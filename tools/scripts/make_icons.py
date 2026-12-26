#!/usr/bin/env python3
"""Draw OpenSosaria's icon and write it in the formats that the systems want. Needs only Python.

    python3 tools/scripts/make_icons.py [--out src/OpenSosaria.Client/Icons]

A compass star over an island, in our own shapes: nothing in it comes from a game. The files it writes are committed:

- Icon.bmp:         256 pixels with transparency, the window's icon (SDL also puts it in the Dock while the game runs);
- OpenSosaria.ico:  16 to 256 pixels, for the Windows program;
- OpenSosaria.icns: 16 to 1024 pixels, for the macOS bundle;
- OpenSosaria.png:  256 pixels, for the Linux download.

After a change, run it, look at the result at 16 pixels too, and put the new checksums in export_public.py.
"""
import argparse
import math
import struct
import zlib
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
ROWS = 8  # sample rows per pixel; along a row the cover is exact

RIM, SKY, SEA = (0xE9, 0xD8, 0xA6), (0x1F, 0x4E, 0x79), (0x3A, 0x9B, 0xB8)
SAND, LAND = (0xE9, 0xD8, 0xA6), (0x4C, 0x9A, 0x4A)
STAR_LIGHT, STAR_DARK = (0xFF, 0xE0, 0x82), (0xE0, 0x8E, 0x1B)


def rounded(inset, radius):
    """A square with round corners, in a picture that is 1 wide and 1 high."""
    low, high, points = inset + radius, 1 - inset - radius, []
    for x, y, start in ((high, high, 0), (low, high, 90), (low, low, 180), (high, low, 270)):
        for step in range(25):
            angle = math.radians(start + step * 90 / 24)
            points.append((x + radius * math.cos(angle), y + radius * math.sin(angle)))
    return points


def below(points, top):
    """The part of a convex shape below a level line."""
    result = []
    for (x0, y0), (x1, y1) in zip(points, points[1:] + points[:1]):
        if y0 >= top:
            result.append((x0, y0))
        if (y0 >= top) != (y1 >= top):
            result.append((x0 + (top - y0) * (x1 - x0) / (y1 - y0), top))
    return result


def island(left, right, base, height):
    """A long low island: a hill on the left, a lower one on the right, a flat shore."""
    outline = []
    for step in range(65):
        at = step / 64
        rise = max(math.exp(-((at - 0.36) / 0.17) ** 2), 0.62 * math.exp(-((at - 0.72) / 0.15) ** 2))
        shore = min(1, at * 6, (1 - at) * 6)
        outline.append((left + (right - left) * at, base - height * shore * (0.18 + 0.82 * rise)))
    return outline


def star(x, y, long, waist):
    """Four points, each of a light and a dark half, as on a chart's compass."""
    tips = [(x, y - long), (x + long, y), (x, y + long), (x - long, y)]
    near = [(x + waist, y - waist), (x + waist, y + waist), (x - waist, y + waist), (x - waist, y - waist)]
    for index, tip in enumerate(tips):
        yield STAR_DARK, [(x, y), tip, near[index]]
        yield STAR_LIGHT, [(x, y), tip, near[index - 1]]


def short_points(x, y, long, waist):
    """The four points between, shorter and of one colour, behind the star."""
    for across, down in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
        yield STAR_DARK, [(x + across * waist, y), (x + across * long, y + down * long), (x, y + down * waist)]


def shapes(size):
    small = size <= 24
    rim = 1 / 16 if small else 0.03
    margin = 0 if small else 0.02
    inner = rounded(margin + rim, 0.16)
    yield RIM, rounded(margin, 0.16 + rim)
    yield SKY, inner
    yield SEA, below(inner, 0.75)
    middle = round(0.355 * size) / size  # on a whole pixel, so that the halves of the star stay sharp
    if small:
        yield LAND, island(0.1, 0.9, 0.88, 0.22)
        yield from star(0.5, 6 / 16 if size == 16 else middle, 0.29, 0.1)
    else:
        yield SAND, island(0.11, 0.89, 0.87, 0.15)
        yield LAND, island(0.15, 0.85, 0.84, 0.17)
        yield from short_points(0.5, middle, 0.15, 0.07)
        yield from star(0.5, middle, 0.275, 0.072)


