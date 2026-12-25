from pathlib import Path
import json
import wave

import numpy as np

root = Path(__file__).resolve().parents[2]
audio = root / "Game/Assets/MVD/Resources/Audio/Piano/LaCathedrale_NoBass_30s.wav"
score = root / "Game/Assets/MVD/Resources/AlphaStory/TavernBassScore.json"
with wave.open(str(audio), "rb") as stream:
    rate = stream.getframerate()
    channels = stream.getnchannels()
    assert stream.getsampwidth() == 2
    samples = np.frombuffer(stream.readframes(stream.getnframes()), dtype="<i2")
samples = samples.reshape(-1, channels).mean(axis=1) / 32768
hop, size = 1024, 8192
padded = np.pad(samples, (size // 2, size // 2))
window = np.hanning(size)
frames = []
for pos in range(0, len(samples), hop):
    spectrum = abs(np.fft.rfft(padded[pos:pos + size] * window))
    pitches = np.zeros(88)
    for bin_index in np.flatnonzero((spectrum[1:-1] > spectrum[:-2]) &
                                    (spectrum[1:-1] >= spectrum[2:])) + 1:
        if bin_index < 10:
            continue
        a, b, c = np.log(np.maximum(spectrum[bin_index - 1:bin_index + 2], 1e-12))
        shift = .5 * (a - c) / (a - 2 * b + c)
        midi = round(69 + 12 * np.log2((bin_index + shift) * rate / size / 440))
        if 21 <= midi <= 108:
            pitches[midi - 21] = max(pitches[midi - 21], spectrum[bin_index])
    frames.append(pitches)
levels = np.array(frames)
events = []
threshold = levels.max() * .055
for key in range(88):
    envelope = levels[:, key]
    active = envelope > max(threshold, envelope.max() * .14)
    edges = np.diff(np.r_[False, active, False].astype(int))
    for start, end in zip(np.flatnonzero(edges == 1), np.flatnonzero(edges == -1)):
        if end - start < 3:
            continue
        at = max(0, (start * hop / rate) - .035)
        events.append({"At": round(at, 4), "Midi": key + 21,
                       "Duration": round(min(.8, (end - start) * hop / rate), 4), "Velocity": .65})
data = json.loads(score.read_text(encoding="utf8"))
data["VisualNotes"] = sorted(events, key=lambda event: event["At"])
score.write_text(json.dumps(data, ensure_ascii=False, indent=1) + "\n", encoding="utf8")
print(len(events), "visual key events")
