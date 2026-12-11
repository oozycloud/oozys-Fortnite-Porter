"""Portable authored emote props: sockets, independent animation and timed visibility."""
import bpy,base64,copy,json,math,tempfile
from pathlib import Path
from mathutils import Matrix,Quaternion,Vector

BASIS=Matrix.Diagonal((1.,-1.,1.,1.))
DISPLAY=Matrix.Rotation(-math.pi/2,4,'Z')

def _transform(value):
    value=value or {};q=value.get('Quaternion') or [0,0,0,1]
    return Matrix.LocRotScale(Vector(value.get('Location',[0,0,0]))/100,Quaternion((q[3],q[0],q[1],q[2])),Vector(value.get('Scale',[1,1,1])))

def _local(bone):
    q=bone['Rotation'];m=Matrix.LocRotScale(Vector(bone['Translation'])/100,Quaternion((q[3],q[0],q[1],q[2])),Vector(bone['Scale']))
    return BASIS@m@BASIS@DISPLAY if bone['Parent']<0 else DISPLAY.inverted()@BASIS@m@BASIS@DISPLAY

def ensure_prop_bones(rig,data,mapping=None):
    """Create only attachment helpers absent from the skin, retaining source tracks."""
    if not data.get('Props'):return {}
    mapping=dict(mapping or {});bones=data.get('Bones',[]);source={b['Name'].casefold():i for i,b in enumerate(bones)}
    targets={b.get('SourceName',b.name).casefold():b.name for b in rig.data.bones}
    targets.update({s.casefold():t for s,t in mapping.items() if t in rig.data.bones});created={};pending=set()
    for prop in data['Props']:
        name=prop.get('Bone','').casefold()
        while name in source and name not in targets:
            if name in pending:break
            pending.add(name);b=bones[source[name]];name=bones[b['Parent']]['Name'].casefold() if b['Parent']>=0 else ''
    if not pending:return created
    old_active=bpy.context.view_layer.objects.active;old_mode=old_active.mode if old_active else 'OBJECT'
    if bpy.context.object and bpy.context.object.mode!='OBJECT':bpy.ops.object.mode_set(mode='OBJECT')
    rig.hide_set(False);bpy.context.view_layer.objects.active=rig;bpy.ops.object.mode_set(mode='EDIT')
    visiting=set()
    def add(name):
        if name in targets:return rig.data.edit_bones[targets[name]]
        if name in visiting:raise ValueError('Cycle in prop attachment bones')
        visiting.add(name);b=bones[source[name]];parent=add(bones[b['Parent']]['Name'].casefold()) if b['Parent']>=0 else None
        target=rig.data.edit_bones.new('emote_'+b['Name']);target.use_deform=False;target.length=.025
        target.matrix=(parent.matrix@_local(b)) if parent else _local(b)
        target.parent=parent;targets[name]=target.name;created[b['Name']]=target.name;visiting.remove(name);return target
    try:
        for name in pending:add(name)
    finally:bpy.ops.object.mode_set(mode='OBJECT')
    for source_name,target_name in created.items():rig.data.bones[target_name]['SourceName']=source_name;rig.data.bones[target_name]['Emote attachment helper']=True
    if old_active and old_active.name in bpy.data.objects:
        bpy.context.view_layer.objects.active=old_active
        if old_mode=='POSE' and old_active.type=='ARMATURE':bpy.ops.object.mode_set(mode='POSE')
    return created

def clear_props(rig):
    for obj in list(bpy.context.scene.objects):
        if obj.get('PorterEmotePropTarget')==rig.name:bpy.data.objects.remove(obj,do_unlink=True)

def _clock(prop,clip):
    if prop.get('Owner')==clip.get('TimelineOwner'):return float(clip.get('TimelineStart',0)),float(clip.get('TimelineRate',1))
    if prop.get('Owner')==clip.get('Source'):return float(clip.get('LoopSourceStart',0)),float(clip.get('SourceRate',1))
    return None

