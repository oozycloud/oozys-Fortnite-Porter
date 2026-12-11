using System;
using System.Linq;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Objects.UObject;

namespace FortniteObj.Core;

public sealed partial class GameSession
{
    // Read the definition rather than inferring rarity from the character's name.
    private static string? CosmeticMetadata(UObject item, string property)
    {
        try
        {
            object? value = item.Properties.FirstOrDefault(p => p.Name.Text == property)?.Tag?.GenericValue;
            string? text = value switch
            {
                FPackageIndex reference => reference.IsNull ? null : reference.Name,
                FSoftObjectPath path => path.AssetPathName.Text,
                FName name => name.Text,
                _ => value?.ToString()
            };
            return string.IsNullOrWhiteSpace(text) || text == "None" ? null : text;
        }
        catch { return null; } // Optional display metadata must never prevent cataloguing an asset.
    }
}
