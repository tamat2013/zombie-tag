# Makes the sounds only the VR version has: its horror music and the sound of a bite.
#   Assets/Resources/Sounds/vr-music-menu.wav, vr-music-game.wav, vr-bite.wav
# Run with Blender's Python (it ships numpy):  blender --background --python Tools/make_horror_audio.py
# Everything is computed from a fixed seed, so the files come out the same every time. The music loops without a seam:
# notes that run past the end wrap around to the start, drones make whole cycles and noise is filtered as a circle.
import os
import wave

import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Resources", "Sounds")
RATE = 22050
rng = np.random.default_rng(13)


def times(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def midi(note):
    return 440.0 * 2 ** ((note - 69) / 12)


class Loop:
    """A stereo loop. Everything added wraps around the end."""

    def __init__(self, seconds):
        self.seconds = seconds
        self.n = int(seconds * RATE)
        self.t = np.arange(self.n) / RATE
        self.mix = np.zeros((self.n, 2))

    def add(self, sound, at, pan=0.0, gain=1.0):
        where = (int(at * RATE) + np.arange(len(sound))) % self.n
        angle = (pan + 1) * np.pi / 4
        np.add.at(self.mix[:, 0], where, sound * gain * np.cos(angle))
        np.add.at(self.mix[:, 1], where, sound * gain * np.sin(angle))

    def whole(self, frequency):
        """The nearest frequency that makes a whole number of cycles in the loop."""
        return max(1, round(frequency * self.seconds)) / self.seconds

    def swell(self, cycles, phase=0.0, power=1.0):
        return (0.5 - 0.5 * np.cos(2 * np.pi * (cycles * self.t / self.seconds + phase))) ** power

    def noise(self, low, high):
        """Noise between two frequencies that is itself a perfect loop."""
        spectrum = np.fft.rfft(rng.standard_normal(self.n))
        f = np.fft.rfftfreq(self.n, 1 / RATE)
        spectrum *= 1 / (1 + (low / np.maximum(f, 1e-3)) ** 8) / (1 + (f / high) ** 8)
        out = np.fft.irfft(spectrum, self.n)
        return out / np.abs(out).max()

    def reverb(self, seconds=3.5, wet=0.45):
        """A big empty hall, as a circular convolution so the tail comes around too."""
        t = times(seconds)
        spectrum_f = np.fft.rfftfreq(self.n, 1 / RATE)
        for side in range(2):
            tail = rng.standard_normal(len(t)) * np.exp(-t * 6.9 / seconds)
            tail[: int(0.02 * RATE)] = 0
            impulse = np.zeros(self.n)
            impulse[: len(tail)] = tail
            hall = np.fft.rfft(impulse) / (1 + (spectrum_f / 3200) ** 2)
            back = np.fft.irfft(np.fft.rfft(self.mix[:, side]) * hall, self.n)
            back *= np.abs(self.mix[:, side]).std() / max(back.std(), 1e-9)
            self.mix[:, side] = self.mix[:, side] * (1 - wet) + back * wet

    def save(self, name, rms):
        mix = self.mix - self.mix.mean(axis=0)
        mix *= rms / np.sqrt((mix ** 2).mean())
        mix = np.tanh(mix * 1.1) / 1.1  # soft limit
        save(name, mix)


def save(name, samples):
    os.makedirs(OUT, exist_ok=True)
    data = (np.clip(samples, -1, 1) * 32767).astype("<i2")
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1 if data.ndim == 1 else data.shape[1])
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(data.tobytes())
    print("[audio]", name, round(len(data) / RATE, 1), "seconds")


# ---- voices ----

def bell(note, seconds=4.0, detune=0.0):
    """A cracked music box: partials that are not quite in tune with each other."""
    t = times(seconds)
    f = midi(note + detune)
    out = sum(a * np.sin(2 * np.pi * f * r * t + p) * np.exp(-t * d)
              for r, a, d, p in ((1, 1.0, 1.1, 0), (2.76, 0.45, 2.2, 1), (5.4, 0.2, 4.0, 2), (1.006, 0.6, 1.3, 3)))
    return out * np.minimum(1, t * 300) / 2


def piano_low(note, seconds=6.0):
    """A hammer on a slack low string."""
    t = times(seconds)
    f = midi(note)
    out = sum(np.sin(2 * np.pi * f * k * (1 + 0.0007 * k * k) * t) / k ** 0.9 * np.exp(-t * (0.5 + 0.25 * k))
              for k in range(1, 14))
    thud = rng.standard_normal(len(t)) * np.exp(-t * 60)
    return (out * np.minimum(1, t * 200) + thud * 0.4) / 3


