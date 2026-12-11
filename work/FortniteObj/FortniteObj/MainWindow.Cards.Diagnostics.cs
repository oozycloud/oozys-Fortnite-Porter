using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FortniteObj.Core;
namespace FortniteObj;
public partial class MainWindow {
 internal async Task CheckCardGallery(string output){
  Directory.CreateDirectory(output);
  void Save(string name){UpdateLayout();var image=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);image.Render(this);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using var file=File.Create(Path.Combine(output,name));png.Save(file);}
  using var resource=typeof(WebsiteAssetId).Assembly.GetManifestResourceStream("website-id-registry.json")!;using var registry=JsonDocument.Parse(resource);
  List<Cosmetic> Entries(string game)=>registry.RootElement.GetProperty("assets").EnumerateArray().Where(a=>a.GetProperty("game").GetString()==game).Select(a=>new Cosmetic(a.GetProperty("assetId").GetString()!,a.GetProperty("name").GetString()!,a.GetProperty("category").GetString()!,"",ImageUrl:a.TryGetProperty("image",out var v)&&!string.IsNullOrWhiteSpace(v.GetString())?new Uri(new Uri("https://oozycloud.github.io/oozys-Fortnite-Porter/"),v.GetString()!).AbsoluteUri:null)).ToList();
  GameSelector.SelectedIndex=0;
  // Explicit presentation fixtures: these labels are test data, not classifications inferred from names.
  var seriesFixtures=new (string? Series,string? Rarity,string Label)[]{
   ("CreatorCollabSeries","EFortRarity::Legendary","Icon Series"),("MarvelSeries",null,"Marvel Series"),
   ("DCUSeries",null,"DC Series"),("ColumbusSeries",null,"Star Wars Series"),("PlatformSeries",null,"Gaming Legends Series"),
   ("CubeSeries",null,"Dark Series"),("FrozenSeries",null,"Frozen Series"),("LavaSeries",null,"Lava Series"),
   ("ShadowSeries",null,"Shadow Series"),("SlurpSeries",null,"Slurp Series"),
   (null,"EFortRarity::Legendary","Legendary"),(null,"EFortRarity::Epic","Epic"),(null,"EFortRarity::Rare","Rare"),
   (null,"EFortRarity::Uncommon","Uncommon"),(null,"EFortRarity::Common","Common"),
   ("CrewSeries",null,"Crew Series"),("GoldenSeries",null,"Golden Series"),(null,null,"")};
  var palette=new AssetSeriesConverter();var fixtureArt=Entries("Fortnite").FirstOrDefault()?.ImageUrl;
  var fixtures=seriesFixtures.Select((f,i)=>new Cosmetic("QA_SERIES_"+i,$"{i+1:00} · {(f.Label.Length==0?"No metadata":f.Label)} sample","Pickaxes","",ImageUrl:fixtureArt,Rarity:f.Rarity,Series:f.Series)).ToList();
  for(int i=0;i<fixtures.Count;i++)if(!Equals(palette.Convert(fixtures[i],typeof(string),"Label",System.Globalization.CultureInfo.InvariantCulture),seriesFixtures[i].Label))throw new Exception("Series label or precedence failed: "+seriesFixtures[i].Label);
  if(!Equals(palette.Convert(fixtures[^1],typeof(Visibility),"Visibility",System.Globalization.CultureInfo.InvariantCulture),Visibility.Collapsed))throw new Exception("Unknown metadata incorrectly claims a rarity.");
  fixtures.Add(new Cosmetic("QA_ICON_ANIMATION","Icon Encore","Animations","",ImageUrl:fixtureArt,Rarity:"EFortRarity::Legendary",Series:"CreatorCollabSeries"));
  fixtures.Add(new Cosmetic("QA_LAVA_ANIMATION","Lava Encore","Animations","",ImageUrl:fixtureArt,Series:"LavaSeries"));
  fixtures.Add(new Cosmetic("QA_LEGENDARY_SKIN","Legendary Outfit","Skins","",ImageUrl:fixtureArt,Rarity:"EFortRarity::Legendary"));
  _cosmetics=fixtures;_gameCatalogs[0]=_cosmetics;RefreshFilter();await Task.Delay(800);
  await Task.WhenAll(Descendants<AssetThumbnail>(CosmeticsGrid).Where(t=>t.Asset!=null).Select(t=>AssetArtwork.Get(t.Asset!)));await Task.Delay(200);
  bool originalReducedMotion=UiMotion.GetReduceMotion(this);UiMotion.SetReduceMotion(this,false);await Task.Delay(100);
  var animatedCards=Descendants<SeriesCardBackdrop>(CosmeticsGrid).Where(c=>c.IsAnimating).ToArray();
  bool osMotion=SystemParameters.ClientAreaAnimation;
  void EffectSnapshot(SeriesCardBackdrop backdrop,string file){var border=(Border)VisualTreeHelper.GetParent(VisualTreeHelper.GetParent(backdrop));var image=new RenderTargetBitmap((int)Math.Ceiling(border.ActualWidth),(int)Math.Ceiling(border.ActualHeight),96,96,PixelFormats.Pbgra32);image.Render(border);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using var target=File.Create(Path.Combine(output,file));png.Save(target);}
  if(osMotion){
   foreach(string key in new[]{"lava","icon","legendary"})if(!animatedCards.Any(c=>c.SeriesKey==key))throw new Exception("Visible "+key+" card did not register for animation.");
   var counts=animatedCards.ToDictionary(c=>c,c=>c.AnimationFrameCount);
   foreach(string key in new[]{"lava","icon","legendary"})EffectSnapshot(animatedCards.First(c=>c.SeriesKey==key),key+"-frame-a.png");
   await Task.Delay(220);
   if(animatedCards.Any(c=>c.AnimationFrameCount<=counts[c]))throw new Exception("Visible series backdrops did not advance frames.");
   if(animatedCards.Any(c=>c.AnimationFrameCount-counts[c]>8))throw new Exception("Series scheduler exceeded its frame budget.");
   foreach(string key in new[]{"lava","icon","legendary"})EffectSnapshot(animatedCards.First(c=>c.SeriesKey==key),key+"-frame-b.png");
   UiMotion.SetReduceMotion(this,true);var frozen=animatedCards.ToDictionary(c=>c,c=>c.AnimationFrameCount);await Task.Delay(180);
   if(animatedCards.Any(c=>c.AnimationFrameCount!=frozen[c])||SeriesCardBackdrop.SchedulerRunning)throw new Exception("Inherited reduced motion did not stop the shared series scheduler.");
   Save("series-reduced-motion.png");UiMotion.SetReduceMotion(this,false);await Task.Delay(180);
   if(animatedCards.Any(c=>c.AnimationFrameCount<=frozen[c]))throw new Exception("Series animation did not resume after reduced motion was disabled.");
   WindowState=WindowState.Minimized;var minimized=animatedCards.ToDictionary(c=>c,c=>c.AnimationFrameCount);await Task.Delay(120);
   if(animatedCards.Any(c=>c.AnimationFrameCount!=minimized[c])||SeriesCardBackdrop.SchedulerRunning)throw new Exception("Minimized host retained series animation.");
   WindowState=WindowState.Normal;await Task.Delay(180);
   if(!SeriesCardBackdrop.SchedulerRunning)throw new Exception("Restored host did not resume series scheduler.");
  }
  if(SeriesCardBackdrop.RegisteredCount>Descendants<SeriesCardBackdrop>(CosmeticsGrid).Count()||SeriesCardBackdrop.RegisteredHostCount>1)throw new Exception("Series scheduler registration leaked beyond realized card controls.");
  var unknownBackdrop=Descendants<SeriesCardBackdrop>(CosmeticsGrid).FirstOrDefault(c=>c.SeriesKey==null);
  if(unknownBackdrop?.IsRegistered==true)throw new Exception("Unknown asset unexpectedly registered animated effects.");
  UiMotion.SetReduceMotion(this,originalReducedMotion);Save("series-gallery.png");
  var fixturePanel=Descendants<VirtualizingCardPanel>(CosmeticsGrid).First();fixturePanel.SetVerticalOffset(496);await Task.Delay(250);await Task.WhenAll(Descendants<AssetThumbnail>(CosmeticsGrid).Where(t=>t.Asset!=null).Select(t=>AssetArtwork.Get(t.Asset!)));await Task.Delay(200);Save("rarity-gallery.png");
  CosmeticsGrid.SelectedItem=fixtures[0];OpenAssetOverlay(fixtures[0]);await Task.Delay(300);
  var overlayBackdrop=Descendants<SeriesCardBackdrop>(AssetOverlay).Single();long overlayFrame=overlayBackdrop.AnimationFrameCount;await Task.Delay(140);
  if(osMotion&&!originalReducedMotion&&(!overlayBackdrop.IsAnimating||overlayBackdrop.AnimationFrameCount<=overlayFrame))throw new Exception("Opening the export overlay did not start its series animation.");
  Save("icon-series-overlay.png");CloseAssetOverlay();
  void SelectSeries(string? key)=>SeriesFilter.SelectedItem=SeriesFilter.Items.OfType<ComboBoxItem>().First(i=>Equals(i.Tag,key));
  void SelectType(string type)=>Category.SelectedItem=Category.Items.OfType<ComboBoxItem>().First(i=>Equals(i.Content,type));
  foreach(var expected in new[]{(Key:"crew",Hex:"#BACAF2"),(Key:"golden",Hex:"#FDAC3E")}) {
   SelectSeries(expected.Key);await Task.Delay(120);
   if(CosmeticsGrid.Items.Count!=1)throw new Exception(expected.Key+" series filter failed.");
   var colour=(SolidColorBrush)palette.Convert(CosmeticsGrid.Items[0],typeof(Brush),null,System.Globalization.CultureInfo.InvariantCulture);
   if(colour.Color!=(Color)ColorConverter.ConvertFromString(expected.Hex))throw new Exception(expected.Key+" did not retain its authored colour.");
  }
  Save("golden-filter.png");
  SelectSeries("icon");await Task.Delay(120);
  if(CosmeticsGrid.Items.Count!=2 || CosmeticsGrid.Items.Cast<Cosmetic>().Any(a=>CosmeticClassification.Key(a)!="icon"))throw new Exception("Icon filter did not use canonical classification.");
  SelectType("Animations");Search.Text="Encore";await Task.Delay(120);
  if(CosmeticsGrid.Items.Count!=1 || ((Cosmetic)CosmeticsGrid.Items[0]).Id!="QA_ICON_ANIMATION")throw new Exception("Series, category and search did not combine.");
  Save("filtered-icon-animation.png");
  Search.Text="does-not-exist";await Task.Delay(120);
  if(CosmeticsGrid.Items.Count!=0 || EmptyState.Visibility!=Visibility.Visible)throw new Exception("Series search empty state did not appear.");
  Save("series-filter-empty.png");Search.Text="";SelectType("Pickaxes");SelectSeries("legendary");await Task.Delay(120);
  if(CosmeticsGrid.Items.Count!=1 || ((Cosmetic)CosmeticsGrid.Items[0]).Id!="QA_SERIES_10")throw new Exception("Legendary grouping did not preserve series precedence.");
  SelectType("All assets");SelectSeries("lava");await Task.Delay(120);
  if(CosmeticsGrid.Items.Count!=2)throw new Exception("Lava filter did not include both asset types.");
  GameSelector.SelectedIndex=1;await Task.Delay(120);
  if(SeriesFilterPanel.Visibility!=Visibility.Collapsed || SeriesFilter.SelectedIndex!=0)throw new Exception("Non-Fortnite game did not hide and reset series filter.");
  GameSelector.SelectedIndex=0;await Task.Delay(120);
  if(SeriesFilterPanel.Visibility!=Visibility.Visible || CosmeticsGrid.Items.Count!=fixtures.Count)throw new Exception("Returning to Fortnite retained a stale series filter.");
  double normalWidth=Width,normalHeight=Height;Width=MinWidth;Height=MinHeight;await Task.Delay(200);Save("minimum-series-gallery.png");Width=normalWidth;Height=normalHeight;await Task.Delay(200);
  // The only animated asset starts in an already-realized overscan row.
  // Scrolling it into view must restart the stopped scheduler without reloading it.
  int qaColumns=Math.Max(1,(int)(CosmeticsGrid.ActualWidth/190));
  int overscanIndex=((int)(CosmeticsGrid.ActualHeight/248)+1)*qaColumns;
  var overscanAssets=Enumerable.Range(0,120).Select(i=>new Cosmetic("QA_SCROLL_"+i,"Scroll fixture "+i,"Pickaxes","",ImageUrl:fixtureArt,Series:i==overscanIndex?"LavaSeries":null)).ToList();
  _cosmetics=overscanAssets;_gameCatalogs[0]=_cosmetics;RefreshFilter();await Task.Delay(200);UpdateLayout();
  var waitingBackdrop=Descendants<SeriesCardBackdrop>(CosmeticsGrid).Single(c=>c.Asset?.Id=="QA_SCROLL_"+overscanIndex);
  if(!waitingBackdrop.IsRegistered||waitingBackdrop.IsAnimating||SeriesCardBackdrop.SchedulerRunning)throw new Exception("Overscan-only animated card did not remain paused.");
  long overscanFrames=waitingBackdrop.AnimationFrameCount;
  double intoView=waitingBackdrop.TransformToAncestor(CosmeticsGrid).TransformBounds(new Rect(waitingBackdrop.RenderSize)).Top-CosmeticsGrid.ActualHeight+65;
  Descendants<VirtualizingCardPanel>(CosmeticsGrid).First().SetVerticalOffset(intoView);await Task.Delay(220);
  var visibleBackdrop=Descendants<SeriesCardBackdrop>(CosmeticsGrid).Single(c=>c.Asset?.Id=="QA_SCROLL_"+overscanIndex);
  if(!ReferenceEquals(waitingBackdrop,visibleBackdrop)|| (osMotion&&!originalReducedMotion&&(!visibleBackdrop.IsAnimating||visibleBackdrop.AnimationFrameCount<=overscanFrames)))throw new Exception("Scrolling the same realized card into view did not resume its animation.");
  if(SeriesCardBackdrop.RegisteredViewportCount!=1)throw new Exception("Series backdrops registered multiple listeners for one gallery viewport.");
  Save("overscan-resumed.png");
  File.WriteAllText(Path.Combine(output,"series-result.json"),JsonSerializer.Serialize(new{Labels=seriesFixtures.Select(f=>f.Label),SeriesOverridesRarity=true,UnknownMetadataNeutral=true,CrewAndGoldenColours=true,SeriesFilter=true,CategoryAndSearchCombined=true,EmptyState=true,GameSwitchResetsFilter=true,MinimumWindow=true,AnimatedSeries=true,OsAnimationEnabled=osMotion,ReducedMotionStopsAndResumes=true,MinimizedHostPaused=true,SharedScheduler=true,SameRealizedCardResumesOnScroll=true,OverlayAnimation=true}));
  var previousBackdrops=Descendants<SeriesCardBackdrop>(CosmeticsGrid).ToArray();
  _cosmetics=Entries("Fortnite");_gameCatalogs[0]=_cosmetics;RefreshFilter();await Task.Delay(800);
  if(previousBackdrops.Any(c=>c.IsRegistered)||SeriesCardBackdrop.RegisteredCount!=0||SeriesCardBackdrop.RegisteredHostCount!=0||SeriesCardBackdrop.RegisteredViewportCount!=0||SeriesCardBackdrop.SchedulerRunning)throw new Exception("Recycled/unloaded series cards retained scheduler registrations or window handlers.");
  var panel=Descendants<VirtualizingCardPanel>(CosmeticsGrid).FirstOrDefault()??throw new Exception("Gallery is not virtualized.");
  int realized=Descendants<ListBoxItem>(CosmeticsGrid).Count();if(realized>150)throw new Exception("The whole catalogue was realized.");
  for(int i=0;i<200&&!Descendants<AssetThumbnail>(CosmeticsGrid).Any(t=>t.Source!=null);i++)await Task.Delay(100);
  await Task.Delay(800);Save("gallery.png");
  var first=_cosmetics.First();CosmeticsGrid.SelectedItem=first;OpenAssetOverlay(first);await Task.Delay(300);if(PorterWorkspace.IsEnabled||AssetOverlay.Visibility!=Visibility.Visible)throw new Exception("Overlay did not isolate library input.");Save("export-overlay.png");
  var oldFormat=ExportFormat.SelectedIndex;OverlayExportFormat.SelectedIndex=2;if(ExportFormat.SelectedIndex!=2)throw new Exception("Overlay export format is not connected.");ExportFormat.SelectedIndex=oldFormat;
  CloseAssetOverlay();if(!PorterWorkspace.IsEnabled||AssetOverlay.Visibility!=Visibility.Collapsed)throw new Exception("Overlay did not close.");
  CosmeticsGrid.SelectedItems.Add(_cosmetics[1]);if(CosmeticsGrid.SelectedItems.Count!=2||ReviewSelectionButton.Visibility!=Visibility.Visible)throw new Exception("Batch card selection failed.");ReviewSelection_Click(this,new RoutedEventArgs());if(!OverlayAssetName.Text.StartsWith("2"))throw new Exception("Batch review did not retain selections.");CloseAssetOverlay();
  SceneMode.IsChecked=true;if(SceneMode.IsChecked==true||LegacySceneControls.IsVisible)throw new Exception("Combined mode is still available.");
  panel.SetVerticalOffset(12000);await Task.Delay(250);if(Descendants<ListBoxItem>(CosmeticsGrid).Count()>150)throw new Exception("Scrolling stopped virtualizing.");
  Search.Text="Renegade";await Task.Delay(300);if(CosmeticsGrid.Items.Count==0)throw new Exception("Card search did not filter.");Search.Text="";
  GameSelector.SelectedIndex=1;_cosmetics=Entries("PC Building Simulator 2");_gameCatalogs[1]=_cosmetics;RefreshFilter();await Task.Delay(200);
  var motherboard=_cosmetics.First(a=>a.Category=="Motherboards"&&a.Name.Contains("Taichi",StringComparison.OrdinalIgnoreCase));CosmeticsGrid.SelectedItem=motherboard;CosmeticsGrid.ScrollIntoView(motherboard);await Task.Delay(300);
  if(await AssetArtwork.Get(motherboard)==null)throw new Exception("PC part artwork did not load.");File.WriteAllText(Path.Combine(output,"panel-state.json"),JsonSerializer.Serialize(Descendants<VirtualizingCardPanel>(CosmeticsGrid).Select(p=>new{p.VerticalOffset,p.ViewportHeight,p.ExtentHeight,p.ActualHeight,Children=Descendants<ListBoxItem>(p).Select(c=>new{Name=(c.DataContext as Cosmetic)?.Name,Y=c.TranslatePoint(new Point(),CosmeticsGrid).Y,c.ActualHeight}).ToArray()})));if(Descendants<ListBoxItem>(CosmeticsGrid).Count(c=>{double y=c.TranslatePoint(new Point(),CosmeticsGrid).Y;return y>=0&&y<CosmeticsGrid.ActualHeight;})<3)throw new Exception("Scrolling left cards outside the viewport.");Save("pc-parts-gallery.png");OpenAssetOverlay(motherboard);await Task.Delay(300);if(!ExportButton.IsEnabled)throw new Exception($"PC export disabled: selected={CosmeticsGrid.SelectedItems.Count}, can={CanExport()}, busy={_operation!=null}, enabledLocal={ExportButton.ReadLocalValue(IsEnabledProperty)}, inspector={InspectorShell.IsEnabled}, overlay={AssetOverlay.IsEnabled}, scene={SceneMode.IsChecked}");Save("pc-part-overlay.png");
  Width=MinWidth;Height=MinHeight;await Task.Delay(400);Save("minimum-overlay.png");CloseAssetOverlay();await Task.Delay(200);Save("minimum-gallery.png");
  var rl=new Cosmetic("RL1580","Zomba","Wheels",@"C:\Program Files\Epic Games\rocketleague\TAGame\CookedPCConsole\WHEEL_Proto09_SF.upk",PackagePath:@"C:\Program Files\Epic Games\rocketleague\TAGame\CookedPCConsole");
  bool nativeImage=false;if(File.Exists(rl.ObjectPath)){nativeImage=await AssetArtwork.Get(rl)!=null;if(!nativeImage)throw new Exception("Native Rocket League thumbnail did not load.");}
  File.WriteAllText(Path.Combine(output,"cards-result.json"),JsonSerializer.Serialize(new{Virtualized=true,RealizedContainers=realized,RegistryAssets=registry.RootElement.GetProperty("assets").GetArrayLength(),Overlay=true,BatchSelection=true,FormatBinding=true,CombinedModeRemoved=true,NativeRocketLeagueImage=nativeImage}));
 }
 static IEnumerable<T> Descendants<T>(DependencyObject root) where T:DependencyObject{for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){var child=VisualTreeHelper.GetChild(root,i);if(child is T typed)yield return typed;foreach(var nested in Descendants<T>(child))yield return nested;}}
}
