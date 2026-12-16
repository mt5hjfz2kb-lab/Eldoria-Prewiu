"""Bake direct light and sky occlusion from the actual Region One Blender query.
Run from the repo with Python 3, numpy, scipy and Pillow. No changes to the
source geometry, water mask, placement table, walkability or saved game.
"""
from pathlib import Path
import gzip
import struct
import argparse
import numpy as np
from scipy.ndimage import gaussian_filter
from PIL import Image

ROOT = Path(__file__).resolve().parents[2] / "Unity/Assets/Eldoria/World4XCanon/Resources/World4X"


def bake(source):
    with gzip.open(source, "rb") as f:
        magic, width, height, metres_x, metres_z = struct.unpack("<IIIff", f.read(20))
        if (magic, width, height, metres_x, metres_z) != (0x31424C45, 456, 901, 1820, 3600):
            raise ValueError("Unexpected Region One terrain export")
        grid = np.frombuffer(f.read(width*height*4), "<f4").reshape((height, width))
        if not np.isfinite(grid).all():
            raise ValueError("Non-finite terrain")
    padding = 64
    padded = np.pad(grid, padding, mode="edge")

    def horizon(x, z):
        angle = np.zeros_like(grid)
        for radius in (1, 2, 3, 5, 7, 9, 12, 16, 21, 28, 36, 46, 60):
            dx, dz = round(radius*x), round(radius*z)
            other = padded[padding+dz:padding+dz+height, padding+dx:padding+dx+width]
            rise = (other - grid - .12)/(4*np.hypot(dx, dz))
            np.maximum(angle, rise, out=angle)
        return np.arctan(angle)

    # Sun in the north-west at a low angle. Integrate across three directions
    # to soften the penumbra even on the large shelf above the eastern bay.
    sun = np.zeros_like(grid)
    for azimuth, weight in ((138, .22), (145, .56), (152, .22)):
        theta = np.deg2rad(azimuth)
        elevation = horizon(np.cos(theta), np.sin(theta))
        factor = np.clip((np.deg2rad(15)-elevation)/np.deg2rad(8), 0, 1)
        sun += weight*factor*factor*(3-2*factor)

    # Eight directional horizon angles integrate how much sky reaches a
    # valley. Blue stores convexity at 24 m to isolate the broken rock crests.
    occlusion = np.zeros_like(grid)
    for theta in np.arange(8)*(np.pi/4):
        occlusion += np.sin(horizon(np.cos(theta), np.sin(theta)))/8
    crest = .5 + (grid-gaussian_filter(grid, 6))/17
    channels = np.stack((gaussian_filter(sun, .85), 1-occlusion*2, crest), axis=-1)
    # The query runs south to north. PNG scanlines start in the north.
    return np.rint(255*np.clip(channels[::-1], 0, 1)).astype(np.uint8)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, default=ROOT/"Blender/RegionOneBlenderQueries.bytes")
    parser.add_argument("--output", type=Path, default=ROOT/"Illustrated/RegionLight.png")
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    data = bake(args.source)
    if args.check:
        with Image.open(args.output) as existing:
            np.testing.assert_array_equal(data, np.asarray(existing))
    else:
        Image.fromarray(data).save(args.output, compress_level=9)
    print(args.output.name, data.shape, "channel means", np.mean(data, axis=(0, 1)))
