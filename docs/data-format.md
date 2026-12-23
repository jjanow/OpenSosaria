# Game-data format

Version 1 is the contract for modules built from a player's own files. `OpenSosaria.Importer` decodes the source
and records how to rebuild it. `OpenSosaria.Data` reads the module and supplies typed resources to the engine.
Core runs the rules profile named by the module. The Client resolves graphics and sound through a presentation
pack. The specification comes before the loader and the individual game adapters.

## Module layout and version

The unit of import is a directory for one game and one rules release. `module.json` is its entry point.

| Path | Contents |
| --- | --- |
| `module.json` | Version, module identity, rules profile, default locale, resource index, presentation pack index and source set index. |
| `data/` | Gameplay resource documents, including original rule tables and strings. |
| `packs/<id>/` | A pack manifest, indexed presentation resources and any media payloads. |
| `sources/<id>/` | A source manifest, reconstruction metadata and opaque byte ranges used by the importer. |

`module.json` requires `formatVersion` (integer `1`), `id`, `game`, `rulesProfile`, `defaultLocale`,
`resources`, `presentationPacks` and `sourceSets`. The latter three are arrays. Entries in `resources` are
`{ "key": "<kind>/<bank>/<id>", "path": "data/<file>.json" }`. The other two arrays index manifests with
`id` and `path`. `defaultPresentationPack`, if present, names an indexed pack. Profiles determine the resources
required for play and the start procedure. An unrecognized profile or a missing required resource prevents play
and reports the offending key. An import that is still being decoded can be checked for byte parity before it is playable.

`formatVersion` applies to the whole directory. A reader accepts only explicitly supported versions and reports
the found version and the versions it supports. Changes to required fields, meanings or encodings require a new
version. Reserve the top-level `extensions` object in each document for optional, namespaced metadata that can be
ignored without changing play or reconstruction. The format version is independent of the original release,
the importer version and the engine save version. An unsupported imported module can be rebuilt from the player's files.

JSON is UTF-8 without a BOM, with case-sensitive property names and no duplicate properties. Array order is
significant wherever a resource contract uses it. Numeric fields declared as integers are exact. Resource key
components, index IDs and path segments use lower-case ASCII letters, digits, hyphens and underscores, with dots
also allowed within path segments for extensions. Paths resolve from the module root, use `/`, and must stay
within the directory. Reject absolute paths, empty segments, `.` and `..`, symlinks, duplicate indexed paths,
trailing dots and platform-reserved file names. Original file names are metadata and retain their source spelling
independently of module paths. If verification writes reconstructed outputs, it uses an empty destination and
checks containment and name collisions before writing.

### Rules profile selection

Read `formatVersion` before interpreting the version-specific fields. Resolve the exact `rulesProfile` ID,
check that it belongs to the declared `game`, and check the profile's required keys against `resources`.
Report the profile ID and the missing key if a requirement is absent. Presentation pack selection has no
effect on this lookup.

The first profile is `akalabeth-apple2-retail` for game `akalabeth`, based on the 1980 Apple II retail
release. The startup procedure presents the title, then character creation begins with the lucky-number
prompt. Profile selection checks for `string-table/base/startup` and `rule-table/base/character-creation`.
The headless startup loader also checks the shop resources and the references it uses.

The Client's `--check-module <directory>` command reads the manifest's version, profile, game and resource
keys. A successful check confirms that the profile and its required keys are present. Full manifest and
resource validation are later work.

#### Headless startup

`AkalabethStartup.Load(directory, locale)` resolves the manifest's indexed startup files and validates the
resources it consumes. It exposes the welcome and creation text, the six attribute labels in roll order,
the shop text, and item names keyed by offer item. Text can be a string or an ordered array of `text` and
`control` tokens. The retail profile currently uses the `bell` control. Display spaces, explicit empty
strings and token order are preserved. With a locale override, a matching table and entry take precedence
over the default entry. Every required reference must also resolve in the default locale.

The character creation table contains six `attributeLabels` references, `difficulty` with positive integer
`min` and `max` in inclusive order, and `roll` with integer `scale` and `offset`. The retail profile accepts
scale 21 and offset 4, the operands covered by its Apple II Plus ROM roll boundaries. An unsupported pair
fails startup validation. The loaded bounds control difficulty input.

