using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
namespace FortniteObj.Core;

// Cosmetic IDs, rather than display names, keep similarly named variants distinct.
public sealed class CosmeticMetadataCatalog
{
    private static readonly HttpClient Http=new(){Timeout=TimeSpan.FromSeconds(15)};
    private readonly Dictionary<string,string?[]> entries;
    private CosmeticMetadataCatalog(Dictionary<string,string?[]> entries)=>this.entries=entries;
    public static CosmeticMetadataCatalog Bundled() {
        using var resource=typeof(CosmeticMetadataCatalog).Assembly.GetManifestResourceStream("cosmetic-classifications.json")!;
        return new(JsonSerializer.Deserialize<Dictionary<string,string?[]>>(resource) is {} data ? new(data,StringComparer.OrdinalIgnoreCase):new(StringComparer.OrdinalIgnoreCase));
    }
    public Cosmetic Enrich(Cosmetic asset) {
        if(!entries.TryGetValue(asset.Id,out var value)||value.Length!=2)return asset;
        return asset with {Rarity=CosmeticClassification.RarityKey(asset.Rarity)!=null?asset.Rarity:value[0],Series=CosmeticClassification.SeriesKey(asset.Series)!=null?asset.Series:value[1]};
    }
    public static CosmeticMetadataCatalog FromApiJson(string json) {
        using var document=JsonDocument.Parse(json);
        if(!document.RootElement.TryGetProperty("data",out var data)||data.ValueKind!=JsonValueKind.Array)throw new IOException("Cosmetic metadata response has no item array.");
        var entries=new Dictionary<string,string?[]>(StringComparer.OrdinalIgnoreCase);
        foreach(var item in data.EnumerateArray()) {
            if(!item.TryGetProperty("id",out var id)||id.ValueKind!=JsonValueKind.String||string.IsNullOrWhiteSpace(id.GetString()))continue;
            static string? Value(JsonElement item,string property) => item.TryGetProperty(property,out var value)&&value.ValueKind==JsonValueKind.Object&&value.TryGetProperty("backendValue",out var backend)&&backend.ValueKind==JsonValueKind.String?backend.GetString():null;
            string? rarity=Value(item,"rarity"),series=Value(item,"series");
            if(CosmeticClassification.RarityKey(rarity)==null&&CosmeticClassification.SeriesKey(series)==null)continue;
            entries[id.GetString()!]=[rarity,series];
        }
        if(entries.Count==0)throw new IOException("Cosmetic metadata response is empty.");
        return new(entries);
    }
    public static async Task<CosmeticMetadataCatalog> LoadAsync(IProgress<string> progress,CancellationToken ct) {
        var catalog=Bundled();string cache=Path.Combine(AppSettings.DataFolder,"cosmetic-classifications.json");bool fresh=false;
        try {
            var cached=JsonSerializer.Deserialize<Dictionary<string,string?[]>>(await File.ReadAllTextAsync(cache,ct));
            if(cached?.Count>0){foreach(var pair in cached)if(pair.Value?.Length==2)catalog.entries[pair.Key]=pair.Value;fresh=DateTime.UtcNow-File.GetLastWriteTimeUtc(cache)<TimeSpan.FromHours(6);}
        }catch(Exception error)when(error is IOException or UnauthorizedAccessException or JsonException){ }
        if(fresh)return catalog;
        try {
            progress.Report("Loading cosmetic series and rarities…");
            var remote=FromApiJson(await Http.GetStringAsync("https://fortnite-api.com/v2/cosmetics/br",ct));
            foreach(var pair in remote.entries)catalog.entries[pair.Key]=pair.Value;
            try{Directory.CreateDirectory(AppSettings.DataFolder);string temporary=cache+"."+Guid.NewGuid().ToString("N")+".tmp";await File.WriteAllTextAsync(temporary,JsonSerializer.Serialize(catalog.entries),ct);File.Move(temporary,cache,true);}catch(Exception error)when(error is IOException or UnauthorizedAccessException){ }
        }catch(Exception error)when(!ct.IsCancellationRequested&&(error is HttpRequestException or TaskCanceledException or JsonException or IOException)) {progress.Report("Using offline cosmetic series and rarities.");}
        return catalog;
    }
}
