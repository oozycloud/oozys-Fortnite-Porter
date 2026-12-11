# beta 0.14.0

- Export directly referenced emote props with packed textures, socket offsets and timed visibility.
- Keep independently animated props on the selected emote clock in Studio, including Dribblin’s basketball.
- Preserve embedded props when changing emotes and saving Blender projects.
- Read native relative-body animation attributes used by newer animation packages.
- Add series and rarity accents and labels to library cards and the export overlay, including Icon, Marvel and Legendary. Rescan Fortnite to populate older catalogues.

Unreal particle simulations and actor/Blueprint-only props are reported as unsupported; this release does not reproduce those runtimes. Re-export older emotes to include prop data.

Validation: Air Horn and Dribblin’ exported from installed game files; Dribblin’ basketball positions match between the standalone emote and the Aang Studio Blender export. Studio multi-emote switching, BLEND/GLB/FBX export, project save/reopen, timeline seeking and frame stepping pass. Native series/rarity card fixtures and gallery regression pass. Have a Seat currently reports a chair mesh/Nanite decoding failure, rather than including an untextured placeholder.