def draw(size):
    """The picture as rows of red, green, blue and alpha."""
    pixels = [[0.0, 0.0, 0.0, 0.0] for _ in range(size * size)]  # colours times their alpha
    for color, points in shapes(size):
        cover = {}
        for sample in range(size * ROWS):
            y = (sample + 0.5) / (size * ROWS)
            edges = sorted(x0 + (y - y0) * (x1 - x0) / (y1 - y0)
                           for (x0, y0), (x1, y1) in zip(points, points[1:] + points[:1]) if (y0 > y) != (y1 > y))
            row = sample // ROWS * size
            for left, right in zip(edges[::2], edges[1::2]):
                left, right = max(left * size, 0), min(right * size, size)
                for column in range(int(left), min(math.ceil(right), size)):
                    part = min(right, column + 1) - max(left, column)
                    cover[row + column] = cover.get(row + column, 0) + part / ROWS
        for at, part in cover.items():
            part = min(part, 1)
            pixel = pixels[at]
            for channel in range(3):
                pixel[channel] = pixel[channel] * (1 - part) + color[channel] * part
            pixel[3] = pixel[3] * (1 - part) + 255 * part
    result = bytearray()
    for red, green, blue, alpha in pixels:
        solid = alpha / 255 or 1
        result += bytes(min(255, round(value)) for value in (red / solid, green / solid, blue / solid, alpha))
    return bytes(result)


def png(size, pixels):
    def chunk(kind, body):
        return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body))

    rows = b"".join(b"\0" + pixels[at:at + size * 4] for at in range(0, len(pixels), size * 4))
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(rows, 9)) + chunk(b"IEND", b""))


def bottom_up(size, pixels):
    """Blue, green, red, alpha, last row first, as Windows bitmaps have it."""
    swapped = bytearray(pixels)
    swapped[0::4], swapped[2::4] = pixels[2::4], pixels[0::4]
    return b"".join(swapped[at:at + size * 4] for at in range(len(swapped) - size * 4, -1, -size * 4))


def bmp(size, pixels):
    """With the version 4 header, which says where the alpha is."""
    body = bottom_up(size, pixels)
    masks = struct.pack("<IIII", 0xFF0000, 0xFF00, 0xFF, 0xFF000000)
    header = (struct.pack("<IiiHHIIiiII", 108, size, size, 1, 32, 3, len(body), 2835, 2835, 0, 0)
              + masks + b"BGRs" + bytes(48))
    return b"BM" + struct.pack("<IHHI", 14 + len(header) + len(body), 0, 0, 14 + len(header)) + header + body


def ico(pictures):
    """Bitmaps up to 64 pixels, for programs that read no PNG there, and PNG above."""
    entries, bodies, offset = b"", b"", 6 + 16 * len(pictures)
    for size, pixels in pictures:
        if size > 64:
            body = png(size, pixels)
        else:
            alpha, stride, mask = pixels[3::4], (size + 31) // 32 * 4, b""
            for row in range(size - 1, -1, -1):
                bits = "".join("0" if value else "1" for value in alpha[row * size:(row + 1) * size])
                mask += int(bits.ljust(stride * 8, "0"), 2).to_bytes(stride, "big")
            body = struct.pack("<IiiHHIIiiII", 40, size, size * 2, 1, 32, 0, 0, 0, 0, 0, 0) + bottom_up(size, pixels) + mask
        entries += struct.pack("<BBBBHHII", size % 256, size % 256, 0, 0, 1, 32, len(body), offset + len(bodies))
        bodies += body
    return struct.pack("<HHH", 0, 1, len(pictures)) + entries + bodies


def icns(pictures):
    kinds = ((b"icp4", 16), (b"icp5", 32), (b"ic11", 32), (b"ic12", 64), (b"ic07", 128), (b"ic13", 256), (b"ic08", 256),
             (b"ic14", 512), (b"ic09", 512), (b"ic10", 1024))
    body = b"".join(kind + struct.pack(">I", 8 + len(pictures[size])) + pictures[size] for kind, size in kinds)
    return b"icns" + struct.pack(">I", 8 + len(body)) + body


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--out", type=Path, default=REPO / "src" / "OpenSosaria.Client" / "Icons")
    out = parser.parse_args().out
    out.mkdir(parents=True, exist_ok=True)
    drawn = {size: draw(size) for size in (16, 20, 24, 32, 40, 48, 64, 128, 256, 512, 1024)}
    (out / "Icon.bmp").write_bytes(bmp(256, drawn[256]))
    (out / "OpenSosaria.png").write_bytes(png(256, drawn[256]))
    (out / "OpenSosaria.ico").write_bytes(ico([(size, drawn[size]) for size in (16, 20, 24, 32, 40, 48, 64, 128, 256)]))
    (out / "OpenSosaria.icns").write_bytes(icns({size: png(size, drawn[size]) for size in (16, 32, 64, 128, 256, 512, 1024)}))


if __name__ == "__main__":
    main()
