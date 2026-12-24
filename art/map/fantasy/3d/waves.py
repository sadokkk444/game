"""Blender --background --factory-startup --python art/map/fantasy/3d/waves.py

Build the linear RGBA wave tile and two 1:1 crops of the south coast.
The preview uses the baked distance field, flat land mask and one test wake.
"""
from pathlib import Path
import struct
import zlib

import bpy
import numpy as np

HERE = Path(__file__).resolve().parent
DATA = HERE.parents[3] / "unity/Assets/Map/Data"
N = 512


def sat(x):
    return np.clip(x, 0, 1)


def smooth(a, b, x):
    u = sat((x - a) / (b - a))
    return u * u * (3 - 2 * u)


def sample(img, x, y):
    """Bilinear repeat, in texels with integer centres. +Y is north."""
    h, w = img.shape[:2]
    i, j = np.floor(x).astype(int), np.floor(y).astype(int)
    u, v = x - i, y - j
    if img.ndim == 3:
        u, v = u[..., None], v[..., None]
    i, j, k, l = i % w, j % h, (i + 1) % w, (j + 1) % h
    return ((img[j, i] * (1 - u) + img[j, k] * u) * (1 - v)
            + (img[l, i] * (1 - u) + img[l, k] * u) * v)


def waves():
    rng = np.random.default_rng(57129)
    y, x = np.indices((N, N))
    ky, kx = np.meshgrid(np.fft.fftfreq(N), np.fft.fftfreq(N), indexing="ij")

    def band(period, spread, tilt=0):
        # Elliptical bands on a periodic Fourier grid. Long axes run along crests.
        r = period * np.hypot((kx + tilt * ky) * spread, ky)
        white = np.fft.fft2(rng.standard_normal((N, N)))
        field = np.fft.ifft2(white * r**2 * np.exp(-r**2)).real
        return field / field.std()

    def slope(h, axis):
        g = np.roll(h, -1, axis) - np.roll(h, 1, axis)
        return g / g.std()

    swell = band(42, 2.1, .14)
    chop = band(18, 3.3, -.17) + .40 * band(9, 2.8, .48)
    detail = band(5, 2.1)
    # Bend short ripples around the longer waves.
    chop = sample(chop, x + band(24, 1.1) * 2.4, y + 1.65 * swell + .22 * detail)
    sets = band(91, 1.4, -.4)
    h = .51 * swell + .65 * chop + .12 * detail + .61 * sets
    sx, sy = slope(h, 1), slope(h, 0)
    # Partially trace a lip just above the face of a breaking wave.
    lip = 1 - smooth(.06, .59, abs(chop - .65 + .12*detail))
    lace = lip * smooth(-.46, .63, sy + .22*swell + .22*detail)
    lace *= .2 + .8*smooth(-1.0, .75, sets + .42*swell)
    return sat(np.stack((.5 + .19*sx, .5 + .19*sy, lace, .5 + .17*h), axis=-1))


def write_png(path, rgba):
    height, width = rgba.shape[:2]
    im = bpy.data.images.new(path.stem, width=width, height=height, alpha=True)
    im.colorspace_settings.name = "Non-Color"
    im.alpha_mode = "CHANNEL_PACKED"
    im.pixels.foreach_set(np.ascontiguousarray(rgba, dtype=np.float32).ravel())
    im.filepath_raw = str(path)
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)


def read_png(path):
    im = bpy.data.images.load(str(path), check_existing=False)
    im.colorspace_settings.name = "Non-Color"
    im.alpha_mode = "CHANNEL_PACKED"
    pixels = np.empty(im.size[0] * im.size[1] * 4, np.float32)
    im.pixels.foreach_get(pixels)
    pixels = pixels.reshape(im.size[1], im.size[0], 4)
    bpy.data.images.remove(im)
    return pixels


