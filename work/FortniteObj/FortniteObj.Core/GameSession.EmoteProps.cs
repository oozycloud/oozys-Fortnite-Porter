using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.Animation;
using CUE4Parse.UE4.Assets.Exports.Material;
using CUE4Parse.UE4.Assets.Exports.SkeletalMesh;
using CUE4Parse.UE4.Assets.Exports.StaticMesh;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Objects.UObject;

namespace FortniteObj.Core;
public sealed partial class GameSession
{
    private object[] ExportEmoteProps(Cosmetic emote,UAnimationAsset animation,USkeleton skeleton,string folder,IProgress<string> progress,List<string> warnings,CancellationToken ct)
    {
        var props=new List<object>();var extras=new List<object>();var seen=new HashSet<string>();
        var animations=new Queue<UAnimationAsset>();animations.Enqueue(animation);
        var sockets=skeleton.Sockets.Select(s=>s.Load()).OfType<USkeletalMeshSocket>().ToArray();
        var packages=new Dictionary<string,(string File,object? Animation)>();
        while(animations.Count>0 && seen.Count<128){
            ct.ThrowIfCancellationRequested();var owner=animations.Dequeue();if(!seen.Add(owner.GetPathName()))continue;
            if(owner is UAnimMontage montage)foreach(var track in montage.SlotAnimTracks)foreach(var segment in track.AnimTrack.AnimSegments)
                if(segment.AnimReference.Load() is UAnimationAsset child)animations.Enqueue(child);
            if(owner is not UAnimSequenceBase sequence || sequence.Notifies==null)continue;
            foreach(var notify in sequence.Notifies){
                foreach(var reference in new[]{notify.NotifyStateClass,notify.Notify}){
                    if(reference==null||reference.IsNull)continue;
                    UObject? value;
                    try{value=reference.Load();}catch(Exception ex)when(ex is not OperationCanceledException){warnings.Add("Emote notify unavailable: "+ex.Message);continue;}
                    if(value==null)continue;
                    double start=Math.Max(0,notify.GetTime()),end=start+Math.Max(0,notify.Duration);
                    if(end<=start)end=start+Math.Max(.033,sequence.SequenceLength-start);
                    string socket=value.GetOrDefault<FName>("SocketName").Text??"";
                    var socketAsset=sockets.FirstOrDefault(s=>s.SocketName.Text.Equals(socket,StringComparison.OrdinalIgnoreCase));
                    string bone=socketAsset?.BoneName.Text??socket;
                    if(socket.Equals("None",StringComparison.OrdinalIgnoreCase))bone="";
                    var offset=PropTransform(value.GetOrDefault("LocationOffset",FVector.ZeroVector),value.GetOrDefault("RotationOffset",FRotator.ZeroRotator),value.GetOrDefault("Scale",FVector.OneVector));
                    var socketTransform=socketAsset==null?PropTransform(FVector.ZeroVector,FRotator.ZeroRotator,FVector.OneVector):PropTransform(socketAsset.RelativeLocation,socketAsset.RelativeRotation,socketAsset.RelativeScale);
                    if(!value.ExportType.Contains("SpawnProp",StringComparison.OrdinalIgnoreCase)){
                        // Blueprint notify names need not contain Particle or Niagara. Resolve
                        // their templates too (for example the TimesTicking countdown notify).
                        var sources=EmoteEffectSources(value,warnings);
                        if(sources.Any(s=>s.ExportType is "NiagaraSystem" or "ParticleSystem")||value.ExportType.Contains("Particle",StringComparison.OrdinalIgnoreCase)||value.ExportType.Contains("Niagara",StringComparison.OrdinalIgnoreCase)){
                            foreach(var source in sources){
                                ct.ThrowIfCancellationRequested();
                                try{
                                    if(source.ExportType!="NiagaraSystem")throw new IOException("Legacy particle systems are not supported by the CPU effect exporter");
                                    int meshIndex=value.GetOrDefault("MeshInt",0);string key="FX|"+source.GetPathName()+"|"+meshIndex+"|"+(end-start).ToString("R",System.Globalization.CultureInfo.InvariantCulture);
                                    if(!packages.TryGetValue(key,out var package)){
                                        string relative="props/effect-"+extras.Count.ToString("D3");
                                        string file=ExportEmoteEffect(source,Path.Combine(folder,relative),meshIndex,end-start,warnings,progress,ct);
                                        package=(relative+"/"+file,null);packages[key]=package;
                                    }
                                    props.Add(new{Id="effect-"+props.Count.ToString("D3"),Name=source.Name,Source=value.GetPathName(),Owner=owner.GetPathName(),Start=start,End=end,Socket=socket,Bone=bone,SocketTransform=socketTransform,Offset=offset,InheritScale=false,AbsoluteScale=false,Loop=false,Sync=true,Effect=true,EffectFps=30,EffectDuration=end-start,package.File});
                                    extras.Add(new{Type=value.ExportType,Source=source.GetPathName(),Start=start,End=end,Status="CPU effect baked"});
                                }catch(Exception ex)when(ex is not OperationCanceledException){warnings.Add(value.Name+": effect export failed: "+ex.Message);extras.Add(new{Type=value.ExportType,Source=source.GetPathName(),Start=start,End=end,Status="Effect export failed",Error=ex.Message});}
                            }
                        }
                        continue;
                    }
                    try{
                        var meshes=new[]{"SkeletalMeshProp","StaticMeshProp"}.SelectMany(k=>ReferencedObjects(value.Properties.FirstOrDefault(p=>p.Name.Text==k)?.Tag?.GenericValue,warnings)).Where(o=>o is USkeletalMesh or UStaticMesh).ToList();
                        if(meshes.Count==0){warnings.Add(value.Name+": actor/blueprint prop could not be reduced to a mesh; see emote extras report.");extras.Add(new{Type=value.ExportType,Owner=owner.GetPathName(),Start=start,End=end,Status="No directly referenced prop mesh"});continue;}
                        UAnimationAsset? propAnimation=ReferencedObjects(value.Properties.FirstOrDefault(p=>p.Name.Text=="SkeletalMeshPropAnimation")?.Tag?.GenericValue,warnings).OfType<UAnimationAsset>().FirstOrDefault();
                        string key=string.Join("|",meshes.Select(m=>m.GetPathName()))+"|"+propAnimation?.GetPathName();
                        if(!packages.TryGetValue(key,out var package)){
                            string relative="props/asset-"+packages.Count.ToString("D3"),target=Path.Combine(folder,relative);Directory.CreateDirectory(target);
                            progress.Report("Exporting emote prop: "+meshes[0].Name);
                            var propWarnings=new List<string>();var propCosmetic=new Cosmetic("EMOTE_PROP_"+packages.Count,meshes[0].Name,"Emote props",meshes[0].GetPathName());
                            ObjExporter.Export(meshes,propCosmetic,target,propWarnings,progress,ct,new Dictionary<string,List<UMaterialInterface>>(),matteMaterials:false,createBlend:false);
                            object? propData=null;
                            if(propAnimation!=null){WriteAnimation(emote,target,progress,ct,animationOverride:propAnimation,includeExtras:false);using var document=JsonDocument.Parse(File.ReadAllText(Path.Combine(target,"animation.json")));propData=document.RootElement.Clone();}
                            BlenderExport.Create(target,propWarnings,progress,ct,required:true);
                            string blend=Directory.GetFiles(target,"*.blend").Single();package=(relative+"/"+Path.GetFileName(blend),propData);packages[key]=package;
                            warnings.AddRange(propWarnings.Select(w=>"Prop "+meshes[0].Name+": "+w));
                        }
                        props.Add(new{Id="prop-"+props.Count.ToString("D3"),Name=meshes[0].Name,Source=value.GetPathName(),Owner=owner.GetPathName(),Start=start,End=end,Socket=socket,Bone=bone,SocketTransform=socketTransform,Offset=offset,
                            InheritScale=value.GetOrDefault("bInheritScale",false),AbsoluteScale=value.GetOrDefault("bAbsoluteScale",false),Loop=value.GetOrDefault("bPropAnimLooping",false),Sync=value.GetOrDefault("bSyncMontage",false),package.File,package.Animation});
                    }catch(Exception ex)when(ex is not OperationCanceledException){warnings.Add(value.Name+": emote prop export failed: "+ex.Message);}
                }
            }
        }
        File.WriteAllText(Path.Combine(folder,"emote-extras-report.json"),JsonSerializer.Serialize(new{Props=props,OtherNotifies=extras},new JsonSerializerOptions{WriteIndented=true}));
        return props.ToArray();
    }
    private UObject[] EmoteEffectSources(UObject notify,List<string> warnings) =>
        new[]{"PSTemplate","Template","NiagaraSystem","NiagaraTemplate"}
            .SelectMany(k=>ReferencedObjects(notify.Properties.FirstOrDefault(p=>p.Name.Text==k)?.Tag?.GenericValue,warnings))
            .DistinctBy(o=>o.GetPathName()).ToArray();
    private static RigSceneExporter.SceneTransform PropTransform(FVector location,FRotator rotation,FVector scale){var q=rotation.Quaternion();return new([location.X,location.Y,location.Z],[rotation.Pitch,rotation.Yaw,rotation.Roll],[scale.X,scale.Y,scale.Z],[q.X,q.Y,q.Z,q.W]);}
}
