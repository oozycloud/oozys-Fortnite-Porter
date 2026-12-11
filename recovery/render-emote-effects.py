import bpy,sys,math,json
from pathlib import Path
from mathutils import Vector
arguments=sys.argv[sys.argv.index('--')+1:];out=Path(arguments[0]).resolve();scene=bpy.context.scene;scene.frame_set(int(arguments[1]) if len(arguments)>1 else 16)
points=[obj.matrix_world@Vector(point) for obj in scene.objects if obj.type=='MESH' and max(obj.scale)>1e-5 for point in obj.bound_box]
low=Vector(tuple(min(p[i] for p in points) for i in range(3)));high=Vector(tuple(max(p[i] for p in points) for i in range(3)));center=(low+high)/2;extent=max(high-low)
camera=bpy.data.objects.new('Check camera',bpy.data.cameras.new('Check camera'));scene.collection.objects.link(camera);camera.location=center+Vector((max(3,extent*1.6),-extent*.25,extent*.1));camera.rotation_euler=(center-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.lens=45;scene.camera=camera
world=bpy.data.worlds.new('Check world');scene.world=world;world.color=(.025,.025,.025)
scene.render.engine='CYCLES';scene.cycles.samples=16;scene.render.resolution_x=640;scene.render.resolution_y=640;scene.render.resolution_percentage=100;scene.render.filepath=str(out);scene.view_settings.view_transform='Standard';bpy.ops.render.render(write_still=True)
print(json.dumps({'Objects':len(points)//8,'Bounds':[list(low),list(high)]}))
