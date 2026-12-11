using System;
using System.Collections.Generic;
using System.Linq;
namespace FortniteObj.Core;
public static class CosmeticClassification
{
    private static readonly Dictionary<string,string> Series = new(StringComparer.OrdinalIgnoreCase) {
        ["crew"]="crew",["crewseries"]="crew",["golden"]="golden",["goldenseries"]="golden",
        ["icon"]="icon",["iconseries"]="icon",["creatorcollabseries"]="icon",
        ["marvel"]="marvel",["marvelseries"]="marvel",["dc"]="dc",["dcseries"]="dc",["dcuseries"]="dc",
        ["starwars"]="starwars",["starwarsseries"]="starwars",["columbusseries"]="starwars",
        ["gaminglegends"]="gaminglegends",["gaminglegendsseries"]="gaminglegends",["platformseries"]="gaminglegends",
        ["dark"]="dark",["darkseries"]="dark",["cubeseries"]="dark",["frozen"]="frozen",["frozenseries"]="frozen",
        ["lava"]="lava",["lavaseries"]="lava",["shadow"]="shadow",["shadowseries"]="shadow",["slurp"]="slurp",["slurpseries"]="slurp"
    };
    private static string Normalize(string? value) {
        if(string.IsNullOrWhiteSpace(value))return "";
        string name=value.Trim().Trim('\'', '"').Split('/').Last().Split('.').Last().Split(new[]{"::"},StringSplitOptions.None).Last();
        return new string(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    }
    public static string? SeriesKey(string? value)=>Series.TryGetValue(Normalize(value),out var key)?key:null;
    public static string? RarityKey(string? value)=>Normalize(value) is "common" or "uncommon" or "rare" or "epic" or "legendary" or "mythic" or "exotic" ? Normalize(value):null;
    public static string? Key(Cosmetic asset)=>SeriesKey(asset.Series)??RarityKey(asset.Rarity);
    public static string? Label(Cosmetic asset)=>Key(asset) switch {
        "crew"=>"Crew Series","golden"=>"Golden Series","icon"=>"Icon Series","marvel"=>"Marvel Series","dc"=>"DC Series","starwars"=>"Star Wars Series","gaminglegends"=>"Gaming Legends Series",
        "dark"=>"Dark Series","frozen"=>"Frozen Series","lava"=>"Lava Series","shadow"=>"Shadow Series","slurp"=>"Slurp Series",
        "common"=>"Common","uncommon"=>"Uncommon","rare"=>"Rare","epic"=>"Epic","legendary"=>"Legendary","mythic"=>"Mythic","exotic"=>"Exotic",_=>null
    };
}