`StartSession` starts character creation using a new RNG or one supplied by the caller. After the class
is selected, `OpenShop` returns the session's shop with the imported offers and the accepted character.
Repeated calls return the same shop, preserving purchases and the shared RNG. The startup data exposes
the first offer's item key for the existing surface handoff. The startup loader uses gameplay resources
from `data/` and leaves presentation packs and reconstruction to their own readers.

#### Opening shop rule table

For `akalabeth-apple2-retail`, `rule-table/base/opening-shop` contains an `offers` array in retail display order.
Each offer has a unique `item` key referring to an `item` resource, a positive integer `price` in gold
and a positive integer `quantity` per purchase. An optional `requiredClass` is `fighter` or `mage`.
An offer without the field is available to both classes. For older retail imports, startup supplies the
Fighter requirement for slots 1 and 4 when the field is absent. Item names and shop prompts use string-table resources.
Dungeon rules use the designated food item as inventory slot 0 and the remaining five offers in order
as slots 1 through 5 for the rapier, axe, shield, bow and magic amulet. Chest rewards and theft draw from these six slots.

The startup loader requires six ordered offers, `string-table/base/shop`, and each offer's indexed item
resource with a `name` reference. The stream-based `ModuleRules.ReadOpeningShop` entry point also accepts
a standalone offer table and a completed character. The retail D13 importer verifies item and label
references during reconstruction. The startup loader also reads `string-table/base/creatures` when present.
Its decimal entry IDs correspond to dungeon monster types, and combat feedback uses those labels.

## Resource identity and gameplay data

A key has three components, `kind/bank/id`. Use `base` for a single ID space and named banks where the original
reuses IDs across disks, tables or areas. Decimal source IDs retain their value without zero padding. Preserve
source IDs wherever they identify records, and document any adapter-assigned IDs and conversions in the release's
format spec. Keys stay stable across repeat imports of that release. References contain full keys and resolve
within the current module. Validate uniqueness, target existence and target kind before exposing gameplay data.
An explicitly optional reference can be omitted. An unresolved reference cannot stand for an optional feature.

The resource families below define the common representation. Each game's format spec defines the known fields,
source units, IDs, enum mappings and ordering for that game's records before its importer or Core code consumes them.
Loaders validate each document against the resource contract for its kind and profile. Unknown kinds, unknown
fields outside `extensions` and missing required fields fail validation.

| Resource kind | Data carried forward |
| --- | --- |
| `tile-set`, `tile` | Ordered source tile references, terrain and gameplay flags, and presentation slots. Collision and interaction rules use the tile record and profile. |
| `map` | `kind` (`overworld`, `town`, `dungeon` or `combat`), `width`, `height`, a `tileSet` reference and named `layers` for a stored grid. Entries, exits, placed actors and triggers are ordered where the source uses order. Exits reference a map and destination position, or the profile's named transition procedure. Each stored dungeon floor can have its own map key. |
| `map-generator` | A named profile routine and its imported constants or tables. The profile uses the original seed and RNG state at the corresponding point in play. |
| `creature` | Identity, source-ordered variants, stats, encounter and behavior parameters, and references to drops and presentation slots. |
| `item`, `spell` | Identity, prices or costs, availability, flags, and references to names, descriptions and effects. Effects use the profile's documented identifiers and parameters. |
| `conversation`, `script` | Ordered prompts, keyword matches, replies, conditions and effects. A script names the dialect the profile supports. Preserve match and branch ordering and any source-specific comparison rules. |
| `schedule` | Actor or group reference, ordered time conditions and destination or action references. Use the profile's documented clock units, calendar and tie-breaking rules. |
| `string-table` | `locale` as a BCP 47 tag and `entries` keyed within the table. A string reference names the default-locale table key and an entry ID. Locale variants use the same table ID with the lower-case locale tag as the bank. Resolve the requested locale first, then use the default entry if the localized table or entry is absent. Explicit empty strings remain empty. Values carry text or ordered text and control tokens, with original encodings handled by the adapter. |
| `rule-table` | Original constants, lists and lookup tables. Values retain their documented units, ordering and exact precision. The profile defines their interpretation. |

Grid positions use zero-based tile coordinates from the upper-left, with `x` increasing right and `y` increasing
down. Each layer for a stored map is a flat array with `width * height` entries, row first, at index `y * width + x`.
The `terrain` layer contains one tile key from the referenced set per cell. Each additional layer documents its
cell type and empty value. Actor positions refer to a map key and `(x, y)`. A profile defines edge behavior, facing,
and conversion from other source coordinates. Procedural worlds such as Akalabeth's overworld and dungeon floors
use `map-generator` data. Generated layouts, actor state and RNG state belong to the running game and its saves.

