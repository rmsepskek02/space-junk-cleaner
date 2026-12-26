"""
효과음과 배경음악을 코드로 합성해 Assets/Art/Resources/Audio에 WAV로 만든다.
외부 음원 없이 파형(사각·삼각·톱니·사인·잡음)과 음량 곡선만 쓰는 레트로 게임풍이다.

사용법: python3 ArtSource/Audio/make-audio.py [--preview 출력.wav]
같은 입력이면 항상 같은 소리가 나오도록 잡음의 시드를 고정한다.
"""
import os
import sys
import wave

import numpy as np

SR = 44100
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Art", "Resources", "Audio")
rng = np.random.default_rng(20261129)


# ---------- 기본 재료 ----------

def length(seconds):
    return int(SR * seconds)


def sweep(start, end, seconds, curve=1.0):
    """시작 → 끝 주파수로 미끄러지는 주파수 배열. curve > 1이면 처음에 빨리 변한다."""
    x = np.linspace(0, 1, length(seconds), endpoint=False)
    return start + (end - start) * (1 - (1 - x) ** curve)


def steady(freq, seconds):
    return np.full(length(seconds), float(freq))


def phase(freq):
    return np.cumsum(2 * np.pi * np.asarray(freq) / SR)


def square(freq, duty=0.5):
    p = (phase(freq) / (2 * np.pi)) % 1.0
    return np.where(p < duty, 1.0, -1.0)


def triangle(freq):
    p = (phase(freq) / (2 * np.pi)) % 1.0
    return 4 * np.abs(p - 0.5) - 1


def saw(freq):
    p = (phase(freq) / (2 * np.pi)) % 1.0
    return 2 * p - 1


def sine(freq):
    return np.sin(phase(freq))


def noise(seconds, source=None):
    return (source or rng).uniform(-1, 1, length(seconds))


def lowpass(signal, cutoff):
    """한 극 저역 통과. cutoff는 고정값 또는 표본마다의 배열(Hz)."""
    cutoff = np.broadcast_to(np.asarray(cutoff, dtype=float), signal.shape)
    alpha = 1 - np.exp(-2 * np.pi * cutoff / SR)
    out = np.empty_like(signal)
    y = 0.0
    for i, (x, a) in enumerate(zip(signal, alpha)):
        y += a * (x - y)
        out[i] = y
    return out


def highpass(signal, cutoff):
    return signal - lowpass(signal, cutoff)


def decay(seconds, speed=6.0, attack=0.004):
    """짧게 올라갔다가 지수로 줄어드는 음량."""
    n = length(seconds)
    t = np.arange(n) / SR
    env = np.exp(-speed * t / seconds)
    a = max(1, length(attack))
    env[:a] *= np.linspace(0, 1, a)
    return env


def adsr(seconds, attack=0.01, release=0.1, sustain=1.0):
    n = length(seconds)
    env = np.full(n, sustain)
    a = min(n, max(1, length(attack)))
    r = min(n - a, max(1, length(release)))
    env[:a] = np.linspace(0, sustain, a)
    env[n - r:] = np.linspace(sustain, 0, r)
    return env


def place(total, parts):
    """(시작 초, 신호) 목록을 길이 total초 버퍼에 더한다."""
    out = np.zeros(length(total))
    for start, sig in parts:
        s = length(start)
        e = min(len(out), s + len(sig))
        out[s:e] += sig[: e - s]
    return out


def note(name):
    """'A4' 같은 음 이름 → 주파수."""
    names = {"C": -9, "C#": -8, "D": -7, "D#": -6, "E": -5, "F": -4, "F#": -3, "G": -2, "G#": -1, "A": 0, "A#": 1, "B": 2}
    pitch, octave = name[:-1], int(name[-1])
    return 440.0 * 2 ** ((names[pitch] + 12 * (octave - 4)) / 12)


def normalize(signal, peak):
    m = np.max(np.abs(signal))
    return signal if m == 0 else signal * (peak / m)


