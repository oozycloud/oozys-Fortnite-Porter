using FortniteObj.Core;
using CUE4Parse.FileProvider;
using Newtonsoft.Json;
using System.Reflection;
if(args.Contains("--verbose-parser"))Serilog.Log.Logger = new Serilog.LoggerConfiguration().MinimumLevel.Debug().WriteTo.Sink(new DiagnosticLogSink()).CreateLogger();
if(args.Contains("--classification-checks")) {
 var bundled=CosmeticMetadataCatalog.Bundled();var api=CosmeticMetadataCatalog.FromApiJson(File.ReadAllText(args[Array.IndexOf(args,"--classification-checks")+1]));
 foreach(var pair in new[]{("CID_986_Athena_Commando_M_PlumRetro_4AJA2","marvel"),("CID_379_Athena_Commando_M_BattleHoundFire","lava"),("CID_028_Athena_Commando_F","rare"),("EID_AirHorn","uncommon")}) {
  var asset=new Cosmetic(pair.Item1,"fixture","Skins","");
  if(CosmeticClassification.Key(bundled.Enrich(asset))!=pair.Item2||CosmeticClassification.Key(api.Enrich(asset))!=pair.Item2)throw new Exception("Classification missing: "+pair.Item1);
 }
 var local=new Cosmetic("EID_AirHorn","test","Animations","",Rarity:"EFortRarity::Legendary",Series:"CreatorCollabSeries");
 if(CosmeticClassification.Key(api.Enrich(local))!="icon"||CosmeticClassification.Label(local)!="Icon Series")throw new Exception("Local metadata precedence lost");
 if(CosmeticClassification.Key(bundled.Enrich(new Cosmetic("NO_SUCH_ID","Black Panther","Skins","")))!=null)throw new Exception("Unknown IDs must stay neutral");
 Console.WriteLine("PASS real Marvel, Lava and rarity IDs through online parser and embedded offline fallback; local metadata precedence and unknown-ID neutrality");return;
}
if(args.Contains("--container-header-checks")) {
 foreach(int version in new[]{5,6,7}){
  using var data=new MemoryStream();using(var w=new BinaryWriter(data,System.Text.Encoding.UTF8,true)){
   w.Write(0x496f436eU);w.Write(version);w.Write(0UL);w.Write(1);
   if(version>=7){w.Write(16);w.Write(0x1122334455667788UL);}else{w.Write(0x1122334455667788UL);w.Write(16);}
   for(int i=0;i<4;i++)w.Write(0); // Empty imported packages and shader hashes.
   w.Write(0);w.Write(0); // Empty optional segment arrays.
   w.Write(0); // Empty name batch.
   if(version>=7){while(data.Position%8!=0)w.Write((byte)0);w.Write(0);w.Write(0);w.Write(1);w.Write(0);w.Write(0x8877665544332211UL);}
   else{w.Write(0);w.Write(0);if(version>=6){w.Write(1);w.Write(0x8877665544332211UL);}}
   w.Write(0L);w.Write(0L);
  }
  using var ar=new CUE4Parse.UE4.Readers.FByteArchive("container regression",data.ToArray(),new CUE4Parse.UE4.Versions.VersionContainer(CUE4Parse.UE4.Versions.EGame.GAME_UE5_9));
  var header=new CUE4Parse.UE4.IO.Objects.FIoContainerHeader(ar);
  if(header.PackageIds.Length!=1 || header.PackageIds[0].id!=0x1122334455667788UL || header.StoreEntries.Length!=1 || header.StoreEntries[0].ImportedPackages.Length!=0 || ar.Position!=ar.Length)throw new Exception("Container layout failed: "+version);
  if(version>=6 && header.RefOnlyPackages.PackageIds.Single().id!=0x8877665544332211UL)throw new Exception("Reference-only IDs lost");
 }
 Console.WriteLine("PASS legacy v5, reference-only v6 and aligned v7 container arrays, package IDs and table alignment");return;
}
if(args.Contains("--scan-check")) {
 string folder=Path.GetFullPath(args[0]);Directory.CreateDirectory(folder);using var scan=new GameSession();
 Console.WriteLine("Culture check: "+System.Globalization.CultureInfo.GetCultureInfo("en").EnglishName);
 try{var catalog=await scan.Scan(AppSettings.Load(),new LogProgress(),CancellationToken.None);File.WriteAllText(Path.Combine(folder,"catalog.json"),System.Text.Json.JsonSerializer.Serialize(catalog));Console.WriteLine("SCAN SUCCESS "+catalog.Count);}
 catch(Exception ex){File.WriteAllText(Path.Combine(folder,"error.txt"),ex.ToString());Console.WriteLine(ex.Message);}
 File.WriteAllLines(Path.Combine(folder,"warnings.txt"),scan.Warnings);return;
}
if(args.Contains("--texture-checks")) {
 using var source=new SkiaSharp.SKBitmap(3,1);
 source.Pixels=new[]{new SkiaSharp.SKColor(210,120,35,255),new SkiaSharp.SKColor(30,30,30,255),new SkiaSharp.SKColor(100,180,70,91)};
 using var original=source.Encode(SkiaSharp.SKEncodedImageFormat.Png,100);
 using var grey=SkiaSharp.SKBitmap.Decode(MaterialTextureProcessing.Desaturate(original.ToArray(),1));
 for(int i=0;i<3;i++){var p=grey.Pixels[i];if(p.Red!=p.Green || p.Red!=p.Blue || p.Alpha!=source.Pixels[i].Alpha)throw new Exception("Desaturation lost colour neutrality/alpha");}
 using var unchanged=SkiaSharp.SKBitmap.Decode(MaterialTextureProcessing.Desaturate(original.ToArray(),0));
 if(!unchanged.Pixels.SequenceEqual(source.Pixels))throw new Exception("Zero desaturation changed source pixels");
 string empty=Path.Combine(Path.GetTempPath(),"porter-payload-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(empty);
 try{
  using var q=new QualityFileProvider(empty,new CUE4Parse.UE4.Versions.VersionContainer(CUE4Parse.UE4.Versions.EGame.GAME_UE5_9));
  var chunks=(System.Collections.IDictionary)typeof(QualityFileProvider).GetField("_chunks",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(q)!;
  var miss=new CUE4Parse.UE4.IO.Objects.FIoChunkId(11,0,CUE4Parse.UE4.IO.Objects.EIoChunkType5.BulkData);var hit=new CUE4Parse.UE4.IO.Objects.FIoChunkId(12,0,CUE4Parse.UE4.IO.Objects.EIoChunkType5.BulkData);
  chunks[miss]=null;chunks[hit]=new byte[]{1,2,3};q.BeginExport(CancellationToken.None);
  if(chunks.Contains(miss)||!chunks.Contains(hit))throw new Exception("Retry reused a stale missing payload or discarded valid data");
 }finally{Directory.Delete(empty);}
 Console.WriteLine("PASS linear desaturation, zero-strength preservation, alpha preservation, and payload retry invalidation with successful-cache retention");return;
}
if(args.Contains("--loop-checks")) {
 var intro=EmoteLoop.FindCycle(new[]{new EmoteLoop.Section("Intro","Loop",0),new EmoteLoop.Section("Loop","Loop",1),new EmoteLoop.Section("Outro","None",4)},5);
 if(intro!=new EmoteLoop.Window(1,4))throw new Exception("Intro/outro were included in loop");
 var scenario=EmoteLoop.FindCycle(new[]{new EmoteLoop.Section("Loop","Default",0),new EmoteLoop.Section("Default","Loop",.0046577794)},8.133333);
 if(scenario!=new EmoteLoop.Window(0,8.133333))throw new Exception("Two-section loop not detected");
 if(EmoteLoop.FindCycle(new[]{new EmoteLoop.Section("OneShot","None",0)},3)!=null)throw new Exception("One-shot was forced to loop");
 Console.WriteLine("PASS authored self-loop, linked section cycle, intro/outro exclusion and one-shot preservation");return;
}
if(args.Contains("--rocket-zomba-check")) {
 var rl=new RocketLeagueSession();var log=new LogProgress();var folder=Path.GetFullPath(args[0]);Directory.CreateDirectory(folder);
 var catalog=await rl.Scan(RocketLeagueSession.Detect()??throw new Exception("Rocket League not found"),log,CancellationToken.None);
 var painted=args.Contains("--painted");var car=catalog.Single(x=>x.Id==(painted?"RL2919":"RL5823"));var style=painted?"Default":rl.GetDecals(car).Single(x=>x.Id=="RL6065").Id;
 var appearance=new RocketAppearance{WheelId="RL1580",WheelPaint=painted?"Grey":"Default"};
 var result=await rl.Export(car,style,new AppSettings{ExportFolder=folder,OnlyBlend=true},log,CancellationToken.None,appearance,true);
 using var report=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(result.Folder,"export-report.json")));
 if(report.RootElement.GetProperty("AnimatedWheelFaces").GetInt32()!=8)throw new Exception("Zomba attachment layers missing");
 if(!File.Exists(Path.Combine(result.Folder,"preview.png")))throw new Exception("Zomba preview missing");
 File.WriteAllText(Path.Combine(folder,"validation.json"),System.Text.Json.JsonSerializer.Serialize(new {Result=result},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
 Console.WriteLine("PASS actual Camaro + Zomba export with eight animated source rim-face layers and preview.");return;
}
if(args.Contains("--rocket-check")) {
 var rl=new RocketLeagueSession();var log=new LogProgress();var folder=Path.GetFullPath(args[0]);Directory.CreateDirectory(folder);
 var catalog=await rl.Scan(RocketLeagueSession.Detect()??throw new Exception("Rocket League not found"),log,CancellationToken.None);
 var car=catalog.Single(x=>x.Id=="RL23");var decal=rl.GetDecals(car).Single(x=>x.Name=="Octane: Stripes");
 var settings=new AppSettings{ExportFolder=folder,ExportFormat="GLB"};
 try {await rl.Export(car,"not-compatible",settings,log,CancellationToken.None);throw new Exception("Invalid decal accepted");} catch(IOException ex) when(ex.Message.Contains("not compatible")){}
 var appearance=new RocketAppearance{Primary="#86253E",Secondary="#F5CF25",PrimaryFinish="Metallic",SecondaryFinish="Matte",WheelId=rl.Wheels.First(x=>x.Name=="'Za Cruisers").Id,WheelPaint="Crimson",BodyPaint="Cobalt"};
 if(!await rl.SupportsPaint(car,CancellationToken.None)||!await rl.SupportsPaint(rl.Wheels.First(x=>x.Id==appearance.WheelId),CancellationToken.None))throw new Exception("Known paintable materials were not detected");
 var result=await rl.Export(car,decal.Id,settings,log,CancellationToken.None,appearance,true);
 if(!File.Exists(Path.Combine(result.Folder,"preview.png")))throw new Exception("Configured preview missing");
 if(result.Meshes==0||result.Textures==0||!Directory.EnumerateFiles(result.Folder,"*.blend").Any()||!Directory.EnumerateFiles(Path.Combine(result.Folder,"GLB"),"*.glb").Any())throw new Exception("Rocket League packed export incomplete");
 File.WriteAllText(Path.Combine(folder,"validation.json"),System.Text.Json.JsonSerializer.Serialize(new {Count=catalog.Count,CompatibleDecals=rl.GetDecals(car).Count,Result=result},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("PASS Rocket League real scan, compatible decal, invalid decal rejection, packed Blender and GLB.");return;
}
if(args.Contains("--website-id-checks")) {
 var versions = new CUE4Parse.UE4.Versions.VersionContainer(CUE4Parse.UE4.Versions.EGame.GAME_UE5_8);
 versions["SkeletalMesh.KeepMobileMinLODSettingOnDesktop"]=true;
 if(!((CUE4Parse.UE4.Versions.VersionContainer)versions.Clone())["SkeletalMesh.KeepMobileMinLODSettingOnDesktop"]) throw new Exception("Parser cloned away the game mesh setting.");

 using var stream=typeof(WebsiteAssetId).Assembly.GetManifestResourceStream("website-id-registry.json")!;
 using var document=System.Text.Json.JsonDocument.Parse(stream);
 int checkedIds=0, checkedStyles=0;
 foreach(var entry in document.RootElement.GetProperty("assets").EnumerateArray()) {
  string id=entry.GetProperty("id").GetString()!;
  if(!WebsiteAssetId.TryParse(id.ToLowerInvariant(),out var plain) || plain.Id!=entry.GetProperty("assetId").GetString() || plain.StyleValues.Count!=0) throw new Exception("Base ID mismatch: "+id);
  checkedIds++;
  if(!entry.TryGetProperty("styleChannels",out var channels) || channels.GetArrayLength()==0) continue;
  System.Numerics.BigInteger ordinal=0, place=1;
  foreach(var channel in channels.EnumerateArray()) { ordinal+=(channel.GetProperty("options").GetArrayLength()-1)*place;place*=1024; }
  if(!WebsiteAssetId.TryParse(id+"S"+(ordinal+1),out var styled)) throw new Exception("Style rejected: "+id);
  foreach(var channel in channels.EnumerateArray()) {
   var options=channel.GetProperty("options");var last=options[options.GetArrayLength()-1];
   if(styled.StyleValues[channel.GetProperty("key").GetString()!]!=last.GetProperty("key").GetString()) throw new Exception("Style mismatch: "+id);
  }
  if(WebsiteAssetId.TryParse(id+"S"+(place+1),out _)) throw new Exception("Overflow accepted: "+id);
  int count=channels[0].GetProperty("options").GetArrayLength();
  if(count<1024 && WebsiteAssetId.TryParse(id+"S"+(count+1),out _)) throw new Exception("Invalid style gap accepted: "+id);
  checkedStyles++;
 }
 Console.WriteLine($"PASS {checkedIds} exact IDs and {checkedStyles} complete style combinations, including invalid gaps and overflow.");return;
}
var output=Path.GetFullPath(args[0]);Directory.CreateDirectory(output);
using var session=new GameSession();
var progress=new LogProgress();
List<Cosmetic> list;
AbstractFileProvider provider;
if(args.Contains("--meshdiag") || args.Contains("--cached-export") || args.Contains("--texture-audit")) {
 var settings=AppSettings.Load();var compatibility=await Compatibility.Prepare(settings,progress,CancellationToken.None);
 var q=new QualityFileProvider(Installation.Paks(settings.GameFolder),new CUE4Parse.UE4.Versions.VersionContainer(Enum.Parse<CUE4Parse.UE4.Versions.EGame>(settings.EngineVersion), optionOverrides: args.Contains("--mobile-min") || args.Contains("--cached-export") || args.Contains("--texture-audit") ? new Dictionary<string,bool>{{"SkeletalMesh.KeepMobileMinLODSettingOnDesktop",true},{"StaticMesh.KeepMobileMinLODSettingOnDesktop",true}} : null)) {MappingsContainer=new CurrentUsmapProvider(compatibility.MappingPath),EnablePackageStreaming=true,Progress=progress};
 q.Initialize();q.SubmitKeys(compatibility.Keys);q.PostMount();q.LoadVirtualPaths();File.WriteAllText(Path.Combine(output,"engine-config.json"),JsonConvert.SerializeObject(q.DefaultEngine,Formatting.Indented));Console.WriteLine("PROVIDER MOBILE MIN "+q.Versions["SkeletalMesh.KeepMobileMinLODSettingOnDesktop"]);provider=q;list=new();
 if(args.Contains("--cached-export") || args.Contains("--texture-audit")) {
  typeof(GameSession).GetField("_provider",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(session,q);
  int catalogArg=Array.IndexOf(args,"--catalog");
  list=System.Text.Json.JsonSerializer.Deserialize<List<Cosmetic>>(File.ReadAllText(catalogArg>=0?args[catalogArg+1]:"recovery/site-ghoul/catalog.json"))!;
 }
} else {
 list=await session.Scan(AppSettings.Load(),progress,CancellationToken.None);
 provider=(AbstractFileProvider)typeof(GameSession).GetField("_provider",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(session)!;
}
if(args.Contains("--texture-audit")) {
 var names=args[Array.IndexOf(args,"--texture-audit")+1].Split('|');var results=new List<object>();
 foreach(var name in names){
  var asset=list.First(x=>x.Name.Equals(name,StringComparison.OrdinalIgnoreCase) && new[]{"Skins","Back blings","Pickaxes","Gliders"}.Contains(x.Category));
  try{var result=session.Export(asset,output,progress,CancellationToken.None,matteMaterials:false,createBlend:false);results.Add(new{asset.Name,asset.Category,Result=result});Console.WriteLine("AUDITED "+asset.Name);}
  catch(Exception ex){results.Add(new{asset.Name,Error=ex.ToString()});Console.WriteLine("AUDIT FAILED "+asset.Name+": "+ex.Message);}
  File.WriteAllText(Path.Combine(output,"audit-results.json"),System.Text.Json.JsonSerializer.Serialize(results,new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
 }
 return;
}
if(args.Contains("--fx-geometry-probe")) {
 CUE4Parse.Globals.FatalObjectSerializationErrors=true;
 var results=new List<object>();
 foreach(var path in args[Array.IndexOf(args,"--fx-geometry-probe")+1].Split('|')) {
  try{((QualityFileProvider)provider).EnsurePackage(path);var obj=provider.LoadPackageObject(path);string folder=Path.Combine(output,obj.Name);Directory.CreateDirectory(folder);var warnings=new List<string>();
  var result=ObjExporter.Export(new(){obj},new Cosmetic("QA_FX",obj.Name,"Effect meshes",obj.GetPathName()),folder,warnings,progress,CancellationToken.None,new(),matteMaterials:false,createBlend:false);results.Add(new{obj.Name,Result=result});Console.WriteLine("MESH OK "+obj.Name+" "+result.Meshes+" meshes "+result.Textures+" textures");}
  catch(Exception ex){Console.WriteLine("MESH FAILED "+path+" "+ex);results.Add(new{Path=path,Error=ex.ToString()});}
 }
 File.WriteAllText(Path.Combine(output,"results.json"),JsonConvert.SerializeObject(results,Formatting.Indented));return;
}
if(args.Contains("--vector-field-probe")) {
 var path=args[Array.IndexOf(args,"--vector-field-probe")+1];((QualityFileProvider)provider).EnsurePackage(path);
 var field=provider.LoadPackageObject<CUE4Parse.UE4.Objects.Engine.VectorField.UVectorFieldStatic>(path)??throw new InvalidDataException("Vector field was not loaded");
 File.WriteAllText(Path.Combine(output,"field.json"),JsonConvert.SerializeObject(field,Formatting.Indented));
 var data=field.SourceData.Data??throw new InvalidDataException("Vector field payload is missing");File.WriteAllBytes(Path.Combine(output,"field.bin"),data);
 Console.WriteLine("Vector field payload: "+data.Length+" bytes");return;
}
if(args.Contains("--effect-bake-probe")) {
 var path=args[Array.IndexOf(args,"--effect-bake-probe")+1];((QualityFileProvider)provider).EnsurePackage(path);var system=provider.LoadPackageObject(path);
 var method=typeof(GameSession).GetMethod("ExportEmoteEffect",BindingFlags.NonPublic|BindingFlags.Instance)!;
 double duration=args.Contains("--effect-duration")?double.Parse(args[Array.IndexOf(args,"--effect-duration")+1],System.Globalization.CultureInfo.InvariantCulture):1.1;
 var warnings=new List<string>();var result=method.Invoke(session,new object[]{system,output,0,duration,warnings,progress,CancellationToken.None});
 File.WriteAllText(Path.Combine(output,"effect-warnings.json"),JsonConvert.SerializeObject(warnings,Formatting.Indented));Console.WriteLine("BAKED "+result);return;
}
if(args.Contains("--emote-notify-probe")) {
 var method=typeof(GameSession).GetMethod("EmoteEffectSources",BindingFlags.NonPublic|BindingFlags.Instance)!;
 var results=new List<object>();var warnings=new List<string>();
 var path=args[Array.IndexOf(args,"--emote-notify-probe")+1];((QualityFileProvider)provider).EnsurePackage(path);
 var animation=provider.LoadPackageObject<CUE4Parse.UE4.Assets.Exports.Animation.UAnimSequenceBase>(path)??throw new InvalidDataException("Animation was not loaded");
 foreach(var notify in animation.Notifies??[])foreach(var reference in new[]{notify.NotifyStateClass,notify.Notify}){
  if(reference==null||reference.IsNull)continue;var obj=reference.Load();if(obj==null)continue;
  var sources=(CUE4Parse.UE4.Assets.Exports.UObject[])method.Invoke(session,new object[]{obj,warnings})!;
  if(sources.Length>0)results.Add(new{Type=obj.ExportType,Start=notify.GetTime(),Duration=notify.Duration,MeshIndex=obj.GetOrDefault("MeshInt",0),Sources=sources.Select(x=>x.GetPathName()).ToArray()});
 }
 File.WriteAllText(Path.Combine(output,"notifies.json"),JsonConvert.SerializeObject(new{Effects=results,Warnings=warnings},Formatting.Indented));
 Console.WriteLine("Detected "+results.Count+" effect notifies");return;
}
if(args.Contains("--metadata-probe")) {
 var names=args[Array.IndexOf(args,"--metadata-probe")+1].Split('|');var results=new List<object>();
 foreach(var name in names){var asset=list.First(x=>x.Name.Equals(name,StringComparison.OrdinalIgnoreCase));var obj=provider.LoadPackageObject(asset.PackagePath??asset.ObjectPath);var values=new List<object>();
 foreach(var property in new[]{"Rarity","Series"}){var value=obj.Properties.FirstOrDefault(p=>p.Name.Text==property)?.Tag?.GenericValue;values.Add(new{property,Type=value?.GetType().FullName,Value=value?.ToString(),Json=JsonConvert.SerializeObject(value),Extracted=typeof(GameSession).GetMethod("CosmeticMetadata",BindingFlags.NonPublic|BindingFlags.Static)!.Invoke(null,new object[]{obj,property})});}
 results.Add(new{asset.Name,Values=values});}
 File.WriteAllText(Path.Combine(output,"metadata.json"),JsonConvert.SerializeObject(results,Formatting.Indented));Console.WriteLine(JsonConvert.SerializeObject(results,Formatting.Indented));return;
}
if(args.Contains("--animation-probe")) {
 foreach(var path in args.Skip(Array.IndexOf(args,"--animation-probe")+1)) {
  var pkg=provider.LoadPackage(path.Split('.')[0]);
  var exports=pkg.GetExports();
  File.WriteAllText(Path.Combine(output,Installation.SafeName(path.Split('/').Last().Split('.')[0])+".json"),JsonConvert.SerializeObject(exports,Formatting.Indented));
 }
 return;
}
if(args.Contains("--material-probe")) {
 foreach(var path in args.Skip(Array.IndexOf(args,"--material-probe")+1)) {
  var material=provider.LoadPackage(path.Split('.')[0]).GetExports().OfType<CUE4Parse.UE4.Assets.Exports.Material.UMaterialInterface>().First();
  var p=new CUE4Parse.UE4.Assets.Exports.Material.CMaterialParams2();material.GetParams(p,CUE4Parse.UE4.Assets.Exports.Material.EMaterialDepth.AllLayers);
  File.WriteAllText(Path.Combine(output,material.Name+".json"),JsonConvert.SerializeObject(new {Material=material,Scalars=p.Scalars,Colors=p.Colors,Switches=p.Switches,Textures=p.Textures.ToDictionary(x=>x.Key,x=>x.Value.ToString())},Formatting.Indented));
 }
 return;
}
if(args.Contains("--cached-export")) {
 WebsiteAssetId.TryParse(args[2],out var requested);
 var selected=list.First(x=>x.Id==(requested?.Id ?? args[2]) || x.Name.Equals(args[2],StringComparison.OrdinalIgnoreCase));
 string selectedStyle=requested?.Selection ?? (args.Length>3?args[3]:"Default");
 if(requested!=null) {
  var actual=session.GetStyleChannels(selected);
  foreach(var choice in requested.StyleValues) {
   var option=actual.First(x=>x.Id==choice.Key).Options.First(x=>x.Id==choice.Value);
   if(option.Name!=requested.StyleNames[choice.Key])throw new Exception("Real style metadata does not match website ID");
  }
  Console.WriteLine("EXACT WEBSITE ID "+requested+" "+selected.Name+" "+selectedStyle);
 }

 if(args.Contains("--parts-only")) {session.InspectCharacterParts(selected,output);return;}
 if(args.Contains("--with-emote")) {
  var emote=list.First(x=>x.Category=="Animations" && x.Name.Equals(args[Array.IndexOf(args,"--with-emote")+1],StringComparison.OrdinalIgnoreCase));
  var scene=session.ExportScene(selected,emote,output,Installation.SafeName(selected.Name)+"_"+Installation.SafeName(emote.Name),progress,CancellationToken.None,selectedStyle,matteMaterials:false,animationFps:args.Contains("--fps")?double.Parse(args[Array.IndexOf(args,"--fps")+1],System.Globalization.CultureInfo.InvariantCulture):0);
  Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(scene));return;
 }
 var result=session.Export(selected,output,progress,CancellationToken.None,styleName:selectedStyle,matteMaterials:false,animationFps:args.Contains("--fps")?double.Parse(args[Array.IndexOf(args,"--fps")+1],System.Globalization.CultureInfo.InvariantCulture):0);
 Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(result));return;
}
if(args.Contains("--website-icons")) {
 var registry=System.Text.Json.JsonDocument.Parse(File.ReadAllText("website/assets/id-registry.json"));
 var http=System.Text.Json.JsonDocument.Parse(File.ReadAllText("recovery/catalog-image-http.json"));
 int count=0;
 foreach(var entry in registry.RootElement.GetProperty("assets").EnumerateArray()) {
  if(!entry.GetProperty("source").GetString()!.StartsWith("fn:")) continue;
  if(entry.TryGetProperty("image",out var image) && http.RootElement.TryGetProperty(image.GetString()!,out var status) && status.GetInt32()==200) continue;
  var id=entry.GetProperty("id").GetString()!;var folder=Path.Combine(output,id);Directory.CreateDirectory(folder);
  if(Directory.GetFiles(folder,"*_preview.png").Length>0) continue;
  var item=list.First(x=>x.Id==entry.GetProperty("assetId").GetString());
  var result=session.AddPreviewPng(item,"Default",new ExportResult(folder,0,0,Array.Empty<string>()),CancellationToken.None);
  File.WriteAllText(Path.Combine(folder,"warnings.json"),System.Text.Json.JsonSerializer.Serialize(result.Warnings));
  Console.WriteLine("ICON "+(++count)+" "+id+" "+item.Name+" "+Directory.GetFiles(folder,"*_preview.png").Length);
 }
 return;
}
if(args.Contains("--meshdiag")) {
 CUE4Parse.Globals.FatalObjectSerializationErrors=true;
 ((QualityFileProvider)provider).EnablePackageStreaming=true;
 var files=provider.Files.Values.Where(x=>x.Path.EndsWith("/Historian_Male_Axe.uasset",StringComparison.OrdinalIgnoreCase)).ToArray();
 foreach(var file in files) {
  var package=(CUE4Parse.UE4.Assets.IoPackage)provider.LoadPackage(file);
  Console.WriteLine("MESHFILE "+file.Path);
  foreach(var reader in ((QualityFileProvider)provider).MountedVfs) {
   foreach(var found in reader.Files.Values.Where(f=>f.Path.Equals(file.Path,StringComparison.OrdinalIgnoreCase))) Console.WriteLine("ARCHIVE "+reader.Name+" size "+found.Size);
  }

  var io=(CUE4Parse.UE4.IO.Objects.FIoStoreEntry)file;
  Console.WriteLine("OPTIONAL "+provider.Files.TryGetOptionalSegmentPackage(io.ChunkId.AsPackageId(),out var opt)+" "+opt?.Path);
  var tocs=(CUE4Parse.UE4.IO.IoChunkToc[])typeof(Lazy<CUE4Parse.UE4.IO.IoChunkToc[]>).GetProperty("Value")!.GetValue(typeof(QualityFileProvider).GetField("_tocs",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(provider))!;
  foreach(var toc in tocs) foreach(var c in toc.OnDemandToc.Containers) for(ushort ci=0;ci<3;ci++) {
   var chunk=new CUE4Parse.UE4.IO.Objects.FIoChunkId(io.ChunkId.ChunkId,ci,CUE4Parse.UE4.IO.Objects.EIoChunkType5.ExportBundleData);
   if(c.TryGetFileEntryHash(chunk,out var hash))Console.WriteLine("STREAM "+c.ContainerName+" "+ci+" "+hash);
  }

  Console.WriteLine("BULK "+JsonConvert.SerializeObject(package.BulkDataMap));
  foreach(var mesh in ((CUE4Parse.UE4.Assets.IPackage)package).GetExports().OfType<CUE4Parse.UE4.Assets.Exports.SkeletalMesh.USkeletalMesh>()) {
   Console.WriteLine("MESH "+mesh.Name+" LODS "+JsonConvert.SerializeObject(mesh.LODModels?.Select(x=>new{x.NumVertices,x.SkipLod}))+" Nanite "+(mesh.NaniteResources!=null));
   Console.WriteLine("NANITE "+JsonConvert.SerializeObject(mesh.NaniteResources));
   File.WriteAllText(Path.Combine(output,"mesh.json"),JsonConvert.SerializeObject(mesh,Formatting.Indented));

  }
 }
 return;
}
File.WriteAllText(Path.Combine(output,"catalog.json"),JsonConvert.SerializeObject(list,Formatting.Indented));
if(args.Contains("--website-styles")) {
 var records = new Dictionary<string,object>();var errors=new List<string>();int count=0;
 foreach(var asset in list.Where(x=>new[]{"Skins","Back blings","Pickaxes","Gliders"}.Contains(x.Category))) {
  try { records[asset.Id] = session.GetStyleChannels(asset); }
  catch(Exception ex) { errors.Add(asset.Id+": "+ex.Message); }
  if(++count%100==0) Console.WriteLine("Style metadata "+count);
 }
 File.WriteAllText(Path.Combine(output,"style-channels.json"),JsonConvert.SerializeObject(records));
 File.WriteAllLines(Path.Combine(output,"style-errors.txt"),errors);
 Console.WriteLine("STYLE METADATA COMPLETE "+records.Count+"; errors "+errors.Count);return;
}
if(args.Contains("--paths")) {
 var paths=provider.Files.Values.Select(f=>f.Path).Where(p=>p.EndsWith(".uasset",StringComparison.OrdinalIgnoreCase)).ToArray();
 File.WriteAllLines(Path.Combine(output,"paths.txt"),paths.Where(p=>new[]{"/Weapons/","/Vehicles/","/Building/","/BuildingActors/","/PlayerBuilt/","/BuildingMeshes/"}.Any(t=>p.Contains(t,StringComparison.OrdinalIgnoreCase))));
}
File.WriteAllLines(Path.Combine(output,"all-paths.txt"),provider.Files.Values.Select(f=>f.Path));
if(args.Contains("--probe"))foreach(var path in args.Skip(2)) {
 try {File.WriteAllText(Path.Combine(output,Installation.SafeName(path.Split('/').Last())+".json"),JsonConvert.SerializeObject(provider.LoadPackage(path).GetExports(),Formatting.Indented));}catch(Exception ex){Console.WriteLine(ex.Message);}
}
if(args.Contains("--serve")) {
 ((QualityFileProvider)provider).EnablePackageStreaming=true;
 Console.WriteLine("READY FOR REQUESTS");
 while(!File.Exists(Path.Combine(output,"stop"))) {
  var request=Path.Combine(output,"request.json");if(!File.Exists(request)){await Task.Delay(250);continue;}
  var paths=JsonConvert.DeserializeObject<string[]>(File.ReadAllText(request))!;File.Delete(request);
  foreach(var path in paths) {
   try{
    if(path.StartsWith("EXPORT:")) {
      var id=path[7..];var item=list.First(x=>x.Id==id || x.Name==id);
      var result=session.Export(item,output,progress,CancellationToken.None,matteMaterials:false);
      File.WriteAllText(Path.Combine(output,Installation.SafeName(id)+"-result.json"),JsonConvert.SerializeObject(result,Formatting.Indented));continue;
    }
    ((QualityFileProvider)provider).EnsurePackage(path);File.WriteAllText(Path.Combine(output,Installation.SafeName(path.Split('/').Last())+".json"),JsonConvert.SerializeObject(provider.LoadPackage(path.Split('.')[0]).GetExports(),Formatting.Indented));Console.WriteLine("PROBED "+path);}
   catch(Exception ex){Console.WriteLine("ERROR "+path+" "+ex);File.WriteAllText(Path.Combine(output,Installation.SafeName(path)+"-error.txt"),ex.ToString());}
  }
  File.WriteAllText(Path.Combine(output,"done"),"done");
 }
}
class LogProgress:IProgress<string>{public void Report(string s)=>Console.WriteLine(s);}




sealed class DiagnosticLogSink : Serilog.Core.ILogEventSink { public void Emit(Serilog.Events.LogEvent e) { if(e.Level>=Serilog.Events.LogEventLevel.Warning)Console.WriteLine(e.RenderMessage()+" "+e.Exception); } }