## Presentation packs

Each pack manifest has `sourceSet`, `resources` and `bindings`. `sourceSet` is the ID of the indexed source set it
was imported from. `resources` uses the same key and path fields as the module index, with keys scoped to the pack
and paths under `packs/<id>/`. `bindings` maps unique presentation slot IDs to resource keys within that pack.
Reserve `module` for the gameplay scope when resolving resource keys. Gameplay documents and profiles use slot
IDs for graphics and audio. Pack selection changes those bindings while the gameplay resources and rules profile
stay fixed. A selected pack must resolve the profile's required slots.

Presentation resources describe tile images, sprites, palettes, fonts, title images, sound effects and music.
Images can reference indexed PNGs with palette, transparency, frame, anchor and timing metadata. Font documents
map glyphs and supply metrics. Audio documents can reference PCM WAV samples or a named playback format with
its timing and loop metadata. Pack resources can reference other resources in the same pack. Source-specific
encoding choices needed to rebuild an original asset live in its source set.

The retail Akalabeth importer indexes `packs/apple2/pack.json` as its default presentation
pack. Its `title-image` resources have an `encoding` of `apple2-hgr-scanlines` and a
`data` path within the pack. The file contains 7,680 bytes, ordered from the top
scanline to the bottom with 40 bytes per row. Bits 0–6 hold the seven dots from left
to right. Bit 7 carries the Apple II half-dot phase. The pack binds `title-initial`,
`title-wipe-first` and `title-wipe-second` in playback order.

`Apple2TitlePack.Load(directory)` resolves those slots through the default pack in the
module manifest and validates the encoding and byte count. The Client's `--preview-title`
command reads that pack and the startup text. It composites each wipe in packed scanline
order before decoding the display, then passes the two numeric prompts to the loaded
character creation session. An optional `--character-rom <file>` supplies the Client with a
2,048-byte Apple II Plus character-generator ROM. The ROM is read at launch and stays outside
the D13 module and its reconstruction metadata.

For Ultima I with the DOS pack, `--preview-ultima1 ... --adapter-font <file>` likewise supplies the
player's own 8 by 8 display-adapter font: 2,048 bytes, 256 glyphs of eight scanline bytes, most
significant bit leftmost. The Client reads it
at launch for the DOS text cells; it never enters the module.

Fresh Ultima I DOS imports index `sound/dos/speaker-cues` in the DOS presentation pack.
Its `cues` array holds ten speaker routines in the programs' cue-number order. Each lists
half-period lengths in 4,772,727 Hz reference PC clocks.
An optional `iigs-vitesse` pack binds indexed startup plates and sampled effects from the
player's extracted Vitesse resource fork, and the dungeon feature rows from its program file
(the data fork). Each plate has its own sixteen-color RGB palette.
`surface-tiles` holds the 48 surface tiles followed by fifteen water phases and three waving-flag
frames. `settlement-cells` holds the 352 8×8 text and settlement cells. `ending` and `ending-text`
share one picture under the two palettes of the ending fade. `flight-sprites` stores 48 sprites in
22×20 cells with a `sizes` array of each sprite's width and height. The binding of DOS frames to
these tiles is in the Vitesse presentation spec.
`title-music` names the packed title sequence, a 64 KiB sound RAM image and each instrument's key
ranges. The Vitesse audio spec describes the format.
The `pcm-u8-mono` payloads contain unsigned samples at the declared `sampleRate`.
`table/iigs/dungeon-rows` holds nine arrays of viewport coordinates indexed by distance: `doorNear`,
`doorFar`, `inset`, `nearFloor`, `farFloor`, `doorTop`, and the right-hand x rows `doorNearRight`,
`doorFarRight` and `insetRight` (the dungeon view spec
lists them). The importer retains both forks in its own source set (adapter `ultima1-iigs-forks-v1`,
importer version 1.1.0) for byte-for-byte verification. A pack from importer 1.0.0 has no rows and no
data fork: it still loads with the DOS dungeon view, and verifying it asks for a new import.

Fresh Akalabeth imports also expose castle, combat and memorial string tables, the statistics
prompt in the shop table, and the starvation warning in the command table. Display routines
supply live values and place the text. Older modules can use Client fallback dialogue.

