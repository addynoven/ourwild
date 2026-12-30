"""Smaller files with no visible change: palette pictures, and model numbers that compress well."""
import struct
import zlib

import numpy as np
from io_scene_fbx import encode_bin


def save_png(path, rgba):
    """An indexed PNG with its own palette. Rows of `rgba` run bottom-up, as Blender keeps them."""
    px = np.round(np.clip(rgba[::-1], 0, 1) * 255).astype(np.uint32)
    h, w = px.shape[:2]
    for step in (1, 4, 6, 8, 12, 16):  # as fine as 256 colours allow
        q = px.copy()
        q[..., :3] = np.minimum(255, (q[..., :3] + step // 2) // step * step)
        key = q[..., 0] | q[..., 1] << 8 | q[..., 2] << 16 | q[..., 3] << 24
        colours, index = np.unique(key, return_inverse=True)
        if len(colours) <= 256:
            break
    assert len(colours) <= 256, (path, len(colours))
    index = index.reshape(h, w).astype(np.uint8)
    raw = b"".join(b"\0" + row.tobytes() for row in index)

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 3, 0, 0, 0))
                + chunk(b"PLTE", b"".join(struct.pack("<I", int(c))[:3] for c in colours))
                + chunk(b"tRNS", bytes(int(c) >> 24 for c in colours))
                + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


class _Hard:
    """The exporter packs its arrays at zlib's fastest level; this packs them fully."""

    def __getattr__(self, name):
        return getattr(zlib, name)

    @staticmethod
    def compress(data, level=9):
        return zlib.compress(data, 9)


def shrink_fbx():
    """Numbers are snapped to 1/4096 (a quarter of a millimetre), which leaves long runs of zero bytes."""
    plain = encode_bin.FBXElem.add_float64_array

    def snapped(self, data):
        a = np.round(np.asarray(data, dtype=np.float64) * 4096) / 4096
        plain(self, a)

    encode_bin.FBXElem.add_float64_array = snapped
    encode_bin.zlib = _Hard()