def coast_field():
    # MapFile v1 stores width, depth, half-float count, then the coast grid.
    raw = zlib.decompress((DATA / "map.bytes").read_bytes(), -15)
    size = 1280 * 800
    start = raw.index(struct.pack("<iii", 1280, 800, size)) + 12
    return np.frombuffer(raw, "<f2", size, start).reshape(800, 1280).astype(np.float32)


def linear(*rgb):
    return ((np.array(rgb) / 255 + .055) / 1.055) ** 2.4


def mix(a, b, f):
    return a + (b - a) * f[..., None]


def sky(x, z, d, t):
    """Whole-map glint mask and drifting corner clouds from Water.shader."""
    noise = read_png(DATA / "noise.png")
    field = sample(noise, (x*.19-t*.0021)*256-.5, (z*.15+t*.0009)*256-.5)
    sparkle = .085 + .915*smooth(.25, .49, field[:,:,3]*.74 + field[:,:,0]*.26)
    r, g, b, a = np.moveaxis(field - .5, 2, 0)
    frame = smooth(1.02, 2.01, ((x-1.3)/10.67)**2 + ((z-.5)/7.72)**2)
    u = x - 1.3 - t*.011 + .103*g + .035*b
    v = (z-.5)*.77715 + t*.006 + .103*r + .035*b

    def puff(s, t, dx, dy):
        s, t = s%1-.5, t%1-.5
        dome = sat(1 - 4*(s*s + t*t))
        return dome*dome*(2-dome), (s*dx + t*dy)*dome

    bank, lb = puff(.72*u+.31*v, .72*v-.31*u, -.37, .93)
    middle, lm = puff(1.33*u, 1.33*v, -.707, .707)
    tuft, lt = puff(2.27*u-1.1*v, 2.27*v+1.1*u, -.945, .328)
    wisp, lw = puff(4.89*u+2.2*v, 4.89*v-2.2*u, -.35, .94)
    shape = .33*bank + .21*middle + .135*tuft + .086*wisp
    mass = frame + .42*a + .18*r + .12*g + .118*b + shape - .22
    light = (.213 + lb*1.44 + lm*1.16 + lt*.90 + lw*.61
             + .34*(mass-.55) + shape*.72 + .24*b + .125*r)
    cloud = mix(np.array([.172,.244,.375]), np.array([1,.984,.955]), smooth(.06,.935,light))
    cover = smooth(.125,.44,frame) * smooth(.84,2.04,d)
    opacity = .78*smooth(.435,.575,mass) + .22*smooth(.255,.55,mass)
    return sparkle, cloud, cover*opacity