def _load(prop):
    if not prop.get('Data'):raise ValueError('Emote prop data is missing; re-export this emote.')
    if len(prop['Data'])>180_000_000:raise ValueError('Emote prop is too large.')
    raw=base64.b64decode(prop['Data'],validate=True)
    if not (raw.startswith(b'BLENDER') or raw.startswith(bytes.fromhex('28b52ffd')) or raw.startswith(bytes.fromhex('1f8b'))):raise ValueError('Invalid embedded prop model.')
    with tempfile.TemporaryDirectory(prefix='porter-emote-prop-') as temp:
        path=Path(temp)/'prop.blend';path.write_bytes(raw)
        with bpy.data.libraries.load(str(path),link=False) as (available,loaded):loaded.objects=list(available.objects)
    objects=[o for o in loaded.objects if o and (o.type in {'MESH','ARMATURE','EMPTY'} or o.type=='LIGHT' and o.get('PorterEffect'))]
    for obj in loaded.objects:
        if obj and obj not in objects:bpy.data.objects.remove(obj,do_unlink=True)
    return objects

def _retime_effect(objects,prop,clip,start,rate,last,fps):
    source_fps=float(prop['EffectFps']);duration=float(prop['EffectDuration'])
    source_frames=[]
    for frame in range(1,last+1):
        now=start if clip.get('Loop') and frame==last else start+(frame-1)/fps*rate
        source_frames.append(1+max(0,min(duration,now-float(prop['Start'])))*source_fps)
    blocks=set(objects)
    for obj in objects:
        if obj.type=='LIGHT':blocks.add(obj.data)
        if obj.type=='MESH':
            for material in obj.data.materials:
                if material and material.node_tree:blocks.add(material.node_tree)
        if obj.get('PorterEffectSamples'):
            data=json.loads(obj['PorterEffectSamples']);values=data['colours']
            obj['PorterEffectSamples']=json.dumps({'fps':fps,'colours':[values[max(0,min(len(values)-1,round(frame-1)))] for frame in source_frames]},separators=(',',':'))
        if obj.get('PorterEffectLightSamples'):
            data=json.loads(obj['PorterEffectLightSamples']);values=data['values']
            obj['PorterEffectLightSamples']=json.dumps({'fps':fps,'values':[values[max(0,min(len(values)-1,round(frame-1)))] for frame in source_frames]},separators=(',',':'))
    for block in blocks:
        animation=block.animation_data
        if not animation or not animation.action:continue
        if animation.action.users>1:animation.action=animation.action.copy()
        for layer in animation.action.layers:
            for strip in layer.strips:
                for bag in strip.channelbags:
                    for curve in bag.fcurves:
                        values=[curve.evaluate(frame) for frame in source_frames]
                        interpolation=curve.keyframe_points[0].interpolation if curve.keyframe_points else 'LINEAR'
                        curve.keyframe_points.clear();curve.keyframe_points.add(last)
                        curve.keyframe_points.foreach_set('co',[n for frame,value in enumerate(values,1) for n in (frame,value)])
                        for point in curve.keyframe_points:point.interpolation=interpolation
                        curve.update()

