#!/usr/bin/env python3
"""Build a player download of OpenSosaria for one platform (used by the release script).

    python3 tools/scripts/package_release.py --rid linux-x64 --version 1.0.0 [--out dist]

Publishes the Client self-contained (no .NET install needed) for the runtime id (`win-x64`, `linux-x64`, `osx-x64`,
`osx-arm64`) and packs it:

- Windows: `OpenSosaria-<version>-win-x64.zip`, a folder `OpenSosaria/` with `OpenSosaria.exe`;
- Linux:   `OpenSosaria-<version>-linux-x64.tar.gz`, a folder `OpenSosaria/` with `OpenSosaria` (executable);
- macOS:   `OpenSosaria-<version>-osx-<arch>.tar.gz`, an `OpenSosaria.app` bundle, signed ad hoc (Apple silicon refuses unsigned programs) with
           `codesign` on a Mac and with `rcodesign` elsewhere (github.com/indygreg/apple-platform-rs, 0.29.0).
           `Contents/MacOS/` holds only the program and `Contents/Resources/app/` all else: whatever lies beside the
           program must be signed code, which .NET's .dll and .json files are not, and only a Mac can sign them there.

No game data is in the build: the launcher imports the player's own copies. Prints the archive's path.
The unpacked build stays in `<out>/work-<rid>/` (the script deletes nothing; `--out` must not hold a `work-<rid>`
folder yet). Adapted from OpenGoldBox's script of the same name.
"""
from __future__ import annotations

import argparse
import json
import os
import platform
import plistlib
import shutil
import subprocess
import sys
import tarfile
import zipfile
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
CLIENT = REPO / "src" / "OpenSosaria.Client" / "OpenSosaria.Client.csproj"
ICONS = CLIENT.parent / "Icons"
BUILT, PROGRAM = "OpenSosaria.Client", "OpenSosaria"
RIDS = {"win-x64", "win-arm64", "linux-x64", "linux-arm64", "osx-x64", "osx-arm64"}
DOCS = ["LICENSE", "THIRD-PARTY-NOTICES.md", "README.md"]

INFO_PLIST = """<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>OpenSosaria</string>
  <key>CFBundleDisplayName</key><string>OpenSosaria</string>
  <key>CFBundleIdentifier</key><string>io.github.jjanow.opensosaria</string>
  <key>CFBundleExecutable</key><string>{program}</string>
  <key>CFBundleIconFile</key><string>OpenSosaria</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>{version}</string>
  <key>CFBundleVersion</key><string>{version}</string>
  <key>LSMinimumSystemVersion</key><string>12.0</string>
  <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
"""


def run(cmd: list[str]) -> None:
    print("+", " ".join(cmd), flush=True)
    subprocess.run(cmd, check=True)


def point_to_library(program: Path, library: str) -> None:
    """Has the starter look for the program's library elsewhere. .NET leaves 1,024 bytes for this path in it."""
    room = 1024
    data, built = program.read_bytes(), f"{BUILT}.dll".encode()
    at, new = data.find(built), library.encode()
    if data.count(built) != 1 or any(data[at + len(built):at + len(new) + 1]) or len(new) >= room:
        raise SystemExit(f"{program}: the place of the library's path is not as expected")
    program.write_bytes(data[:at] + new + data[at + len(new):])


def check_icon(program: Path) -> None:
    """The compiler puts the icon into the Windows program; stops when its largest picture is not there."""
    icon = (ICONS / "OpenSosaria.ico").read_bytes()
    if icon[icon.rindex(b"\x89PNG"):] not in program.read_bytes():
        raise SystemExit(f"{program}: has no icon")


def sign(app: Path, program: Path) -> None:
    """Signs every native file ad hoc and then the bundle, and checks that the bundle's list has every file."""
    on_mac = platform.system() == "Darwin"
    signer = ["codesign", "--force", "--sign", "-"] if on_mac else [shutil.which("rcodesign") or "", "sign"]
    if not signer[0]:
        raise SystemExit("rcodesign is needed to sign a Mac download here: github.com/indygreg/apple-platform-rs")
    resources = app / "Contents" / "Resources"
    machine_code = (b"\xcf\xfa\xed\xfe", b"\xca\xfe\xba\xbe")
    for native in sorted(f for f in resources.rglob("*") if f.is_file()):
        with native.open("rb") as file:
            if file.read(4) in machine_code:
                run([*signer, str(native)])
    run([*signer, str(app)])
    listed = plistlib.loads((app / "Contents" / "_CodeSignature" / "CodeResources").read_bytes())["files2"]
    missing = [f for f in resources.rglob("*") if f.is_file() and f.relative_to(app / "Contents").as_posix() not in listed]
    if missing or [f for f in program.parent.iterdir() if f != program]:
        raise SystemExit(f"not covered by the signature: {missing or program.parent}")


