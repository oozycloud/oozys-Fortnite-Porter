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
        var tint = Color.FromRgb((byte)(22 + color.R * .32), (byte)(22 + color.G * .32), (byte)(22 + color.B * .32));
        var background = new LinearGradientBrush(tint, Color.FromRgb(32, 32, 32), 90); background.Freeze();
        return new(label, accent, background);
    }
    private static readonly Appearance Neutral = Make("", "#AFA799");
    private static readonly Dictionary<string, Appearance> Palette = new(StringComparer.OrdinalIgnoreCase)
    {
        ["icon"] = Make("Icon Series", "#72DEDE"),
        ["marvel"] = Make("Marvel Series", "#FA777D"),
        ["dc"] = Make("DC Series", "#85ACED"),
        ["starwars"] = Make("Star Wars Series", "#9BA9DD"),
        ["gaminglegends"] = Make("Gaming Legends Series", "#B79AF5"),
        ["dark"] = Make("Dark Series", "#CE8DE7"),
        ["frozen"] = Make("Frozen Series", "#B9E5FC"),
        ["lava"] = Make("Lava Series", "#FFA16B"),
        ["shadow"] = Make("Shadow Series", "#C8C8D2"),
        ["slurp"] = Make("Slurp Series", "#65E4CB"),
        ["crew"] = Make("Crew Series", "#BACAF2"),
        ["golden"] = Make("Golden Series", "#FDAC3E"),
        ["common"] = Make("Common", "#BAC1C7"),
        ["uncommon"] = Make("Uncommon", "#80CF75"),
        ["rare"] = Make("Rare", "#79B7F3"),
        ["epic"] = Make("Epic", "#CB96F2"),
        ["legendary"] = Make("Legendary", "#F5AF68"),
        ["mythic"] = Make("Mythic", "#E9CC74"),
        ["exotic"] = Make("Exotic", "#6CE2D5")
    };
    private static Appearance For(Cosmetic? asset)
    {
        string? key = asset == null ? null : CosmeticClassification.Key(asset);
        return key != null && Palette.TryGetValue(key, out var appearance) ? appearance : Neutral;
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
