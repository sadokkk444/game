"""Makes the game's sounds and music from the free CC0 packs listed in README.md.

    python art/sound/build.py <packs folder> <output folder> [name ...]

The packs folder has one folder per page of opengameart.org, with the pack's files in it.
Needs numpy and soundfile. A sound is a list of layers; bell(), wood() and chord() are made here.
"""
import glob, os, sys
import numpy as np
import soundfile as sf

SR = 44100
rng = np.random.default_rng(106)
PACKS = ''


# ---- tools ----
def resample(x, n):
    """x stretched or squeezed to n samples (this also changes its pitch)."""
    m = len(x)
    X = np.fft.rfft(x)
    k = n // 2 + 1
    X = X[:k] if len(X) >= k else np.pad(X, (0, k - len(X)))
    return np.fft.irfft(X, n) * n / m


def band(x, lp=None, hp=None):
    n = len(x)
    pad = min(n, SR // 2)
    X = np.fft.rfft(np.pad(x, (0, pad)))
    f = np.fft.rfftfreq(n + pad, 1 / SR)
    g = np.ones(len(f))
    if lp: g /= np.sqrt(1 + (f / lp) ** 6)
    if hp: g *= (f / hp) ** 3 / np.sqrt(1 + (f / hp) ** 6)
    return np.fft.irfft(X * g, n + pad)[:n]


def fade(x, fi=.003, fo=.03):
    x = x.copy()
    a, b = min(int(fi * SR), len(x)), min(int(fo * SR), len(x))
    if a: x[:a] *= np.linspace(0, 1, a)
    if b: x[-b:] *= np.linspace(1, 0, b) ** 1.5
    return x


def load(name):
    """'pack-start/file-start' -> mono samples at 44.1 kHz."""
    pack, file = name.split('/')
    folder = pack if os.path.isdir(os.path.join(PACKS, pack)) else pack + '*'
    found = [f for f in sorted(glob.glob(os.path.join(PACKS, folder, '*' + file + '*')))
             if f.lower().endswith(('.ogg', '.wav', '.mp3'))]
    if len(found) != 1: raise SystemExit(f'{name}: {len(found)} files')
    x, sr = sf.read(found[0], always_2d=True)
    x = x.mean(1)
    return x if sr == SR else resample(x, int(len(x) * SR / sr))


def L(name, at=0., db=0., s=None, d=None, rate=1., rev=False, lp=None, hp=None, fi=.003, fo=.04):
    """A layer: a file (or samples), placed at `at` seconds. s, d: the part to take. rate: pitch and speed."""
    x = load(name) if isinstance(name, str) else name
    if s is None:                                   # drop the silence in front
        loud = np.where(np.abs(x) > .04 * np.abs(x).max())[0]
        x = x[max(0, loud[0] - 60):]
    else: x = x[int(s * SR):]
    if d: x = x[:int(d * SR)]
    if rate != 1: x = resample(x, int(len(x) / rate))
    if rev: x = x[::-1]
    if lp or hp: x = band(x, lp, hp)
    x = fade(x, fi, fo)
    return at, x / (np.abs(x).max() + 1e-9) * 10 ** (db / 20)


def bell(f, d=1.2, warm=1.):
    t = np.arange(int(d * SR)) / SR
    parts = [(.5, .35, .9), (1, 1, 1), (1.19, .28, .8), (2, .45, .55), (2.74, .22, .4), (3.76, .12 / warm, .28), (5.4, .06 / warm, .2)]
    return sum(a * np.sin(2 * np.pi * f * r * t) * np.exp(-t * 5 / (d * k)) for r, a, k in parts)


def wood(f, d=.45):
    t = np.arange(int(d * SR)) / SR
    return np.sin(2 * np.pi * f * t) * np.exp(-t * 11) + .3 * np.sin(2 * np.pi * f * 3.93 * t) * np.exp(-t * 38)


def chord(fs, d, attack=.25, lp=1400):
    t = np.arange(int(d * SR)) / SR
    x = sum(np.sin(2 * np.pi * f * det * k * t + rng.uniform(0, 6)) / k for f in fs for det in (.997, 1, 1.0035) for k in range(1, 9))
    return fade(band(x, lp), attack, d * .55)


def room(x, size=.5, wet=.2):
    n = int(size * SR)
    ir = rng.standard_normal(n) * np.exp(-np.arange(n) / n * 6.5)
    ir = band(ir, 4500, 180)
    m = len(x) + n
    w = np.fft.irfft(np.fft.rfft(x, m) * np.fft.rfft(ir, m), m)
    return np.pad(x, (0, n)) + w / (np.abs(w).max() + 1e-9) * np.abs(x).max() * wet


def phone(x):
    """Small phone speakers can't play very low notes: add the overtones of the low part, so the ear still finds it."""
    low = band(x, 260)
    top = np.abs(low).max() + 1e-9
    extra = band(np.tanh(low / top * 5) + .5 * np.abs(low / top), 1500, 260)
    return x + extra / (np.abs(extra).max() + 1e-9) * top * .55


DRUM = 'horde/horde'            # one hit of the war drums
RPG, K1, K2, KM, BR, KN, IF, AR = '80-cc0/', '100-cc0-sfx/', '100-cc0-sfx-2/', '100-cc0-metal/', '75-cc0/', '50-rpg/', 'interface/', 'rpg-sound/'
drum = lambda at=0, db=0, d=.8, rate=.85: L(DRUM, at, db, s=3.95, d=d, rate=rate, lp=1500, fo=d * .6)
horn = lambda at=0, db=0, d=2., rate=1., s=0.: L('their/theircoming3', at, db, s=s, d=d, rate=rate, lp=2200, fi=.03, fo=d * .5)
step = lambda at, db=0: [L(KN + f'footstep0{rng.integers(0, 10)}', max(0, at + rng.uniform(0, .05)), db - rng.uniform(0, 6), rate=rng.uniform(.8, 1.1)) for _ in range(6)]


# ---- the sounds: name -> (longest length, loudness, room size, room amount, layers) ----
# loudness: 1 quiet (buttons), 2 normal, 3 loud (big moments)
def recipes():
    return {
    'ui-tap': (.12, 1, 0, 0, [L(KM + 'wood_hit_07', rate=1.3)]),
    'ui-confirm': (.5, 2, .2, .1, [L(KM + 'wood_hammer_02', rate=.8), L(K1 + 'metal_03', .005, -8)]),
    'ui-back': (.12, 1, 0, 0, [L(KM + 'wood_hit_09')]),
    'ui-error': (.3, 1, 0, 0, [L(BR + 'wood_hit_03', rate=1.1, hp=150), L(BR + 'wood_hit_03', .11, -2, rate=.95, hp=150)]),
    'ui-notice': (.7, 1, .3, .1, [L(bell(523, .7, 2))]),
    'room-join': (1.1, 2, .3, .12, [L(KN + 'doorOpen_1'), L(KN + 'footstep03', .72, -4)]),
    'hero-pick': (1.0, 2, .5, .2, [L(AR + 'sword-unsheathe.'), L(bell(1318, .9), .22, -14)]),
    'chat': (.35, 1, 0, 0, [L('10-book/flip.8')]),
    'match-start': (3.0, 3, 1.2, .3, [horn(0, 0, 2.4), drum(1.0, 1, 1.2, .75)]),
    'question-show': (.7, 1, 0, 0, [L('10-book/flip.7')]),
    'answer-lock': (.35, 2, .15, .08, [L(KN + 'bookPlace1', rate=.85), L(KM + 'wood_hammer_01', .01, -7)]),
    'timer-tick': (.1, 1, 0, 0, [L('clock/Timetick')]),
    'time-up': (1.2, 2, .6, .15, [L(K1 + 'gong_02', rate=.7)]),
    'answer-right': (1.1, 2, .5, .15, [L(bell(784, .6), 0, -3), L(bell(988, .6), .11, -2), L(bell(1175, .9), .22)]),
    'answer-wrong': (.65, 2, .25, .1, [L(wood(233)), L(wood(175), .2)]),
    'your-turn': (.9, 2, .5, .2, [L('85-short/PIZZA10')]),
    'land-tap': (.15, 1, 0, 0, [L(RPG + 'item_stone_01', rate=1.2, d=.12)]),
    'land-taken': (.95, 2, .2, .1, [L(BR + 'wood_hit_03', rate=.75), L(KN + 'cloth1', .2, -4, hp=150), L(KN + 'cloth3', .5, -8, hp=150)]),
    'capital-reveal': (2.6, 3, 1., .25, [L(KN + 'creak2', 0, -4, rate=.6), L(RPG + 'chain_03', .1, -13, rate=.6), L('iron-door/iron', .85, -3, rate=.6), *[drum(1.05 + i * .11, -12 + i * 1.4, .3, 1.) for i in range(8)], drum(1.95, 0, .9, .75)]),
    'planning-start': (1.5, 2, .8, .2, [L(RPG + 'book_03'), horn(.35, -11, 1.3)]),
    'order-army': (.85, 2, .2, .1, [*[x for i in range(4) for x in step(i * .17)], L(AR + 'chainmail1', .02, -9), L(AR + 'chainmail2', .32, -10)]),
    'order-recruit': (.45, 2, .25, .12, [L(BR + 'wood_hit_02'), L(KM + 'metal_hit_02', 0, -8)]),
    'order-build': (.75, 2, .25, .12, [L(KM + 'hammer_03', rate=.75), L(K2 + 'stones_02', .02, -9), L(KM + 'hammer_04', .32, -1, rate=.72), L(K2 + 'stones_01', .34, -9)]),
    'order-spell': (.95, 2, .7, .3, [L('magic-spell/magical_7', 0, 0, d=.9, fi=.1, fo=.3)]),
    'orders-reveal': (2.0, 3, 1.4, .35, [drum(0, 0, 1.3, .65), horn(.3, -12, 1.6, .9)]),
    'march': (3.0, 2, 0, 0, [*[x for i in range(6) for x in step(i * .5)], *[L(AR + 'chainmail1', i * .5 + .03, -13 - i % 3) for i in range(6)], *[drum(i, -7, .7, .7) for i in range(3)]]),
    'battle': (2.7, 3, .5, .12, [*[L('20-sword/clash.' + str(1 + i % 10) + '.', t, -rng.uniform(0, 7), rate=rng.uniform(.7, 1.)) for i, t in enumerate((0, .16, .33, .45, .7, .86, 1.0, 1.24, 1.4, 1.62, 1.8, 2.02))],
        *[L(BR + 'wood_hit_03', t, -5, rate=.9) for t in (.08, .55, .95, 1.5, 1.9)], L('crowd/crowd', 0, -8, s=6, d=2.6, hp=200, fi=.05, fo=.7), L(AR + 'chainmail2', .3, -12), L(AR + 'chainmail1', 1.3, -12)]),
    'battle-won': (1.7, 2, .8, .15, [L('medieval-victory/victory', 0, 0, s=0, d=1.6, fo=.7)]),
    'battle-lost': (1.9, 2, .8, .15, [L('medieval-defeat/defeat', 0, 0, s=0, d=1.8, fo=.8)]),
    'land-captured': (1.4, 2, .4, .15, [L(BR + 'rock_breaking_02'), L(RPG + 'stones_03', .15, -2, rate=.8), L(K1 + 'slam_03', .25, -4, rate=.7), L(KN + 'cloth1', .75, -5, hp=150)]),
    'capital-fell': (3.4, 3, 1.2, .3, [L(K2 + 'thunder_01', 0, -3, s=.8, d=2.4, fo=1.2), *[L(BR + f, t, db, rate=.6) for f, t, db in (('rock_breaking_02', 0, 0), ('rock_falling_01', .3, -1), ('rock_falling_03', .6, -2), ('bfh1_falling_04', .8, -3), ('rock_falling_09', 1.1, -4))], drum(.45, 0, 1., .6), L(bell(98, 2.6, 2), 1.0, -3)]),
    'region-done': (2.3, 3, 1.4, .35, [L(chord((262, 330, 392, 523), 1.9), 0, -6), *[L(bell(f, .9), i * .1, -5) for i, f in enumerate((523, 659, 784, 1047))]]),
    'hero-wounded': (1.3, 2, .4, .15, [L(KN + 'dropLeather', 0, 0, rate=.7), L(AR + 'chainmail2', .03, -4, rate=.8), L(KM + 'metal_falling_01', .3, -6, s=.1, d=.95, rate=.85)]),
    'traitor': (1.6, 2, .8, .25, [L(AR + 'sword-unsheathe5'), L(chord((55, 58.3, 110), 1.4, .06, 700), .2, -1)]),
    'pact-signed': (1.4, 2, .5, .15, [L(KM + 'wood_hammer_02', 0, 0, rate=.8), L(KM + 'wood_hammer_02', .28, 0, rate=.75), L(chord((196, 247, 294), 1.1, .15), .3, -7)]),
    'rebel': (1.8, 2, .8, .2, [L(KN + 'clothBelt.', 0, -2, rate=.8), L('10-book/flip.6', .1, -3, rate=.7), drum(.8, 0, 1., .65)]),
    'coins': (.7, 2, 0, 0, [L(AR + 'inventory_coin.', 0, 0, rate=.85, lp=9000)]),
    'great-war': (4.6, 3, 1.6, .35, [horn(0, 0, 3., .8), horn(.5, -2, 3., 1.), horn(1.1, -2, 3., .6), drum(1.9, 2, 1.4, .6), L(K2 + 'thunder_01', 2.0, -4, s=.8, d=2.4, fo=1.6)]),
    'spell-veyra': (1.8, 2, 1.2, .4, [L('magic-spell/magical_7', 0, 0, rate=1.1), *[L(bell(f, .7), .2 + i * .13, -9) for i, f in enumerate((2093, 1760, 2349, 2637))]]),
    'spell-korrik': (1.6, 2, .7, .2, [drum(0, 0, .8, .75), *step(.5, 0), *step(.52, 0), L(AR + 'chainmail1', .52, -5), drum(.52, -3, .6, .9), L(BR + 'metal_hit_04', .54, -8)]),
    'spell-draxen': (1.4, 2, .6, .2, [L(K2 + 'stones_03', 0, -6, rate=.55), L(KN + 'dropLeather', .1, -12, rate=.6), L(KM + 'wood_slam_02', .72, 0, rate=.8), L(RPG + 'item_stone_01', .72, -4, rate=.7)]),
    'spell-brakka': (1.8, 2, 1., .25, [L(chord((82, 123, 165), 1.3, .7, 900), 0, -4), L(K1 + 'gong_01', .85, -1, rate=.75), L(BR + 'metal_hit_05', .85, -4, rate=.8)]),
    'spell-tivor': (1.8, 2, .5, .15, [*[L(K1 + 'machine_01', i * .13, -9 + i, d=.16, rate=.7 + i * .12) for i in range(6)], L(K1 + 'slam_03', .85, 0, rate=.7), L(KM + 'metal_slam_01', .85, -2), L(BR + 'rock_breaking_02', .88, -2, rate=.8), L(RPG + 'stones_03', .95, -5, rate=.8)]),
    'spell-mirell': (1.9, 2, 1., .3, [L(RPG + 'stones_03', 0, -3, rate=.6, rev=True, hp=400), L(K2 + 'air_01', 0, -8, d=1.1, rev=True, fi=.5), *[L(bell(f, .8), 1.0 + i * .1, -6) for i, f in enumerate((880, 1109, 1319))]]),
    }


def mix(name, r):
    length, loud, size, wet, layers = r
    n = int(length * SR)
    x = np.zeros(max(n, max(int(at * SR) + len(l) for at, l in layers)))
    for at, l in layers: x[int(at * SR):int(at * SR) + len(l)] += l
    if name == 'march':                             # a loop: what goes past the end comes back at the start
        tail = x[n:]; x = x[:n]; x[:len(tail)] += tail[:n]
    else:
        if size: x = room(x, size, wet)
        x = fade(x[:n], .001, min(.35, length * .3))
    x = band(phone(x) if loud > 1 else x, hp=60)
    return level(x[:, None], {1: -25, 2: -19, 3: -15}[loud], loop=name == 'march')


def level(x, target, top=-1.5, loop=False):
    """Same loudness for sounds of the same group: the loudest 0.1 s is brought to target, soft-limited at the top."""
    h = SR // 10
    p = np.convolve((x ** 2).mean(1), np.ones(h) / h, 'same')
    x = x * 10 ** (target / 20) / np.sqrt(p.max())
    t = 10 ** (top / 20)
    k = .7 * t
    a = np.abs(x)
    return np.where(a > k, np.sign(x) * (k + (t - k) * np.tanh((a - k) / (t - k))), x)


# ---- the music: name -> (file, earliest start, wanted length, loudness, loop?) ----
MUSIC = {
    'music-home': ('fantasy-orch/Fantasy', .3, 125, -23, True),
    'music-question': ('153572/war_horns', 1.5, 15, -27, True),
    'music-planning': ('war-theme/war_theme', 0, 90, -23, True),
    'music-battle': ('battle-theme/battle', .3, None, -19, True),
    'music-great-war': ('determined/determined', 0, None, -18, True),
    'music-victory': ('medieval-victory/victory', 0, 32, -18, False),
    'music-defeat': ('medieval-defeat/defeat', 0, 34, -18, False),
}


def music(name):
    file, start, length, loud, loop = MUSIC[name]
    pack, f = file.split('/')
    path = [p for p in glob.glob(os.path.join(PACKS, pack + '*', f + '*')) if p.lower().endswith(('.ogg', '.wav', '.mp3'))]
    x, sr = sf.read(path[0], always_2d=True)
    assert sr == SR and len(path) == 1 and x.shape[1] == 2, (name, sr, x.shape, path)
    a = int(start * SR)
    score = 1.
    if length is None:                              # the whole track: a ready loop, or one with a real ending
        x = x[a:np.where(np.abs(x).max(1) > .004)[0][-1] + 1].copy()
    elif loop:                                      # cut between two places that sound the same
        h = 4096
        m = x.mean(1)
        fr = m[:len(m) // h * h].reshape(-1, h) * np.hanning(h)
        S = np.log1p(np.abs(np.fft.rfft(fr, axis=1))[:, 3:300])
        S -= S.mean(0)
        S /= np.linalg.norm(S, axis=1, keepdims=True) + 1e-9
        w, fps, best = 32, SR / h, (-1, 0, 0)       # compares 3 seconds
        first, last = int(start * fps), len(S) - w - 2
        for lag in range(int(length * .7 * fps), int(length * 1.3 * fps)):
            if last - lag <= first: break
            sim = (S[first:last - lag + w] * S[first + lag:last + w]).sum(1)
            c = np.convolve(sim, np.ones(w) / w, 'valid')
            k = int(np.argmax(c))
            if c[k] > best[0]: best = (c[k], first + k, lag)
        score, i, lag = best
        a, b = i * h, (i + lag) * h
        r, q = m[a:a + 2 * SR], m[max(0, b - h):b + 2 * SR + h]
        nf = len(q) + len(r)
        c = np.fft.irfft(np.fft.rfft(q, nf) * np.conj(np.fft.rfft(r, nf)), nf)[:2 * h]
        b = max(0, b - h) + int(np.argmax(c))
        n = int(.4 * SR)
        y = x[a:b].copy()
        g = np.linspace(0, 1, n)[:, None]
        y[:n] = x[a:a + n] * np.sqrt(g) + x[b:b + n] * np.sqrt(1 - g)
        x = y
    else:
        x = x[a:a + int(length * SR)].copy()
        n = int(3 * SR)
        x[-n:] *= (np.linspace(1, 0, n) ** 1.5)[:, None]
    x = x * 10 ** (loud / 20) / np.sqrt((x ** 2).mean())
    return np.clip(x, -.97, .97), score


def save(x, path):
    with sf.SoundFile(path, 'w', SR, x.shape[1], format='OGG', subtype='VORBIS', compression_level=.6) as f:
        for i in range(0, len(x), 8192): f.write(x[i:i + 8192])


def main():
    global PACKS
    PACKS, out, only = sys.argv[1], sys.argv[2], sys.argv[3:]
    os.makedirs(out, exist_ok=True)
    for name, r in recipes().items():
        if only and name not in only: continue
        x = mix(name, r)
        save(x, os.path.join(out, name + '.ogg'))
        print(f'{name:16} {len(x) / SR:5.2f} s')
    for name in MUSIC:
        if only and name not in only: continue
        x, score = music(name)
        save(x, os.path.join(out, name + '.ogg'))
        print(f'{name:16} {len(x) / SR:5.1f} s  loop match {score:.2f}')


if __name__ == '__main__': main()
