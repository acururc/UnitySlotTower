"""Turn the generated BGM takes into seamless, equally loud loops (spec 035 FR-002, FR-003).

Reads scripts/audio/gen_bgm.json and Artifacts/audio/035-new-bgm/raw/**/<track>_<take>.wav,
writes Artifacts/audio/035-new-bgm/loops/<track>_<take>.ogg.
Standard library and ffmpeg only.
Usage: python -I scripts/audio/process_gen_bgm.py [--check]
--check only measures the written loops (AC-002) and exits 1 on a failure.
"""
import array
import concurrent.futures
import glob
import json
import math
import os
import re
import subprocess
import sys
import tempfile
import wave

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
WORK = os.path.join(ROOT, "Artifacts", "audio", "035-new-bgm")
LOOPS = os.path.join(WORK, "loops")
TARGET = -16.0  # LUFS
PEAK = -1.5  # dBTP before encoding; the check allows -1
FADE = 0.25  # seconds of overlap at the seam
MATCH = 4.0  # seconds compared to find the loop length
SLACK = 7.0  # how far the loop length may move from the table
RATE = 8000
PHRASE = 16  # beats in 4 bars


def db(value):
    return 20 * math.log10(max(value, 1e-6))


def median(values):
    return sorted(values)[len(values) // 2]


def mono(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(RATE), "-f", "s16le", "-"],
                         capture_output=True, check=True).stdout
    return [v / 32768 for v in array.array("h", raw)]


def blocks(samples, seconds):
    size = int(RATE * seconds)
    return [math.sqrt(sum(v * v for v in samples[i:i + size]) / size) for i in range(0, len(samples) - size + 1, size)]


def loudness(path):
    text = subprocess.run(["ffmpeg", "-hide_banner", "-nostats", "-i", path, "-af", "ebur128=peak=true", "-f", "null", "-"],
                          capture_output=True, text=True, encoding="utf-8", errors="replace", check=True).stderr
    text = text[text.rindex("Summary:"):]
    return float(re.search(r"I:\s+(-?[\d.]+) LUFS", text)[1]), float(re.search(r"Peak:\s+(-?[\d.]+) dBFS", text)[1])


def onsets(samples, step):
    """Rise of the level per step: marks the beats and ignores how loud the part is."""
    level = [db(v) for v in blocks(samples, step)]
    return [max(0.0, min(12.0, b - a)) if b > -50 else 0.0 for a, b in zip(level, level[1:])]


def similarity(a, i, b, j, count):
    x, y = a[i:i + count], b[j:j + count]
    mx, my = sum(x) / count, sum(y) / count
    top = sum((p - mx) * (q - my) for p, q in zip(x, y))
    low = math.sqrt(sum((p - mx) ** 2 for p in x) * sum((q - my) ** 2 for q in y))
    return top / low if low > 0 else 0.0


def tempo(coarse, near):
    """Beats per minute close to the one asked for, from how the beats repeat after 1, 2, 4 and 8 bars."""
    mean = sum(coarse) / len(coarse)
    flat = [v - mean for v in coarse]

    def score(bpm):
        lags = [round(6000 / bpm * beats) for beats in (4, 8, 16, 32)]
        return sum(sum(a * b for a, b in zip(flat, flat[lag:])) / (len(flat) - lag) for lag in lags)

    return max((near * 0.9 + 0.25 * i for i in range(int(near * 0.2 / 0.25) + 1)), key=score)


def find_loop(path, seconds, near):
    """Start and length in seconds, tempo, and how well the beats match at the seam (1 is the same).
    The length is always a whole number of 4-bar phrases."""
    samples = mono(path)
    second = blocks(samples, 0.5)
    floor = median(second) * 10 ** (-6 / 20)
    steady = [i for i, v in enumerate(second) if v >= floor]
    start = steady[0] * 0.5
    if start == 0:
        start = next(i for i, v in enumerate(samples) if abs(v) > 0.02) / RATE
    end = (steady[-1] + 1) * 0.5
    low, high = max(20.0, seconds - SLACK), min(seconds + SLACK, end - start - MATCH)

    bpm = tempo(onsets(samples, 0.01), near)
    phrase = PHRASE * 60 / bpm
    size = RATE // 1000
    fine = [sum(abs(v) for v in samples[i:i + size]) for i in range(0, len(samples) - size, size)]
    at, count = round(start * 1000), int(MATCH * 1000)
    # The tempo is known to about 0.1 BPM: search 80 ms around each whole phrase, first in 4 ms steps, then in 1 ms steps.
    scores = []
    for phrases in range(math.ceil(low / phrase), math.floor(high / phrase) + 1):
        middle = round(phrases * phrase * 1000)
        _, rough = max((similarity(fine, at, fine, at + n, count), n) for n in range(middle - 80, middle + 81, 4))
        scores.append(max((similarity(fine, at, fine, at + n, count), n / 1000) for n in range(rough - 4, rough + 5)))
    if not scores:
        raise ValueError(f"{path}: only {end - start:.1f} s of steady music for {seconds} s")
    match, length = max(scores)
    return start, length, bpm, match


