<p align="center"><img src="docs/assets/porter.png" width="96" height="96" alt="oozy’s porter studio icon"></p>

# oozy's porter studio

Export game assets and add emotes to rigged Blender models in one desktop app. Switch between **Porter** and **Emote Studio** using the two tabs at the very top center. Includes Fortnite, PC Building Simulator 2 PC parts, and installed Rocket League asset resources.

**Windows x64 · Blender workflow · Beta**

· [Release history](CHANGELOG.md) · [Report a problem](https://github.com/oozycloud/oozys-Fortnite-Porter/issues)

> **Current tested build: beta 0.15.0.** Adds supported CPU emote effects, including authored particle animation and material changes in Blender and Studio, and fixes current Fortnite static meshes. Local installer, portable package and source backup are available; published older versions remain in [GitHub Releases](https://github.com/oozycloud/oozys-Fortnite-Porter/releases). See [release notes](docs/releases/beta-0.15.0.md) for changes and [available builds](docs/releases/AVAILABLE-BUILDS.md) for preserved older versions.

## Two tools, one window

**Porter** browses supported game files and exports models, textures and animations. **Emote Studio** imports a rigged `.blend`, keeps a library of exported emotes, and previews the selected move with a timeline. Save `.blend`, `.glb`, `.fbx` or a portable Studio project. Each tab retains its state while you switch. In Porter, click a model card to open its export overlay; Ctrl-click selects a batch. The old combined skin + emote mode has been removed. Apply emotes through the Emote Studio tab.

Install **oozys-Porter-Studio-Installer (beta 0.15.0).exe**, then run **oozys-Porter-Studio (beta 0.15.0).exe**. Supporting files live in `app`. The installer recognizes earlier Porter installations for Update and preserves existing settings. Blender runs in the background for Studio processing; WebView2 powers the preview. .NET is included.

[Studio workflow and rig compatibility](work/EmoteStudio/README.md) · [Merged release notes](docs/releases/beta-0.15.0.md)

## What it does

The [website source](website/README.md) includes a dark 3D entrance, a textured Black & Gold Renegade Raider performing Scenario, with drag rotation and zoom, and a download button that checks the newest published beta installer. Run it locally with `python -m http.server 8080 --directory website`, then open `http://localhost:8080`. The catalogue has searchable cards with stable IDs, complete style combinations and source thumbnails. Paste an ID into the app to select and export that asset from your installed game files.

- Exports skins, pickaxes, back blings, gliders, emotes, emoticons, sidekicks, prefabs, weapons, building pieces and edits, vehicles, and kicks from a local Fortnite installation.
- Browses Rocket League cars, known compatible decals, wheels, goal explosions, maps, balls, boosts, trails and other installed cosmetic resources. Mesh assets convert to packed Blender and exchange formats.
- Creates a `.blend` with the model, rig, materials and texture images packed together.
- Applies separately exported emotes to rigged models in Emote Studio or with the included Blender tools. Direct mesh props carry packed textures, socket attachments, timing and their own supported animation. Supported CPU Niagara effects also carry mesh/sprite resources, particle animation, material changes and point lights.
- Supports multiple selections, authored cosmetic styles, automatic previews of skin customization combinations, animation resampling and selected animated material effects.
- Provides a custom title bar with the app name and minimize, maximize/restore and close buttons.
- Provides a charcoal studio interface with soft-grey text, restrained gold accents and Manrope typography, dark dropdowns, hover help, animated backgrounds and reduced motion.
- Installs through one self-contained EXE, with supporting application files kept in an `app` folder.

This is a Blender reconstruction of Fortnite assets. Support varies by asset; the exporter does not reproduce the entire Unreal material, physics or gameplay runtime.

## Rocket League

Select **Rocket League** in the games sidebar, choose its installation folder and scan. Select a car, then choose a known compatible decal under **Decal style**. Choose car/decal colours, supported paint tints such as Cobalt and Crimson, common finish reconstructions, and wheels with their own paint. Click **Generate preview** to render the same appearance used for export. Colour presets and custom hex colours are supported; appearances are remembered per asset. Multiple assets can be exported together. The scan lists locally installed packages; unavailable products are not invented. Unknown new packages remain searchable with an unverified label.

Car meshes retain their rig and available textures. Decal masks use a simplified editable paint material. Paint tints are enabled when the source exposes a paint parameter; this does not imply every variant is obtainable in the game. The eight common finishes approximate surface properties. Previews are generated on demand, with source thumbnails used for resource-only packages; custom animated shaders are not fully reproduced. Maps follow authored streamed levels and assemble placed mesh instances. Effects reconstruct supported skeletal attachments and sprite timelines, and animated UberSkin noise inputs use frame-rate-aware Blender drivers. These are partial reconstructions: baked lighting, gameplay, ribbons, mesh particles and other unsupported modules remain source data and are listed in each export report. Texture-only assets are retained as resources without fabricating a model. Read each export report and reader log for missing dependencies.

Rocket League keys refresh in the background at launch and before scans/exports, with a saved fallback when offline. The public website catalogue currently covers Fortnite and PCBS2; Rocket League browsing is in the desktop app.

## Requirements

| Requirement | Details |
| --- | --- |
| Operating system | Windows x64 |
| Game files | A local Fortnite, PC Building Simulator 2 or Rocket League installation |
| Blender | Required for `.blend` conversion; tested with Blender **5.1.1**. The emote importer requires Blender **4.4 or newer**. |
| Internet | Used for compatibility data, catalogue images, streamed asset data and optional update checks |
| .NET | Included in the installer; no separate runtime installation is required |
| Storage | Space for the app, downloaded asset cache and exported files; usage depends on your selections |

## Install or update

1. Download the installer from [GitHub Releases](https://github.com/oozycloud/oozys-Fortnite-Porter/releases).
2. Run `oozys-Porter-Studio-Installer (beta 0.15.0).exe`.
3. Choose an installation folder. If the installer detects an existing installation there, it offers **Update**.
4. Close the running porter before updating, then install.
5. Open `oozys-Porter-Studio (beta 0.15.0).exe` from that folder.

The installed layout is:

```text
oozys-Porter-Studio (beta 0.15.0).exe
app/
    Porter.exe
    Porter.dll
    README.md
    ...runtime, libraries and Blender tools
```

Keep the launcher and `app` folder together. If you use the full application download instead of the installer, extract the whole folder before opening the launcher. Running an EXE from inside an archive or copying only `app/Porter.exe` leaves required files behind.

Settings and cache are stored under `%LOCALAPPDATA%\FortniteObj`. Updates preserve settings and unrelated files in the selected installation folder. Re-export assets to apply exporter fixes: updating the app does not rewrite existing Blender projects.

## Your first export

1. Choose **Fortnite** on the left. In **Library**, select its installation folder. In **Settings**, choose an output folder.
2. Scan the installation, then search by name or use the category filter.
3. Select an asset and choose its style. Use **Ctrl-click** or **Shift-click** to select several assets.
4. Choose **Blender file (packed)** for a portable Blender project, then export.
5. Wait for the operation to finish and review any warnings before opening the resulting `.blend`.

While a scan runs, you can use settings, search an existing catalogue and switch games. Each game keeps its own results. The active scan uses the settings it started with; exports and another scan become available when it finishes or is cancelled.

For **Skin + emote**, use the separate skin and emote selection lists. Multiple selections export the selected combinations, so large selections can create many scenes. Leave a list empty when you do not want that asset type included, and use the individual-asset mode when exporting it on its own.

### Website IDs

Browse the [model catalogue](https://oozycloud.github.io/oozys-Fortnite-Porter/), copy a card's ID, then paste it into **Website asset ID** in the Library. **Find ID** selects the exact asset and any encoded styles; **Export ID** starts export using your current output settings. The game must be installed and scanned. IDs select local assets; website cards do not download model files.

A base ID such as `G167` identifies one asset. An `S` suffix identifies a complete combination of independent style channels. Choose all the desired options on the card before copying. IDs stay fixed when the catalogue is sorted or filtered. Unknown or changed styles are rejected instead of silently exporting a different appearance. New catalogue entries may require an app update.

### File formats

| Output | Use it for |
| --- | --- |
| Packed Blender `.blend` | A Blender project containing the model, textures, rig and available animation |
| Blender + OBJ source files | Keeping geometry, material files, textures and conversion data for inspection or another workflow |
| Preview PNG | The cosmetic's source icon; this is not a rendered portrait of every possible custom combination |

An OBJ does not store an armature or animation. Keep its `.mtl` and textures beside it. The packed `.blend` is the recommended format for animated characters.

### PC Building Simulator 2

Choose **PC Building Simulator 2** in the left game tabs. Use **Auto-detect** for an Epic installation or browse to the game folder, then scan. Browse GPUs, motherboards, CPUs, coolers, fans, cases, RAM, storage, power supplies, radiators, water cooling, cables and fittings. Ctrl/Shift selection works here too. Each game remembers its own folder.

Part exports preserve enabled mesh hierarchies, transforms, base-colour textures, normal/detail maps, metallic/smoothness masks, authored transparency and colour-variant material substitutions. Referenced images are packed into the Blender file; unsupported shader maps are retained as labelled image nodes. Loose images, workshop props and peripherals are excluded. After upgrading from beta 0.3.1, scan again to replace the old catalogue.

This is static model export. Custom Unity shaders, lighting, runtime component replacements and gameplay scripts are not fully reconstructed. Detail layers and ambient occlusion are approximations. Review export warnings. The Unity reader and Python runtime are bundled; this mode does not use Fortnite AES keys or mappings. Re-export older models to apply texture fixes.

### Startup compatibility refresh

Every normal launch checks UEDB for current public Fortnite AES keys and matching mappings in the background. Settings shows the result. If the service fails or returns mismatched/invalid data, the app retains the last valid pair and clearly reports that it is using saved data. Without a usable saved pair, automatic scanning requires a connection. Custom keys and mapping settings are preserved; disabling automatic compatibility makes Fortnite scans use your custom values.

### Styles and colours

The style panel provides separate tabs for independent customization channels, such as Omega's armour stage and light colour, or Tricksy's mask, pattern, base colour, pattern colour and accent colour. Those choices are combined during export.

Not every option shown in Fortnite maps to an equivalent Blender feature. For example, gameplay reactions and alternate LEGO forms require more than a colour or mesh swap. Combined-style PNG previews currently use the base source icon and report that limitation.

### Emote speed and traversal

- Leave **Animation FPS** blank to use the authored rate, or enter a value from **1 to 240**, including fractional rates. Resampling preserves clip duration and playback speed.
- **Traversal** and **Static traversal** appear only for traversal emotes. They select the authored moving or stationary clip. Gameplay-driven travel may still require a path or root movement in Blender.
- Emote exports are silent. Emote audio was removed in version 2.0.1.
- Combined exports build the final Blender file after the animation has been attached. A file appearing during an unfinished or failed export is not proof that the scene is complete.

## Add an emote to a skin you already exported

1. In the porter's **Settings**, select **Install Blender emote tools**. Restart Blender if it was open.
2. Open the skin's `.blend` and select its mesh or armature.
3. In Blender's 3D View, press **N** and open the **Porter** tab.
4. Choose **Apply exported emote**, then select the separately exported emote `.blend`.
5. Choose an imported action if needed and press **Space** to play.

The importer attaches animation to the existing rig. Appending another armature and pressing **Ctrl+P** does not retarget the animation. If the skin has a baked cloth simulation, clear the old bake and simulate again from frame 1 after changing its action.

For manual installation, use the included `app/PorterEmoteTools.zip` through Blender's **Preferences → Add-ons → Install from Disk**, then enable the add-on.

## Materials, physics and environments

Use **Material Preview** or **Rendered** mode to inspect textures. Play the timeline to see supported animated surfaces. The **Source** material preset retains supported surface properties; **Matte** deliberately reduces reflections.

Toon materials use authored colour maps and an outer outline where supported. Garment physics use inferred pins and body collisions. Play sequentially from frame 1, adjust **Physics Pins** if necessary and bake before rendering. The garment's **Enable Cloth** property can disable simulation while editing.

Terrain has been removed. Skyboxes now offers **Daylight, Sunrise, Sunset, Overcast and Night**, with procedural Blender materials and no external image dependencies. Kicks, sprays and loading screens are included. Experimental exports also cover wraps, pets/carriers, toys and battle buses. See [release notes](docs/releases/beta-0.15.0.md) for tested examples and outstanding work.

## Update checks

**Check for updates** reads releases from [oozycloud/oozys-Fortnite-Porter](https://github.com/oozycloud/oozys-Fortnite-Porter). Enable **Check automatically** for a check at startup. A newer release opens its GitHub page; downloading and installing it remain manual.

Beta release tags use `beta-0.0.1`, `beta-0.0.2`, and so on, and may be marked as prereleases. Uploading an EXE to the repository without creating a GitHub Release does not advertise an update.

## Troubleshooting

| Problem | What to check |
| --- | --- |
| Installer or app does not open | Extract the full download, check that the root launcher sits beside `app`, and reinstall the complete package if files are missing. |
| A .NET prompt appears | Use the supplied root launcher and complete self-contained package. An isolated internal EXE or incomplete installation may not find the bundled runtime. |
| Export takes a long time | Check the current stage and session log. New high-resolution assets may need downloading. This build streams archive indexes and reports downloaded bytes. |
| The model is white or has incorrect materials | Use Material Preview/Rendered mode, review texture warnings and re-export with the latest tested build. Do not assume an export is visually correct just because it finished. |
| Emote does not move the skin | Use Skin + emote export or the Porter importer above; confirm that an action is selected and that you are inside its frame range. |
| Cloth clips or bunches | Play from frame 1, clear stale caches and review pins/collisions. Marge's dress still clips in raised-knee Business Hips poses. |
| Catalogue images are blank | Check the connection. This build uses a replacement thumbnail source for known BR items; missing images can still occur for other assets. |
| No update is found | Check GitHub Releases. The update checker cannot offer a build that has not been published there. |

For a bug report, include the app version, Blender version, exact asset and style choices, export format, what happened, and the relevant session/export log. Add a screenshot when the problem is visual. Export folders may contain `blender.log`, `export-report.json` and `INCOMPLETE.txt`; keep these when reporting a failed export.

## Current limitations

- Marge's dress can clip or bunch during raised-knee animation. A recent looser-pin experiment made the result worse and was not adopted.
- Cloth, some animated shaders, particles and reactive appearances are approximations. Gameplay-triggered behaviour is not universally supported.
- The full cosmetic-type audit is unfinished. Contrails, music packs and other omitted types are not all exportable in the current app.
- PC Building Simulator 2 support covers static part models with packed referenced textures; game scripts and runtime component changes are not reproduced.
- A successful automated check covers the tested asset and scenario, not every cosmetic in Fortnite.

## Development and release history

See [development and release instructions](docs/DEVELOPMENT.md), the [changelog](CHANGELOG.md), and [notes for each version](docs/releases/README.md).

Version increments follow the project's convention: fixes add **0.0.1**, medium updates add **0.1.0**, and major updates add **1.0.0**. The beta reset deliberately follows the older 2.2.0 development build; it is not an accidental downgrade. New releases must include their own notes and validation results.

## Exchange formats and new categories

Choose **Weapons**, **Builds**, **Vehicles** or **Kicks** in the category dropdown. Building pieces and edits are separate entries; search by material or piece name, then use Ctrl/Shift to select several. Weapons include rarity in their names. Vehicle exports contain models and rigs, not driving logic.

Under Settings → File format, choose packed Blender, source files, GLB, glTF, FBX, OBJ or STL. The Blender scene is always retained. GLB embeds standard materials and textures; glTF keeps separate files; FBX supports embedded textures; OBJ and STL are static. STL uses millimetres and has no materials.

Exchange controls let you include animation, triangulate meshes and limit texture dimensions. The original Blender file keeps full-resolution textures. Custom shaders, effects and cloth may simplify in exchange files.

## Credits

PC Building Simulator 2 asset reading uses [UnityPy](https://github.com/K0lb3/UnityPy) 1.25.2 with a bundled Python 3.12.10 runtime. Their license files and dependency notices are included under `app/unity-runtime`.

## Emote music

Re-export an emote to include its WAV audio and embedded Porter emote data. Add the new emote `.blend` in Emote Studio, then press Play. The emote audio checkbox mutes it; the adjacent slider controls volume. Pause, seek and playback speed follow the model timeline. Music continues across shorter dance loops, and portable Studio projects retain the audio.

Newer RADA-cooked audio, including Midnight Sun, uses a separately installed local [RADADecoder v1.0](https://github.com/GhostScissors/RadA-Decoder/releases/tag/1.0). Select it through Settings → Choose RAD audio decoder. Studio playback of already decoded/exported audio needs no game-audio decoder. The app checks the supported decoder’s integrity; it is configured on the test computer and is not bundled with the installer. Bundled vgmstream handles other supported cooked formats; its included notices and [upstream source](https://github.com/vgmstream/vgmstream) apply.

Sabrina’s six current style combinations were exported and rendered. Authored sequin palettes, effect masks, trim and detail textures are retained; view-dependent Unreal thin-film and reactive effects remain approximations.
