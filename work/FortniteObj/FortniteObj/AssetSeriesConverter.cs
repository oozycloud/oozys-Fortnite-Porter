using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using FortniteObj.Core;

namespace FortniteObj;

/// <summary>One palette for library cards and the selected asset. Series takes precedence over rarity.</summary>
public sealed class AssetSeriesConverter : IValueConverter
{
    private sealed record Appearance(string Label, SolidColorBrush Accent, LinearGradientBrush Background);
    private static Appearance Make(string label, string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        var accent = new SolidColorBrush(color); accent.Freeze();
        var tint = Color.FromRgb((byte)(25 + color.R * .13), (byte)(25 + color.G * .13), (byte)(25 + color.B * .13));
        var background = new LinearGradientBrush(tint, Color.FromRgb(32, 32, 32), 90); background.Freeze();
        return new(label, accent, background);
    }
    private static readonly Appearance Neutral = Make("", "#AFA799");
    private static readonly Dictionary<string, Appearance> Palette = new(StringComparer.OrdinalIgnoreCase)
    {
        ["creatorcollabseries"] = Make("Icon Series", "#72DEDE"),
        ["iconseries"] = Make("Icon Series", "#72DEDE"),
        ["marvelseries"] = Make("Marvel Series", "#FA777D"),
        ["dcuseries"] = Make("DC Series", "#85ACED"),
        ["dcseries"] = Make("DC Series", "#85ACED"),
        ["columbusseries"] = Make("Star Wars Series", "#9BA9DD"),
        ["starwarsseries"] = Make("Star Wars Series", "#9BA9DD"),
        ["platformseries"] = Make("Gaming Legends Series", "#B79AF5"),
        ["gaminglegendsseries"] = Make("Gaming Legends Series", "#B79AF5"),
        ["cubeseries"] = Make("Dark Series", "#CE8DE7"),
        ["darkseries"] = Make("Dark Series", "#CE8DE7"),
        ["frozenseries"] = Make("Frozen Series", "#B9E5FC"),
        ["lavaseries"] = Make("Lava Series", "#FFA16B"),
        ["shadowseries"] = Make("Shadow Series", "#C8C8D2"),
        ["slurpseries"] = Make("Slurp Series", "#65E4CB"),
        ["common"] = Make("Common", "#BAC1C7"),
        ["uncommon"] = Make("Uncommon", "#80CF75"),
        ["rare"] = Make("Rare", "#79B7F3"),
        ["epic"] = Make("Epic", "#CB96F2"),
        ["legendary"] = Make("Legendary", "#F5AF68"),
        ["mythic"] = Make("Mythic", "#E9CC74"),
        ["exotic"] = Make("Exotic", "#6CE2D5")
    };
    private static string Key(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        string key = value.Split('/').Last().Split('.').First().Split(new[] { "::" }, StringSplitOptions.None).Last();
        return key.Replace(" ", "").Replace("_", "").ToLowerInvariant();
    }
    private static Appearance For(Cosmetic? asset)
    {
        if (asset == null) return Neutral;
        if (Palette.TryGetValue(Key(asset.Series), out var series)) return series;
        return Palette.TryGetValue(Key(asset.Rarity), out var rarity) ? rarity : Neutral;
    }
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var appearance = For(value as Cosmetic);
        return (parameter as string) switch
        {
            "Label" => appearance.Label,
            "Visibility" => appearance.Label.Length == 0 ? Visibility.Collapsed : Visibility.Visible,
            "Background" => appearance.Background,
            _ => appearance.Accent
        };
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
