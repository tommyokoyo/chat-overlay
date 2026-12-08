"""Generate ChatOverlay's dependency-free multi-resolution Windows icon."""

from __future__ import annotations

import pathlib
import struct
import zlib


ROOT = pathlib.Path(__file__).resolve().parent.parent
OUTPUT = ROOT / "assets" / "ChatOverlay.ico"
SIZES = (16, 24, 32, 48, 64, 128, 256)
SCALE = 4


def inside_rounded_rectangle(x: float, y: float, left: float, top: float,
                              right: float, bottom: float, radius: float) -> bool:
    nearest_x = min(max(x, left + radius), right - radius)
    nearest_y = min(max(y, top + radius), bottom - radius)
    return (x - nearest_x) ** 2 + (y - nearest_y) ** 2 <= radius ** 2


def distance_to_segment(x: float, y: float, x1: float, y1: float,
                        x2: float, y2: float) -> float:
    dx, dy = x2 - x1, y2 - y1
    length_squared = dx * dx + dy * dy
    projection = 0.0 if length_squared == 0 else max(
        0.0, min(1.0, ((x - x1) * dx + (y - y1) * dy) / length_squared))
    return ((x - (x1 + projection * dx)) ** 2
            + (y - (y1 + projection * dy)) ** 2) ** 0.5


def render(size: int) -> bytes:
    side = size * SCALE
    pixels = bytearray(side * side * 4)
    background = (32, 38, 51, 255)
    border = (100, 116, 145, 255)
    accent = (143, 169, 232, 255)
    white = (238, 242, 250, 255)
    bubble = (
        (0.29, 0.46), (0.71, 0.46), (0.71, 0.68),
        (0.47, 0.68), (0.34, 0.79), (0.36, 0.68), (0.29, 0.68),
    )
    bubble_width = 0.035

    for py in range(side):
        for px in range(side):
            x = (px + 0.5) / side
            y = (py + 0.5) / side
            color = (0, 0, 0, 0)
            if inside_rounded_rectangle(x, y, 0.04, 0.04, 0.96, 0.96, 0.20):
                color = background
                if min(x - 0.04, y - 0.04, 0.96 - x, 0.96 - y) < 0.025:
                    color = border
                circle_distance = ((x - 0.31) ** 2 + (y - 0.29) ** 2) ** 0.5
                if 0.085 <= circle_distance <= 0.137:
                    color = accent
                if circle_distance < 0.085:
                    color = (112, 137, 204, 255)
                for index, point in enumerate(bubble):
                    next_point = bubble[(index + 1) % len(bubble)]
                    if distance_to_segment(x, y, *point, *next_point) <= bubble_width / 2:
                        color = white
                        break
            offset = (py * side + px) * 4
            pixels[offset:offset + 4] = bytes(color)

    png = bytearray(b"\x89PNG\r\n\x1a\n")

    def chunk(kind: bytes, data: bytes) -> None:
        png.extend(struct.pack(">I", len(data)))
        png.extend(kind)
        png.extend(data)
        png.extend(struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF))

    chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0))
    scanlines = bytearray()
    for y in range(size):
        scanlines.append(0)
        for x in range(size):
            for channel in range(4):
                total = 0
                for sy in range(SCALE):
                    row_offset = ((y * SCALE + sy) * side + x * SCALE) * 4 + channel
                    total += sum(pixels[row_offset:row_offset + SCALE * 4:SCALE])
                scanlines.append((total + SCALE * SCALE // 2) // (SCALE * SCALE))
    chunk(b"IDAT", zlib.compress(scanlines, level=9))
    chunk(b"IEND", b"")
    return bytes(png)


def main() -> None:
    images = [render(size) for size in SIZES]
    header_size = 6 + 16 * len(images)
    entries = bytearray()
    payload = bytearray()
    offset = header_size
    for size, image in zip(SIZES, images):
        entries.extend(struct.pack(
            "<BBBBHHII", size & 0xFF, size & 0xFF, 0, 0, 1, 32,
            len(image), offset))
        payload.extend(image)
        offset += len(image)
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    OUTPUT.write_bytes(struct.pack("<HHH", 0, 1, len(images)) + entries + payload)
    print(f"Generated {OUTPUT} with {len(images)} sizes: {', '.join(map(str, SIZES))} px")


if __name__ == "__main__":
    main()
