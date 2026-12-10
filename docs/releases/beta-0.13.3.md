# beta 0.13.3 — Fortnite Infinite update scanning

10 December 2026

- Support archive header versions 6 and 7, including reference-only package IDs and aligned arrays, through a focused CUE4Parse backport. This corrects the zero-cosmetics scan on the installed Fortnite 44.00 update.
- Keep the existing mesh version-option patch and parser interfaces.
- Report the first actual package-decoding exception when a scan yields no cosmetics, rather than an unrelated localization warning.
- Add container-format regression checks for legacy version 5 and the newer version 6/7 layouts.

The installed 44.00 files scanned successfully: 25,209 catalogue entries across 20 categories, zero unreadable candidate packages. Localized-name loading may still fall back to names stored in the cosmetic definitions if the game does not provide its culture metadata.

Parser source, pinned commits, patch and binary checksum are documented in `recovery/parser-patches/infinite-parser.json` and `INFINITE-UPDATE.md` in the source backup.
