import bpy,json,sys,math
from mathutils import Vector
from pathlib import Path
source=Path(sys.argv[sys.argv.index('--')+1]);bpy.ops.wm.open_mainfile(filepath=str(source),use_scripts=False)
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.get('PorterEmotePropTarget')]
assert len(meshes)==1,[(o.name,o.type) for o in bpy.context.scene.objects]
mesh=meshes[0];points=[];images=[i for i in bpy.data.images if i.packed_file]
for frame in [1,15,30,60,90,120,150,183,184]:
 bpy.context.scene.frame_set(frame);deps=bpy.context.evaluated_depsgraph_get();ob=mesh.evaluated_get(deps);geo=ob.to_mesh();center=sum((ob.matrix_world@v.co for v in geo.vertices),Vector())/len(geo.vertices);points.append([frame,*center]);ob.to_mesh_clear()
assert images,'Prop/skin textures not packed'
assert max(p[3] for p in points)-min(p[3] for p in points)>.2,'Basketball has no bounce'
assert all(math.isfinite(v) for p in points for v in p),'Invalid prop transform'
result={'prop':mesh.name,'packedImages':len(images),'samples':points,'animations':[o.animation_data.action.name for o in bpy.context.scene.objects if o.get('PorterEmotePropTarget') and o.animation_data and o.animation_data.action]}
print('PROP_VALIDATION '+json.dumps(result));Path(str(source)+'.props-check.json').write_text(json.dumps(result,indent=2))