def strings(notes, seconds, shake=7.0):
    """Bowed strings crowding each other, swelling in and out with a nervous tremble."""
    t = times(seconds)
    out = np.zeros(len(t))
    for note in notes:
        for cents in (-0.11, 0.0, 0.13):
            f = midi(note + cents)
            vibrato = 0.004 * np.sin(2 * np.pi * rng.uniform(4, 6) * t + rng.uniform(0, 6))
            phase = 2 * np.pi * np.cumsum(f * (1 + vibrato)) / RATE
            out += sum(np.sin(k * phase) / k for k in range(1, 9))
    tremble = 0.65 + 0.35 * np.sin(2 * np.pi * shake * t)
    envelope = np.sin(np.pi * t / seconds) ** 2
    return out * tremble * envelope / (len(notes) * 4)


def thump(frequency=48.0, seconds=0.5):
    t = times(seconds)
    phase = 2 * np.pi * np.cumsum(frequency * (1 + 1.2 * np.exp(-t * 30))) / RATE
    return np.sin(phase) * np.exp(-t * 10) * np.minimum(1, t * 400)


def scrape(seconds, from_hz, to_hz):
    """Metal dragged over metal."""
    t = times(seconds)
    f = np.linspace(from_hz, to_hz, len(t)) * (1 + 0.015 * np.sin(2 * np.pi * 11 * t))
    phase = 2 * np.pi * np.cumsum(f) / RATE
    grit = np.convolve(rng.standard_normal(len(t)), np.ones(40) / 40, "same")
    tone = np.sin(phase + 2.5 * np.sin(phase * 1.414))
    return tone * (0.4 + 3 * np.abs(grit)) * np.sin(np.pi * t / seconds) ** 3 / 2


def knock(seconds=0.35):
    t = times(seconds)
    wood = np.sin(2 * np.pi * 172 * t) + 0.6 * np.sin(2 * np.pi * 291 * t) + 0.5 * rng.standard_normal(len(t)) * np.exp(-t * 70)
    return wood * np.exp(-t * 22) / 2


def moan(seconds, note):
    """Something far down the corridor: a throat made of a wavering buzz through two resonances."""
    t = times(seconds)
    f = midi(note) * (1 + 0.05 * np.sin(2 * np.pi * 0.7 * t) - 0.12 * (t / seconds) ** 2
                      + 0.012 * np.convolve(rng.standard_normal(len(t)), np.ones(900) / 30, "same"))
    phase = 2 * np.pi * np.cumsum(f) / RATE
    out = np.zeros(len(t))
    for k in range(1, 24):
        hz = midi(note) * k
        mouth = np.exp(-((hz - 420) / 170) ** 2) + 0.7 * np.exp(-((hz - 980) / 240) ** 2)
        out += np.sin(k * phase) * mouth / k ** 0.3
    return out * np.sin(np.pi * t / seconds) ** 2 / 3


def drone(loop, note, gain, breaths, phase=0.0):
    """Two almost equal low tones per ear, beating slowly against each other."""
    for side, off in ((0, 0.0), (1, 0.09)):
        out = np.zeros(loop.n)
        for cents, level in ((0.0, 1.0), (0.13 + off, 0.8), (-0.1 - off, 0.6)):
            f = loop.whole(midi(note + cents))
            out += level * sum(np.sin(2 * np.pi * loop.whole(f * k) * loop.t) / k ** 1.6 for k in range(1, 7))
        loop.mix[:, side] += out / 3 * gain * (0.55 + 0.45 * loop.swell(breaths, phase + side * 0.1))


def wind(loop, gain):
    for side in range(2):
        low = loop.noise(120, 500) * loop.swell(3, side * 0.17, 2.0)
        high = loop.noise(600, 1100) * loop.swell(5, 0.4 + side * 0.13, 4.0)
        loop.mix[:, side] += (low + high * 0.6) * gain


# ---- the music ----