def cut(path, start, length, out):
    """Overlap the music that follows the loop onto its beginning, so the wrap is the original performance."""
    with wave.open(path) as w:
        channels, rate, width = w.getnchannels(), w.getframerate(), w.getsampwidth()
        if width != 2:
            raise ValueError(f"{path}: not 16-bit")
        data = array.array("h", w.readframes(w.getnframes()))
    first, frames, fade = round(start * rate), round(length * rate), round(FADE * rate)
    body = data[first * channels:(first + frames) * channels]
    after = data[(first + frames) * channels:(first + frames + fade) * channels]
    for i in range(fade):
        k = i / fade
        for c in range(channels):
            n = i * channels + c
            body[n] = max(-32768, min(32767, round(body[n] * math.sqrt(k) + after[n] * math.sqrt(1 - k))))
    with wave.open(out, "wb") as w:
        w.setnchannels(channels)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(body.tobytes())


def prepare(job):
    name, path, seconds, near, out = job
    try:
        start, length, bpm, match = find_loop(path, seconds, near)
        cut(path, start, length, out)
        return name, start, length, (bpm, match), *loudness(out), None
    except (ValueError, StopIteration) as error:
        return name, 0, 0, 0, 0, 0, str(error) or "silent"


def measure(path, near):
    samples = mono(path)
    parts = blocks(samples, 0.05)
    steps = sorted(abs(db(a) - db(b)) for a, b in zip(parts, parts[1:]))
    seam = abs(db(parts[0]) - db(parts[-1]))
    jumps = sorted(abs(a - b) for a, b in zip(samples, samples[1:]))
    quiet = min(blocks(samples, 0.25)) / median(parts)
    phrases = len(samples) / RATE * tempo(onsets(samples, 0.01), near) / 60 / PHRASE
    return {
        "off": abs(phrases - round(phrases)) * PHRASE,
        "name": os.path.splitext(os.path.basename(path))[0], "seconds": len(samples) / RATE,
        "seam": seam, "seam_limit": steps[int(len(steps) * 0.99)],
        "jump": abs(samples[0] - samples[-1]), "jump_limit": jumps[int(len(jumps) * 0.999)],
        "quiet": db(quiet), "loud": loudness(path),
    }


def check():
    files = sorted(glob.glob(os.path.join(LOOPS, "*.ogg")))
    with open(os.path.join(ROOT, "scripts", "audio", "gen_bgm.json"), encoding="utf-8") as f:
        bpm = {t["name"]: t["bpm"] for t in json.load(f)["tracks"]}
    with concurrent.futures.ProcessPoolExecutor(10) as pool:
        rows = list(pool.map(measure, files, [bpm[re.sub(r"_[a-z]$", "", os.path.basename(p)[:-4])] for p in files]))
    if not rows:
        print("no loops")
        return 1
    middle = median([r["loud"][0] for r in rows])
    failed = 0
    for r in rows:
        level, peak = r["loud"]
        problems = [text for bad, text in (
            (r["seam"] > r["seam_limit"], "level step at the seam"), (r["jump"] > r["jump_limit"], "click at the seam"),
            (r["off"] > 0.2, "not whole bars"),
            (r["quiet"] < -20, "silent gap"), (abs(level - middle) > 0.5, "loudness"), (peak > -1, "peak")) if bad]
        failed += bool(problems)
        print(f"{r['name']:16} {r['seconds']:6.2f}s {level:6.1f} LUFS peak {peak:5.1f}  seam {r['seam']:4.1f}/{r['seam_limit']:4.1f} dB"
              f"  off the beat {r['off']:4.2f}  quietest {r['quiet']:6.1f} dB  {', '.join(problems) or 'ok'}")
    print(f"{len(rows)} loops, failed {failed}")
    return 1 if failed else 0


def main():
    if "--check" in sys.argv:
        return check()
    with open(os.path.join(ROOT, "scripts", "audio", "gen_bgm.json"), encoding="utf-8") as f:
        table = json.load(f)
    os.makedirs(LOOPS, exist_ok=True)
    with tempfile.TemporaryDirectory() as temp:
        jobs = []
        for track in table["tracks"]:
            for take in table["takes"]:
                name = f"{track['name']}_{take}"
                found = glob.glob(os.path.join(WORK, "raw", "**", name + ".wav"), recursive=True)
                if found:
                    jobs.append((name, found[0], track["seconds"], track["bpm"], os.path.join(temp, name + ".wav")))
                else:
                    print(f"{name}: not generated")
        with concurrent.futures.ProcessPoolExecutor(10) as pool:
            rows = list(pool.map(prepare, jobs))
        good = [r for r in rows if r[6] is None]
        # One target for the whole set: lower everything when a peak would not fit.
        target = min([TARGET] + [r[4] + PEAK - r[5] for r in good])
        for name, start, length, match, level, peak, error in rows:
            if error:
                print(f"{name}: {error}")
                continue
            print(f"{name:16} start {start:5.2f} length {length:7.3f} {match[0]:6.2f} BPM, {length * match[0] / 240:6.2f} bars, beat match {match[1]:4.2f}  {level:6.1f} LUFS -> {target:.1f}")
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", os.path.join(temp, name + ".wav"), "-af",
                            f"volume={target - level:.2f}dB", "-c:a", "libvorbis", "-q:a", "7", os.path.join(LOOPS, name + ".ogg")], check=True)
    return check()


if __name__ == "__main__":
    sys.exit(main())