New Akalabeth imports also bind `dungeon-geometry` to a resource with the
`apple2-hgr-dungeon-masks-v1` encoding. Its Brotli-compressed file contains 10 distances,
each with 22 layers in `Apple2DungeonArt.Layer` order. Each layer has 160 rows of 40 packed
bytes. Bits 0–6 carry the white dots. The Client combines the visible layers before applying
the composite color decoder. Older packs may omit the slot and use the preview wireframe.

The `overworld-geometry` slot uses the `apple2-hgr-overworld-masks-v1` encoding.
Its Brotli-compressed file uses the same 160×40-byte layers. The player cross comes first,
followed by five layers for each of the nine map positions in row-major order. Within each
position the layers follow terrain IDs 1–5. Terrain 0 needs no layer. The Client combines
the player and terrain masks before composite decoding. Packs without the slot show labeled
terrain tiles until reimported.

The optional module resource `string-table/base/commands` contains the command prompt,
status labels, and surface and dungeon traversal messages. These strings use the same text
tokens and locale resolution as the startup table. Older modules use Client text for their HUD.

The Ultima I DOS retail format adapter imports an extracted 25-file program directory. Its
`rule-table/base/overworld-map` and `rule-table/base/settlement-layouts` documents carry dimensions
and original cell IDs in row order. The `dos-retail` pack stores one byte per pixel for indexed
images and bit masks, including all stored alignment variants of the space sprites. The
source recipes restore the original packing and padding. The Client loads the castle plate and
the EGA surface and settlement sprite banks from the pack index. The recipes also encode DOS MZ headers and
preserve their load images as opaque ranges for reconstruction. The `ultima1-dos-retail` rules profile requires
both map keys. Its headless session also reads these indexed resources:

| Key | Contents |
| --- | --- |
| `rule-table/base/surface-rules` | Outdoor, settlement and dungeon tables, including the dungeon obstacle coordinates. |
| `string-table/base/surface-text` | Named messages, indexed names and groups of lines. |
| `rule-table/base/space-rules` | Berth offsets, targeting bounds, and decoded space obstacle masks. Imports from 1.8.0 add `text`: `liftedOff`, `countdownSeparator` and `shieldDrained`, the flight lines the DOS pack prints. Earlier modules omit it and the Client keeps its own wording. |
| `rule-table/base/chamber-rules` | Chamber map, starting positions, enemy HP, weapon ranges and graphics length suffix. |
| `string-table/base/chamber-text` | Named chamber messages, indexed names and positioned text panels. Imports from 1.2.0 include the three-line Kill response. Earlier runtime modules use a built-in message with the same meaning. |

Ship collision checks also read the imported CGA space sprite pixels. Verification compares the runtime
resources against the supplied program files. For headless play with a module imported before these
resources were added, import again into an empty directory and keep using the same player roster.

Player-owned Ultima I DOS roster files are separate from the module. `OpenSosaria.Core.Ultima1DosSave`
reads a complete `PLAYERn.U1` file, exposes the character name and the fields used at startup,
and can write the input record back byte for byte.

`Ultima1Startup.Load(moduleDirectory, rosterDirectory)` starts a headless DOS retail session.
Call `AdvanceTitle` with elapsed DOS timer ticks and send input through `Press`. At the character
menu, create a new slot or continue an existing one. A confirmed character is written as a complete
820-byte DOS record. Continuing yields the slot number and decoded save in `Overworld`.
`StartOverworld` loads the indexed terrain grid and starts a headless session at the saved surface
position. It passes the roster record to the caller's player-state initializer and uses the caller's
movement and turn rules. Those rules receive the stored cell IDs. The on-foot `StartSession` entry point
also provides read-only map inspection. `TryGetGroundFrame` maps source cell IDs to display frames.
`TryGetSurfaceFrame` reports the first saved object at a cell in slot order, with a ground frame as
the fallback. The player marker follows the session position after movement.

