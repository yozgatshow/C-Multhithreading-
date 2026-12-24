#!/usr/bin/env python3
"""Generates the tileable surface textures in Assets/Titan/Textures.

Every texture is filtered random noise, computed here and taken from nowhere else, so there is no third-party licence to track.
The same seed always gives the same files.

Needs Python 3 with numpy and Pillow:  python3 Tools/generate_textures.py
"""
from pathlib import Path

import numpy as np
from PIL import Image

SIZE = 512
OUTPUT = Path(__file__).resolve().parent.parent / "Assets" / "Titan" / "Textures"


def noise(seed, spectrum):
    """Random height field with mean 0 and standard deviation 1. It repeats without a seam, because it is a Fourier series.

    The spectrum gets the frequencies in cycles per texture along u (columns) and v (rows).
    """
    frequency = np.fft.fftfreq(SIZE, 1.0 / SIZE)
    u, v = np.meshgrid(frequency, frequency)
    white = np.random.default_rng(seed).standard_normal((SIZE, SIZE))
    field = np.fft.ifft2(np.fft.fft2(white) * spectrum(u, v)).real
    field -= field.mean()
    return field / field.std()


def band(low, high):
    """Isotropic noise with features between SIZE/high and SIZE/low pixels."""
    return lambda u, v: np.exp(-((np.hypot(u, v) / high) ** 2)) - np.exp(-((np.hypot(u, v) / low) ** 2))


def grain(along, across):
    """Fine lines along u: slow changes along the line, fast changes across it."""
    return lambda u, v: np.exp(-((u / along) ** 2) - (v / across) ** 2) * (np.abs(v) > 4)


def normal_map(height, slope_u, slope_v):
    """Tangent-space normals whose slopes have the given standard deviations (tangent of the tilt angle)."""
    du = np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)
    dv = np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)
    # Image rows run downwards while v runs upwards.
    normal = np.dstack((-du / du.std() * slope_u, dv / dv.std() * slope_v, np.ones_like(height)))
    normal /= np.linalg.norm(normal, axis=2, keepdims=True)
    return to_bytes(0.5 + 0.5 * normal)


def mask_map(smoothness):
    """HDRP mask map: metallic, ambient occlusion, detail mask, smoothness. The material scales metallic and smoothness."""
    height, width = smoothness.shape
    mask = np.empty((height, width, 4), np.uint8)
    mask[..., 0] = 255
    mask[..., 1] = 255
    mask[..., 2] = 0
    mask[..., 3] = to_bytes(smoothness)
    return mask


def to_unit(field, deviations=2.5):
    """Maps ± the given number of standard deviations to 0..1."""
    return np.clip(0.5 + 0.5 * field / deviations, 0.0, 1.0)


def to_bytes(values):
    return np.round(np.clip(values, 0.0, 1.0) * 255.0).astype(np.uint8)


def save(name, pixels):
    Image.fromarray(pixels).save(OUTPUT / f"{name}.png", optimize=True)


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)

    # Brushed metal. One tile covers 240 mm along the brushing direction and 60 mm across it.
    brushed = 0.8 * noise(1, grain(9, 170)) + 0.6 * noise(2, grain(3, 60))
    save("BrushedMetal_Normal", normal_map(brushed, 0.004, 0.09))
    save("BrushedMetal_Mask", mask_map(to_unit(0.7 * brushed + 0.5 * noise(3, band(1, 5)))))

    # Powder coat: the shallow "orange peel" of baked paint with a finer grain on top. One tile is 100 mm.
    peel = noise(4, band(18, 42)) + 0.25 * noise(5, band(80, 160))
    save("PowderCoat_Normal", normal_map(peel, 0.055, 0.055))

    # Epoxy floor: faint clouds from pouring and sparse colour flakes. One tile is 2.4 m.
    clouds = noise(9, band(1, 7)) + 0.5 * noise(10, band(8, 40))
    flakes = noise(11, band(90, 200))
    shade = 0.94 + 0.018 * clouds
    shade += 0.05 * (flakes > 2.6) - 0.10 * (flakes < -2.6)
    save("EpoxyFloor_BaseColor", np.repeat(to_bytes(shade)[..., None], 3, axis=2))
    save("EpoxyFloor_Mask", mask_map(to_unit(clouds + 0.35 * noise(12, band(20, 90)))))

    # Wall paint applied with a roller. One tile is 400 mm.
    roller = noise(13, band(45, 110)) + 0.4 * noise(14, band(4, 14))
    save("WallPaint_Normal", normal_map(roller, 0.07, 0.07))


if __name__ == "__main__":
    main()
