import bpy,sys,json,base64,math
from pathlib import Path
root=Path(__file__).resolve().parents[1];sys.path.insert(0,str(root/'work/EmoteStudio/engine'))
from porter_emote_tools.blender_emote_props import apply_props,clear_props
bpy.ops.wm.read_factory_settings(use_empty=True)
rig=bpy.data.objects.new('Clock test rig',bpy.data.armatures.new('Clock test rig'));bpy.context.scene.collection.objects.link(rig);bpy.context.view_layer.objects.active=rig;rig.select_set(True);bpy.ops.object.mode_set(mode='EDIT');bone=rig.data.edit_bones.new('root');bone.head=(0,0,0);bone.tail=(0,0,1);bpy.ops.object.mode_set(mode='OBJECT')
path=root/'recovery/miku-searchlight-render/NS_Emote_JadeTowelGloss_Searchlight.blend'
prop={'Id':'clock','Name':'Searchlight','Data':base64.b64encode(path.read_bytes()).decode(),'Owner':'test','Start':2,'End':7.08,'Bone':'root','Effect':True,'EffectFps':30,'EffectDuration':5.08}
clip={'Fps':30,'Frames':301,'Duration':10,'TimelineOwner':'test','Loop':True}
report=apply_props(rig,{'Props':[prop]},clip)
objects=[o for o in bpy.context.scene.objects if o.get('PorterEmotePropTarget')==rig.name]
assert any(o.type=='LIGHT' for o in objects),'Effect lights lost while appending'
anchor=next(o for o in objects if o.get('EmotePropId')=='clock' and o.type=='EMPTY')
for frame,visible in [(1,False),(62,True),(214,False),(301,False)]:
 bpy.context.scene.frame_set(frame);assert (max(anchor.scale)>1e-4)==visible,(frame,list(anchor.scale))
mesh=next(o for o in objects if o.type=='MESH' and o.get('PorterEffectSamples'))
assert len(json.loads(mesh['PorterEffectSamples'])['colours'])==301
assert all(math.isfinite(v) for o in objects for v in o.matrix_world[0])
out=root/'recovery/miku-clock-check';out.mkdir(exist_ok=True);bpy.ops.wm.save_as_mainfile(filepath=str(out/'effect-clock.blend'))
clear_props(rig);assert not any(o.get('PorterEmotePropTarget')==rig.name for o in bpy.context.scene.objects),'Stale effects after clearing'
print('PASS baked transforms, material clock, particle lights, timed visibility, looping boundary, packed save and removal')
