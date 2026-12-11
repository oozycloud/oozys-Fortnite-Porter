# beta 0.15.0

## Emote effects

- Export supported authored CPU Niagara effects with their real mesh and sprite resources, renderer material overrides, particle timing and attachment offsets.
- Include custom Blueprint effect notifies, such as Miku Miku Beam's three countdown numbers, and retain each notify's mesh selection.
- Bake particle movement, rotation, scale, visibility, colour, opacity and supported point lights into packed Blender files.
- Keep effects on the selected emote's clock in Emote Studio, including timeline scrubbing, looping, switching emotes and saving a portable project.
- Preview particle colours and opacity independently of the skin's lighting, and turn supported camera-facing particles toward the preview camera.
- Reuse particle objects after their previous particle dies and write animation curves in batches to reduce conversion time and file size.

## Fixes

- Read the mobile minimum LOD field retained in current Fortnite static meshes. Countdown meshes, light-cone meshes and chair props now decode with textures.
- Preserve named effect texture inputs beyond ordinary PBR maps, including renderer overrides.
- Keep effect texture filenames short enough for Blender to load from deeply nested export folders.
- Treat textureless emissive effect materials as valid rather than reporting a missing albedo texture.

## Compatibility

This implements supported CPU particle programs, mesh/sprite renderers and point-light reconstruction. It does **not** run the entire Unreal renderer. GPU simulations, event-driven systems, world-space owner-motion effects, legacy Cascade effects and unsupported data interfaces are reported in export warnings rather than silently replaced.

Effect shaders are translated into Blender and Studio materials. Complex refraction, scene depth, material WPO, distortion and game-specific shader functions can differ from Fortnite. Blender is the most complete saved format. Exchange formats preserve supported geometry animation and textures; Studio also reads the exported effect metadata to animate material colours and opacity. Other GLB/FBX viewers may not play those material changes.

Use newly exported emotes to get effect data; existing emote files do not contain these resources.

## Validation

Eight CPU-simulation integration tests pass, covering all 56 Miku programs and 24 emitters. A real Aang + Miku Miku Beam export contains all six effect events and completes without warnings. Native Studio checks pass two-emote switching, timeline stepping, audio playback, Blender/GLB/FBX exports and portable project reopening; the reopened preview contains 731 effect mesh tracks. Thirteen final installer/package checks pass, including installation, repair, update detection, user-file preservation and launching without an external .NET runtime.
