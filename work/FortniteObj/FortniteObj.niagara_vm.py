"""Bounded scalar reader for authored CPU Niagara VectorVM programs.

Instruction numbers are the public EVectorVMOp interface. This does not execute
native code or substitute named effects when an instruction/interface is unknown.
"""
import math, random, struct

class NiagaraError(ValueError): pass

_F=struct.Struct('<f');_U=struct.Struct('<I')
def bits(value):
    try:return _U.unpack(_F.pack(float(value)))[0]
    except OverflowError:return 0xff800000 if value<0 else 0x7f800000
def floating(value):return _F.unpack(_U.pack(value&0xffffffff))[0]
def signed(value):return value if value<0x80000000 else value-0x100000000
def mask(value):return 0xffffffff if value else 0
def _divide(a,b):return a/b if b else (math.nan if not a else math.copysign(math.inf,a))
def _call(fn,*args):
    try:return fn(*args)
    except ValueError:return math.nan
    except OverflowError:return math.inf

class VectorField:
    """Trilinear, cell-centred sampling of a static RGBA16F vector volume."""
    def __init__(self,properties,data):
        self.size=tuple(properties.get('Size'+axis,0) for axis in 'XYZ')
        if any(not isinstance(n,int) or n<1 or n>256 for n in self.size):raise NiagaraError('Invalid vector field dimensions')
        if len(data)!=math.prod(self.size)*8:raise NiagaraError('Vector field payload size mismatch')
        bounds=properties.get('Bounds',{})
        self.minimum=tuple(bounds['Min'][axis] for axis in 'XYZ')
        self.extent=tuple(bounds['Max'][axis]-low for axis,low in zip('XYZ',self.minimum))
        if any(not math.isfinite(n) or n<=1e-8 for n in self.extent):raise NiagaraError('Invalid vector field bounds')
        self.data=data
    def sample(self,position,tiles):
        axes=[]
        for value,minimum,extent,size,tile in zip(position,self.minimum,self.extent,self.size,tiles):
            point=(value-minimum)/extent*size-.5
            if not math.isfinite(point):raise NiagaraError('Non-finite vector field coordinate')
            lo=math.floor(point);blend=point-lo
            index=lambda n:n%size if tile else max(0,min(size-1,n))
            axes.append(((index(lo),1-blend),(index(lo+1),blend)))
        result=[0.,0.,0.]
        sx,sy,_=self.size
        for x,wx in axes[0]:
            for y,wy in axes[1]:
                for z,wz in axes[2]:
                    sample=struct.unpack_from('<4e',self.data,((z*sy+y)*sx+x)*8)
                    for component in range(3):result[component]+=sample[component]*wx*wy*wz
        return result

# Source count; the destination follows the input operands.
_UNARY={7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,23,24,26,27,32,33,35,51,52,53,54,64,70,71,72,73,74,75,76}
_TERNARY={5,6,28,43,48,90}
def decode(vm):
    data=bytes(vm.get('ByteCode',{}).get('Data',[]))
    if not data or len(data)>16*1024*1024:raise NiagaraError('Missing or oversized CPU particle program')
    funcs=vm.get('CalledVMExternalFunctions',[]);pc=0;result=[]
    def byte():
        nonlocal pc
        if pc>=len(data):raise NiagaraError('Truncated particle instruction')
        value=data[pc];pc+=1;return value
    def words(count):
        nonlocal pc
        if pc+count*2>len(data):raise NiagaraError('Truncated particle operands')
        values=struct.unpack_from('<'+'H'*count,data,pc);pc+=count*2;return values
    while pc<len(data):
        start=pc;op=byte();flags=0
        if op==0:
            if any(data[pc:]):raise NiagaraError('Unexpected data after particle program')
            return result
        if 1<=op<=76 or op in (89,90):
            count=1 if op in _UNARY else 3 if op in _TERNARY or op==36 else 2
            flags=byte();args=words(count+1)
        elif 77<=op<=82:args=words(3)
        elif 83<=op<=85:flags=byte();args=words(4)
        elif op==86:flags=byte();args=words(3)
        elif op==87:
            index=words(1)[0]
            if index>=len(funcs):raise NiagaraError('Particle interface index outside function table')
            fn=funcs[index];args=(index,*words(len(fn['InputParamLocations'])+fn['NumOutputs']))
        elif op in (88,91):args=words(1)
        elif op==92:args=()
        else:raise NiagaraError('Unsupported particle instruction '+str(op)+' at '+str(start))
        result.append((op,flags,args))
        if len(result)>100000:raise NiagaraError('Particle instruction budget exceeded')
    raise NiagaraError('Particle program has no end instruction')

