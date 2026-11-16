"""Generate short, original mono battle cues; no external samples or dependencies."""
import math
from pathlib import Path
import random
import struct
import wave

RATE = 22050
DEST = Path(__file__).resolve().parents[1] / "Assets/Resources/BattleAudio"


def render(name, duration):
    rng = random.Random(907)
    samples = []
    previous_noise = 0.0
    for i in range(int(RATE * duration)):
        t = i / RATE
        x = t / duration
        noise = rng.uniform(-1, 1)
        soft_noise = (noise + previous_noise) * 0.5
        previous_noise = noise
        attack = min(1, t / 0.007)
        tail = (1 - x) ** 2
        if name == "Swing":
            value = soft_noise * math.sin(math.pi * x) ** 2 * 0.55
        elif name in ("Hit", "Critical"):
            frequency = 125 if name == "Hit" else 90
            value = (math.sin(2 * math.pi * (frequency * t - 40 * t * t)) * math.exp(-18 * t)
                     + noise * 0.35 * math.exp(-65 * t)) * 0.6
        elif name == "Heal":
            value = sum(math.sin(2 * math.pi * hz * t) for hz in (523.25, 659.25, 783.99)) / 5
        elif name == "Control":
            value = (math.sin(2 * math.pi * 880 * t) + math.sin(2 * math.pi * 1320 * t) * 0.45) * 0.4
        else:
            value = (math.sin(2 * math.pi * (160 * t - 100 * t * t)) * 0.5 + soft_noise * 0.15)
        samples.append(int(max(-1, min(1, value * attack * tail)) * 32767))
    with wave.open(str(DEST / (name + ".wav")), "wb") as output:
        output.setnchannels(1)
        output.setsampwidth(2)
        output.setframerate(RATE)
        output.writeframes(struct.pack("<" + "h" * len(samples), *samples))


if __name__ == "__main__":
    DEST.mkdir(parents=True, exist_ok=True)
    for cue, seconds in (("Swing", .14), ("Hit", .12), ("Critical", .21),
                         ("Heal", .32), ("Control", .26), ("Defeat", .30)):
        render(cue, seconds)
    print("Generated 6 battle cues:", sum(p.stat().st_size for p in DEST.glob("*.wav")), "bytes")