def apply_props(rig,data,clip,bone_map=None):
    """Apply one selected clip. Every supported prop is baked to the same clock."""
    props=data.get('Props',[])
    if not props:clear_props(rig);return []
    previous={o for o in bpy.context.scene.objects if o.get('PorterEmotePropTarget')==rig.name}
    try:from .blender_animation import apply_animation
    except ImportError:from blender_animation import apply_animation
    scene=bpy.context.scene;settings=(scene.render.fps,scene.render.fps_base,scene.frame_start,scene.frame_end,scene.frame_current)
    fps=float(clip['Fps']);frames=int(clip.get('LoopFrames') or clip['Frames']);duration=float(clip.get('Duration',(frames-1)/fps));last=max(frames,round(duration*fps)+1)
    bone_map=bone_map or {};targets={b.get('SourceName',b.name).casefold():b.name for b in rig.data.bones};targets.update({k.casefold():v for k,v in bone_map.items() if v in rig.data.bones})
    report=[]
    if bpy.context.object and bpy.context.object.mode!='OBJECT':bpy.ops.object.mode_set(mode='OBJECT')
    try:
        for prop in props:
            clock=_clock(prop,clip)
            if clock is None:continue
            start,rate=clock;end=start+duration*rate
            if float(prop['End'])<=start or float(prop['Start'])>end:continue
            source_bone=prop.get('Bone','');target=targets.get(source_bone.casefold())
            if source_bone and not target:raise ValueError('Missing emote prop attachment bone: '+source_bone)
            objects=_load(prop)
            if not any(o.type=='MESH' for o in objects):raise ValueError('Emote prop has no mesh: '+prop['Name'])
            if prop.get('Effect'):_retime_effect(objects,prop,clip,start,rate,last,fps)
            anchor=bpy.data.objects.new('Emote prop · '+prop['Name'],None);scene.collection.objects.link(anchor)
            anchor['PorterEmotePropTarget']=rig.name;anchor['EmotePropId']=prop['Id'];anchor['EmotePropSource']=prop.get('Source','');anchor['EmotePropSocket']=prop.get('Socket','')
            offset=_transform(prop.get('SocketTransform'))@_transform(prop.get('Offset'))
            anchor.rotation_mode='QUATERNION'
            if target:
                anchor.matrix_basis=DISPLAY.inverted()@BASIS@offset@BASIS
                constraint=anchor.constraints.new('CHILD_OF');constraint.target=rig;constraint.subtarget=target;constraint.inverse_matrix=Matrix.Identity(4)
                if not prop.get('InheritScale') or prop.get('AbsoluteScale'):
                    constraint.use_scale_x=constraint.use_scale_y=constraint.use_scale_z=False
            else:anchor.parent=rig;anchor.matrix_basis=BASIS@offset@BASIS
            roots=[o for o in objects if o.parent not in objects]
            for obj in objects:
                if not obj.users_collection:scene.collection.objects.link(obj)
                obj['PorterEmotePropTarget']=rig.name;obj['EmotePropId']=prop['Id'];obj.hide_set(False);obj.hide_viewport=False;obj.hide_render=False
            for obj in roots:obj.parent=anchor
            base_scale=anchor.scale.copy()
            for frame in range(1,last+1):
                now=start if clip.get('Loop') and frame==last else start+(frame-1)/fps*rate
                visible=float(prop['Start'])-1e-5<=now<float(prop['End'])-1e-5
                anchor.scale=base_scale*(1 if visible else .000001);anchor.keyframe_insert('scale',frame=frame,group='Prop visibility')
            for layer in anchor.animation_data.action.layers:
                for strip in layer.strips:
                    for bag in strip.channelbags:
                        for curve in bag.fcurves:
                            for point in curve.keyframe_points:point.interpolation='CONSTANT'
            animated=False;own=next((o for o in objects if o.type=='ARMATURE'),None);animation=prop.get('Animation')
            if own and animation and animation.get('Clips'):
                animation=copy.deepcopy(animation)
                for b in animation.get('Bones',[]):b['TranslationMode']='Animation'
                for c in animation['Clips']:
                    for b in c.get('Bones',[]):b['TranslationMode']='Animation'
                applied=apply_animation(own,animation);chosen=next((r for r in applied if r.get('Active')),applied[0]);ownfps=float(chosen['Fps']);length=float(chosen['Duration']);samples=[]
                for frame in range(1,last+1):
                    seconds=max(0,start+(frame-1)/fps*rate-float(prop['Start']))
                    if prop.get('Loop') and length>0:seconds%=length
                    else:seconds=min(seconds,length)
                    source_frame=1+seconds*ownfps;scene.frame_set(int(source_frame),subframe=source_frame%1)
                    samples.append([(pb.location.copy(),pb.rotation_quaternion.copy(),pb.scale.copy()) for pb in own.pose.bones])
                if clip.get('Loop'):samples[-1]=[(p.copy(),q.copy(),s.copy()) for p,q,s in samples[0]]
                own.animation_data.action=bpy.data.actions.new('Emote prop animation · '+prop['Name'])
                for frame,pose in enumerate(samples,1):
                    for pb,(p,q,s) in zip(own.pose.bones,pose):
                        pb.rotation_mode='QUATERNION';pb.location=p;pb.rotation_quaternion=q;pb.scale=s
                        for channel in ('location','rotation_quaternion','scale'):pb.keyframe_insert(channel,frame=frame,group=pb.name)
                animated=True
            report.append({'Name':prop['Name'],'Socket':prop.get('Socket'),'Bone':target,'Animated':animated or bool(prop.get('Effect')),'Effect':bool(prop.get('Effect')),'Start':prop['Start'],'End':prop['End'],'Meshes':sum(o.type=='MESH' for o in objects)})
        for obj in previous:bpy.data.objects.remove(obj,do_unlink=True)
    except Exception:
        for obj in list(bpy.context.scene.objects):
            if obj not in previous and obj.get('PorterEmotePropTarget')==rig.name:bpy.data.objects.remove(obj,do_unlink=True)
        raise
    finally:
        scene.render.fps,scene.render.fps_base,scene.frame_start,scene.frame_end=settings[:4];scene.frame_set(settings[4])
    rig['Emote prop report']=json.dumps(report);return report
