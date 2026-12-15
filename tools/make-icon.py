#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-2.0-only
# Copyright (C) 2026 Dan Tappan
"""Draw the Rediviva Flasher icon and pack it as a multi-size .ico.

The picture is original: a charcoal field, a champagne-gold Art Deco frame
and stepped base, and an orchid bloom. It is drawn as pixels, not traced
from another icon.
"""

import struct
import zlib
from pathlib import Path

CHARCOAL = (0x2B, 0x2A, 0x28, 255)
GOLD = (0xD8, 0xBC, 0x7E, 255)
PINK = (0xE8, 0xA0, 0xCC, 255)
IVORY = (0xF4, 0xEB, 0xDD, 255)

SIZES = (16, 32, 48, 256)


def blank(size):
    return [[CHARCOAL for _ in range(size)] for _ in range(size)]


def put(image, x, y, color):
    size = len(image)
    if 0 <= x < size and 0 <= y < size:
        image[y][x] = color


def fill_rect(image, x0, y0, x1, y1, color):
    for y in range(y0, y1):
        for x in range(x0, x1):
            put(image, x, y, color)


def fill_disk(image, cx, cy, radius, color):
    r2 = radius * radius
    for y in range(cy - radius, cy + radius + 1):
        for x in range(cx - radius, cx + radius + 1):
            if (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r2:
                put(image, x, y, color)


def draw(size):
    image = blank(size)
    stroke = max(1, size // 16)
    # Outer gold frame, then a thin inner line, the usual Deco double rule.
    fill_rect(image, 0, 0, size, stroke, GOLD)
    fill_rect(image, 0, size - stroke, size, size, GOLD)
    fill_rect(image, 0, 0, stroke, size, GOLD)
    fill_rect(image, size - stroke, 0, size, size, GOLD)
    inner = stroke * 2
    if size >= 32:
        fill_rect(image, inner, inner, size - inner, inner + max(1, stroke // 2), GOLD)
        fill_rect(image, inner, size - inner - max(1, stroke // 2), size - inner, size - inner, GOLD)
        fill_rect(image, inner, inner, inner + max(1, stroke // 2), size - inner, GOLD)
        fill_rect(image, size - inner - max(1, stroke // 2), inner, size - inner, size - inner, GOLD)

    cx = size // 2
    cy = size * 3 // 8
    bloom = max(2, size // 7)
    # Four petals around a gold center. At 16 px the petals collapse into one bloom.
    fill_disk(image, cx, cy - bloom // 2, bloom, PINK)
    fill_disk(image, cx, cy + bloom // 2, bloom, PINK)
    fill_disk(image, cx - bloom // 2, cy, bloom, PINK)
    fill_disk(image, cx + bloom // 2, cy, bloom, PINK)
    fill_disk(image, cx, cy, max(1, bloom // 2), GOLD)
    if size >= 48:
        fill_disk(image, cx, cy, max(1, bloom // 5), IVORY)

    # Stepped base under the bloom, widening toward the bottom.
    top = min(size - stroke * 3, cy + bloom + stroke)
    bottom = size - stroke * 3
    steps = 4 if size >= 32 else 3
    for step in range(steps):
        y0 = top + (bottom - top) * step // steps
        y1 = top + (bottom - top) * (step + 1) // steps
        half = max(stroke * 2, (size // 2 - stroke * 3) * (step + 1) // steps)
        fill_rect(image, cx - half, y0, cx + half, y1, GOLD)
        # A charcoal notch in each step so the stack still reads when small.
        notch = max(1, half // 5)
        if y1 - y0 > notch * 2:
            fill_rect(image, cx - notch, y0 + notch, cx + notch, y1 - notch, CHARCOAL)
    return image


def png_bytes(image):
    size = len(image)
    raw = bytearray()
    for row in image:
        raw.append(0)
        for pixel in row:
            raw.extend(pixel)

    def chunk(tag, data):
        body = tag + data
        return struct.pack(">I", len(data)) + body + struct.pack(">I", zlib.crc32(body) & 0xFFFFFFFF)

    header = struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b"")


def ico_bytes(images):
    count = len(images)
    header = struct.pack("<HHH", 0, 1, count)
    entries = bytearray()
    payload = bytearray()
    offset = 6 + 16 * count
    for image in images:
        png = png_bytes(image)
        size = len(image)
        width = 0 if size >= 256 else size
        height = 0 if size >= 256 else size
        entries += struct.pack("<BBBBHHII", width, height, 0, 0, 1, 32, len(png), offset)
        payload += png
        offset += len(png)
    return header + bytes(entries) + bytes(payload)


def main():
    root = Path(__file__).resolve().parents[1]
    assets = root / "src" / "RedivivaFlasher" / "Assets"
    assets.mkdir(parents=True, exist_ok=True)
    images = [draw(size) for size in SIZES]
    ico = assets / "rediviva.ico"
    ico.write_bytes(ico_bytes(images))
    # The AppImage needs a PNG. This is the same 256px drawing as the .ico,
    # not a conversion of another project's icon.
    png = assets / "rediviva.png"
    png.write_bytes(png_bytes(images[-1]))
    print(ico)
    print(png)


if __name__ == "__main__":
    main()
