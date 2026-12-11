"""Bounded offline stepping of exported CPU Niagara systems.

Development adapter: produces particle samples, not a renderer. Unknown data
interfaces are reported per emitter; they are never replaced with dummy effects.
"""
import importlib.util
import math
import struct
from pathlib import Path

_vm_path=Path(__file__).with_name('FortniteObj.niagara_vm.py')
if not _vm_path.exists():_vm_path=Path(__file__).with_name('niagara_vm.py')
_spec = importlib.util.spec_from_file_location('porter_niagara_vm', _vm_path)
vm = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(vm)


class Layout:
    def __init__(self, data):
        self.variables = dict(zip((v['Name'] for v in data['Variables']), data['VariableLayouts']))

    def read(self, row, name):
        layout = self.variables.get(name)
        if layout is None:
            raise vm.NiagaraError('Missing compiled variable ' + name)
        info = layout['LayoutInfo']
        return ([vm.floating(row.get(('f', layout['FloatComponentStart'] + i), 0)) for i in range(info['NumFloatComponents'])]
                + [vm.signed(row.get(('i', layout['Int32ComponentStart'] + i), 0)) for i in range(info['NumInt32Components'])])

    def values(self, row):
        return {name: self.read(row, name) for name in self.variables}

    def native(self, row, name):
        """Restore native struct order, including SpawnInfo's mixed int/float fields."""
        layout = self.variables[name]
        info = layout['LayoutInfo']
        offsets = info['ComponentsOffsets']
        result = {}
        at = 0
        for kind, key, start in [('f', 'NumFloatComponents', 'FloatComponentStart'), ('i', 'NumInt32Components', 'Int32ComponentStart')]:
            count = info[key]
            for i, offset in enumerate(offsets[at:at + count]):
                raw = row.get((kind, layout[start] + i), 0)
                result[offset] = vm.floating(raw) if kind == 'f' else vm.signed(raw)
            at += count * 2
        return result


def _bind(target, mapping, raw):
    for key, kind in [('FloatOffsets', 'f'), ('Int32Offsets', 'i')]:
        for item in mapping.get(key, []):
            offset = item['ParameterOffset']
            if offset < 0 or offset + 4 > len(raw):
                raise vm.NiagaraError('Compiled binding outside parameter buffer')
            target[(kind, item['DataSetComponentOffset'])] = struct.unpack_from('<I', raw, offset)[0]


