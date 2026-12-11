"""Bake authored CPU particles onto portable Blender object/material actions."""
import bpy,json,math,heapq
from pathlib import Path
from mathutils import Matrix,Quaternion,Vector
from niagara_sim import Simulation,vm

BASIS=Matrix.Diagonal((1.,-1.,1.,1.))

def curves(action):
    for layer in action.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                yield from bag.fcurves

def bake(block,samples):
    """Allocate each curve once; per-key insertion is quadratic on dense effects."""
    for path in samples:block.keyframe_insert(data_path=path,frame=1)
    for curve in curves(block.animation_data.action):
        values=samples.get(curve.data_path)
        if values is None:continue
        scalar=isinstance(values[0],(int,float));values=[v if scalar else v[curve.array_index] for v in values]
        curve.keyframe_points.clear();curve.keyframe_points.add(len(values));curve.keyframe_points.foreach_set('co',[n for frame,value in enumerate(values,1) for n in (frame,value)])
        for index,point in enumerate(curve.keyframe_points):
            point.interpolation='CONSTANT' if curve.data_path=='scale' and abs(values[index])<1e-5 else 'LINEAR'
        curve.update()

def binding(properties,name,default):
    return properties.get(name,{}).get('DataSetName') or properties.get(name,{}).get('RootName') or default

def value(row,properties,name,default,default_value):
    return row.get(binding(properties,name,default),default_value)

def pool_particles(rows,properties,mesh_index=None):
    """Reuse scene objects only after a source particle has died."""
    tracks=[];active={};free=[]
    for frame,row in enumerate(rows):
        current={identity:particle for identity,particle in row.items() if mesh_index is None or int(value(particle,properties,'MeshIndexBinding','MeshIndex',[0])[0])==mesh_index}
        for identity in list(active):
            if identity not in current:heapq.heappush(free,active.pop(identity))
        for identity,particle in current.items():
            if identity not in active:
                if free:slot=heapq.heappop(free)
                else:slot=len(tracks);tracks.append({})
                active[identity]=slot
            tracks[active[identity]][frame]=particle
    return tracks

def effect_material(source,spec,folder):
    if not source.get('PorterEffectPruned'):
        keep=set();pending=[node for node in source.node_tree.nodes if node.type=='OUTPUT_MATERIAL']
        while pending:
            node=pending.pop()
            if node in keep:continue
            keep.add(node);pending.extend(link.from_node for socket in node.inputs for link in socket.links)
        for node in list(source.node_tree.nodes):
            if node not in keep:source.node_tree.nodes.remove(node)
        source['PorterEffectPruned']=True
    material=source.copy();material.name=source.name+' · particle'
    tree=material.node_tree;tree.animation_data_clear()
    shader=next((n for n in tree.nodes if n.type=='BSDF_PRINCIPLED'),None)
    if shader is None:raise ValueError('Effect material has no surface shader: '+source.name)
    # Only effect materials are changed. Retain the exported texture/UV network.
    colour=tree.nodes.new('ShaderNodeRGB');colour.label='Authored particle colour'
    alpha=tree.nodes.new('ShaderNodeValue');alpha.label='Authored particle opacity'
    base=shader.inputs['Base Color'];old=base.links[0].from_socket if base.is_linked else None
    maps=spec.get('Maps',{});scalars=spec.get('Scalars',{})
    priority=['effectemissivetex','effectemissivetexture','effectparticletexture','effectbasetexture','effectpointtexture']
    if scalars.get('Use_StarGlowTexture',0) or scalars.get('Use_StarCenterGlowTexture',0):priority=['effectstartexture','effectbasetexture',*priority]
    candidates=[]
    for key,file in maps.items():
        normal=''.join(c for c in key.casefold() if c.isalnum())
        if normal in priority:candidates.append((priority.index(normal),file))
    if candidates:
        file=min(candidates)[1];texture=tree.nodes.new('ShaderNodeTexImage');texture.image=bpy.data.images.load(str(folder/file),check_existing=True);old=texture.outputs['Color']
    multiply=tree.nodes.new('ShaderNodeMixRGB');multiply.blend_type='MULTIPLY';multiply.inputs[0].default_value=1
    if old:tree.links.new(old,multiply.inputs[1])
    else:multiply.inputs[1].default_value=base.default_value
    tree.links.new(colour.outputs[0],multiply.inputs[2]);tree.links.new(multiply.outputs[0],base)
    emission=shader.inputs.get('Emission Color')
    if emission:tree.links.new(multiply.outputs[0],emission)
    if shader.inputs.get('Emission Strength'):shader.inputs['Emission Strength'].default_value=1
    shader.inputs['Roughness'].default_value=1;shader.inputs['Metallic'].default_value=0
    opacity=shader.inputs['Alpha'];original=opacity.links[0].from_socket if opacity.is_linked else None
    if old is not None:
        luminance=tree.nodes.new('ShaderNodeRGBToBW');tree.links.new(old,luminance.inputs[0])
        if original is not None:
            mask=tree.nodes.new('ShaderNodeMath');mask.operation='MULTIPLY';tree.links.new(original,mask.inputs[0]);tree.links.new(luminance.outputs[0],mask.inputs[1]);original=mask.outputs[0]
        else:original=luminance.outputs[0]
    if original is None and 'glow' in spec.get('Source','').casefold():
        uv=tree.nodes.new('ShaderNodeTexCoord');distance=tree.nodes.new('ShaderNodeVectorMath');distance.operation='DISTANCE';distance.inputs[1].default_value=(.5,.5,0);tree.links.new(uv.outputs['UV'],distance.inputs[0])
        edge=tree.nodes.new('ShaderNodeMapRange');edge.inputs['From Min'].default_value=0;edge.inputs['From Max'].default_value=.5;edge.inputs['To Min'].default_value=1;edge.inputs['To Max'].default_value=0;tree.links.new(distance.outputs['Value'],edge.inputs['Value']);original=edge.outputs[0]
    if original:
        mix=tree.nodes.new('ShaderNodeMath');mix.operation='MULTIPLY';tree.links.new(original,mix.inputs[0]);tree.links.new(alpha.outputs[0],mix.inputs[1]);tree.links.new(mix.outputs[0],opacity)
    else:tree.links.new(alpha.outputs[0],opacity)
    if hasattr(material,'surface_render_method'):material.surface_render_method='DITHERED'
    material.use_backface_culling=False
    colours=spec.get('Colors',{})
    factor=colours.get('Base_Color/OpacityMultiply',colours.get('LightConeColor',colours.get('EmissiveColor',[1,1,1,1])))
    particle=spec.get('Scalars',{}).get('EnableParticleColorControl',1)!=0
    return material,colour.outputs[0],alpha.outputs[0],factor,particle