def menu():
    """The empty ward: a deep drone, wind, a broken music box that never finishes its tune, and things far away."""
    loop = Loop(48)
    drone(loop, 33, 0.20, 3)          # A1
    drone(loop, 39, 0.09, 2, 0.5)     # E flat: the devil's interval
    wind(loop, 0.14)
    tune = [(0.0, 81), (1.1, 84), (2.2, 83), (3.5, 76), (5.2, 81), (6.3, 84), (7.4, 87), (9.4, 86)]
    for start, slow, off in ((3.0, 1.0, -0.12), (17.5, 1.12, -0.25), (33.0, 1.3, -0.45)):
        for i, (when, note) in enumerate(tune):
            sag = off - 0.04 * i  # the spring running down
            loop.add(bell(note, 4.0, sag), start + when * slow, rng.uniform(-0.5, 0.5), 0.24)
    for when, notes in ((9.0, (57, 58, 63)), (25.0, (68, 69, 74)), (40.0, (56, 62, 63))):
        loop.add(strings(notes, 9.0, 5.5), when, rng.uniform(-0.3, 0.3), 0.16)
    for when, note in ((14.0, 45), (30.5, 41), (44.5, 43)):
        loop.add(moan(3.8, note), when, rng.uniform(-0.8, 0.8), 0.11)
    for when in (21.0, 21.55, 22.1, 38.2, 38.5):
        loop.add(knock(), when, -0.7 if when < 30 else 0.75, 0.2)
    for when in (0.0, 16.0, 32.0):
        loop.add(piano_low(26), when, 0.0, 0.34)
    loop.reverb(4.0, 0.42)
    loop.save("vr-music-menu", 0.17)


def match():
    """The hunt: a slow pulse that doubles half way, strings that creep upward, metal and hammer blows."""
    loop = Loop(64)
    drone(loop, 28, 0.22, 4)          # E1
    drone(loop, 34, 0.07, 3, 0.3)     # B flat
    wind(loop, 0.07)
    beat = 64 / 56
    for i in range(56):
        when = i * beat
        urgent = 24 <= i < 48
        loop.add(thump(52), when, 0.0, 0.42)
        loop.add(thump(44), when + 0.22, 0.0, 0.28)
        if urgent:
            loop.add(thump(60, 0.3), when + beat * 0.5, 0.0, 0.2)
            for k in range(4):  # a dry ticking
                loop.add(knock(0.08), when + k * beat / 4, 0.6 if k % 2 else -0.6, 0.045)
    for i, (when, low) in enumerate(((6, 64), (18, 65), (30, 67), (38, 68), (46, 70), (56, 63))):
        loop.add(strings((low, low + 1, low + 6), 10.0, 9.0), when, -0.4 if i % 2 else 0.4, 0.13)
    for when, a, b in ((12.0, 900, 620), (27.0, 500, 1150), (43.0, 1300, 700), (59.0, 640, 400)):
        loop.add(scrape(3.2, a, b), when, rng.uniform(-0.9, 0.9), 0.09)
    for when, note in ((0.0, 28), (16.0, 29), (32.0, 28), (48.0, 34)):
        loop.add(piano_low(note), when, 0.0, 0.42)
        loop.add(piano_low(note + 13), when + 0.03, 0.2, 0.16)
    for when, note in ((22.0, 40), (51.0, 38)):
        loop.add(moan(3.0, note), when, rng.uniform(-0.8, 0.8), 0.08)
    for i in range(9):  # lonely high notes
        loop.add(bell((88, 89, 82, 95)[i % 4], 3.0, -0.3), 3.7 + i * 6.9, rng.uniform(-0.8, 0.8), 0.06)
    loop.reverb(3.0, 0.32)
    loop.save("vr-music-game", 0.14)


# ---- the bite ----

def bite():
    """A snarl rushing in, teeth closing wetly, tearing."""
    out = np.zeros(int(1.4 * RATE))

    def put(sound, at, gain):
        start = int(at * RATE)
        piece = sound[: len(out) - start]
        out[start:start + len(piece)] += piece * gain

    t = times(0.5)
    throat = np.sin(2 * np.pi * np.cumsum(np.linspace(95, 150, len(t))) / RATE)
    rasp = np.convolve(rng.standard_normal(len(t)), np.ones(8) / 8, "same")
    put(np.tanh(4 * (throat + rasp)) * np.sin(np.pi * t / 0.5) ** 1.5 * (0.6 + 0.4 * np.sin(2 * np.pi * 34 * t)), 0.0, 0.45)

    def crunch(seconds=0.22):
        t = times(seconds)
        noise = rng.standard_normal(len(t))
        clicks = noise * (rng.random(len(t)) < 0.05) * 3
        wet = np.convolve(noise, np.ones(18) / 18, "same") * 2.5
        return (clicks + wet) * np.exp(-t * 16) * np.minimum(1, t * 500)

    for at, gain in ((0.32, 0.9), (0.62, 0.6), (0.86, 0.45)):
        put(crunch(), at, gain)
        put(thump(70, 0.25), at, gain * 0.7)
    t = times(0.7)
    gurgle = np.convolve(rng.standard_normal(len(t)), np.ones(30) / 30, "same") * 4
    put(gurgle * (0.5 + 0.5 * np.sin(2 * np.pi * 17 * t)) * np.sin(np.pi * t / 0.7), 0.5, 0.35)
    save("vr-bite", out / np.abs(out).max() * 0.9)


menu()
match()
bite()