class Program:
    def __init__(self,vm,interfaces=None):
        self.vm=vm;self.instructions=decode(vm);self.functions=vm.get('CalledVMExternalFunctions',[])
        self.interfaces=interfaces or {};self.random=random.Random(0)
    def run(self,constants,datasets,index=0):
        registers={};outputs={};counters={}
        def constant(offset):
            if offset+4>len(constants):raise NiagaraError('Particle constant outside parameter buffer: '+str(offset))
            return struct.unpack_from('<I',constants,offset)[0]
        def reg(number):
            if number not in registers:raise NiagaraError('Particle register read before assignment: '+str(number))
            return registers[number]
        def store(number,value):
            if number!=65535:
                if number>8192:raise NiagaraError('Particle register limit exceeded')
                registers[number]=int(value)&0xffffffff
        for op,flags,args in self.instructions:
            if op in (91,92):continue
            if op==88:store(args[0],index);continue
            if 77<=op<=82:
                dataset,component,target=args
                if dataset not in datasets:raise NiagaraError('Missing particle input dataset '+str(dataset))
                kind='f' if op in (77,80) else 'i' if op in (78,81) else 'h'
                store(target,datasets[dataset].get((kind,component),0));continue
            if 83<=op<=85:
                dataset,which,source,component=args
                if signed(reg(which))>=0:
                    kind='f' if op==83 else 'i' if op==84 else 'h'
                    outputs.setdefault(dataset,{})[(kind,component)]=constant(source) if flags&1 else reg(source)
                continue
            if op==86:
                dataset,valid,target=args;keep=constant(valid) if flags&1 else reg(valid)
                if keep:counters[dataset]=counters.get(dataset,-1)+1;store(target,counters[dataset])
                else:store(target,-1)
                continue
            if op==87:
                function=self.functions[args[0]];count=len(function['InputParamLocations'])
                values=[reg(v&32767) if v&32768 else constant(v) for v in args[1:1+count]]
                result=self.external(function,values)
                if len(result)!=function['NumOutputs']:raise NiagaraError('Particle interface output count mismatch')
                for target,value in zip(args[1+count:],result):store(target,value)
                continue
            values=[constant(v) if flags&(1<<i) else reg(v) for i,v in enumerate(args[:-1])]
            a=[floating(v) for v in values];i=[signed(v) for v in values]
            result=None;integer=False
            if op==1:result=a[0]+a[1]
            elif op==2:result=a[0]-a[1]
            elif op==3:result=a[0]*a[1]
            elif op==4:result=a[0]/a[1] if abs(a[1])>1e-8 else 0.0
            elif op==5:result=a[0]*a[1]+a[2]
            elif op==6:result=a[0]+(a[1]-a[0])*a[2]
            elif op==7:result=1/a[0] if abs(a[0])>1e-8 else 0.0
            elif op==8:result=1/math.sqrt(a[0]) if a[0]>1e-8 else 0.0
            elif op==9:result=math.sqrt(a[0]) if a[0]>1e-8 else 0.0
            elif op==10:result=-a[0]
            elif op==11:result=abs(a[0])
            elif op==12:result=_call(math.exp,a[0])
            elif op==13:result=_call(math.pow,2,a[0])
            elif op==14:result=math.log(a[0]) if a[0]>0 else 0.0
            elif op==15:result=_call(math.log2,a[0])
            elif op in (16,17,18,19,20,21):result=_call({16:math.sin,17:math.cos,18:math.tan,19:math.asin,20:math.acos,21:math.atan}[op],a[0])
            elif op==22:result=math.atan2(a[0],a[1])
            elif op==23:result=_call(math.ceil,a[0])
            elif op==24:result=_call(math.floor,a[0])
            elif op==25:result=_call(math.fmod,*a)
            elif op==26:result=a[0]-_call(math.floor,a[0])
            elif op==27:result=_call(math.trunc,a[0])
            elif op==28:result=min(max(a[0],a[1]),a[2])
            elif op==29:result=min(a)
            elif op==30:result=max(a)
            elif op==31:result=_call(math.pow,*a) if a[0]>1e-8 else 0.0
            elif op==32:result=_call(round,a[0])
            elif op==33:result=(a[0]>0)-(a[0]<0)
            elif op==34:result=1.0 if a[1]>=a[0] else 0.0
            elif op==35:result=self.random.random()*a[0]
            elif 37<=op<=42:result=mask({37:lambda:a[0]<a[1],38:lambda:a[0]<=a[1],39:lambda:a[0]>a[1],40:lambda:a[0]>=a[1],41:lambda:a[0]==a[1],42:lambda:a[0]!=a[1]}[op]());integer=True
            elif op==43:result=values[1] if values[0] else values[2];integer=True
            elif op==44:result=i[0]+i[1];integer=True
            elif op==45:result=i[0]-i[1];integer=True
            elif op==46:result=i[0]*i[1];integer=True
            elif op==47:result=math.trunc(i[0]/i[1]) if i[1] else 0;integer=True
            elif op==48:result=min(max(i[0],i[1]),i[2]);integer=True
            elif op==49:result=min(i);integer=True
            elif op==50:result=max(i);integer=True
            elif op==51:result=abs(i[0]);integer=True
            elif op==52:result=-i[0];integer=True
            elif op==53:result=(i[0]>0)-(i[0]<0);integer=True
            elif op==54:result=self.random.randrange(max(1,i[0]));integer=True
            elif 55<=op<=60:result=mask({55:lambda:i[0]<i[1],56:lambda:i[0]<=i[1],57:lambda:i[0]>i[1],58:lambda:i[0]>=i[1],59:lambda:i[0]==i[1],60:lambda:i[0]!=i[1]}[op]());integer=True
            elif op in (61,67):result=values[0]&values[1];integer=True
            elif op in (62,68):result=values[0]|values[1];integer=True
            elif op in (63,69):result=values[0]^values[1];integer=True
            elif op in (64,70):result=~values[0];integer=True
            elif op==65:result=values[0]<<(i[1]&31);integer=True
            elif op==66:result=i[0]>>(i[1]&31);integer=True
            elif op==71:result=math.trunc(a[0]) if math.isfinite(a[0]) else -2147483648;integer=True
            elif op==72:result=float(i[0])
            elif op==73:result=mask(a[0]!=0);integer=True
            elif op==74:result=float(bool(values[0]))
            elif op==75:result=mask(values[0]!=0);integer=True
            elif op==76:result=int(bool(values[0]));integer=True
            else:raise NiagaraError('Unsupported particle operation '+str(op))
            store(args[-1],result if integer else bits(result))
        return outputs

    def external(self,function,values):
        owner=function['OwnerName'];entry=self.interfaces.get(owner)
        if entry is None:raise NiagaraError('Unbound particle interface '+owner)
        kind=entry.get('Type','');props=entry.get('Properties',{});name=function['Name'];count=function['NumOutputs']
        if name=='SampleField' and kind=='NiagaraDataInterfaceVectorField':
            field=entry.get('_VectorField')
            if field is None:raise NiagaraError('Missing vector field payload: '+props.get('Field',{}).get('ObjectPath',owner))
            return [bits(v) for v in field.sample([floating(v) for v in values[-3:]],[props.get('bTile'+axis,False) for axis in 'XYZ'])]
        if name.startswith('Sample') and name.endswith('Curve'):
            table=props.get('ShaderLUT',[]);samples=len(table)//count
            if samples==0:raise NiagaraError('Particle curve has no samples: '+owner)
            # Constant authored curves contain one sample and an infinite inverse
            # time range. Sampling their range would introduce NaNs unnecessarily.
            if samples==1:return [bits(v) for v in table[:count]]
            time=floating(values[-1]);minimum=props.get('LUTMinTime',0);scale=props.get('LUTInvTimeRange',1)
            at=max(0,min(samples-1,(time-minimum)*scale*(samples-1)));lo=int(at);hi=min(samples-1,lo+1);blend=at-lo
            return [bits(table[lo*count+c]*(1-blend)+table[hi*count+c]*blend) for c in range(count)]
        if name=='IsActive':
            platforms=props.get('Platforms',props.get('PlatformSet',{}));return [mask(platforms.get('QualityLevelMask',-1)&8)]
        if name=='Get' and 'Array' in kind:
            data=next((props[k] for k in ('ColorData','VectorData','Vector2DData','FloatData','IntData','BoolData','QuatData') if k in props),[])
            if not data:return [0]*count
            item=data[max(0,min(len(data)-1,signed(values[-1])))];components=('R','G','B','A') if 'Color' in kind else ('X','Y','Z','W')
            result=[item.get(c,0) for c in components[:count]] if isinstance(item,dict) else [item]
            integer=kind.endswith(('ArrayInt32','ArrayInt','ArrayBool'))
            return [int(v)&0xffffffff if integer else bits(v) for v in result]
        raise NiagaraError('Unsupported particle interface '+kind+'.'+name)
