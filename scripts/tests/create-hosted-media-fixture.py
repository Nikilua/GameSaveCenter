#!/usr/bin/env python3
"""Build a tiny deterministic, dependency-free media fixture in a new empty directory."""
import binascii
from pathlib import Path
import struct
import sys
import zlib


def chunk(name, data):
    return struct.pack(">I", len(data)) + name + data + struct.pack(">I", binascii.crc32(name + data))


def png(index):
    width, height = (90, 160) if index == 4 else (160, 90)
    pixels = bytearray()
    for y in range(height):
        pixels.append(0)
        for x in range(width):
            stripe = (x // (index + 2) + y // 11) % 4
            pixels.extend(((index * 23 + x + stripe * 12) % 256,
                           (index * 31 + y + stripe * 16) % 256,
                           (index * 47 + x // 3 + y // 2) % 256))
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">2I5B", width, height, 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(bytes(pixels), 9)) + chunk(b"IEND", b""))


def avi():
    """Two 32x24 BGR24 frames at 2 fps; standard AVI, no embedded commands or external links."""
    width, height, fps = 32, 24, 2
    frames = [bytes(channel for y in range(height) for x in range(width)
                    for channel in (y * 9, x * 7, 42 + i * 95)) for i in range(2)]

    def riff_chunk(name, data):
        return name + struct.pack("<I", len(data)) + data + (b"\0" if len(data) % 2 else b"")

    def riff_list(name, data):
        return riff_chunk(b"LIST", name + data)

    size = len(frames[0])
    main = struct.pack("<14I", 1_000_000 // fps, size * fps, 0, 0, len(frames), 0, 1, size, width, height, 0, 0, 0, 0)
    stream = struct.pack("<4s4sIHH8I4h", b"vids", b"DIB ", 0, 0, 0, 0, 1, fps, 0, len(frames), size,
                         0xFFFFFFFF, 0, 0, 0, width, height)
    fmt = struct.pack("<IiiHHIIiiII", 40, width, height, 1, 24, 0, size, 0, 0, 0, 0)
    header = riff_list(b"hdrl", riff_chunk(b"avih", main)
                       + riff_list(b"strl", riff_chunk(b"strh", stream) + riff_chunk(b"strf", fmt)))
    data = riff_list(b"movi", b"".join(riff_chunk(b"00db", frame) for frame in frames))
    return riff_chunk(b"RIFF", b"AVI " + header + data)


def create(destination):
    # The caller independently checks containment in the marked hosted profile.
    if not destination.is_dir() or any(destination.iterdir()):
        raise ValueError("the media input directory must already exist and be empty")
    valid = {f"capture-{i:02}.png": png(i) for i in range(1, 10)}
    samples = dict(valid, **{"inbox-01.png": png(10), "inbox-02.png": png(11),
                            "capture-corrupt.png": b"\x89PNG\r\n\x1a\ntruncated test image",
                            "capture-video.avi": avi()})
    for name, data in samples.items():
        with (destination / name).open("xb") as output:
            output.write(data)


if __name__ == "__main__":
    create(Path(sys.argv[1]))