The `ultima2-dos-retail` profile loads the Sierra 1983 IBM DOS data via `Ultima2DosModule`.
Map, actor and dialogue keys have the form `map/<disk>/<selector>`,
`actor-table/<disk>/<selector>` and `string-table/<disk>/<selector>`. The disk is
`player-master` or `galactic` and the selector is two decimal digits. There are 41
maps, 41 actor tables and 17 dialogue tables. Surface and settlement maps store
64 × 64 cells. Tower and dungeon maps store sixteen 16 × 16 floors. Actor slots
retain all fields in source order. Dialogue preserves the original encoded strings
and any unterminated tail. `Ultima2DosSave` reads and writes the original `PLAYER`
record, including its trailer when present. The module's `save/base/player` contains
the 256-byte payload from the Player Master. Surface snapshots preserve the equipped weapon and armour,
combat rewards, updated attributes and other inventory fields. The `rules/surface/combat-text` resource contains
equipment menus, labels and combat replies. The `rules/surface/exchange-text` resource contains Get and Offer
prompts and replies. The `rules/surface/steal-text` resource contains the Steal direction prompt and replies.
The `rules/surface/ending-text` resource contains the victory announcements. The
`rules/surface/vehicle-text` resource contains Board, Xit, Fire and plane launch, flight and landing messages.
The `rules/surface/space-travel` resource contains planetary Xeno, Yako and Zabo coordinates,
planet names and rocket command messages.
The `rules/interiors/text` resource contains tower and dungeon command messages and spell names.
These resources are decoded from the Program Master executable. Re-import an older module to add them.

The optional `pc98-pony-canyon` presentation pack adds `image/pc98/art` and `audio/pc98/music`.
The art resource contains indexed raster images, preserve masks, custom glyphs, title and ending scenes,
and the native wireframe line endpoints. The music resource contains expanded score events and instrument
records. Its source set retains the original presentation data files and fingerprints of the executables
from which the labels and geometry are read. The importer verifies the source bytes and re-decodes the
presentation resources for comparison. The Client uses the pack when the module holds it.
`--dos-presentation` selects the Sierra DOS presentation instead.

`Ultima2DosSurfaceSession.Vehicle` reports on-foot, horse, frigate, plane or rocket travel. The `IsFlying`
property indicates the plane's active flight loop. Compass commands change heading and advance a flight
poll, `AdvanceFlight()` advances without new input, and `LaunchLand` attempts landing. Original-format
save eligibility requires foot travel. A vehicle snapshot is for inspection.

`Ultima2DosSurfaceSession.Space` exposes the rocket's active phase, coordinates, orbit and remaining fuel.
In space, `Hyperspace` starts coordinate entry and `PressSpaceKey()` submits each digit. Compass commands
steer the view, and `LaunchLand` begins the landing approach when in orbit. Call `AdvanceSpace()` for an
idle poll or `PressSpaceKey()` to touch down. `Planet`, `World` and `Area` identify the current loaded map.
Original-format saving requires the player to be on foot on the Earth surface. Snapshots retain the parked
rocket flag and coordinates.

Entering a tower or dungeon through `Step(Enter)` loads its sixteen floors and actor slots, with
`Ultima2DosSurfaceSession.Interior` reporting floor index, facing and remaining light turns. Compass
commands advance, retreat or rotate in the interior. Climb and Descend use the ladder on the current
square. Cast uses the selected spell, and Magic opens a selection answered through `PressEquipmentKey()`.
The snapshot includes all sixteen live floors and current actor slots. On returning to the exterior,
the original-format save retains the ready spell, counts of supplies and spells, and the packed health bytes.
Original-format saving is unavailable while inside a tower or dungeon.

After a killing hit against Minax, `Ultima2DosSurfaceSession.Ending` exposes the initial victory
event. Call `AdvanceEnding()` once per presentation event to obtain the castle-collapse redraws,
transition and repeating Earth flyover. Frames contain the camera centre, 20 × 10 display codes
when a redraw occurs, the newly printed message and the speaker cue. Save remains unavailable.

The DOS pack provides six 320 × 200, 2-bit CGA screens as `indexed8` pixels and
dungeon monster point lists. The `ultima2-dos-retail-files-v1` adapter consumes 107
files in three extracted directories, one per disk. The Program Master executable
identifies the edition by SHA-256. The reconstruction boundary includes the 107
data files and excludes the executable and DOS system files. Each provenance entry
uses the disk role and canonical DOS filename. Reconstruction restores file trailers,
image bank padding and unused ranges within the monster pages.

