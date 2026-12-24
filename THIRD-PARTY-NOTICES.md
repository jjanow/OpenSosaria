# Third-party software

OpenSosaria's own code and documentation are under the MIT licence (`LICENSE`). The packages below are fetched by NuGet
when it is built, and the downloads contain the ones that the program needs to run. The folder `licences` in a download
holds the licence files that come with them.

| Package | Used for | Licence |
|---|---|---|
| MonoGame.Framework.DesktopGL | the game window: graphics, input, audio | Microsoft Public License (MS-PL) |
| SDL2 (native library in MonoGame) | window, input, gamepads | zlib licence |
| OpenAL Soft (native library in MonoGame) | audio output | GNU LGPL 2.1 (a library file of its own, which can be replaced) |
| NVorbis (needed by MonoGame) | MonoGame's audio | MIT |
| SkiaSharp and the Skia library | text of the launcher and the strips below the games | MIT; Skia: BSD 3-Clause |
| .NET runtime | everything | MIT |

Packages used only to test the source are not in the downloads.

The games themselves (their programs, text, maps, pictures, music and sounds) are not part of this project. The importer
reads them from the player's own copies and keeps what it builds on the player's machine.
