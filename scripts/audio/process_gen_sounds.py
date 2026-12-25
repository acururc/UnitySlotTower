"""Trim, shape and level the generated sound effects (spec 033 FR-004).

Reads scripts/audio/gen_sounds.json and the raw WAV files, and writes 48 kHz
16-bit mono files Assets/UnitySlotTower/Audio/Se/gen_<name>.wav.
Standard library only.
Usage: python -I scripts/audio/process_gen_sounds.py [--check] [name ...]
--check only measures the written files (AC-002) and exits 1 on a failure.
"""
import array
import glob
import json
import math
import os
import sys
import wave

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
RAW = os.path.join(ROOT, "Artifacts", "audio", "033-new-sounds", "raw")
OUT = os.path.join(ROOT, "Assets", "UnitySlotTower", "Audio", "Se")
LOOP = "reel_spin"
LEVEL = 10 ** (-9 / 20)  # loudest 50 ms, RMS
PEAK = 10 ** (-1 / 20)
ONSET = 0.03  # share of the peak that counts as the start


def read(path):
    """Mono samples in -1..1 and the rate."""
    with wave.open(path) as w:
        if w.getsampwidth() != 2:
            raise ValueError(f"{path}: not 16-bit")
        rate, channels = w.getframerate(), w.getnchannels()
        data = array.array("h", w.readframes(w.getnframes()))
    return [sum(data[i:i + channels]) / channels / 32768 for i in range(0, len(data), channels)], rate


def write(path, samples, rate):
    data = array.array("h", (round(max(-1, min(1, x)) * 32767) for x in samples))
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(data.tobytes())


def peak(x):
    return max(map(abs, x), default=0)


def onset(x):
    limit = peak(x) * ONSET
    return next((i for i, v in enumerate(x) if abs(v) > limit), len(x))