def preview(tile, coast, shade, ppu, cx, cz, t=7.5, whole_map=False):
    y, x = np.indices((360, 1080), dtype=np.float32)
    dz = 1 / (ppu * np.sin(np.deg2rad(51)))
    x, z = (x - 539.5) / ppu + cx, (y - 179.5) * dz + cz
    d = 3 * sample(coast, (x+16)*40-.5, (z+10)*40-.5)
    direct = sample(shade, (x/24+.5)*shade.shape[1]-.5, (z/13.5+.5)*shade.shape[0]-.5)
    direct += (1-direct) * smooth(.1, .64, d)

    def layer(u, v, scale):
        # Approximate GPU trilinear filtering for the tilted orthographic view.
        lod = max(0, np.log2(N * dz * scale))
        def level(n):
            stride = 1 << n
            s = N // stride
            mip = tile.reshape(s, stride, s, stride, 4).mean((1, 3))
            return sample(mip, u*s-.5, v*s-.5)
        lo = int(lod)
        return np.moveaxis(level(lo)*(1-(lod-lo)) + level(lo+1)*(lod-lo), 2, 0)

    u, v = x*.98 + z*(.20+.011*x), z*.98 - x*(.20+.009*x)
    r, g, b, a = layer(u*.19+t*.004, v*.19-t*.008, .19)
    q, s, c, h = layer((x*.87-z*.49)*.32-t*.009, (z*.87+x*.49)*.32+t*.012, .32)
    height = a-.5 + .68*(h-.5)
    face = g-.5 + .64*(s-.5) + .32*(r-q)
    depth = d * (1 + .8*height)
    col = mix(linear(31,110,122), linear(15,73,105), smooth(.015,.15,depth))
    col = mix(col, linear(13,50,90), smooth(.08,.42,depth))
    col *= np.maximum(.44, 1 + .67*face + .79*height)[...,None]
    crest = b*sat(.43+1.7*(h-.5)) + c*sat(.30+1.45*(a-.5))
    sun = sat(crest + .45*face - .23)
    highlights = linear(158,199,235) * (.135*crest)[...,None] + np.array([.69,.78,.84]) * (sun**2)[...,None]
    if whole_map:
        sparkle, cloud, cover = sky(x, z, d, t)
        highlights *= sparkle[...,None]
    col += highlights
    col *= (.57+.43*direct)[...,None]

    lace = sat(b + c + .65*face + .35*abs(r-q))
    reach = d + .085*height + .034*(r-q)
    net = sat(1 - 5*abs(face - .58*height))
    wash = (1-smooth(.018,.081,reach)) * sat(.09 + lace*1.95 + .8*net + .66*height)
    phase = d*7.3 + t*.24 + .49*height + .15*(r-q)
    # Match fwidth over screen-space 2x2 pixel groups.
    du = np.repeat(abs(phase[:,1::2]-phase[:,::2]), 2, axis=1)
    dv = np.repeat(abs(phase[1::2]-phase[::2]), 2, axis=0)
    width = np.maximum(.092 + max(.048, dz*5), np.minimum(.34, du+dv))
    breaker = 1-smooth(.01,width,abs(phase%1-.5))
    foam = wash + breaker * smooth(.005,.27,lace) * (1-smooth(.035,.37,d)) * .85
    foam += (1-smooth(.025,.165,d)) * net * sat(1.4*lace+.15)
    # Southern trading sail, hull omitted.
    dx, dy = (x-1.5)/.7, (z+5.82)/.7
    aft = .345 - (.934*dx + .358*dy)
    side = abs(.934*dy - .358*dx)
    edge = side-.235*aft-.028-(height+.54*(r-q))*(.057+.095*aft)
    wake = 1-smooth(.008,.037+.046*sat(aft)+dz*.65,abs(edge))
    wake *= sat(.27+1.24*lace+.6*net+.56*height)
    wake += (1-smooth(.02,.14,side)) * smooth(.5,.76,aft) * (.06+.43*net*lace)
    wake *= (1-smooth(.34,1.16,aft)) * smooth(-.04,.14,aft)
    col = mix(col, linear(235,245,248)*(.65+.35*direct)[...,None], sat(foam+wake))
    open_water = (d>.65) & (wake==0)
    if whole_map:
        col = mix(col, cloud, cover)
        open_water &= cover == 0
    rgb = sat(1.055 * sat(col)**(1/2.4) - .055)
    sea = rgb[open_water]*255
    print(ppu, "mean", sea.mean(0).round(1), "percentiles", np.percentile(sea,[10,50,90,99,99.9],axis=0).round(1))
    rgb[d<.013] = [.23,.18,.16]
    return np.dstack((rgb, np.ones_like(d)))


if __name__ == "__main__":
    path = DATA / "waves.png"
    source = waves()
    write_png(path, source)
    tile = read_png(path)
    assert np.max(abs(source-tile)) < 1/255, "Check PNG data channels"
    coast = coast_field()
    shade = read_png(DATA / "shade.png")[:,:,0]
    far = preview(tile, coast, shade, 90, 6.0, -4.65, whole_map=True)
    close = preview(tile, coast, shade, 225, 1.8, -5.14)
    write_png(HERE / "waves-preview.png", np.vstack((close, far)))