The `ultima3-dos-retail` profile loads Origin's 1987 IBM PC edition via `Ultima3DosModule`.
`import-ultima3 <program-directory> <empty-module-directory>` reads one folder with the files of the disk, and
`verify-ultima3 <program-directory> <module-directory>` rebuilds every data file and compares it with the player's.
The three programs identify the edition by SHA-256. They are not kept, and neither are their instructions: the module takes
only the named texts and tables that the rules and the title need. DUNGEON.DAT is a data file that also holds the
original's drawing code. It is kept whole for the reconstruction, with its code in a field that nothing reads or runs.
Pictures are stored one pixel a byte. `Ultima3DosFiles` names the fields.

`Ultima3PlayerFiles` is the player's folder: PARTY.ULT, ROSTER.ULT and the changed maps in the original's
format. A file that is not there is read from the module. `Ultima3DosModule.CreateSession(files, seed)` starts the game from it, and
`Ultima3Startup` the party program before it. `--preview-ultima3 <module-directory> <player-directory>` plays all of it
in the Client. Re-import an older module when a text or table is missing.

The optional `amiga-origin` presentation pack adds `image/amiga/art` and `audio/amiga/music-and-effects`, from an image of the
1986 Amiga disk given with `--amiga-disk <file>` to both commands. `AmigaDisk` reads an IPF or an ADF. The art resource
contains the palette, tiles, characters, title pieces, dungeon walls and the layout of the character page. The audio resource
contains the songs in the original player's form, its waves, periods and voices, and the samples of the effects. The program identifies the
edition by SHA-256 and is not kept. Verification decodes the disk again and compares. The rules and texts stay those of the
DOS edition. The Client uses the pack when the module holds it; `--dos-presentation` selects the DOS presentation.

The `ultima4-dos-retail` profile loads Origin's 1987 IBM PC edition via `Ultima4DosModule`.
`import-ultima4 <program-directory> <empty-module-directory> [--player-files <directory>] [--amiga-disk <file>]` reads the folder of the original disk,
with the player's files inside AVATAR.FLS, or an installed copy where they stand on their own. `--player-files` names another folder whose files come
first, which also takes a saved game along. `verify-ultima4` takes the same arguments and compares the module with those files. Data files are put
together again byte for byte. Pictures are kept as one palette index per pixel, so they are decoded again and compared. AVATAR.EXE
and TITLE.EXE identify the edition by the SHA-256 of their expanded images. They are not kept: the module takes only named texts
and tables. `Ultima4DosFiles` names the fields. `Ultima4PlayerFiles` is the folder of the engine's saves,
PARTY.SAV, MONSTERS.SAV, OUTMONST.SAV and DNGMAP.SAV in the original's format. The player's own files are never written.
The Client refuses a module from an importer older than 1.1.0; import again into a new directory.

The module holds a pack for each of the DOS edition's two sets of pictures: `dos-retail` for the EGA, which the Tandy also shows, and one for
the CGA. The optional Amiga pack comes from an image of the 1988 Amiga disk, IPF or ADF, given with `--amiga-disk` to both commands. It holds the
art, the songs, the waves and samples, and the layouts of dungeon walls. The program identifies the edition by SHA-256 and is not kept.
Verification decodes the disk again and compares. The Client uses the Amiga pack when the module holds it; `--dos-presentation`,
`--cga-presentation` and `--tandy-presentation` select the others.

## Byte-for-byte reconstruction

### Scope and provenance

Each supported adapter and release documents its accepted inputs and the original blocks it exposes. A block
is an exact byte sequence, such as a disk sector, file, record, compressed stream, or table in an executable.
The adapter lists every original input in that boundary and every block in its format spec. With a folder
adapter the boundary is the declared original files. With a disk-image adapter it includes the supplied image
and the original blocks extracted from it. An extracted file has its on-disk payload bytes as defined by the
adapter. Listings, decoded screenshots and relocated RAM are derived evidence. For example, a loader that
rewrites program pointers in RAM still rebuilds the pointers as they were stored on disk.

