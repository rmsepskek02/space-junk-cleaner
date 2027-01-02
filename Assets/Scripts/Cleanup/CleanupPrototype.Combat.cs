using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceJunkCleaner
{
    // 목표 선택·이동·발사와 잔해 연출 (12-23 큰 클래스 파일 분리).
    internal sealed partial class CleanupPrototype
    {
        private void RestartStage()
        {
            grid = CleanupStage.Build(run.Stage, run.LayoutVersion);
            run.RestartStage(grid.Remaining);
            removed.Clear();
            cell = run.Info.StartCell;
        }
        private static long UtcNow() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        private void FindNextTarget()
        {
            fragmentsLanded = false;
            if (grid.Remaining == 0)
            {
                // 스테이지 완료. 띠를 잠깐 보여 준 뒤 다음으로 넘어간다.
                // 반복 청소 중이면 피해량이 기준을 넘으면 보스에 재도전하고, 아니면 챕터의 반복 청소를 이어 간다.
                phase = Phase.StageClear;
                timer = CleanupBalance.StageClearPause;
                engine.color = mint;
                if (Battle.Farming)
                {
                    // 보스 앞(N-4)이 아니면 다음 스테이지로, 보스 앞이면 재도전하거나 챕터 첫 스테이지부터 다시 청소한다.
                    if (!Battle.AtBossGate)
                    {
                        transition = Transition.ContinueFarm;
                        int left = CleanupStage.StagesPerChapter - 1 - Battle.Info.Sub;
                        hud.ShowStrip($"{Battle.Info.Name} 완료 · 보스까지 {left}스테이지", Gold);
                    }
                    else
                    {
                        bool retryBoss = Battle.CanRetryBoss;
                        transition = retryBoss ? Transition.RetryBoss : Transition.RepeatFarm;
                        hud.ShowStrip(retryBoss ? "보스 재도전!" : $"강화 부족 · {Battle.Info.ChapterStartName}부터 다시 청소",
                            retryBoss ? Gold : Danger);
                    }
                    CleanupAudio.Play(Sfx.StageClear);
                }
                else
                {
                    transition = Transition.Next;
                    // 보스 격파 배너가 떠 있으면 완료 띠는 겹치므로 띄우지 않는다.
                    if (!celebration.IsShowing)
                    {
                        hud.ShowStageClear(Battle.Info.Name);
                        CleanupAudio.Play(Sfx.StageClear);
                    }
                }
                return;
            }

            if (!grid.TryFindTarget(cell, path, out target))
            {
                phase = Phase.Stalled;
                Debug.LogError("Cleanup Prototype has debris with no reachable attack position.");
                hud.Refresh(run, stalled: true);
                return;
            }

            if (Battle.InBossFight && !bossEngaged && grid.IsBoss(target))
            {
                // 주변 잔해를 다 치우고 처음 보스를 조준했다. 여기서부터 제한시간과 파편 낙하를 잰다.
                bossEngaged = true;
                bossFight ??= new CleanupBossFight(Battle.Info, Battle.Research, grid, Battle.Challenge);
                // 타이머를 먼저 켜야 시작 띠부터 하단 패널 위에 뜬다.
                hud.SetBossTimer(BossTimeLimit, BossTimeLimit);
                hud.ShowStrip($"보스 도전!  {BossTimeLimit:0}초 · {CleanupBoss.Hint(bossKind)}", Danger);
                // 처음 만나는 패턴이면 띠 아래에 설명(12-15). 타이틀 화면이 덮고 있으면 다음 도전으로 미룬다.
                if (!hud.QuietStrips && challenge == null)
                    hud.ShowBossExplain(Battle.MeetBossPatterns());
                CleanupAudio.Play(Sfx.BossWarning);
            }
            if (bossEngaged && grid.IsBoss(target))
            {
                bossFight ??= new CleanupBossFight(Battle.Info, Battle.Research, grid, Battle.Challenge);
                bossFight.Guide(grid, cell, path, bossTime);
            }

            if (path.Count == 0)
            {
                BeginCleaning();
                return;
            }

            waypoint = path.Dequeue();
            phase = Phase.Flying;
            engine.color = mint;
        }

        private void Fly(float distance)
        {
            while (distance > 0f)
            {
                Vector3 destination = ToWorld(waypoint);
                Vector3 offset = destination - robot.position;
                Face(offset);
                if (offset.magnitude > distance)
                {
                    robot.position = Vector3.MoveTowards(robot.position, destination, distance);
                    return;
                }

                distance -= offset.magnitude;
                robot.position = destination;
                cell = waypoint;
                if (path.Count == 0)
                {
                    BeginCleaning();
                    return;
                }

                waypoint = path.Dequeue();
            }
        }

        private readonly List<Vector2Int> dotCleared = new();

        private void BeginCleaning()
        {
            Face(ToWorld(target) - robot.position);
            engine.color = new Color(0.19f, 0.42f, 0.51f);
            phase = Phase.Cleaning;
            shots.Begin(combatTime, Battle.AimTime);
        }

        private void Fire()
        {
            int clearedBefore = removed.Count;
            // 특수 잔해 연출은 온라인 사격 동안에만 받는다(오프라인 정산에서는 비어 있다).
            CleanupCombat.Exploded = coordinate => ShowAfterBlast(() => ShowExplosion(coordinate));
            CleanupCombat.CrateOpened = (coordinate, special, payout) => ShowAfterBlast(() => ShowCrate(coordinate, special, payout));
            CleanupCombat.CriticalFired = ShowCritical;
            try
            {
                shots.FireDue(combatTime, grid, Battle, removed, cell, target, ShowHit, OnDebrisCleared, ShowPulse);
            }
            finally
            {
                // 예외가 나도 정적 연출 연결을 풀어, 사라진 화면을 오프라인 정산이 부르지 않게 한다.
                CleanupCombat.Exploded = null;
                CleanupCombat.CrateOpened = null;
                CleanupCombat.CriticalFired = null;
            }
            if (bossEngaged && bossFight != null)
                bossFight.NoteShots(shots);
            if (removed.Count != clearedBefore)
            {
                SpendAndAnnounce();
                RefreshWeaponProgress();
                UpdateLens();
            }
            if (bossView && bossFight != null && bossEngaged && grid.HasBoss)
            {
                // 충전 끊기, 빙결 풀기, 쌍둥이 시간 재기, 분열(오프라인은 사격 뒤 같은 함수).
                if (bossFight.ChargeHit(grid, bossTime))
                {
                    hud.ShowStrip($"충전 차단! {CleanupBoss.ChargeBrokenSeconds:0}초 동안 피해 2배", mint);
                    CleanupAudio.Play(Sfx.ShieldDown);
                }
                if (bossFight.ThawHit(grid))
                {
                    hud.ShowStrip("해빙! 무기가 다시 움직여요", mint);
                    CleanupAudio.Play(Sfx.ShieldDown);
                }
                if (bossFight.TwinHit(grid, bossTime))
                {
                    hud.ShowStrip($"하나 격파! {CleanupBoss.TwinWindow:0}초 안에 나머지도 부숴요", Danger);
                    CleanupAudio.Play(Sfx.BossWarning, 0.7f);
                }
                if (bossFight.ShellHit(grid, bossTime))
                {
                    hud.ShowStrip("껍질을 다 벗겼어요! 지금 때려요", mint);
                    CleanupAudio.Play(Sfx.ShieldDown);
                    for (int i = 0; i < 5; i++)
                        effects.PlayBreak(bossView.transform.position + (Vector3)(UnityEngine.Random.insideUnitCircle * 1.3f), CleanupBalance.DebrisKind.Light);
                }
                if (bossFight.LightHit(grid, bossTime))
                {
                    hud.ShowStrip("불이 켜졌어요! 지금 때려요", mint);
                    CleanupAudio.Play(Sfx.ShieldDown);
                }
                if (bossFight.CoolHit(grid))
                    CleanupAudio.Play(Sfx.ShieldDown, 0.6f);
                dotCleared.Clear();
                ShowDustTime(bossFight.DustHit(grid, dotCleared), dotCleared);
                dotCleared.Clear();
                if (bossFight.DotHit(grid, bossTime, dotCleared))
                    ShowDotOut(dotCleared);
                if (bossFight.TrySplit(grid))
                    ShowSplit();
            }
            if (bossView)
            {
                if (grid.HasBoss)
                    SetBossHealth();
                else
                    BossDefeated();
            }
            if (challenge != null && !grid.HasBoss)
            {
                WinChallenge();
                return;
            }
            if (!grid.ContainsDebris(target))
            {
                phase = Phase.Departing;
                timer = CleanupBalance.DepartureTime;
            }
            else if (fragmentsLanded && grid.IsBoss(target))
            {
                // 보스를 쏘는 동안 파편이 떨어지면 주변 잔해부터 치우도록 다시 조준한다.
                phase = Phase.Departing;
                timer = CleanupBalance.DepartureTime;
            }
        }

        private void ShowHit(CleanupWeapon weapon, Vector2Int from, Vector2Int coordinate)
        {
            // 무기마다 다른 발사음. 관통·범위 공격처럼 한 번에 여러 곳을 맞혀도 같은 소리는 짧은 간격 안에 한 번만 난다.
            CleanupAudio.Play(CleanupAudio.WeaponSound(weapon));
            Vector3 end = ToWorld(coordinate);
            // 보스는 잔해 화면이 없고 CleanupBossView가 맞은 표시를 한다.
            if (debrisViews.TryGetValue(coordinate, out SpriteRenderer view))
            {
                hitViewColors.TryAdd(coordinate, view.color);
                Color hitColor = view.sprite == debrisSprite ? Color.white : LaserHeat;
                view.color = Color.Lerp(view.color, hitColor, 0.28f);
            }
            else if (bossView && grid.IsBoss(coordinate))
            {
                if (twinView && grid.IsSplit && coordinate == twinViewCell)
                    twinView.Hit();
                else
                    bossView.Hit();
            }
            if (weapon == CleanupWeapon.Cutter)
            {
                // 한 번 휘두를 때 여러 잔해를 맞혀도 휩쓰는 연출은 한 번만 보여 준다.
                if (cutterSweptFrame == Time.frameCount)
                    return;
                cutterSweptFrame = Time.frameCount;
                if (effects.HasCutterArt)
                {
                    bool full = Battle.TraitTier(weapon) >= 5;
                    effects.PlayCutter(robot.position, robot.up, CutterColor, full ? 0.36f : 0.24f, full);
                    return;
                }
                cutterFlash.transform.position = robot.position;
                cutterFlash.transform.rotation = robot.rotation;
                cutterTime = PulseDuration;
                cutterFlash.enabled = true;
                return;
            }

            if (ShowArmsHit(weapon, from, coordinate))
                return;

            if (weapon == CleanupWeapon.Chain && effects.HasBoltArt)
            {
                // 연쇄 방전기는 로봇 발사구에서 첫 잔해로, 그다음 잔해끼리 번개가 이어진다.
                Vector3 boltStart = from == cell ? robot.position + robot.up * 0.36f : ToWorld(from);
                effects.PlayBolt(boltStart, end, ShotColor(weapon), 0.18f);
                return;
            }

            if (weapon == CleanupWeapon.Laser && from != cell)
            {
                if (coordinate != pierceEnd)
                {
                    Vector3 direction = (end - robot.position).normalized;
                    effects.PlayImpact(end - direction * 0.2f, direction);
                }
                return;
            }

            Vector3 start = from == cell ? robot.position + robot.up * 0.36f : ToWorld(from);
            if (weapon == CleanupWeapon.Twin && from == cell)
            {
                // 쌍발 레이저는 로봇 양옆 두 발사구에서 번갈아 나간다.
                twinSide = -twinSide;
                start = robot.position + robot.up * 0.28f + robot.right * (0.22f * twinSide);
            }
            if (weapon == CleanupWeapon.Laser)
                pierceEnd = CleanupCombat.PierceEnd(grid, cell, coordinate, Battle.Research.PierceCells);
            Vector3 beamEnd = weapon == CleanupWeapon.Laser ? ToWorld(pierceEnd) : end;
            Color shotColor = ShotColor(weapon);
            if (effects.HasLaserArt)
            {
                effects.PlayLaser(start, beamEnd, BeamDuration, weapon == CleanupWeapon.Focused ? 4 : Battle.LaserTier, shotColor);
                if (weapon == CleanupWeapon.Laser && pierceEnd != coordinate)
                {
                    Vector3 direction = (beamEnd - start).normalized;
                    effects.PlayImpact(end - direction * 0.2f, direction);
                }
            }
            else
            {
                Vector3 offset = beamEnd - start;
                beam.transform.position = (start + beamEnd) * 0.5f;
                beam.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg);
                beam.transform.localScale = new Vector3(offset.magnitude, 0.075f, 1f);
                beam.color = shotColor;
                beamTime = BeamDuration;
                beam.enabled = true;
            }
        }

        private void ShowPulse(Vector2Int coordinate)
        {
            if (CleanupArt.FxRing)
            {
                effects.PlayShockwave(ToWorld(coordinate), Lilac);
                return;
            }
            pulseFlash.transform.position = ToWorld(coordinate);
            pulseFlash.transform.localScale = Vector3.one * 0.8f;
            pulseTime = PulseDuration;
            pulseFlash.enabled = true;
        }

        // 연료통 연쇄를 차례로 보여 주는 간격과 가장 늦은 시점(AND-T31). 피해·보상은 이미 한 번에 끝났고 화면과 소리만 늦춘다.
        private const float BlastStepDelay = 0.1f;
        private const float BlastDelayMax = 0.5f;

        /// <summary>폭발에 휘말린 단계만큼 연출을 늦춘다. 직접 맞힌 대상은 바로 보여 준다.</summary>
        private void ShowAfterBlast(Action show, SpriteRenderer view = null)
        {
            float delay = Mathf.Min(CleanupCombat.BlastDepth * BlastStepDelay, BlastDelayMax);
            if (delay > 0f)
                blastShows.Add((delay, show, view));
            else
                show();
        }

        private void TickBlastShows(float delta)
        {
            for (int i = 0; i < blastShows.Count; i++)
            {
                (float wait, Action show, SpriteRenderer view) = blastShows[i];
                if ((wait -= delta) > 0f)
                {
                    blastShows[i] = (wait, show, view);
                    continue;
                }
                blastShows.RemoveAt(i--);
                if (view)
                    Destroy(view.gameObject);
                show();
            }
        }

        /// <summary>스테이지 화면을 새로 만들 때 남은 연출과 떼어 둔 잔해 그림을 버린다.</summary>
        private void ClearBlastShows()
        {
            foreach ((_, _, SpriteRenderer view) in blastShows)
                if (view)
                    Destroy(view.gameObject);
            blastShows.Clear();
        }

        private void OnDebrisCleared(Vector2Int coordinate, CleanupBalance.DebrisKind kind, double reward)
        {
            if (CleanupCombat.BlastDepth == 0)
            {
                RemoveDebrisView(coordinate);
                ShowCleared(coordinate, kind, reward);
                return;
            }
            // 격자에서는 이미 사라진 칸이다. 같은 칸에 새 잔해가 와도 부딪치지 않게 그림을 목록에서 떼어 두고 터질 때 지운다.
            ShowAfterBlast(() => ShowCleared(coordinate, kind, reward), DetachDebrisView(coordinate));
        }

        private void ShowCleared(Vector2Int coordinate, CleanupBalance.DebrisKind kind, double reward)
        {
            Vector3 position = ToWorld(coordinate);
            effects.PlayBreak(position, kind);
            // 되살아난 쌍둥이 덩어리와 보스 도전은 고철을 주지 않아 숫자를 띄우지 않는다.
            if (!CleanupSettings.Current.HideNumbers && reward > 0d && challenge == null)
                effects.PlayScrap(position, reward);
            CleanupAudio.Play(CleanupAudio.BreakSound(kind));
            CleanupAudio.Play(Sfx.Scrap);
        }

        // 연료통 폭발: 주황 충격파 두 겹, 큰 파괴 연출, 짧은 화면 흔들림.
        private void ShowExplosion(Vector2Int coordinate)
        {
            Vector3 position = ToWorld(coordinate);
            effects.PlayShockwave(position, FuelBlast);
            effects.PlayBreak(position, CleanupBalance.DebrisKind.Heavy);
            CleanupAudio.Play(Sfx.Explosion);
            shakeTime = Mathf.Max(shakeTime, 0.18f);
        }

        // 보급 상자 "+1 부품", 데이터 칩 보관함 "+N 칩". 반복 청소에서 게이지만 찼으면 "부품 2/4"처럼 보여 준다.
        private void ShowCrate(Vector2Int coordinate, DebrisSpecial special, SpecialPayout payout)
        {
            CleanupAudio.Play(Sfx.CrateOpen);
            bool chip = special == DebrisSpecial.DataChip;
            string label = payout.Parts > 0 ? UiIcons.Parts(payout.Parts, true)
                : payout.Chips > 0 ? UiIcons.Chips(payout.Chips, true)
                : $"{(chip ? UiIcons.Chip : UiIcons.Part)} {payout.Charge}/{Battle.Research.RepeatChargeSteps}";
            effects.PlayLabel(ToWorld(coordinate) + Vector3.up * 0.4f, label, chip ? DataChipColor : CratePartsColor);
        }

        private void ShowCritical(Vector2Int coordinate) =>
            effects.PlayLabel(ToWorld(coordinate) + Vector3.up * 0.55f, "치명타!", new Color(1f, 0.45f, 0.35f));

        private void RemoveDebrisView(Vector2Int coordinate)
        {
            SpriteRenderer view = DetachDebrisView(coordinate);
            if (view)
                Destroy(view.gameObject);
        }

        /// <summary>잔해 그림을 화면에 둔 채 목록에서만 뺀다. 없으면 null.</summary>
        private SpriteRenderer DetachDebrisView(Vector2Int coordinate)
        {
            if (!debrisViews.Remove(coordinate, out SpriteRenderer view))
                return null;
            hitViewColors.Remove(coordinate);
            bombScales.Remove(coordinate);
            return view;
        }
    }
}
