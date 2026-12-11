# Emote effects development checkpoint

This is development work after beta 0.14.1. It is not a released effect renderer.
The installed application remains beta 0.14.1.

## Implemented

- Current Fortnite static meshes retain a mobile minimum LOD int32. Enable the
  corresponding parser option for UE 5.9 and later, alongside the skeletal option.
- Detect effect templates on custom notify classes, rather than relying on a
  Particle/Niagara substring in the notify name. Preserve MeshInt for countdowns.
- Original, bounded Python CPU VectorVM decoder/interpreter and offline system
  stepper, with compiled variable layouts, system spawn/update bindings, authored
  spawn bursts, particle lifetimes, curves, arrays and static vector fields.
- Isolate unsupported emitters and report missing payloads, unsupported interfaces,
  non-finite results and particle/frame limits. Do not invent substitute effects.

## Validation on local game data

- Miku Miku Beam: all six montage effect notifies found, including three custom
  countdown notifies with mesh indices 0, 1 and 2, without load warnings.
- All 56 CPU programs decode. All 24 emitters across Number, Ready, Burstlight and
  Searchlight step through 165 frames at 30 fps without simulation errors when the
  authored TilingCurl32 field payload is supplied.
- Eight integration tests cover mesh-index selection, particle death, spawn counts,
  fractional/negative float arrays, constant curves with infinite inverse ranges,
  vector interpolation/wrapping/clamping, malformed bytecode and simulation limits.
- Fresh geometry exports using the normal parser DLL succeeded: countdown digit
  (one mesh/two textures), light cone (one mesh/one texture), chair (one mesh/five
  textures). No temporary parser trace build is needed.

Fixtures and reference engine sources are local only. They are not source-package
or repository content. Run `python recovery/test-niagara-simulation.py` from this
workspace to use the locally extracted fixtures.

## Required before an effects release

1. Export generic Niagara renderer geometry, sprite resources, renderer material
   overrides and supplemental field payloads with the animation export.
2. Translate effect materials and material bindings without changing skin shaders.
3. Bake particle transforms, visibility and material changes onto the emote clock.
4. Integrate rendering, audio-reactive inputs, looping and attachment transforms
   into Blender and Studio; validate their previews and saved/reopened files.
5. Compare real Miku effect phases visually; regress Air Horn, Dribblin' and chair
   props. CPU simulation tests alone do not establish visual fidelity.
6. Review simulation details: RNG parity, interpolated spawn timing, previous-frame
   parameter buffers, device profiles and unsupported GPU/event/data interfaces.
7. Increment version and package/release only after end-to-end validation.

The new Python modules are deliberately not embedded into the shipping app yet.
