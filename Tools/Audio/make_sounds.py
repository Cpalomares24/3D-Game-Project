"""Makes the game's sound effects from scratch (no samples, so nothing to credit).

Run from the project folder:  python3 Tools/Audio/make_sounds.py
Needs numpy. Writes WAV files into Assets/Audio/SFX. Same output every time.
"""
import math, os, wave, zlib
import numpy as np

SR = 44100
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Audio", "SFX")
rng = np.random.default_rng(1)


# ---------- building blocks ----------
def t_(d): return np.arange(int(d * SR)) / SR
def noise(d): return rng.uniform(-1, 1, int(d * SR))
def curve(d, *pts):
    """Smooth line through (time, value) points."""
    return np.interp(t_(d), [p[0] for p in pts], [p[1] for p in pts])
def decay(d, tau, attack=0.002):
    t = t_(d)
    end = np.clip((d - t) / (d * .3), 0, 1)      # reach silence, so nothing clicks
    return np.minimum(t / attack, 1) * np.exp(-t / tau) * end
def osc(freq, d, shape="sine"):
    f = np.broadcast_to(np.asarray(freq, float), (int(d * SR),))
    ph = np.cumsum(f) / SR
    if shape == "sine": return np.sin(2 * np.pi * ph)
    if shape == "saw": return 2 * (ph % 1) - 1
    return np.tanh(4 * np.sin(2 * np.pi * ph))      # soft square
def filt(x, cutoff, q=0.8, kind="low"):
    """Filter whose cutoff can move over time."""
    c = np.broadcast_to(np.asarray(cutoff, float), x.shape)
    g = np.tan(np.pi * np.clip(c, 20, 18000) / SR).tolist()
    k, a, b, out = 1 / q, 0.0, 0.0, [0.0] * len(x)
    for i, (v, gi) in enumerate(zip(x.tolist(), g)):
        h = (v - (k + gi) * a - b) / (1 + gi * (gi + k))
        bp = gi * h + a; a = gi * h + bp
        lp = gi * bp + b; b = gi * bp + lp
        out[i] = lp if kind == "low" else bp * k if kind == "band" else h
    return np.array(out)
def mix(d, *parts):
    """Each part is (sound, start time, volume)."""
    out = np.zeros(int(d * SR))
    for s, at, vol in parts:
        i = int(at * SR); n = min(len(s), len(out) - i)
        if n > 0: out[i:i + n] += s[:n] * vol
    return out
def space(x, size=0.25, wet=0.25):
    """Cheap room echo."""
    ir = noise(size) * np.exp(-t_(size) / (size / 5)); ir[0] = 0
    n = len(x) + len(ir)
    r = np.fft.irfft(np.fft.rfft(x, n) * np.fft.rfft(ir, n), n)[:len(x)]
    return x + r / (np.abs(r).max() + 1e-9) * np.abs(x).max() * wet
def thump(d, f0, f1, tau):
    """Deep hit, with overtones so small speakers can still play it."""
    f = f1 + (f0 - f1) * np.exp(-t_(d) / 0.03)
    return (.6 * osc(f, d) + .4 * np.tanh(3 * osc(f * 2, d)) + .25 * np.tanh(4 * osc(f * 4, d)) * decay(d, tau * .5)) * decay(d, tau)
def ring(d, freqs, tau):
    return sum(osc(f, d) * decay(d, tau / (1 + i * .5), .001) / (1 + i * .6) for i, f in enumerate(freqs))
def whoosh(d, lo, hi, q=1.5, peak=.45):
    f = curve(d, (0, lo), (d * peak, hi), (d, lo * .8))
    return filt(noise(d), f, q, "band") * np.sin(np.pi * np.clip(t_(d) / d, 0, 1) ** (math.log(.5) / math.log(peak))) ** 2
def crackle(d, rate, tau=.002):
    out = np.zeros(int(d * SR))
    for _ in range(int(rate * d)):
        n = int(rng.uniform(.5, 3) * tau * SR) + 8; i = rng.integers(0, max(1, len(out) - n))
        out[i:i + n] += rng.uniform(-1, 1, n) * np.exp(-np.arange(n) / (n / 4)) * rng.uniform(.2, 1)
    return out
