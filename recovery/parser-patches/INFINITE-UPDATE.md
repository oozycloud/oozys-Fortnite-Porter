# Infinite update parser backport

The bundled parser is based on FabianFG/CUE4Parse commit `605672df7a993a90094bad92d30c388d87ae6c1a`. Its archive header reader predates the reference-only package table (v6) and aligned package/name arrays (v7). The installed Fortnite 44.00 archives use the newer layout, causing the old reader to misinterpret array sizes and fail every cosmetic package.

`infinite-container-headers.patch` backports the three header-related files from upstream commit `1f1b7ae6dc1f6e9675bccaaad05f3df12293c3a6`. `version-options.patch` retains the existing mesh option clone fix. No conversion-library API changes are required. Both source revisions retain upstream Apache-2.0 licensing.

To reproduce: clone https://github.com/FabianFG/CUE4Parse, check out the base commit above, apply the listed patches from this directory, and run:

    dotnet build CUE4Parse/CUE4Parse.csproj -c Release -p:CUE4PARSE_SKIP_NATIVE=true

Copy the built managed CUE4Parse.dll into recovery/dependencies. Keep the existing native DLL and conversion DLL. `infinite-parser.json` records the shipped managed DLL checksum. Run the AssetChecks `--container-header-checks` and perform an installed-game scan before packaging.

## beta 0.14.0 animation attributes

`emote-attributes-and-optional-index.patch` reads native RelativeBodyAnnotationRef values as the serialized soft-object path plus float time, rather than using the reflected TopLevelAssetPath layout. Tested against Dribblin’ motion and static sequences: both retain their 6.1-second duration, skeleton and compressed tracks. It also includes upstream’s optional `.o.uasset` index classification fix.