def build_effect(folder,descriptor,specs):
    folder=Path(folder);config=json.loads((folder/descriptor).read_text());objects=json.loads((folder/config['System']).read_text())
    fields={f['Path']:vm.VectorField(f['Properties'],(folder/f['File']).read_bytes()) for f in config['Fields']}
    simulation=Simulation(objects,{'User.MeshInt':config['MeshIndex']},fps=config['Fps'],vector_fields=fields)
    fps=config['Fps'];count=math.ceil(config['Duration']*fps)+1
    if count>1800:raise ValueError('Effect exceeds the 60-second bake limit')
    frames=[];sample_count=0
    for _ in range(count):
        sample=simulation.step();sample_count+=sum(len(rows) for rows in sample.values())
        if sample_count>250000:raise ValueError('Effect exceeds the particle sample budget')
        frames.append(sample)
    if simulation.errors:raise ValueError('Unsupported effect emitters: '+json.dumps(simulation.errors))
    templates={obj.get('SourcePart',obj.name):obj for obj in bpy.context.scene.objects if obj.type=='MESH'}
    renderers={r['ObjectPath']:r for r in config['Renderers']};specs={s['Name']:s for s in specs};created=[]
    for handle in simulation.props['EmitterHandles']:
        emitter=simulation._object(handle['VersionedInstance']['Emitter']);version=emitter['Properties']['VersionData'][0]
        if not version.get('bLocalSpace',False):raise ValueError('World-space particle attachment requires owner motion: '+handle['Name'])
        for reference in version.get('RendererProperties',[]):
            if reference is None:continue
            renderer=renderers.get(reference['ObjectPath'])
            if not renderer:raise ValueError('Unsupported particle renderer: '+reference['ObjectPath'])
            props=renderer['Properties'];sprite=renderer['Type']=='NiagaraSpriteRendererProperties'
            rows=[frame.get(handle['Name'],{}) for frame in frames]
            if renderer['Type']=='NiagaraLightRendererProperties':
                for identity,track in enumerate(pool_particles(rows,props)):
                    light=bpy.data.lights.new('Particle light','POINT');obj=bpy.data.objects.new('FX light · '+handle['Name']+' · '+str(identity),light);bpy.context.scene.collection.objects.link(obj);obj['PorterEffect']=True;created.append(obj)
                    samples=[];positions=[];energies=[];colours=[]
                    for frame,row in enumerate(rows,1):
                        particle=track.get(frame-1);colour=[0,0,0,0]
                        if particle:
                            obj.location=Vector(value(particle,props,'PositionBinding','Position',[0,0,0]))/100;obj.location.y*=-1
                            colour=value(particle,props,'ColorBinding','Color',[1,1,1,1]);radius=value(particle,props,'RadiusBinding','LightRadius',[100])[0]*props.get('RadiusScale',1)/100
                            light.energy=max(colour[:3])*max(radius,0)**2;light.color=[max(0,min(1,v)) for v in colour[:3]];light.shadow_soft_size=max(.01,radius*.05)
                        else:light.energy=0
                        positions.append(list(obj.location));energies.append(light.energy);colours.append(list(light.color))
                        samples.append([*light.color,light.energy])
                    bake(obj,{'location':positions});bake(light,{'energy':energies,'color':colours})
                    obj['PorterEffectLightSamples']=json.dumps({'fps':fps,'values':samples},separators=(',',':'))
                continue
            selected={int(value(particle,props,'MeshIndexBinding','MeshIndex',[0])[0]) if not sprite else 0 for row in rows for particle in row.values()}
            for mesh_index in selected:
                for identity,track in enumerate(pool_particles(rows,props,None if sprite else mesh_index)):
                    if mesh_index<0 or mesh_index>=len(renderer['Templates']):raise ValueError('Particle mesh index outside renderer templates')
                    entry=renderer['Templates'][mesh_index];template=templates[entry['Part']];obj=bpy.data.objects.new('FX · '+handle['Name']+' · '+str(identity),template.data.copy());bpy.context.scene.collection.objects.link(obj)
                    settings=entry.get('Settings',{});mesh_scale=settings.get('Scale',{});pivot=settings.get('PivotOffset',{});rotation=settings.get('Rotation',{})
                    q=(Quaternion((0,0,1),math.radians(rotation.get('Yaw',0))) @ Quaternion((0,1,0),-math.radians(rotation.get('Pitch',0))) @ Quaternion((1,0,0),-math.radians(rotation.get('Roll',0))))
                    local=Matrix.LocRotScale(Vector(tuple(pivot.get(axis,0) for axis in 'XYZ'))/100,q,Vector(tuple(mesh_scale.get(axis,1) for axis in 'XYZ')))
                    obj.data.transform(BASIS@local@BASIS)
                    obj.rotation_mode='QUATERNION';obj['PorterEffect']=True;obj['PorterEffectFacing']=props.get('FacingMode','FaceCamera' if sprite else '');created.append(obj)
                    channels=[]
                    for index,material in enumerate(obj.data.materials):
                        mat,colour,alpha,factor,enabled=effect_material(material,specs.get(material.name,{}),folder);obj.data.materials[index]=mat;channels.append((colour,alpha,factor,enabled))
                    obj['PorterEffectMaterials']=json.dumps([{'factor':factor,'particle':enabled} for _,_,factor,enabled in channels],separators=(',',':'))
                    samples=[];transforms={name:[] for name in ('location','rotation_quaternion','scale')};material_samples=[({},colour,alpha) for colour,alpha,_,_ in channels]
                    for frame,row in enumerate(rows,1):
                        particle=track.get(frame-1);valid=particle is not None
                        rgba=[1,1,1,0]
                        if valid:
                            position=value(particle,props,'PositionBinding','Position',[0,0,0]);scale=value(particle,props,'ScaleBinding','Scale',[1,1,1]);q=value(particle,props,'MeshOrientationBinding','MeshOrientation',[0,0,0,1])
                            if sprite:
                                size=value(particle,props,'SpriteSizeBinding','SpriteSize',[1,1]);scale=[size[0]/100,1,size[1]/100]
                                angle=math.radians(value(particle,props,'SpriteRotationBinding','SpriteRotation',[0])[0]);q=Quaternion((0,1,0),angle);q=[q.x,q.y,q.z,q.w]
                            matrix=Matrix.LocRotScale(Vector(position)/100,Quaternion((q[3],q[0],q[1],q[2])),Vector(scale));obj.matrix_basis=BASIS@matrix@BASIS
                            rgba=value(particle,props,'ColorBinding','Color',[1,1,1,1]);rgba=[*rgba[:3],max(0,min(1,rgba[3]))]
                        else:obj.scale=(.000001,)*3
                        for name in transforms:transforms[name].append(list(getattr(obj,name)))
                        for channel,((colour,alpha,factor,enabled),(tracks,_,_)) in enumerate(zip(channels,material_samples)):
                            colour.default_value=(*(max(0,c*f) for c,f in zip(rgba[:3] if enabled else [1,1,1],factor[:3])),1);alpha.default_value=max(0,min(1,rgba[3]*factor[3]))
                            tracks.setdefault(colour.path_from_id('default_value'),[]).append(list(colour.default_value));tracks.setdefault(alpha.path_from_id('default_value'),[]).append(alpha.default_value)
                        samples.append(rgba)
                    bake(obj,transforms)
                    for tracks,colour,_ in material_samples:bake(colour.id_data,tracks)
                    obj['PorterEffectSamples']=json.dumps({'fps':fps,'colours':samples},separators=(',',':'))
    for obj in list(bpy.context.scene.objects):
        if obj not in created:bpy.data.objects.remove(obj,do_unlink=True)
    scene=bpy.context.scene;scene.render.fps=fps;scene.frame_start=1;scene.frame_end=count;scene.frame_set(1)
    scene.view_settings.view_transform='Standard'
    (folder/'effect-report.json').write_text(json.dumps({'Emitters':len(simulation.emitters),'Objects':len(created),'Frames':count,'Fps':fps,'Errors':simulation.errors},indent=2))
    return created
