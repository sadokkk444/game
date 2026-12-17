"""Draw the plan: mode 'borders' (for the image tool), 'names' (to check) or 'terrain' (colours by terrain)."""
import json, sys
import numpy as np
from scipy import ndimage
from PIL import Image, ImageDraw, ImageFont

D, MODE = sys.argv[1], sys.argv[2]
plan = json.load(open(f'{D}/plan.json', encoding='utf-8'))
labels = np.load(f'{D}/labels.npy')
H, W = labels.shape
S = 2  # draw at 1920x1080
lab = np.kron(labels, np.ones((S, S), int))
lands = plan['lands']

TCOL = {'plains': (190, 205, 120), 'coast': (225, 210, 150), 'forest': (85, 140, 80), 'mountains': (150, 135, 120),
        'snow': (235, 240, 245), 'desert': (230, 195, 120), 'swamp': (110, 130, 100)}
img = np.zeros(lab.shape + (3,), np.uint8); img[:] = (255, 255, 255)
land = lab >= 0
if MODE == 'terrain':
    for l in lands: img[lab == l['n']] = TCOL[l['terrain']]
    img[~land] = (170, 200, 225)
else:
    img[land] = (242, 242, 242)
# land borders (thin) and region borders (thick, names mode only)
edge = np.zeros(lab.shape, bool)
edge[:, 1:] |= lab[:, 1:] != lab[:, :-1]; edge[1:, :] |= lab[1:, :] != lab[:-1, :]
edge &= ndimage.binary_dilation(land)
img[ndimage.binary_dilation(edge, iterations=1)] = (0, 0, 0)
if MODE != 'borders':
    reg = np.where(lab >= 0, np.array([l['region'] for l in lands])[np.clip(lab, 0, None)], -1)
    redge = np.zeros(lab.shape, bool)
    redge[:, 1:] |= (reg[:, 1:] != reg[:, :-1]) & (reg[:, 1:] >= 0) & (reg[:, :-1] >= 0)
    redge[1:, :] |= (reg[1:, :] != reg[:-1, :]) & (reg[1:, :] >= 0) & (reg[:-1, :] >= 0)
    img[ndimage.binary_dilation(redge, iterations=3)] = (180, 0, 0)
im = Image.fromarray(img)
if MODE != 'borders':
    dr = ImageDraw.Draw(im)
    try: f = ImageFont.truetype('arialbd.ttf', 17); fs = ImageFont.truetype('arial.ttf', 13)
    except OSError: f = fs = ImageFont.load_default()
    for l in lands:
        x, y = l['x'] * S, l['y'] * S
        name = l.get('name', {}).get('en', str(l['n']))
        dr.text((x, y - 9), name, fill=(0, 0, 0), font=f, anchor='mm')
        dr.text((x, y + 10), f"{l['terrain']} · {l['value']}", fill=(60, 60, 60), font=fs, anchor='mm')
im.save(f'{D}/fantasy-{MODE}.png')
print('saved', MODE)
