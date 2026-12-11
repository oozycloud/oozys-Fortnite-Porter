# Emote effects validation checkpoint

Validated build: beta 0.15.0. See `docs/releases/beta-0.15.0.md` for the supported scope and format limitations.

Implemented the CPU VM, system stepper, mesh/sprite/light resource export, renderer material overrides, particle baking, notify attachment, Studio clock retiming, camera-facing preview and material playback. Current Fortnite static-mesh minimum-LOD decoding is fixed. Particle objects are reused after death, and animation curves are written in batches. Large Studio source payloads use linear-time wrapping.

Validated locally:

- All 56 Miku CPU programs decode; all 24 emitters across four systems simulate without errors with the authored field data.
- Eight simulation integration tests pass.
- The real montage exports all six effect events, including three countdown mesh selections.
- Combined Aang + Miku Miku Beam export completes without warnings.
- Clock tests cover timed visibility, material timing, lights, loop boundaries, packed saving and clearing stale effects.
- Studio's actual preview module loads and scrubs the effect GLB with 301 effect mesh tracks.
- Native Studio smoke test passes Blender/GLB/FBX exports, two-emote switching, portable project reopening, frame stepping and audio playback. Reopened preview has 731 effect mesh tracks.
- All thirteen installer/package checks pass on the final rebuilt payload.

CPU simulation is not a claim of Unreal shader parity. GPU, event-driven, world-space owner-motion, legacy Cascade and unsupported data interfaces are reported. Complex WPO, refraction and scene-depth effects can differ.

Game fixtures, vector-field payloads and reference engine files stay local and are excluded from the repository/source package.
