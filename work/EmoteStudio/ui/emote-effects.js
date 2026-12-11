import * as THREE from 'three';

export function createEmoteEffects(root) {
  const tracks=[],lights=[];
  root.traverse(node=>{
    if(node.userData?.PorterEffectLightSamples){
      try{const data=JSON.parse(node.userData.PorterEffectLightSamples);if(data.fps>0&&Array.isArray(data.values)&&data.values.length<=18000)node.traverse(light=>{if(light.isLight)lights.push({light,data});});}catch{}
    }
    if(!node.userData?.PorterEffectSamples)return;
    let samples,settings;
    try {samples=JSON.parse(node.userData.PorterEffectSamples);settings=JSON.parse(node.userData.PorterEffectMaterials||'[]');}catch{return;}
    if(!Array.isArray(samples.colours)||samples.colours.length>18000||!(samples.fps>0))return;
    node.traverse(mesh=>{
      if(!mesh.isMesh)return;
      const materials=(Array.isArray(mesh.material)?mesh.material:[mesh.material]).map((source,index)=>{
        // Native particle surfaces emit their own light. A lit PBR preview
        // multiplies stage lights back into the beam and washes it to white.
        const material=new THREE.MeshBasicMaterial({map:source.map,alphaMap:source.map,transparent:true,depthWrite:false,side:THREE.DoubleSide,blending:THREE.AdditiveBlending,toneMapped:true});
        return {material,settings:settings[index]||{factor:[1,1,1,1],particle:true}};
      });
      mesh.material=Array.isArray(mesh.material)?materials.map(x=>x.material):materials[0].material;
      mesh.geometry.computeBoundingBox();const size=mesh.geometry.boundingBox.getSize(new THREE.Vector3());const axis=[size.x,size.y,size.z].indexOf(Math.min(size.x,size.y,size.z));
      tracks.push({mesh,materials,samples,facing:/Camera/.test(node.userData.PorterEffectFacing||''),normal:new THREE.Vector3(axis===0?1:0,axis===1?1:0,axis===2?1:0)});
    });
  });
  const cameraPosition=new THREE.Vector3(),target=new THREE.Vector3();
  return {count:tracks.length,update(time,camera){
    for(const {light,data} of lights){const v=data.values[Math.max(0,Math.min(data.values.length-1,Math.round(time*data.fps)))];light.color.setRGB(...v.slice(0,3));light.intensity=Math.max(0,v[3])*683/(4*Math.PI);}
    if(camera)camera.getWorldPosition(cameraPosition);
    for(const track of tracks){
      const values=track.samples.colours;const at=Math.max(0,Math.min(values.length-1,time*track.samples.fps));const low=Math.floor(at),high=Math.min(values.length-1,low+1),mix=at-low;
      const rgba=values[low].map((value,i)=>value+(values[high][i]-value)*mix);
      for(const {material,settings} of track.materials){
        const factor=settings.factor;const rgb=(settings.particle?rgba.slice(0,3):[1,1,1]).map((v,i)=>Math.max(0,v*factor[i]));
        material.color.setRGB(...rgb);if(material.emissive)material.emissive.setRGB(...rgb);material.opacity=THREE.MathUtils.clamp(rgba[3]*factor[3],0,1);
      }
      if(track.facing&&camera){
        track.mesh.parent.updateWorldMatrix(true,false);target.copy(cameraPosition);track.mesh.parent.worldToLocal(target);target.sub(track.mesh.position).normalize();track.mesh.quaternion.setFromUnitVectors(track.normal,target);
      }
    }
  }};
}