Each `sources/<id>/source.json` requires `platform`, `release`, `adapter`, `importerVersion`, `inputs` and
`blocks`. `adapter` identifies a versioned decoder and encoder set whose implementation ships with the importer.
The rules source set has ID `rules`. Packs can share this set or point to an alternate port's set. Each entry in
`inputs` records `name` (the original relative file or image name) and `block` (the complete input's block ID).
Each block has `id`, `length` in bytes, `sha256` (64 lower-case hex digits), and an ordered `parts` array. The
adapter documents how to locate each block in the original inputs, including banks and extraction order. It
computes lengths and hashes from the input bytes before normalization.

### Reconstruction recipes

Rebuild a block by concatenating its parts in order. A block of length zero has an empty `parts` array. Each
nonempty part has a positive byte `length` and has one of the following shapes, selected by `kind`.

| `kind` | Other fields and operation |
| --- | --- |
| `raw` | `path` names a local binary file under this source set. Read the entire file. |
| `copy` | `block` names another block in this source set. Read `length` bytes from its zero-based byte `offset`. |
| `encode` | `codec` names an encoder registered by the adapter. `resources` lists the resource keys to encode in argument order, `scope` selects `module` or an indexed pack ID, and `blocks` lists any reconstructed blocks the encoder needs. An optional `metadata` path names a JSON document under the source set for lossless encoding details. |

Check that every part produces its stated length, every `copy` range is within bounds, and the total equals the
block length. Treat both `copy` and `encode` block references as dependencies, rejecting cycles and missing IDs.
All length and offset arithmetic is checked. An unknown adapter or codec fails reconstruction with its identifier.

Encoders use the decoded resources for decoded fields. Keep information lost during decoding in reconstruction
metadata or raw ranges. This includes reserved bits, padding and gaps, aliases, duplicate entries, original string
bytes where conversion is ambiguous, container index ordering and compression choices. Reuse reconstructed blocks
for repeated or overlapping byte ranges where possible. Opaque ranges can round-trip as raw bytes until decoded.
Mark the undecoded ranges in the adapter's spec. Retaining a raw copy alone demonstrates preservation but gives
no evidence that the decoder and encoder agree on the known fields. The runtime reads typed resource data and
presentation payloads. Only importer and verification tools use the reconstruction section.

### Acceptance checks

1. Import the supported source into a clean module directory. Check version, paths, resources, references and the
   adapter's expected inventory. A missing required input or an unrecognized release fails with a diagnostic.
2. Rebuild every declared block using the module alone. Compare rebuilt lengths and SHA-256 values to the
   manifest and compare the byte streams directly with the corresponding source blocks. Do the same for whole
   inputs so gaps between decoded records and container metadata are tested. Report the source set, block ID and
   first differing byte offset on a byte mismatch.
3. Repeat the import on identical input bytes with the same adapter version. Compare outputs by relative path
   and contents. Original file names within the import boundary are part of the input. Host paths, timestamps
   and directory enumeration order must have no effect on the outputs.
4. Exercise the encoders with synthetic data, including an edited decoded field whose change must reach the
   expected reconstructed bytes. Check aliasing, opaque bytes and any release-specific edge cases. Use the
   player's local files for original-byte checks. Keep original inputs, imported assets and raw ranges local.

The adapter reports which blocks passed and which contain opaque ranges. Decoding completeness and gameplay
parity are checked independently. Original save import/export has its own adapter contract. Engine saves are
versioned runtime state outside the module.

### Synthetic reconstruction example

A two-byte rule table encoded as unsigned bytes is stored twice in an invented five-byte input. The final byte
is opaque. The table resource `rule-table/base/example` contains `{"values":[4,9]}`.

```json
{
  "platform": "example",
  "release": "synthetic",
  "adapter": "example-v1",
  "importerVersion": "1.0.0",
  "inputs": [{ "name": "Example.bin", "block": "file" }],
  "blocks": [
    {
      "id": "table",
      "length": 2,
      "sha256": "fa3b026410137a2445d8b01e7f8ebca49f9bbc990589e5dfe7f83fc304f37e45",
      "parts": [
        {
          "kind": "encode", "length": 2, "codec": "u8-table", "scope": "module",
          "resources": ["rule-table/base/example"], "blocks": []
        }
      ]
    },
    {
      "id": "file",
      "length": 5,
      "sha256": "d30be00def76704c3b3409f1b211f044ae2e82fb75583d80a213a25785e6cc43",
      "parts": [
        { "kind": "copy", "length": 2, "block": "table", "offset": 0 },
        { "kind": "copy", "length": 2, "block": "table", "offset": 0 },
        { "kind": "raw", "length": 1, "path": "sources/rules/tail.bin" }
      ]
    }
  ]
}
```

With a tail byte of `0xff`, the reconstructed input is `[4, 9, 4, 9, 255]`. A byte-parity check on an edit to
the table would report a mismatch against the input, and inspecting the output would show the edit in both copies.