def write(name, signal, peak=0.8):
    signal = normalize(signal, peak)
    # 끝을 아주 짧게 줄여 딸깍 소리를 막는다.
    fade = min(len(signal), length(0.005))
    signal[-fade:] *= np.linspace(1, 0, fade)
    data = (np.clip(signal, -1, 1) * 32767).astype(np.int16)
    path = os.path.join(OUT, name + ".wav")
    with wave.open(path, "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes(data.tobytes())
    return signal


# ---------- 효과음 ----------

def sfx():
    s = {}
    # 무기
    s["sfx_laser"] = square(sweep(1500, 520, 0.11, 2.0), 0.25) * decay(0.11, 4) * 0.7 + sine(sweep(1500, 520, 0.11, 2.0)) * decay(0.11, 5) * 0.3
    s["sfx_focused"] = lowpass(saw(sweep(700, 170, 0.24, 1.5)), 2400) * decay(0.24, 3.5) + lowpass(noise(0.24), 1800) * decay(0.24, 8) * 0.5
    s["sfx_pulse"] = sine(sweep(320, 55, 0.28, 2.0)) * decay(0.28, 3) + lowpass(noise(0.28), sweep(3000, 300, 0.28)) * decay(0.28, 6) * 0.6
    crackle = noise(0.2) * (rng.random(length(0.2)) < 0.12)
    s["sfx_chain"] = highpass(crackle, 800) * decay(0.2, 3) + square(steady(1, 0.2) * np.repeat(rng.uniform(300, 1400, 20), length(0.01)), 0.3) * decay(0.2, 5) * 0.35
    shot = square(sweep(1900, 950, 0.08, 2.0), 0.2) * decay(0.08, 4)
    s["sfx_twin"] = place(0.13, [(0, shot), (0.045, shot * 0.85)])
    whoosh = lowpass(highpass(noise(0.26), 600), sweep(900, 5000, 0.26)) * adsr(0.26, 0.08, 0.15)
    s["sfx_cutter"] = whoosh + saw(sweep(220, 420, 0.26)) * adsr(0.26, 0.05, 0.12) * 0.25
    # 청소
    for kind, (cut, thud, seconds) in {"light": (5000, 260, 0.12), "metal": (3000, 160, 0.18), "heavy": (1600, 90, 0.3)}.items():
        crunch = lowpass(noise(seconds), sweep(cut, 300, seconds)) * decay(seconds, 5)
        body = sine(sweep(thud, thud * 0.5, seconds)) * decay(seconds, 6)
        sig = crunch + body * 0.8
        if kind == "metal":
            sig = sig + (sine(steady(910, seconds)) + 0.6 * sine(steady(1470, seconds))) * decay(seconds, 7) * 0.25
        s["sfx_break_" + kind] = sig
    s["sfx_scrap"] = place(0.11, [(0, square(steady(1320, 0.045), 0.5) * decay(0.045, 2)),
                                   (0.045, square(steady(1980, 0.065), 0.5) * decay(0.065, 4))])
    # 진행
    s["sfx_upgrade"] = place(0.3, [(i * 0.055, square(steady(note(n), 0.09), 0.25) * decay(0.09, 3))
                                   for i, n in enumerate(["C5", "E5", "G5", "C6"])])
    s["sfx_stage_clear"] = place(0.75, [(i * 0.11, (triangle(steady(note(n), 0.3)) + 0.3 * square(steady(note(n), 0.3), 0.5)) * decay(0.3, 3))
                                        for i, n in enumerate(["G4", "C5", "E5", "G5"])] +
                                 [(0.44, triangle(steady(note("C6"), 0.3)) * decay(0.3, 2.5))])
    s["sfx_click"] = square(steady(1800, 0.025), 0.5) * decay(0.025, 6)
    # 보스
    siren = np.concatenate([square(steady(f, 0.16), 0.5) * adsr(0.16, 0.01, 0.03) for f in [660, 880] * 3])
    s["sfx_boss_alarm"] = lowpass(siren, 3500)
    s["sfx_boss_warning"] = place(0.22, [(0, sine(steady(1046, 0.07)) * adsr(0.07, 0.005, 0.03)),
                                          (0.11, sine(steady(1046, 0.07)) * adsr(0.07, 0.005, 0.03))])
    s["sfx_fragment"] = sine(sweep(140, 60, 0.2)) * decay(0.2, 5) + lowpass(noise(0.2), 1200) * decay(0.2, 9) * 0.6
    boom = lowpass(noise(1.4), sweep(4000, 120, 1.4, 1.5)) * decay(1.4, 4, 0.002) + sine(sweep(110, 35, 1.4)) * decay(1.4, 3) * 0.9
    s["sfx_boss_kill"] = place(1.9, [(0, boom)] + [(0.55 + i * 0.1, square(steady(note(n), 0.35), 0.25) * decay(0.35, 3) * 0.45)
                                                    for i, n in enumerate(["C5", "E5", "G5", "C6"])])
    s["sfx_boss_fail"] = place(0.9, [(i * 0.2, (triangle(steady(note(n), 0.32)) + 0.2 * square(steady(note(n), 0.32), 0.5)) * decay(0.32, 2.5))
                                     for i, n in enumerate(["E5", "C5", "A4"])])
    # 성장
    vib = 1 + 0.03 * np.sin(2 * np.pi * 9 * np.arange(length(1.1)) / SR)
    s["sfx_warp"] = sine(sweep(180, 1900, 1.1, 0.6) * vib) * adsr(1.1, 0.05, 0.35) + \
        lowpass(noise(1.1), sweep(400, 7000, 1.1)) * adsr(1.1, 0.3, 0.4) * 0.3
    sparkle = [(rng.uniform(0, 0.5), sine(steady(rng.uniform(1800, 3200), 0.12)) * decay(0.12, 5) * rng.uniform(0.4, 1)) for _ in range(9)]
    s["sfx_chip_gain"] = place(0.7, sparkle)
    s["sfx_new_weapon"] = place(0.9, [(i * 0.09, (square(steady(note(n), 0.25), 0.25) * 0.6 + triangle(steady(note(n), 0.25))) * decay(0.25, 3))
                                      for i, n in enumerate(["G4", "C5", "E5", "G5", "C6"])] +
                                [(0.45, (square(steady(note("E6"), 0.4), 0.25) * 0.4 + triangle(steady(note("C6"), 0.4))) * decay(0.4, 2.5))])
    steps = np.concatenate([square(steady(f, 0.05), 0.5) for f in np.geomspace(330, 1320, 8)])
    s["sfx_merge"] = place(0.6, [(0, steps * adsr(len(steps) / SR, 0.005, 0.05) * 0.7),
                                 (0.4, triangle(steady(note("C6"), 0.2)) * decay(0.2, 3))])
    # 보스 종류(정거장 보호막, 화물선 수리 드론). 뒤에 덧붙인 소리는 따로 난수를 써서 기존 소리·배경음악이 바뀌지 않게 한다.
    extra = np.random.default_rng(20261130)
    hum = sine(steady(220, 0.45)) * 0.5 + triangle(steady(440, 0.45)) * 0.35
    s["sfx_shield_up"] = (sine(sweep(260, 880, 0.45, 0.7)) * 0.6 + hum) * adsr(0.45, 0.02, 0.18) + \
        highpass(noise(0.45, extra), 4000) * decay(0.45, 6) * 0.15
    s["sfx_shield_down"] = sine(sweep(880, 180, 0.35, 1.4)) * decay(0.35, 4) * 0.8 + \
        lowpass(noise(0.35, extra), 1500) * decay(0.35, 7) * 0.4
    beep = square(steady(1568, 0.05), 0.25) * decay(0.05, 3)
    s["sfx_drone_launch"] = place(0.4, [(0, lowpass(noise(0.25, extra), sweep(600, 2600, 0.25)) * adsr(0.25, 0.02, 0.15) * 0.6),
                                        (0.22, beep), (0.3, beep * 0.8)])
    s["sfx_heal"] = place(0.3, [(0, triangle(steady(note("E6"), 0.12)) * decay(0.12, 4)),
                                (0.07, triangle(steady(note("B6"), 0.16)) * decay(0.16, 4) * 0.7)])
    # 특수 잔해와 임무 보상(11-29). 따로 난수를 써서 기존 소리·배경음악이 바뀌지 않게 한다.
    more = np.random.default_rng(20261201)
    s["sfx_explosion"] = lowpass(noise(0.6, more), sweep(2400, 200, 0.6)) * decay(0.6, 4) + \
        sine(sweep(110, 40, 0.6)) * decay(0.6, 3) * 0.9
    s["sfx_crate_open"] = place(0.35, [(0, lowpass(noise(0.06, more), 2500) * decay(0.06, 5) * 0.7),
                                       (0.05, square(steady(note("G5"), 0.1), 0.25) * decay(0.1, 3) * 0.6),
                                       (0.12, triangle(steady(note("D6"), 0.18)) * decay(0.18, 3))])
    s["sfx_mission_claim"] = place(0.7, [(i * 0.08, (triangle(steady(note(n), 0.22)) + 0.3 * square(steady(note(n), 0.22), 0.25)) * decay(0.22, 3))
                                         for i, n in enumerate(["C6", "E6", "G6", "C7"])])
    # 보조 무기 4종(12-14). 따로 난수를 써서 기존 소리·배경음악이 바뀌지 않게 한다.
    arms = np.random.default_rng(20261214)
    launch = lowpass(noise(0.18, arms), sweep(1200, 4200, 0.18)) * adsr(0.18, 0.01, 0.08) * 0.7 + \
        square(sweep(380, 760, 0.18, 0.8), 0.3) * decay(0.18, 4) * 0.3
    blast = lowpass(noise(0.32, arms), sweep(2600, 220, 0.32)) * decay(0.32, 5) + sine(sweep(130, 50, 0.32)) * decay(0.32, 4) * 0.8
    s["sfx_missile"] = place(0.46, [(0, launch), (0.14, blast)])
    zap = sine(sweep(2600, 900, 0.3, 0.6)) * decay(0.3, 3) * 0.5 + square(sweep(1300, 260, 0.3, 1.8), 0.15) * decay(0.3, 4) * 0.45
    charge = sine(sweep(400, 2400, 0.12, 0.7)) * adsr(0.12, 0.08, 0.02) * 0.35
    s["sfx_railgun"] = place(0.44, [(0, charge), (0.11, zap + highpass(noise(0.3, arms), 3000) * decay(0.3, 7) * 0.35)])
    buzz = square(steady(1, 0.09) * (1760 + 120 * np.sin(2 * np.pi * 40 * np.arange(length(0.09)) / SR)), 0.3)
    s["sfx_drone"] = buzz * adsr(0.09, 0.005, 0.05) * 0.6 + sine(sweep(2200, 1400, 0.09)) * decay(0.09, 4) * 0.4
    bubble = sine(steady(1, 0.42) * (180 + 70 * np.sin(2 * np.pi * 11 * np.arange(length(0.42)) / SR)))
    s["sfx_plasma"] = bubble * adsr(0.42, 0.02, 0.2) * 0.6 + \
        lowpass(noise(0.42, arms), sweep(3200, 600, 0.42)) * adsr(0.42, 0.01, 0.25) * 0.45
    # 보조 무기 3종(12-26). 따로 난수를 써서 기존 소리·배경음악이 바뀌지 않게 한다.
    late = np.random.default_rng(20261226)
    # 냉각 빔: 얇게 내려가는 빛 소리 뒤에 얼음이 어는 맑은 잔울림.
    s["sfx_cryo"] = place(0.4, [(0, sine(sweep(1900, 1100, 0.18)) * decay(0.18, 4) * 0.5 + highpass(noise(0.18, late), 4500) * decay(0.18, 5) * 0.25),
                                (0.08, triangle(steady(2637, 0.3)) * decay(0.3, 6) * 0.35),
                                (0.13, triangle(steady(3520, 0.25)) * decay(0.25, 7) * 0.3)])
    # 부메랑 톱날: 휙휙 도는 바람 소리가 커졌다 작아졌다 하며 갔다가 돌아온다.
    whirl = 0.5 + 0.5 * np.sin(2 * np.pi * 15 * np.arange(length(0.44)) / SR)
    s["sfx_boomerang"] = lowpass(noise(0.44, late), sweep(1400, 3600, 0.44)) * whirl * adsr(0.44, 0.04, 0.16) * 0.9 + \
        sine(sweep(620, 940, 0.44)) * whirl * adsr(0.44, 0.03, 0.2) * 0.25
    # 낙뢰 폭풍: 날카롭게 갈라지는 소리와 낮게 구르는 천둥.
    s["sfx_storm"] = place(0.5, [(0, highpass(noise(0.1, late), 2500) * decay(0.1, 6) * 0.8),
                                 (0.06, highpass(noise(0.08, late), 1800) * decay(0.08, 6) * 0.6),
                                 (0.02, lowpass(noise(0.46, late), sweep(900, 160, 0.46)) * decay(0.46, 4) * 0.9),
                                 (0.02, sine(sweep(120, 45, 0.4)) * decay(0.4, 4) * 0.5)])
    return s


# ---------- 배경음악 ----------

def bgm():
    """96 BPM, 4/4, 16마디(약 40초). Am - F - C - G 진행을 두 번. 잔잔한 패드, 베이스, 메아리 아르페지오, 가벼운 박자."""
    bpm = 96
    beat = 60 / bpm
    bars = 16
    total = bars * 4 * beat
    tail = 2.0
    n = length(total + tail)
    out = np.zeros(n)

    chords = [["A3", "C4", "E4"], ["F3", "A3", "C4"], ["C4", "E4", "G4"], ["G3", "B3", "D4"]]
    roots = ["A2", "F2", "C2", "G2"]

    def add(start, sig, gain=1.0):
        s = length(start)
        e = min(n, s + len(sig))
        out[s:e] += sig[: e - s] * gain

    for bar in range(bars):
        chord = chords[(bar // 2) % 4]
        root = roots[(bar // 2) % 4]
        t0 = bar * 4 * beat
        if bar % 2 == 0:
            # 패드. 두 마디 동안 천천히 부풀었다 사라지는 톱니 화음(살짝 어긋난 음정으로 두껍게).
            dur = 8 * beat + 0.8
            pad = sum(saw(steady(note(p) * d, dur)) for p in chord for d in (0.997, 1.003))
            add(t0, lowpass(pad, 900) * adsr(dur, 1.2, 1.4, 1.0), 0.05)
        # 베이스. 1·3박과 그 사이 8분음표.
        for b, length_beats in [(0, 1.5), (1.5, 0.5), (2, 1.5), (3.5, 0.5)]:
            dur = length_beats * beat
            add(t0 + b * beat, triangle(steady(note(root), dur)) * adsr(dur, 0.01, 0.08), 0.22)
        # 아르페지오. 16분음표로 화음을 한 옥타브 위에서 오르내린다. 3/16박 뒤 메아리.
        pattern = [0, 1, 2, 1, 2, 0, 1, 2]
        for i in range(16):
            p = chord[pattern[i % len(pattern)]]
            freq = note(p) * 2
            dur = beat / 4
            tone = square(steady(freq, dur * 0.9), 0.125) * decay(dur * 0.9, 3)
            add(t0 + i * dur, lowpass(tone, 3000), 0.06)
            add(t0 + i * dur + 3 * dur, lowpass(tone, 1800), 0.025)
        # 박자. 1·3박 낮은 쿵, 8분 뒷박 가벼운 칙.
        for b in (0, 2):
            add(t0 + b * beat, sine(sweep(120, 45, 0.18)) * decay(0.18, 5), 0.18)
        for b in np.arange(0.5, 4, 1.0):
            add(t0 + b * beat, highpass(noise(0.04), 6000) * decay(0.04, 6), 0.035)

    # 끝에서 넘친 소리를 앞으로 접어 이음매 없이 반복되게 한다.
    loop = length(total)
    out[: n - loop] += out[loop:]
    return out[:loop]


def main():
    os.makedirs(OUT, exist_ok=True)
    # 지속음이 긴 소리는 같은 최대 음량이어도 더 크게 들리므로 최대 음량을 낮춰 서로 비슷한 크기로 맞춘다.
    quieter = {"sfx_boss_alarm": 0.4, "sfx_merge": 0.5, "sfx_warp": 0.55, "sfx_click": 0.45, "sfx_scrap": 0.5,
               "sfx_upgrade": 0.6, "sfx_twin": 0.6, "sfx_boss_warning": 0.6,
               "sfx_shield_up": 0.55, "sfx_heal": 0.5, "sfx_mission_claim": 0.6,
               "sfx_drone": 0.55, "sfx_plasma": 0.65, "sfx_cryo": 0.6, "sfx_boomerang": 0.65}
    made = {name: write(name, sig, quieter.get(name, 0.8)) for name, sig in sfx().items()}
    music = write("bgm_space_cleanup", bgm(), peak=0.7)
    print(f"made {len(made)} sound effects and bgm ({len(music) / SR:.1f}s) in {os.path.normpath(OUT)}")
    if "--preview" in sys.argv:
        # 미리 듣기: 효과음을 0.4초 간격으로 이어 붙이고 배경음악 앞 12초를 덧붙인다.
        target = sys.argv[sys.argv.index("--preview") + 1]
        gap = np.zeros(length(0.4))
        chunks = []
        for name, sig in made.items():
            chunks += [sig, gap]
        chunks.append(music[: length(12)])
        data = (np.clip(np.concatenate(chunks), -1, 1) * 32767).astype(np.int16)
        with wave.open(target, "wb") as f:
            f.setnchannels(1)
            f.setsampwidth(2)
            f.setframerate(SR)
            f.writeframes(data.tobytes())
        print("preview order:", ", ".join(made))


if __name__ == "__main__":
    main()