def loopable(x, fade=.25):
    """Blend the end into the start so it repeats without a click."""
    n = int(fade * SR); r = np.sqrt(np.linspace(0, 1, n)); y = x[:-n].copy()
    y[:n] = y[:n] * r + x[-n:] * r[::-1]
    return y


# ---------- saving ----------
made = []
def save(name, x, peak=.85, loop=False):
    x = x - x.mean()
    if not loop:
        n = int(.004 * SR); x[:n // 4] *= np.linspace(0, 1, n // 4)
        m = min(len(x) // 5, int(.06 * SR)); x[-m:] *= np.linspace(1, 0, m) ** 2
    x = x / np.abs(x).max() * peak
    path = os.path.join(OUT, name + ".wav"); os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype("<i2").tobytes())
    made.append(name)
def versions(name, n, make, **kw):
    for i in range(n): sound(f"{name}_{i + 1}", lambda: make(2 ** (rng.uniform(-2, 2) / 12)), **kw)
def sound(name, make, **kw):
    global rng
    rng = np.random.default_rng(zlib.crc32(name.encode()))
    save(name, make(), **kw)


# ---------- player ----------
def bow_draw():
    d = .8
    creak = np.zeros(int(d * SR)); t = 0.05
    while t < .72:
        creak += mix(d, (filt(noise(.012), rng.uniform(700, 1400), 6, "band") * decay(.012, .004), t, rng.uniform(.4, 1)))
        t += rng.uniform(.012, .035) * (1.2 - t)
    return creak * 2 + filt(noise(d), curve(d, (0, 300), (d, 900)), 2, "band") * curve(d, (0, 0), (.6, .25), (d, 0))
def bow_release(p):
    d = .45
    twang = filt(osc(np.array(150 * p) * (1 + .06 * np.exp(-t_(d) / .03)), d, "saw"), curve(d, (0, 3500), (.15, 500), (d, 250)), 1.5) * decay(d, .07)
    return mix(d, (twang, 0, .8), (filt(noise(.02), 2500, 1, "band") * decay(.02, .005), 0, 1), (whoosh(.28, 900, 3200 * p, 1.2, .25), .01, .8))
def arrow_hit(p):
    d = .35
    return mix(d, (thump(.25, 260 * p, 95 * p, .05), 0, 1), (filt(noise(.06), 1800 * p, 1, "band") * decay(.06, .012), 0, 1.2),
               (osc(230 * p + 12 * np.sin(2 * np.pi * 34 * t_(.3)), .3) * decay(.3, .06), .02, .35))
def player_dash(): return mix(.45, (whoosh(.42, 350, 2400, 1.1, .3), 0, 1), (thump(.2, 140, 60, .05), 0, .35))
def player_hurt(p):
    d = .4; v = osc(curve(d, (0, 190 * p), (.06, 230 * p), (d, 105 * p)), d, "saw")
    body = filt(v, 620, 5, "band") + .7 * filt(v, 1150, 6, "band") + .2 * filt(noise(d), 1500, 1, "band")
    return mix(d, (body / np.abs(body).max() * decay(d, .13, .012), .01, 1), (thump(.2, 170, 60, .04), 0, .35))


# ---------- skeleton and whelp ----------
def bone(p=1.):
    f = rng.uniform(750, 1900) * p
    return mix(.12, (ring(.12, [f, f * 2.32, f * 3.9], .018), 0, 1), (filt(noise(.01), 3500, 1, "band") * decay(.01, .002), 0, .8))
def bone_rattle(p):
    return space(mix(.55, *[(bone(p), .02 + i * .055 + rng.uniform(0, .03), rng.uniform(.4, 1)) for i in range(8)]), .2, .15)
def skeleton_death():
    n = 24; d = 1.5
    return space(mix(d, (thump(.3, 150, 60, .07), .28, .7), *[(bone(1 - .25 * i / n), 1.15 * (i / n) ** .8 + rng.uniform(0, .04), rng.uniform(.4, 1) * (1 - .4 * i / n)) for i in range(n)]), .3, .2)
def sword_swing(p): return mix(.4, (whoosh(.36, 500 * p, 2900 * p, 2.2, .5), 0, 1), (whoosh(.3, 1800, 6000 * p, 2, .5), .04, .25))
def sword_hit(p):
    return mix(.4, (thump(.3, 220 * p, 70, .06), 0, 1), (filt(noise(.09), curve(.09, (0, 4000), (.09, 700)), .8) * decay(.09, .02), 0, 1), (bone(p), .01, .5))
def whelp_bite(p):
    snap = filt(noise(.04), 2200 * p, 1, "band") * decay(.04, .008)
    return mix(.35, (whoosh(.14, 500, 1700, 1.5, .7), 0, .4), (snap, .12, 1.5), (bone(1.2 * p), .12, .6), (bone(1.5 * p), .135, .4), (thump(.15, 200, 90, .03), .12, .6))
def whelp_screech(p):
    d = .65; t = t_(d); f = curve(d, (0, 520 * p), (.08, 980 * p), (.3, 860 * p), (d, 420 * p)) * (1 + .05 * np.sin(2 * np.pi * 31 * t))
    v = np.tanh(2 * osc(f, d, "saw") * (1 + .6 * np.sin(2 * np.pi * 63 * t))) + .5 * noise(d)
    return space((filt(v, 1700 * p, 3, "band") + .6 * filt(v, 3300, 4, "band")) * curve(d, (0, 0), (.03, 1), (.35, .8), (d, 0)), .25, .2)


# ---------- dragon ----------
def fire(d):
    """Roaring flame: rumble, hiss and crackle."""
    flutter = 1 + .5 * filt(noise(d), 14, .7) / .03
    return filt(noise(d), 260, .7) * 2.2 * np.clip(flutter, .3, 1.8) + filt(noise(d), 1400, .6, "band") * .55 * np.clip(flutter, .5, 1.5) + filt(crackle(d, 60), 2500, .7, "band") * .7
def dragon_bite():
    g = osc(curve(.5, (0, 70), (.5, 48)), .5, "saw") * (1 + .7 * osc(27, .5)); g = filt(g, 420, 1.5) * curve(.5, (0, 0), (.1, 1), (.5, 0))
    return space(mix(.9, (g, 0, .6), (whoosh(.3, 200, 900, 1.2, .8), .1, .5), (thump(.35, 190, 45, .09), .36, 1.2), (filt(noise(.08), 1500, 1, "band") * decay(.08, .015), .36, 1.6), (bone(.5), .365, .6)), .35, .2)
def dragon_tail(): return space(mix(1., (whoosh(.8, 110, 750, 1.1, .55), 0, 1.2), (whoosh(.6, 400, 1800, 1.4, .55), .12, .35)), .3, .15)
def dragon_fire_charge():
    d = 1.4; up = curve(d, (0, 0), (1.25, 1), (d, .8))
    return (filt(noise(d), curve(d, (0, 250), (d, 1700)), 2, "band") * 1.2 + osc(curve(d, (0, 45), (d, 95)), d, "saw") * .16 * (1 + .6 * osc(curve(d, (0, 9), (d, 26)), d))) * up ** 1.5 + crackle(d, 50) * .25 * up
def fireball(): return mix(.75, (filt(noise(.7), curve(.7, (0, 2800), (.12, 1100), (.7, 260)), .8) * decay(.7, .17, .015), 0, 1.4), (thump(.4, 170, 50, .09), 0, .8), (filt(crackle(.7, 70), 2400, .7, "band") * decay(.7, .25), .02, .5))
def explosion():
    d = 1.8
    return np.tanh(1.8 * space(mix(d, (thump(1., 150, 34, .28), 0, 1.3), (filt(noise(d), curve(d, (0, 6000), (.1, 1300), (.5, 420), (d, 120)), .7) * decay(d, .36), 0, 1.5), (filt(crackle(1.5, 45, .004), 1800, .7, "band") * decay(1.5, .5), .1, .5)), .6, .3))
def wing_flap(p): return mix(.6, (whoosh(.5, 90, 480 * p, .9, .45), 0, 1.4), (filt(noise(.15), 700 * p, 1, "band") * decay(.15, .03, .01), .2, .35), (thump(.3, 90, 42, .08), .18, .5))
def dragon_land(): return space(mix(1.4, (thump(.8, 120, 36, .2), 0, 1.1), (filt(noise(.9), curve(.9, (0, 2600), (.9, 250)), .7) * decay(.9, .16), 0, 1.7), *[(filt(noise(.05), rng.uniform(500, 1500), 2, "band") * decay(.05, .01), rng.uniform(.1, .8), rng.uniform(.2, .6)) for _ in range(14)]), .5, .25)
def acid_sizzle():
    d = 2.3; bub = np.zeros(int(d * SR))
    for _ in range(26):
        f = rng.uniform(300, 900); bub += mix(d, (osc(curve(.07, (0, f), (.07, f * 1.9)), .07) * decay(.07, .02, .005), rng.uniform(0, d - .08), rng.uniform(.2, .7)))
    return loopable(filt(noise(d), 5200, .7, "band") * .5 + filt(crackle(d, 150), 3800, .7, "band") * .8 + bub * .35, .3)


# ---------- Sentinel (machine boss) ----------
METAL = [1, 1.47, 2.09, 2.56, 3.39, 4.1]
def sentinel_awaken():
    d = 2.; f = curve(d, (0, 35), (1.6, 110), (d, 112)); env = curve(d, (0, 0), (.4, .6), (1.7, 1), (d, 0))
    hum = filt(osc(f, d, "saw") + osc(f * 1.503, d, "saw"), curve(d, (0, 200), (1.6, 2200), (d, 1200)), 2) * env
    return space(mix(d, (hum, 0, .6), (osc(f * 8, d) * env ** 3, 0, .15), (ring(.5, [310 * m for m in METAL], .12), .25, .4), (ring(.5, [240 * m for m in METAL], .14), .9, .5)), .4, .2)
def sentinel_slam(): return np.tanh(1.5 * space(mix(1.3, (thump(.9, 160, 38, .2), 0, 1.), (ring(1.2, [196 * m for m in METAL], .3), 0, .6), (filt(noise(.6), curve(.6, (0, 6000), (.6, 400)), .7) * decay(.6, .12), 0, 1.6)), .5, .3))
def sentinel_charge_windup():
    d = .9; f = curve(d, (0, 90), (d, 520))
    return (filt(osc(f, d, "saw"), f * 4, 2) * .5 + osc(f * 3, d) * .2 + filt(noise(d), f * 5, 2, "band") * .4) * curve(d, (0, 0), (.8, 1), (d, .7)) * (1 + .35 * osc(curve(d, (0, 10), (d, 40)), d))
def sentinel_charge(): return mix(.9, (whoosh(.85, 160, 1300, 1, .3), 0, 1.3), (filt(osc(curve(.85, (0, 210), (.85, 75)), .85, "saw"), 900, 1.5) * decay(.85, .35, .02), 0, .5), (thump(.4, 170, 45, .1), 0, .9))
def sentinel_shoot(p): return space(mix(.45, (filt(osc(120 * p + 1700 * p * np.exp(-t_(.4) / .05), .4, "square"), curve(.4, (0, 7000), (.4, 700)), 1) * decay(.4, .08), 0, .9), (filt(noise(.06), 3000, 1, "band") * decay(.06, .012), 0, .9), (thump(.25, 190, 60, .05), 0, .8)), .25, .15)
def sentinel_phase(): return space(mix(1.5, *[(filt(osc(f, .34, "square"), 1900, 1) * curve(.34, (0, 0), (.02, 1), (.28, 1), (.34, 0)), i * .36, .5) for i, f in enumerate([220, 311, 220, 311])], (filt(osc(55, 1.45, "saw"), 400, 1) * curve(1.45, (0, 0), (.1, 1), (1.45, 0)), 0, .5)), .4, .25)
def sentinel_destroyed():
    d = 3.2; f = curve(d, (0, 180), (2.6, 24), (d, 20))
    return np.tanh(1.5 * space(mix(d, (explosion(), 0, .7), (explosion(), .75, .6), (explosion(), 1.5, .9), (filt(osc(f, d, "saw"), f * 9, 1.5) * curve(d, (0, 1), (2.4, .6), (d, 0)), 0, .4), *[(ring(.5, [rng.uniform(150, 420) * m for m in METAL], .12), rng.uniform(.2, 2.5), .25) for _ in range(9)]), .6, .25))


# ---------- capture points and menus ----------
def note(f, d, tau): return osc(f, d) * decay(d, tau, .004) + .35 * osc(f * 2, d) * decay(d, tau * .6, .004) + .12 * osc(f * 3.01, d) * decay(d, tau * .3, .004)
def capture_tick(): return note(880, .12, .025) + mix(.12, (filt(noise(.01), 4000, 1, "band") * decay(.01, .002), 0, .4))
def capture_complete(): return space(mix(1.6, *[(note(f, 1.2, .35), i * .11, .6) for i, f in enumerate([523.25, 659.26, 783.99, 1046.5])]), .6, .3)
def capture_lost(): return space(mix(1.5, *[(filt(osc(f, .7, "saw"), 900, 1) * decay(.7, .25, .01), i * .22, .6) for i, f in enumerate([311.1, 293.7, 207.7])], (thump(.6, 110, 38, .16), .44, .9)), .5, .3)
def ui_hover(): return note(1320, .07, .014)
def ui_click(): return mix(.14, (note(740, .12, .022), 0, .8), (note(1110, .1, .022), .025, .6), (filt(noise(.008), 2500, 1, "band"), 0, .5))


if __name__ == "__main__":
    sound("Player/bow_draw", bow_draw, peak=.5)
    versions("Player/bow_release", 3, bow_release, peak=.75)
    versions("Player/arrow_hit", 3, arrow_hit, peak=.8)
    sound("Player/player_dash", player_dash, peak=.7)
    versions("Player/player_hurt", 2, player_hurt, peak=.8)
    versions("Enemies/bone_rattle", 3, bone_rattle, peak=.6)
    sound("Enemies/skeleton_death", skeleton_death, peak=.8)
    versions("Enemies/sword_swing", 3, sword_swing, peak=.7)
    versions("Enemies/sword_hit", 2, sword_hit)
    versions("Enemies/whelp_bite", 2, whelp_bite, peak=.8)
    versions("Enemies/whelp_screech", 2, whelp_screech, peak=.7)
    sound("Dragon/dragon_bite", dragon_bite)
    sound("Dragon/dragon_tail_swipe", dragon_tail)
    sound("Dragon/dragon_fire_charge", dragon_fire_charge, peak=.75)
    sound("Dragon/dragon_fire_breath_loop", lambda: loopable(fire(2.4), .4), loop=True)
    sound("Dragon/fireball_launch", fireball)
    sound("Dragon/fireball_explosion", explosion, peak=.95)
    versions("Dragon/wing_flap", 2, wing_flap, peak=.8)
    sound("Dragon/dragon_land", dragon_land, peak=.95)
    sound("Dragon/acid_sizzle_loop", acid_sizzle, peak=.5, loop=True)
    sound("Sentinel/sentinel_awaken", sentinel_awaken)
    sound("Sentinel/sentinel_slam", sentinel_slam, peak=.95)
    sound("Sentinel/sentinel_charge_windup", sentinel_charge_windup, peak=.75)
    sound("Sentinel/sentinel_charge", sentinel_charge)
    versions("Sentinel/sentinel_shoot", 2, sentinel_shoot, peak=.75)
    sound("Sentinel/sentinel_phase_change", sentinel_phase, peak=.75)
    sound("Sentinel/sentinel_destroyed", sentinel_destroyed, peak=.95)
    sound("Capture/capture_tick", capture_tick, peak=.45)
    sound("Capture/capture_complete", capture_complete, peak=.7)
    sound("Capture/capture_lost", capture_lost, peak=.7)
    sound("UI/ui_hover", ui_hover, peak=.3)
    sound("UI/ui_click", ui_click, peak=.5)
    print(len(made), "sounds saved to", os.path.normpath(OUT))
