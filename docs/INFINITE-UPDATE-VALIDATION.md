# Infinite update validation — beta 0.13.3

10 December 2026

The prior parser failed all 30,613 cosmetic candidate packages in the installed Fortnite 44.00 archives. The underlying exception came from reading the container header package arrays; a preceding nonfatal localization warning obscured that error in the UI.

After the focused archive-header backport, the real installed-game scan returned **25,209 entries across 20 categories with zero unreadable candidate packages**. English name loading still falls back to cosmetic definition names when culture metadata is unavailable.

Regression fixtures passed for header v5 (legacy), v6 (reference-only IDs) and v7 (aligned package/name arrays), verifying nonzero package IDs, imported package arrays, reference-only IDs and complete stream consumption. The earlier VersionContainer clone option patch remains applied.

Aang exported from the updated installation into a packed Blender file: 2 meshes, 11 textures, zero export warnings. The Blender render was inspected and retained the correct textured model and outline. Local evidence is under `recovery/infinite-after`, `recovery/infinite-export`, and `recovery/infinite-package-results.json` (game fixtures are excluded from GitHub).

See `recovery/parser-patches/INFINITE-UPDATE.md` for pinned upstream commits, a reproducible patch and the shipped managed DLL checksum. This is a backport of the container header changes, not a wholesale parser/API replacement.
