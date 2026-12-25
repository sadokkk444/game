"""Cuts figures out of a picture with a plain green background (art/battle/infantry.webp, made by Yusf)."""
import numpy as np
from PIL import Image, ImageDraw, ImageFilter


def key(path):
    """The picture without its green: an RGBA array, 0 to 255."""
    a = np.asarray(Image.open(path).convert('RGB')).astype(float)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    green = g - np.maximum(r, b)
    alpha = 1 - np.clip((green - 14) / 190, 0, 1)
    alpha = np.clip((alpha - .12) / .8, 0, 1)
    rgb = (a - np.array([0, 249, 0.]) * (1 - alpha[..., None])) / np.maximum(alpha[..., None], .2)
    rgb[..., 1] = np.minimum(rgb[..., 1], np.maximum(rgb[..., 0], rgb[..., 2]))          # no green light left on the edges
    return np.dstack([np.clip(rgb, 0, 255), alpha * 255])


def area(shape, polygon):
    m = Image.new('L', (shape[1], shape[0])); ImageDraw.Draw(m).polygon(polygon, fill=255)
    return np.asarray(m.filter(ImageFilter.GaussianBlur(1.2))) / 255.


def other_legs(a, box, legs, keep, legs2, move):
    """The figure in box with another figure's legs: `legs` goes (but not `keep`, the spear before them), `legs2` comes, moved by `move`."""
    x0, y0, x1, y1 = box
    top = a[y0:y1, x0:x1].copy(); top[..., 3] *= 1 - (area(a.shape, legs) * (1 - area(a.shape, keep)))[y0:y1, x0:x1]
    low = a.copy(); low[..., 3] *= area(a.shape, legs2)
    dx, dy = move
    low = np.roll(low, (dy, dx), (0, 1))[y0:y1, x0:x1]
    return Image.alpha_composite(Image.fromarray(low.astype('uint8')), Image.fromarray(top.astype('uint8')))
