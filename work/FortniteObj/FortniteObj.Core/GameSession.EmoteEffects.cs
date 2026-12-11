using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.Material;
using CUE4Parse.UE4.Assets.Exports.StaticMesh;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Objects.Engine.VectorField;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FortniteObj.Core;
public sealed partial class GameSession
{
    private UObject? EffectObject(JToken? reference)
    {
        string? path=(string?)reference?["ObjectPath"];
        if(string.IsNullOrEmpty(path))return null;
        int dot=path.LastIndexOf('.');string package=dot<0?path:path[..dot];
        _provider!.EnsurePackage(package);
        // Engine plugin virtual mounts are not always present in the game's INI.
        string physical=package.StartsWith("/Niagara/",StringComparison.Ordinal)?"Engine/Plugins/FX/Niagara/Content/"+package[9..]:package;
        var exports=_provider.LoadPackage(physical).GetExports().ToArray();
        if(dot>=0&&int.TryParse(path[(dot+1)..],out int index))return exports.ElementAtOrDefault(index);
        return exports.FirstOrDefault(x=>x.GetPathName()==path)??exports.FirstOrDefault();
    }

    private string ExportEmoteEffect(UObject system,string folder,int meshIndex,double duration,List<string> warnings,IProgress<string> progress,CancellationToken ct)
    {
        Directory.CreateDirectory(folder);ct.ThrowIfCancellationRequested();
        var objects=_provider!.LoadPackage(system.GetPathName().Split('.')[0]).GetExports().ToArray();
        var raw=JArray.Parse(JsonConvert.SerializeObject(objects));
        var renderers=new JArray();var fields=new JArray();var meshes=new List<UObject>();
        var overrides=new Dictionary<string,List<UMaterialInterface>>();var parameters=new Dictionary<string,StyleMaterialParameters>();
        var spriteMaterials=new List<(string Name,UMaterialInterface Material,StyleMaterialParameters Parameters)>();
        StyleMaterialParameters Params(JToken? value){
            var result=new StyleMaterialParameters();
            foreach(var p in value?["ScalarParameters"]??new JArray())result.Scalars[(string)p["MaterialParameterName"]!]=(float)p["Value"]!;
            foreach(var p in value?["VectorParameters"]??new JArray()){var c=p["Value"]!;result.Colors[(string)p["MaterialParameterName"]!]=new FLinearColor((float)c["R"]!,(float)c["G"]!,(float)c["B"]!,(float)c["A"]!);}
            foreach(var p in value?["TextureParameters"]??new JArray())if(EffectObject(p["Texture"]) is UUnrealMaterial texture)result.Textures[(string)p["MaterialParameterName"]!]=texture;
            return result;
        }
        foreach(var renderer in raw.Where(x=>(string?)x["Type"] is "NiagaraMeshRendererProperties" or "NiagaraSpriteRendererProperties" or "NiagaraLightRendererProperties")){
            ct.ThrowIfCancellationRequested();var p=renderer["Properties"]!;var templates=new JArray();var settings=Params(p["MaterialParameters"]);
            var materials=(p["OverrideMaterials"]??new JArray()).Select(x=>EffectObject(x["ExplicitMat"])).OfType<UMaterialInterface>().ToList();
            if((string?)renderer["Type"]=="NiagaraMeshRendererProperties"){
                foreach(var entry in p["Meshes"]??new JArray()){
                    if(EffectObject(entry["Mesh"]) is not UStaticMesh mesh)throw new IOException("Effect renderer mesh is missing: "+entry["Mesh"]);
                    int number=meshes.Count;meshes.Add(mesh);if(materials.Count>0)overrides["instance:"+number]=materials;parameters["instance:"+number]=settings;
                    templates.Add(new JObject{["Part"]="FX_mesh_"+number,["Settings"]=entry.DeepClone()});
                }
            }else if((string?)renderer["Type"]=="NiagaraSpriteRendererProperties"){
                if(EffectObject(p["Material"]) is not UMaterialInterface material)throw new IOException("Effect sprite material is missing: "+renderer["Name"]);
                string name="FX_sprite_"+spriteMaterials.Count;spriteMaterials.Add((name,material,settings));templates.Add(new JObject{["Part"]=name});
            }
            renderers.Add(new JObject{["ObjectPath"]=system.GetPathName().Split('.')[0]+"."+raw.IndexOf(renderer),["Type"]=renderer["Type"]!.DeepClone(),["Properties"]=p.DeepClone(),["Templates"]=templates});
        }
        foreach(var reference in raw.Where(x=>(string?)x["Type"]=="NiagaraDataInterfaceVectorField").Select(x=>x["Properties"]?["Field"]).Where(x=>x!=null).DistinctBy(x=>(string?)x!["ObjectPath"])){
            ct.ThrowIfCancellationRequested();if(EffectObject(reference) is not UVectorFieldStatic field)throw new IOException("Unsupported or missing effect vector field");
            string file="field-"+fields.Count+".bin";File.WriteAllBytes(Path.Combine(folder,file),field.SourceData.Data??throw new IOException("Missing vector field data"));
            fields.Add(new JObject{["Path"]=((string)reference!["ObjectPath"]!).Split('.')[0],["Properties"]=JObject.Parse(JsonConvert.SerializeObject(field))["Properties"]!.DeepClone(),["File"]=file});
        }
        progress.Report("Exporting effect resources: "+system.Name);
        ObjExporter.Export(meshes,new Cosmetic("EMOTE_FX",system.Name,"Emote effects",system.GetPathName()),folder,warnings,progress,ct,overrides,matteMaterials:false,parameterOverrides:parameters,createBlend:false,effectMaterials:true);
        var scene=JObject.Parse(File.ReadAllText(Path.Combine(folder,"scene.json")));var manifest=JObject.Parse(File.ReadAllText(Path.Combine(folder,"materials.json")));
        int partIndex=0;foreach(var part in scene["Parts"]!)part["Name"]="FX_mesh_"+partIndex++;
        var exporter=new MaterialExporter(folder,warnings,ct,matteMaterials:false);
        using(var mtl=new StreamWriter(Path.Combine(folder,"sprites.mtl"))){
            foreach(var (name,material,settings) in spriteMaterials){
                exporter.Write(mtl,name,material,settings,effect:true);
                var part=new RigSceneExporter.Part(name,[[-.5f,0,-.5f],[.5f,0,-.5f],[.5f,0,.5f],[-.5f,0,.5f]],[[0,-1,0],[0,-1,0],[0,-1,0],[0,-1,0]],[[0,1],[1,1],[1,0],[0,0]],[[0,1,2],[0,2,3]],[0,0],[name],[],[[],[],[],[]],false);
                ((JArray)scene["Parts"]!).Add(JObject.Parse(System.Text.Json.JsonSerializer.Serialize(part)));
            }
        }
        foreach(var material in exporter.Materials)((JArray)manifest["Materials"]!).Add(JObject.Parse(System.Text.Json.JsonSerializer.Serialize(material)));
        File.WriteAllText(Path.Combine(folder,"scene.json"),scene.ToString());
        File.WriteAllText(Path.Combine(folder,"niagara-system.json"),raw.ToString(Formatting.None));
        File.WriteAllText(Path.Combine(folder,"effect.json"),new JObject{["System"]="niagara-system.json",["Renderers"]=renderers,["Fields"]=fields,["MeshIndex"]=meshIndex,["Duration"]=duration,["Fps"]=30}.ToString());
        manifest["NiagaraEffect"]="effect.json";File.WriteAllText(Path.Combine(folder,"materials.json"),manifest.ToString());
        BlenderExport.Create(folder,warnings,progress,ct,required:true);
        return Path.GetFileName((string)manifest["Blend"]!);
    }
}
