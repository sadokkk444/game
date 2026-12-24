"""Build the map's linear shader textures with NumPy, Pillow and SciPy.

noise.png: R broad tonal variation, G independent directional variation,
B fine brush grain, A soft cloud density baked from several scales. The tile
wraps in both directions.

biomes.png: R soft-edged swamp coverage (the high end marks pools),
G coastal grass (the high end marks fresh grass), B beach sand on low shores.
North is the top row.
"""

import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage


SEED = 3103
NOISE_SIZE = 256
BIOME_WIDTH, BIOME_HEIGHT = 1024, 576
OUTPUT = Path(__file__).resolve().parents[4] / "unity/Assets/Map/Data"


def smoothstep(start, end, values):
    t = np.clip((values - start) / (end - start), 0, 1)
    return t * t * (3 - 2 * t)


def field(rng, shape, spread, mode="reflect"):
    values = ndimage.gaussian_filter(rng.standard_normal(shape), spread, mode=mode)
    return (values - values.mean()) / values.std()


def make_noise(rng):
    shape = (NOISE_SIZE, NOISE_SIZE)

    def tile(spread):
        return field(rng, shape, spread, mode="wrap")

    tone = 0.79 * tile(11.0) + 0.21 * tile(4.5)
    direction = 0.82 * tile((5.0, 15.0)) + 0.18 * tile((2.5, 7.0))
    grain = 0.73 * tile(1.8) + 0.27 * tile(4.3)
    cloud = 0.70 * tile((14.0, 22.0)) + 0.22 * tile(7.0) + 0.08 * tile(3.4)
    return (
        smoothstep(-1.75, 1.75, tone),
        smoothstep(-1.85, 1.85, direction),
        smoothstep(-1.85, 1.85, grain),
        smoothstep(-1.65, 1.65, cloud),
    )


def make_biomes(rng):
    # Reuse the land builder's outline raster and relief. These already follow
    # the shared map-shapes/governorates data and the river opening at the shore.
    from ground import Ground, IDS, SCALE, SEED as LAND_SEED, VW

    land = Ground.__new__(Ground)
    land.R = BIOME_WIDTH / VW
    land.W, land.H = BIOME_WIDTH, BIOME_HEIGHT
    land.rng = np.random.default_rng(LAND_SEED)
    land._lands()
    land._height()

    shape = (land.H, land.W)
    y, x = np.indices(shape, dtype=float)
    dy = 7.5 * field(rng, shape, 16.0) + 1.8 * field(rng, shape, 4.2)
    dx = 7.5 * field(rng, shape, 16.0) + 1.8 * field(rng, shape, 4.2)
    warped = (y + dy, x + dx)
    shore_weight = ndimage.gaussian_filter(land.land.astype(float), 8.0)

    def soften(terrain):
        mask = ndimage.gaussian_filter(land.mask[terrain], 8.0)
        # Dividing out the sea preserves a full mask up to the physical shore.
        on_land = mask / np.maximum(shore_weight, 0.05)
        edge = ndimage.map_coordinates(on_land, warped, order=1, mode="nearest")
        return smoothstep(0.14, 0.82, edge) * land.land

    wetland = soften("swamp")
    coast = soften("coast") * (1.0 - 0.88 * soften("desert"))

    elevation = ndimage.gaussian_filter(land.height_land, 1.1)
    dz, dx = np.gradient(elevation, SCALE / land.R)
    slope = np.hypot(dx, dz)
    breakup = field(rng, shape, 5.6)

    basins = 0.72 * field(rng, shape, (5.2, 8.6)) + 0.28 * field(rng, shape, (10.0, 16.0))
    mirefen = ndimage.gaussian_filter((land.lab == IDS.index("mirefen")).astype(float), 7.0)
    basins += 0.18 * mirefen
    pools = smoothstep(-0.10, 1.10, basins) * (1.0 - smoothstep(0.37, 0.80, slope))
    swamp = wetland * (0.72 + 0.28 * pools)

    moisture = 0.76 * field(rng, shape, 9.0) + 0.24 * field(rng, shape, 4.5)
    coast *= 0.66 + 0.34 * smoothstep(-0.95, 0.68, moisture)

    width = 4.85 + 1.65 * np.clip(breakup, -1, 1)
    strip = 1.0 - smoothstep(width - 1.85, width, land.shore)
    low_shore = 1.0 - smoothstep(0.382, 0.443, elevation)
    gentle = 1.0 - smoothstep(0.33, 0.93, slope)
    beach = strip * low_shore * gentle * (1.0 - 0.82 * wetland) * land.land
    return swamp, coast, beach


def save_png(path, channels):
    pixels = np.rint(np.clip(np.stack(channels, axis=-1), 0, 1) * 255).astype(np.uint8)
    Image.fromarray(pixels).save(path)


def main():
    noise_rng, biome_rng = map(np.random.default_rng, np.random.SeedSequence(SEED).spawn(2))
    noise = make_noise(noise_rng)
    biomes = make_biomes(biome_rng)
    save_png(OUTPUT / "noise.png", noise)
    save_png(OUTPUT / "biomes.png", biomes)


if __name__ == "__main__":
    sys.dont_write_bytecode = True
    main()