def loudest(x, rate):
    """RMS of the loudest 50 ms (or of the whole clip if it is shorter)."""
    size = min(len(x), rate // 20)
    step = max(1, size // 5)
    return max(math.sqrt(sum(v * v for v in x[i:i + size]) / size) for i in range(0, len(x) - size + 1, step))


def make_loop(x, rate, seconds):
    """A stretch whose end runs into its own start through a crossfade."""
    start, fade = int(0.5 * rate), int(0.08 * rate)
    head = x[start:start + fade:8]
    best = None
    for length in range(int(seconds * 0.85 * rate), int(seconds * 1.15 * rate), 6):
        tail = x[start + length:start + length + fade:8]
        if len(tail) < len(head):
            break
        score = sum(a * b for a, b in zip(head, tail)) / (math.sqrt(sum(b * b for b in tail)) or 1)
        if best is None or score > best[0]:
            best = (score, length)
    if best is None:
        raise ValueError("clip too short for a loop")
    length = best[1]
    body = x[start:start + length]
    for i in range(fade):
        t = i / fade
        body[i] = body[i] * t + x[start + length + i] * (1 - t)
    return body


def shape(x, rate, seconds):
    x = x[max(0, onset(x) - int(0.002 * rate)):]
    if seconds is None:
        limit = peak(x) * 0.003
        seconds = (max(i for i, v in enumerate(x) if abs(v) > limit) + 1) / rate
    x = x[:int(seconds * rate)]
    fade_in = int(0.001 * rate)
    for i in range(min(fade_in, len(x))):
        x[i] *= i / fade_in
    fade = max(int(0.01 * rate), len(x) // 4)
    for i in range(min(fade, len(x))):
        x[-1 - i] *= 0.5 - 0.5 * math.cos(math.pi * i / fade)
    return x


def limit(x, rate, gain, loop):
    """Apply gain and turn down only the 1 ms stretches whose peaks would pass PEAK."""
    size = rate // 1000
    need = [min(1, PEAK / max(peak(x[i:i + size]) * gain, 1e-9)) for i in range(0, len(x), size)]
    n, reach = len(need), 4
    at = (lambda i: need[i % n]) if loop else (lambda i: need[max(0, min(n - 1, i))])
    low = [min(at(i + k) for k in range(-reach, reach + 1)) for i in range(n)]
    at2 = (lambda i: low[i % n]) if loop else (lambda i: low[max(0, min(n - 1, i))])
    smooth = [sum(at2(i + k) for k in range(-3, 4)) / 7 for i in range(n)]
    out = []
    for i, v in enumerate(x):
        pos = i / size - 0.5
        k, f = math.floor(pos), pos - math.floor(pos)
        a = smooth[k % n] if loop else smooth[max(0, k)]
        b = smooth[(k + 1) % n] if loop else smooth[min(n - 1, k + 1)]
        out.append(v * gain * (a * (1 - f) + b * f))
    return out


def level(x, rate, loop, most):
    """Bring the loudest 50 ms to LEVEL, with at most `most` dB of peak limiting."""
    base = PEAK / peak(x)
    wanted = LEVEL / loudest(x, rate)
    if wanted <= base:
        return [v * wanted for v in x]
    for step in range(0, most + 1):
        out = limit(x, rate, base * 10 ** (step / 20), loop)
        if loudest(out, rate) >= LEVEL:
            break
    top = peak(out)
    return [v * PEAK / top for v in out] if top > PEAK else out


def items():
    with open(os.path.join(ROOT, "scripts", "audio", "gen_sounds.json"), encoding="utf-8") as f:
        table = json.load(f)
    for s in table["chosen"]:
        yield s["name"], s["seconds"], os.path.join(ROOT, s["raw"]), 9
    for s in table["sounds"]:
        found = glob.glob(os.path.join(RAW, "*", s["name"] + ".wav"))
        yield s["name"], s["seconds"], max(found, key=os.path.getmtime) if found else None, s.get("limit_db", 9)


def build(name, seconds, raw, most):
    if raw is None:
        return "no raw file"
    x, rate = read(raw)
    if peak(x) < 0.02:
        return f"raw is almost silent (peak {peak(x):.4f})"
    x = make_loop(x, rate, seconds) if name == LOOP else shape(x, rate, seconds)
    write(os.path.join(OUT, f"gen_{name}.wav"), level(x, rate, name == LOOP, most), rate)
    return None


def check(name, seconds):
    path = os.path.join(OUT, f"gen_{name}.wav")
    if not os.path.exists(path):
        return ["missing"], ""
    x, rate = read(path)
    bad = []
    lead, length = onset(x) / rate * 1000, len(x) / rate
    if name != LOOP and lead > 10:
        bad.append(f"starts {lead:.0f} ms late")
    if peak(x) >= 0.999:
        bad.append("clipped")
    if seconds and abs(length / seconds - 1) > 0.2:
        bad.append(f"length {length:.2f} s, wanted {seconds}")
    if name == LOOP and abs(x[0] - x[-1]) > max(abs(a - b) for a, b in zip(x, x[1:])):
        bad.append("step at the loop point")
    loud = 20 * math.log10(max(loudest(x, rate), 1e-6))
    if loud < -24:
        bad.append(f"too quiet ({loud:.1f} dB)")
    size = rate // 100
    parts = [math.sqrt(sum(v * v for v in x[i:i + size]) / size) for i in range(0, len(x) - size, size)]
    heard = (max((i for i, v in enumerate(parts) if v > 0.01), default=-1) + 1) / 100
    return bad, f"{length:.2f} s, audible {heard:.2f} s, loudest {loud:.1f} dB, lead {lead:.0f} ms"


def main():
    args = sys.argv[1:]
    only_check = "--check" in args
    names = [a for a in args if a != "--check"]
    failed = 0
    for name, seconds, raw, most in items():
        if names and name not in names:
            continue
        error = None if only_check else build(name, seconds, raw, most)
        bad, info = check(name, seconds) if error is None else ([error], "")
        failed += bool(bad)
        print(f"{'NG' if bad else 'ok'} {name}: {info} {'; '.join(bad)}")
    print(f"failed {failed}")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
