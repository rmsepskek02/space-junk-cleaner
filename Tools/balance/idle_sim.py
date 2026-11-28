import math, sys
# 프로토타입 밸런스 시뮬레이션 (Assets/_Docs/_Task/11-28-17-52-plan-core-loop-feature-roadmap.md F6 논의용)
# 온라인 플레이를 가정하고, 고철이 생기면 가장 싼 업그레이드(공격력·공격 속도·고철 획득)를 산다.
# 잔해 한 개 시간 = 이동 + 조준 + (발사 수 - 1) × 발사 간격 + 출발. 실제 게임 시간 상수를 쓴다.
# 사용법: python3 Tools/balance/idle_sim.py
# 한계: 경로 길이는 평균값으로 근사하고, 펄스·집중 레이저와 3슬롯 동시 사격은 반영하지 않는다.
KINDS = {"L": (1, 3, 0.2), "M": (2, 4, 0.6), "H": (5, 8, 0.2)}  # 기본 체력, 기본 보상, 비율
P = dict(
    hp_growth=1.42, reward_growth=1.20, base_debris=40, debris_step=8, stages_per_chapter=5, boss_debris=48, boss_hp=14, boss_reward=15,
    atk_cost=10, atk_cost_growth=1.15, atk_gain=1.0,            # 공격력: 레벨당 피해 +1 (기본 1)
    spd_cost=25, spd_cost_growth=1.20, spd_gain=0.04, spd_floor=0.25,  # 공격 속도: 간격 ×(1-0.04)^lv
    gain_cost=30, gain_cost_growth=1.22, gain_gain=0.10,        # 고철 획득: +10%/lv
    travel=0.45, aim=0.28, depart=0.2, interval=0.66,
)
def stage_layout(s):
    """(개수, 체력, 보상) 목록과 보스 여부. 보스 스테이지는 잔해 48개와 3×3칸 보스 1기."""
    sub = (s - 1) % P["stages_per_chapter"] + 1
    boss = sub == P["stages_per_chapter"]
    n = P["boss_debris"] if boss else P["base_debris"] + P["debris_step"] * (sub - 1)
    hpm = P["hp_growth"] ** (s - 1)
    rwm = P["reward_growth"] ** (s - 1)
    out = []
    for k, (hp, rw, frac) in KINDS.items():
        out.append((round(n * frac), math.ceil(hp * hpm), math.floor(rw * rwm)))
    if boss:
        out.append((1, math.ceil(KINDS["H"][0] * P["boss_hp"] * hpm), math.floor(KINDS["H"][1] * P["boss_reward"] * rwm)))
    return out, boss
def run(perm_atk=1.0, perm_gain=1.0, pierce=0, limit_min=30, wall_min=5, verbose=False):
    lv = dict(atk=0, spd=0, gain=0); scrap = 0; t = 0.0; s = 1; chips = 0; log = []
    cost = lambda k: P[k+"_cost"] * P[k+"_cost_growth"] ** lv[k]
    while t < limit_min * 60:
        layout, boss = stage_layout(s); st = 0.0
        for count, hp, rw in layout:
            for _ in range(count):
                dmg = (1 + P["atk_gain"] * lv["atk"]) * perm_atk
                interval = max(P["spd_floor"], P["interval"] * (1 - P["spd_gain"]) ** lv["spd"])
                shots = math.ceil(hp / dmg)
                dt = P["travel"] + P["aim"] + (shots - 1) * interval + P["depart"]
                if pierce: dt /= (1 + 0.35 * pierce)   # 관통: 뒤 잔해 동시 타격 효과를 시간 단축으로 근사
                st += dt
                scrap += rw * (1 + P["gain_gain"] * lv["gain"]) * perm_gain
                while True:
                    k = min(("atk", "spd", "gain"), key=cost)
                    if scrap < cost(k): break
                    scrap -= cost(k); lv[k] += 1
        t += st
        chips += 3 if boss else 1
        ch = (s - 1) // P["stages_per_chapter"] + 1; sub = (s - 1) % P["stages_per_chapter"] + 1
        log.append((f"{ch}-{sub}", st, t, dict(lv), chips))
        if st > wall_min * 60: break
        s += 1
    if verbose:
        for name, st, tt, l, c in log:
            print(f"  {name:>5} 스테이지 {st/60:5.1f}분 누적 {tt/60:5.1f}분 칩 {c:3d}  공격Lv{l['atk']:3d} 속도Lv{l['spd']:3d} 고철Lv{l['gain']:3d}")
    return log
if __name__ == "__main__":
    print("1회차 (연구 없음)"); a = run(verbose=True)
    print("2회차 (영구 공격력 +30%)"); b = run(perm_atk=1.3)
    print(f"  도달 {b[-1][0]}  누적 {b[-1][2]/60:.1f}분  칩 {b[-1][4]}")
    print("2회차 (관통 1)"); c = run(pierce=1)
    print(f"  도달 {c[-1][0]}  누적 {c[-1][2]/60:.1f}분  칩 {c[-1][4]}")