class Simulation:
    def __init__(self, objects, users=None, fps=30, max_particles=2048, vector_fields=None):
        if not 1 <= fps <= 240 or not 1 <= max_particles <= 10000:
            raise vm.NiagaraError('Invalid simulation limits')
        self.objects = objects
        self.vector_fields = vector_fields or {}
        self.system = next(o for o in objects if o['Type'] == 'NiagaraSystem')
        self.props = self.system['Properties']
        self.compiled = self.props['SystemCompiledData']
        self.layout = Layout(self.compiled['DataSetCompiledData'])
        self.users = {'User.bIsFrontEnd': -1, 'User.bIsFrontEndPreview': -1, **(users or {})}
        self.dt = 1 / fps
        self.frame = 0
        self.max_particles = max_particles
        self.errors = {}
        self.state = {}
        self.emitters = []
        self.spawn = self._system_program('Spawn')
        self.update = self._system_program('Update')
        for handle, compiled in zip(self.props['EmitterHandles'], self.system['EmitterCompiledStructs']):
            if not handle.get('bIsEnabled', True):
                continue
            try:
                emitter = self._object(handle['VersionedInstance']['Emitter'])
                versions = emitter['Properties']['VersionData']
                version = next((v for v in versions if v.get('Version', {}).get('VersionGuid') == handle['VersionedInstance']['Version']), versions[0])
                if not version.get('SimTarget', '').endswith('CPUSim'):
                    raise vm.NiagaraError('GPU particle simulation is not supported')
                scripts = []
                for kind, usages in [('Spawn', ('ParticleSpawnScriptInterpolated', 'ParticleSpawnScript')), ('Update', ('ParticleUpdateScript',))]:
                    entry = next(e['Value'] for e in self.props['ScriptRuntimeCookedDataMap']
                                 if e['Key']['EmitterHandleId'] == handle['Id'] and e['Key']['ScriptUsage'].split('::')[-1] in usages)
                    interfaces = self._interfaces(entry)
                    script = self._object(version[kind + 'ScriptProps']['Script'])
                    scripts.append((vm.Program(script['Properties']['CachedScriptVM'], interfaces), entry['CookedExecutionParameterStore']))
                self.emitters.append(dict(name=handle['Name'], compiled=compiled, layout=Layout(compiled['DataSetCompiledData']), scripts=scripts,
                                          rows={}, total=0, previous=None))
            except (vm.NiagaraError, KeyError, StopIteration, IndexError) as exc:
                self.errors[handle['Name']] = str(exc)

    def _object(self, reference):
        return self.objects[int(reference['ObjectPath'].rsplit('.', 1)[-1])]

    def _interfaces(self,entry):
        result={}
        for binding in entry['CookedScriptRuntimeCompiledData']['ResolvedDataInterfaces']:
            interface=self._object(binding['ResolvedDataInterface'])
            field_path=interface.get('Properties',{}).get('Field',{}).get('ObjectPath','').rsplit('.',1)[0]
            if field_path in self.vector_fields:
                interface={**interface,'_VectorField':self.vector_fields[field_path]}
            result[binding['CompileName']]=interface
        return result

    def _system_program(self, kind):
        script = self._object(self.props['System' + kind + 'Script'])
        entry = next(e['Value'] for e in self.props['ScriptRuntimeCookedDataMap']
                     if e['Key']['ScriptUsage'].endswith('::System' + kind + 'Script'))
        interfaces = self._interfaces(entry)
        return vm.Program(script['Properties']['CachedScriptVM'], interfaces), entry['CookedExecutionParameterStore']

    def _buffers(self, emitter=None):
        age = self.frame * self.dt
        global_data = struct.pack('<5f3i', self.dt, self.dt, 1 / self.dt, age, age, 3, 0, 0)
        system = bytearray(64)
        struct.pack_into('<f', system, 12, age)
        struct.pack_into('<3i', system, 20, self.frame, len(self.emitters), len(self.emitters))
        owner = bytearray(512)
        for matrix in range(6):
            struct.pack_into('<16f', owner, matrix * 64, *[1 if n % 5 == 0 else 0 for n in range(16)])
        struct.pack_into('<4f', owner, 384, 0, 0, 0, 1)
        for offset, values in [(432, (1, 0, 0)), (448, (0, 1, 0)), (464, (0, 0, 1)), (480, (1, 1, 1))]:
            struct.pack_into('<3f', owner, offset, *values)
        def state_value(key, fallback):
            reference = emitter['compiled'].get(key) if emitter else None
            if reference and reference['Name'] in self.layout.variables and self.state:
                return self.layout.read(self.state, reference['Name'])[0]
            return fallback
        emitter_data = struct.pack('<2i2f4i', len(emitter['rows']) if emitter else 0, emitter['total'] if emitter else 0, 1,
                                   state_value('EmitterAgeVar', age), state_value('EmitterRandomSeedVar', 0),
                                   state_value('EmitterInstanceSeedVar', 0), 0, 0)
        return global_data, bytes(system), bytes(owner), emitter_data

    def _external(self, store, overrides=None):
        raw = bytearray(store['ParameterData'])
        values = {**self.users, **(overrides or {})}
        for item in store['SortedParameterOffsets']:
            name = item['Name'].removeprefix('PREV_')
            if name not in values:
                continue
            kind = item['TypeDef']['ClassStructOrEnum']['ObjectName']
            struct.pack_into('<i' if 'NiagaraInt' in kind or 'NiagaraBool' in kind else '<f', raw, item['Offset'], values[name])
        return raw

    def _system_step(self, kind):
        program, store = self.spawn if kind == 'Spawn' else self.update
        global_data, system, owner, _ = self._buffers()
        inputs = {}
        for suffix, raw in [('Global', global_data), ('System', system), ('Owner', owner)]:
            _bind(inputs, self.compiled.get(kind + 'Instance' + suffix + 'Binding', {}), raw)
        bindings = self.compiled.get(kind + 'InstanceEmitterBindings', [])
        by_name = {e['name']: e for e in self.emitters}
        for handle, binding in zip(self.props['EmitterHandles'], bindings):
            _bind(inputs, binding, self._buffers(by_name.get(handle['Name']))[-1])
        constants = global_data + self._external(store) + bytes(program.vm['ScriptLiterals'])
        self.state = program.run(constants, {0: self.state, 1: inputs}).get(0, {})

    def _particle_constants(self, emitter, program, store, overrides):
        prefix = b''.join(self._buffers(emitter))
        external = self._external(store, overrides)
        size = store['ParameterSize']
        body = prefix + external[:size]
        if len(external) > size:
            body += (emitter['previous'] or prefix) + external[size:]
        return body + bytes(program.vm['ScriptLiterals'])

    def step(self):
        if self.frame >= 14400:
            raise vm.NiagaraError('Simulation frame limit exceeded')
        if self.frame == 0:
            self._system_step('Spawn')
        self._system_step('Update')
        samples = {}
        for emitter in self.emitters:
            name = emitter['name']
            if name in self.errors:
                continue
            try:
                update, store = emitter['scripts'][1]
                constants = self._particle_constants(emitter, update, store, {'Engine.ExecutionCount': len(emitter['rows'])})
                alive = {}
                for index, (identity, row) in enumerate(emitter['rows'].items()):
                    result = update.run(constants, {0: row}, index).get(0)
                    if result:
                        alive[identity] = result
                emitter['rows'] = alive
                spawn, store = emitter['scripts'][0]
                for attribute in emitter['compiled']['SpawnAttributes']:
                    spawn_info = self.layout.native(self.state, attribute)
                    count = spawn_info.get(0, 0)
                    if not isinstance(count, int) or count < 0 or count + len(emitter['rows']) > self.max_particles:
                        raise vm.NiagaraError('Particle spawn limit exceeded')
                    overrides = {'Engine.ExecutionCount': count, name + '.SpawnInterval': spawn_info.get(8, 0),
                                 name + '.InterpSpawnStartDt': spawn_info.get(4, 0), name + '.SpawnGroup': spawn_info.get(12, 0)}
                    constants = self._particle_constants(emitter, spawn, store, overrides)
                    base = emitter['total']
                    for index in range(count):
                        result = spawn.run(constants, {0: {}}, index).get(0)
                        if result:
                            emitter['rows'][base + index] = result
                    emitter['total'] += count
                emitter['previous'] = b''.join(self._buffers(emitter))
                samples[name] = {identity: emitter['layout'].values(row) for identity, row in emitter['rows'].items()}
                for row in samples[name].values():
                    for attribute, values in row.items():
                        if any(not math.isfinite(v) for v in values):
                            raise vm.NiagaraError('Non-finite particle sample: ' + attribute)
            except (vm.NiagaraError, KeyError, IndexError, struct.error, ValueError) as exc:
                self.errors[name] = str(exc)
                emitter['rows'].clear()
                samples.pop(name, None)
        self.frame += 1
        return samples