def copy_licences(publish: Path, target: Path) -> None:
    """Copies the licence files of every package in the build, as its .deps.json lists them, from NuGet's folder."""
    cache = Path(os.environ.get("NUGET_PACKAGES") or Path.home() / ".nuget" / "packages")
    libraries = json.loads((publish / f"{BUILT}.deps.json").read_text(encoding="utf-8"))["libraries"]
    for name in libraries:
        package = name.lower().removeprefix("runtimepack.")
        folder = cache / package
        for source in sorted(folder.iterdir()) if folder.is_dir() else []:
            if source.is_file() and source.name.lower().startswith(("license", "third-party")):
                destination = target / package.replace("/", "-")
                destination.mkdir(parents=True, exist_ok=True)
                shutil.copy2(source, destination / source.name)
    if not target.is_dir():
        raise SystemExit(f"no licence files found under {cache}")


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--rid", required=True, choices=sorted(RIDS))
    ap.add_argument("--version", required=True, help="1.2.3 for a release, 0.0.0-ci.1 for a trial")
    ap.add_argument("--out", default="dist")
    args = ap.parse_args()

    out = Path(args.out).resolve()
    work = out / f"work-{args.rid}"
    if work.exists():
        raise SystemExit(f"{work} exists: pick an empty --out (this script never deletes)")
    mac = args.rid.startswith("osx")
    win = args.rid.startswith("win")
    root_name = "OpenSosaria.app" if mac else "OpenSosaria"
    contents = work / root_name / "Contents"
    publish = contents / "Resources" / "app" if mac else work / root_name

    run(["dotnet", "publish", str(CLIENT), "-c", "Release", "-r", args.rid, "--self-contained", "true",
         f"-p:Version={args.version}", "-p:DebugType=none", "-o", str(publish)])

    # The player looks for the game's name; the program finds its library by the name built into it.
    suffix = ".exe" if win else ""
    program = (contents / "MacOS" if mac else publish) / (PROGRAM + suffix)
    program.parent.mkdir(parents=True, exist_ok=True)
    (publish / (BUILT + suffix)).rename(program)
    if mac:
        point_to_library(program, f"../Resources/app/{BUILT}.dll")

    if win:
        check_icon(program)

    docs_root = publish if not mac else contents / "Resources"
    docs_root.mkdir(parents=True, exist_ok=True)
    for name in DOCS:
        src = REPO / name
        if not src.exists():
            src = REPO / "tools" / "public" / name
        if src.exists():
            shutil.copy2(src, docs_root / name)

    if not win:
        icon = "OpenSosaria.icns" if mac else "OpenSosaria.png"  # on Linux for a menu entry that the player makes
        shutil.copy2(ICONS / icon, docs_root / icon)

    copy_licences(publish, docs_root / "licences")

    if mac:
        plist = INFO_PLIST.format(program=PROGRAM, version=args.version.split("-")[0])
        (contents / "Info.plist").write_text(plist, encoding="utf-8")
    if not win:
        program.chmod(program.stat().st_mode | 0o111)
    if mac:
        sign(work / root_name, program)

    out.mkdir(parents=True, exist_ok=True)
    stem = f"OpenSosaria-{args.version}-{args.rid}"
    if win:
        archive = out / f"{stem}.zip"
        with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as z:
            for f in sorted((work / root_name).rglob("*")):
                if f.suffix != ".pdb":  # SkiaSharp's debug symbols come along on Windows
                    z.write(f, f.relative_to(work).as_posix())
    elif platform.system() == "Darwin":
        # The system's tar keeps the extended attributes, where codesign puts the signatures of files that are no programs.
        archive = out / f"{stem}.tar.gz"
        run(["tar", "-czf", str(archive), "-C", str(work), root_name])
    else:
        archive = out / f"{stem}.tar.gz"

        def clean(info: tarfile.TarInfo) -> tarfile.TarInfo:
            info.uid = info.gid = 0
            info.uname = info.gname = ""
            return info

        with tarfile.open(archive, "w:gz") as t:
            t.add(work / root_name, arcname=root_name, filter=clean)
    print(archive)
    return 0


if __name__ == "__main__":
    sys.exit(main())
