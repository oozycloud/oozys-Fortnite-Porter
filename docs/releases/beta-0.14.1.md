# beta 0.14.1

- Fix neutral/missing Fortnite card colours when current cooked definitions omit series and rarity properties.
- Match cosmetics by exact asset ID to Fortnite-API metadata, with a bundled offline snapshot and a six-hour refresh cache. Preserve valid local metadata and leave unknown IDs neutral.
- Add a dark Series & rarity dropdown directly above asset type. Combine it with asset type, search and website IDs; reset it when switching games.
- Add animated series card backgrounds, including Lava flows, Icon light sweeps and Legendary embers. Keep them behind artwork and respect reduced motion and minimized windows.
- Make series colours clearer with a complete artwork border and stronger tinted background.
- Use shared classification for colours, labels and filtering; a special series takes precedence over its underlying rarity.
- Keep the Studio version label aligned with its assembly version.

Metadata source: [Fortnite-API cosmetics](https://fortnite-api.com/v2/cosmetics/br), snapshot 11 December 2026. No model or texture data is included in the metadata snapshot.

Validation: installed-game scan returned 25,209 entries with zero unreadable candidate packages; 16,366 entries have series/rarity metadata. Real Black Panther, Molten Battle Hound, Renegade Raider and Air Horn IDs classify correctly. Native card checks cover combined search/type/series filters, no results, series precedence, Crew/Golden colours, minimum window size and game-switch reset.
