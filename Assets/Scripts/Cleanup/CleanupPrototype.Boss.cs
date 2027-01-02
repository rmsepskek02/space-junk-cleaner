using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceJunkCleaner
{
    // 보스전 진행과 보스 연출 (12-23 큰 클래스 파일 분리).
    internal sealed partial class CleanupPrototype
    {
        /// <summary>보스전 시간, 보호막(정거장), 드론 회복(화물선), 파편·드론 낙하(폐위성·화물선).</summary>
        private void TickBoss(float delta)
        {
            bossTime += delta;
            hud.SetBossTimer(BossTimeLimit - bossTime, BossTimerLength);
            if (bossTime >= BossTimeLimit)
            {
                grid.BossDamageScale = 1d;
                FailBossFight();
                return;
            }

            // 보호막. 이 프레임의 사격에 배율이 적용된다(오프라인도 사격 시각의 배율을 쓴다).
            bossFight ??= new CleanupBossFight(Battle.Info, Battle.Research, grid, Battle.Challenge);
            if (twinView)
                twinView.Mirror(bossView);
            bossFight.Prepare(grid, cell);
            bool shield = bossFight.ShieldUp(bossTime);
            grid.BossDamageScale = bossFight.DamageScale(bossTime);
            if (shield != shieldShown)
            {
                shieldShown = shield;
                bossView.SetShield(shield);
                hud.SetBossState(shield, grid.DroneCount > 0);
                CleanupAudio.Play(shield ? Sfx.ShieldUp : Sfx.ShieldDown);
            }

            // 반사막(금성). 켜지고 꺼질 때 보스 화면을 바꾸고, 지난 프레임 사격으로 맞힌 만큼 파편을 놓는다.
            bool reflect = bossFight.ReflectUp(bossTime);
            if (reflect != reflectShown)
            {
                reflectShown = reflect;
                bossView.SetReflect(reflect);
                CleanupAudio.Play(reflect ? Sfx.ShieldUp : Sfx.ShieldDown);
            }
            UpdateForbidden();
            IReadOnlyList<Vector2Int> reflected = bossFight.Reflect(grid, bossTime, forbidden, volleyRandom);
            if (reflected.Count > 0)
                ShowLanded(reflected, Sfx.Fragment);

            // 시한 폭탄(화성)·좌우 이동(목성)·빙결(명왕성). 시간이 된 사건을 처리하고 화면을 고친다.
            CleanupBossFight.Changes changes = bossFight.Advance(grid, bossTime, forbidden, cell, Battle);
            if (changes.Any)
            {
                ShowBossChanges(changes);
                // 이 프레임에 어두워졌거나 폭발했으면 이 프레임의 사격부터 배율을 쓴다(오프라인은 사격 시각의 배율).
                grid.BossDamageScale = bossFight.DamageScale(bossTime);
            }
            PulseBombs();

            // 충전 공격. 핵 빛(끊기까지 채운 만큼 줄어든다)과 끊은 뒤 피해 2배 표시.
            bossView.SetCoreCharge(bossFight.Charging, (float)bossFight.ChargeProgress(grid));
            bossView.SetExposed(bossFight.ChargeBroken(bossTime) || bossFight.FlareResting(bossTime));

            // 폭주(수성). 남은 시간 20초부터 붉게 달아오른다.
            bool rampage = bossFight.Rampaging(bossTime);
            if (rampage != rampageShown)
            {
                rampageShown = rampage;
                bossView.SetRampage(rampage);
                if (rampage)
                    hud.ShowStrip("보스 폭주! 체력을 회복해요", Danger);
            }

            // 회복. 살아 있는 드론마다 초당 최대 체력의 0.5%, 폭주 중 초당 2%(연구로 줄어든다).
            int drones = grid.DroneCount;
            bossView.SetHealing(drones > 0 || rampage);
            hud.SetBossState(shieldShown || reflectShown, drones > 0 || rampage);
            double heal = bossFight.HealBetween(grid, bossTime - delta, bossTime);
            if (heal > 0d)
            {
                grid.HealBoss(heal);
                SetBossHealth();
                if ((healSoundTime -= delta) <= 0f)
                {
                    healSoundTime = 1f;
                    CleanupAudio.Play(Sfx.Heal);
                }
            }

            float landing = CleanupBoss.LandingTime(bossKind, volley);
            if (!telegraphing && bossTime >= landing - CleanupBoss.Telegraph)
            {
                telegraphing = true;
                arcsLaunched = false;
                UpdateForbidden();
                volleyPicks = CleanupBoss.PickVolley(Battle.Info, grid, forbidden, volleyRandom, CleanupBoss.VolleyReduction(bossKind, Battle.Research));
                foreach ((Vector2Int pick, _) in volleyPicks)
                    effects.PlayWarning(ToWorld(pick), CleanupBoss.Telegraph);
                if (volleyPicks.Count > 0)
                    CleanupAudio.Play(Sfx.BossWarning, 0.6f);
            }
            if (!telegraphing)
                return;

            bossView.SetCharge(1f - (landing - bossTime) / CleanupBoss.Telegraph);
            if (!arcsLaunched && bossTime >= landing - ArcTime)
            {
                arcsLaunched = true;
                // 중력장은 남은 잔해를 먼저 옮긴다(낙하 때 ShowPulled). 모자란 자리만 새 파편이 화면 밖에서 날아온다.
                int pulled = bossKind == BossKind.Gravity ? CleanupBoss.PullSources(grid, forbidden).Count : 0;
                foreach ((Vector2Int pick, CleanupBalance.DebrisKind kind) in volleyPicks)
                {
                    if (pulled-- > 0)
                        continue;
                    Sprite art = bossKind == BossKind.TimeBomb ? (CleanupArt.DebrisBomb ? CleanupArt.DebrisBomb : CleanupArt.DebrisFuel)
                        : bossKind == BossKind.Barrier ? CleanupArt.DebrisBarrier : null;
                    if (!art)
                        art = bossKind == BossKind.Cargo ? CleanupArt.BossDrone : Battle.Info.Boss?.fragment;
                    if (!art)
                        art = CleanupArt.Debris(kind, pick) ?? debrisSprite;
                    Vector3 center = ToWorld(grid.BossCenter);
                    Vector3 origin = bossKind == BossKind.Gravity ? center + (ToWorld(pick) - center).normalized * GravityArcDistance : center;
                    effects.PlayArc(origin, ToWorld(pick), art, ArcTime, DebrisArtScale);
                }
            }
            if (bossTime < landing)
                return;

            telegraphing = false;
            bossView.SetCharge(0f);
            UpdateForbidden();
            if (bossKind == BossKind.Gravity)
            {
                volley++;
                var pulled = CleanupBoss.Pull(grid, Battle.Info, volleyPicks, forbidden);
                ShowPulled(pulled.Moves);
                if (pulled.Added.Count > 0)
                {
                    ShowLanded(pulled.Added, Sfx.Fragment);
                    RetargetIfLost();
                }
                return;
            }
            List<Vector2Int> landed = CleanupBoss.Land(bossKind, grid, Battle.Info, volleyPicks, forbidden, Battle.Research.BarrierHealthScale);
            bossFight.ArmBombs(grid, landed, bossTime);
            volley++;
            if (landed.Count == 0)
                return;
            ShowLanded(landed, bossKind == BossKind.Cargo ? Sfx.DroneLaunch : Sfx.Fragment);
        }

        private void PulseBombs()
        {
            foreach (KeyValuePair<Vector2Int, double> bomb in bossFight.Bombs)
            {
                if (grid.SpecialAt(bomb.Key) != DebrisSpecial.Bomb || !debrisViews.TryGetValue(bomb.Key, out SpriteRenderer view))
                    continue;
                if (!bombScales.TryGetValue(bomb.Key, out Vector3 size))
                    bombScales[bomb.Key] = size = view.transform.localScale;
                double left = bomb.Value - bossTime;
                float pulse = left < 3d ? 1f + 0.18f * Mathf.Abs(Mathf.Sin((float)left * (left < 1d ? 18f : 9f))) : 1f;
                view.transform.localScale = size * pulse;
            }
        }

        /// <summary>중력장(소행성대): 끌려온 잔해를 보스 둘레로 날려 옮긴다. 잔해 수는 그대로.</summary>
        private void ShowPulled(IReadOnlyList<(Vector2Int From, Vector2Int To)> pulled)
        {
            if (pulled.Count == 0)
                return;
            foreach ((Vector2Int from, Vector2Int to) in pulled)
            {
                Sprite art = debrisViews.TryGetValue(from, out SpriteRenderer old) ? old.sprite : debrisSprite;
                RemoveDebrisView(from);
                if (grid.TryGetDebris(to, out CleanupGrid.Debris moved))
                    CreateDebrisView(to, moved);
                effects.PlayArc(ToWorld(from), ToWorld(to), art, 0.25f, DebrisArtScale);
            }
            CleanupAudio.Play(Sfx.Fragment);
            fragmentsLanded = true;
            RetargetIfLost();
        }

        /// <summary>시한 폭탄이 터져 쌓인 잔해, 보스 회복, 보스 이동을 화면에 반영한다.</summary>
        private void ShowBossChanges(CleanupBossFight.Changes changes)
        {
            if (changes.ChargeStarted && !hud.QuietStrips)
            {
                hud.ShowStrip("보스 충전! 세게 때려 끊어요", Danger);
                CleanupAudio.Play(Sfx.BossWarning, 0.7f);
            }
            if (changes.ChargeFailed && !hud.QuietStrips)
                hud.ShowStrip("충전 완료… 보스가 회복했어요", Danger);
            // 빙결은 단독 패턴이라 Added는 얼음 조각뿐이다.
            if (changes.FrozeSlot > 0)
            {
                ShowFreeze(changes.Added, changes.FrozeSlot);
                return;
            }
            if (changes.Flared)
            {
                bossView.Flare();
                CleanupAudio.Play(Sfx.BossWarning, 0.7f);
                if (!hud.QuietStrips)
                    hud.ShowStrip($"폭발! 지금 {bossFight.FlareRestSeconds:0.#}초가 기회예요", LampColor);
            }
            if (changes.WindTurned)
            {
                int blocked = bossFight.CloudedSlot;
                CleanupAudio.Play(Sfx.ShieldUp, 0.7f);
                if (blocked >= 0 && !hud.QuietStrips)
                    hud.ShowStrip($"바람이 바뀌었어요! 구름이 {WithObject(CleanupCombat.Name(Battle.WeaponAt(blocked)))} 막아요", Danger);
            }
            // 먼지 띠도 단독 패턴이라 Added는 먼지 덩이뿐이다.
            if (changes.Dusted)
            {
                foreach (Vector2Int dust in changes.Added)
                    if (Battle.Info.Boss?.fragment is Sprite ball && ball)
                        effects.PlayArc(ToWorld(grid.BossCenter), ToWorld(dust), ball, 0.25f, DebrisArtScale);
                ShowLanded(changes.Added, Sfx.Fragment);
                RetargetIfLost();
                return;
            }
            // 어둠도 단독 패턴이라 Added는 등불뿐이다.
            if (changes.Darkened)
            {
                ShowDusk(changes.Added);
                return;
            }
            if (changes.Thawed)
                CleanupAudio.Play(Sfx.ShieldDown);
            if (changes.Shelled)
            {
                CleanupAudio.Play(Sfx.ShieldUp);
                if (!hud.QuietStrips)
                    hud.ShowStrip("얼음 껍질! 자주 맞혀 벗겨요", Danger);
            }
            if (changes.Revived is Vector2Int part)
                ShowRevived(part);
            foreach (Vector2Int cell in changes.Removed)
                RemoveDebrisView(cell);
            foreach (Vector2Int cell in changes.Added)
            {
                if (grid.TryGetDebris(cell, out CleanupGrid.Debris debris))
                    CreateDebrisView(cell, debris);
                effects.PlayBreak(ToWorld(cell), CleanupBalance.DebrisKind.Heavy);
            }
            int net = changes.Added.Count - changes.Removed.Count;
            if (net != 0)
                Battle.AddDebris(net);
            if (changes.Added.Count > 0)
            {
                CleanupAudio.Play(Sfx.Explosion);
                fragmentsLanded = true;
                hud.Refresh(run);
            }
            if (changes.Healed)
                SetBossHealth();
            if (changes.BossMoved)
            {
                bossView.MoveTo(ToWorld(grid.BossCenter));
                if (grid.IsBoss(target) || !grid.ContainsDebris(target))
                    fragmentsLanded = true;
                Reroute(changes.RobotMovedTo);
            }
            RetargetIfLost();
        }

        /// <summary>빙결(명왕성): 얼음 조각을 보스에서 날려 놓고 언 무기를 알린다.</summary>
        private void ShowFreeze(IReadOnlyList<Vector2Int> ice, int slot)
        {
            foreach (Vector2Int cell in ice)
                if (Battle.Info.Boss?.fragment is Sprite art && art)
                    effects.PlayArc(ToWorld(grid.BossCenter), ToWorld(cell), art, 0.25f, DebrisArtScale);
            ShowLanded(ice, Sfx.Fragment);
            CleanupAudio.Play(Sfx.ShieldUp);
            if (!hud.QuietStrips)
                hud.ShowStrip($"{CleanupCombat.Name(Battle.WeaponAt(slot))} 빙결! 얼음 조각을 부숴요", Danger);
            RetargetIfLost();
        }

        /// <summary>어둠(떠돌이 행성): 등불을 보스에서 날려 놓고 알린다.</summary>
        private void ShowDusk(IReadOnlyList<Vector2Int> lamps)
        {
            foreach (Vector2Int lamp in lamps)
                if (Battle.Info.Boss?.fragment is Sprite art && art)
                    effects.PlayArc(ToWorld(grid.BossCenter), ToWorld(lamp), art, 0.25f, DebrisArtScale);
            ShowLanded(lamps, Sfx.Fragment);
            CleanupAudio.Play(Sfx.ShieldUp);
            if (!hud.QuietStrips)
                hud.ShowStrip("어둠이 내렸어요! 등불을 부숴요", Danger);
            RetargetIfLost();
        }

        // 세 점 보스의 겹침 그림 차례(ChapterBoss.overlays). 규칙이 하나인 보스는 fragment 하나를 쓴다.
        private const int DotArt = 0;
        private const int HeatArt = 1;
        private const int DayArt = 2;

        private Sprite RuleArt(int index) => bossFight.Has(BossKind.ThreeDots) ? Battle.Info.Boss?.overlays[index] : Battle.Info.Boss?.fragment;

        private bool Shows(BossKind kind) => bossFight.Has(kind) || bossFight.Has(BossKind.ThreeDots);

        // 규칙이 하나인 보스만 규칙마다 적는다. 세 점 보스는 UpdateDotsView가 한 줄로 모아 적는다.
        private void RuleNote(string note, Color color)
        {
            if (!bossFight.Has(BossKind.ThreeDots))
                hud.SetBossNote(note, color);
        }

        // 세 점(알파 센타우리): 남은 점을 켜 두고, 체력 바에 지금 점과 그 규칙의 상태를 적는다.
        private void UpdateDotsView()
        {
            if (!bossView || bossFight == null || !bossFight.Has(BossKind.ThreeDots))
                return;
            bossView.SetDots(RuleArt(DotArt), bossFight.Dot);
            if (!grid.HasBoss || !bossEngaged)
                return;
            bool helping = bossFight.Helping(bossTime);
            int state = helping ? 0 : bossFight.Dot switch
            {
                0 => lampsShown,
                1 => heatShown + 10,
                _ => dawnShown
            };
            int shown = 1 + bossFight.Dot * 100 + (helping ? 50 : 0) + state;
            if (shown == dotsShown)
                return;
            dotsShown = shown;
            if (helping)
            {
                hud.SetBossNote($"친구가 도와요 · 피해 {Battle.Research.HelpDamage:0.##}배", mint);
                return;
            }
            string note = bossFight.Dot switch
            {
                0 => "첫째 점 · 어둠" + (lampsShown > 0 ? $" · 등불 {lampsShown}개" : ""),
                1 => "둘째 점 · 폭발" + (heatShown < 0 ? " · 지금 약해요" : heatShown > 0 ? $" · 열 {heatShown}단계" : ""),
                _ => "셋째 점 · 새벽" + (dawnShown > 0 ? $" · 피해 {CleanupBoss.DawnDamage:0}배" : "")
            };
            hud.SetBossNote(note, bossFight.Dot == 1 ? heatShown < 0 ? mint : HeatColor : LampColor);
        }

        // 받침이 있으면 "을", 없으면 "를".
        private static string WithObject(string name) =>
            name + (name.Length > 0 && name[^1] is >= '가' and <= '힣' && (name[^1] - '가') % 28 != 0 ? "을" : "를");

        // 구름 옷(루만 16): 막힌 무기의 그림을 구름 안에 띄우고 체력 바에 적는다.
        private void UpdateCloudView()
        {
            if (!bossView || bossFight == null || !bossFight.Has(BossKind.CloudCoat))
                return;
            int slot = grid.HasBoss && bossEngaged ? bossFight.CloudedSlot : -1;
            // 보스전 중에 무기를 바꿔 달아도 그림이 따라가게 칸과 무기를 함께 본다.
            int shown = slot < 0 ? 0 : slot * 100 + (int)Battle.WeaponAt(slot) + 1;
            if (shown == cloudShown)
                return;
            cloudShown = shown;
            CleanupWeapon weapon = slot < 0 ? CleanupWeapon.Laser : Battle.WeaponAt(slot);
            bossView.SetCloud(slot < 0 ? null : Battle.Info.Boss?.fragment, UiArt.WeaponIcon(weapon));
            double scale = Battle.Research.CloudedScale;
            hud.SetBossNote(slot < 0 ? null : $"구름 · {CleanupCombat.Name(weapon)} {(scale == 0.5d ? "절반" : $"{scale * 100d:0}%")}", CloudColor);
        }

        // 눈부심(시리우스): 예고 1초에는 가운데 빛과 테두리만 노랗고, 빛나는 동안 꽃잎이 금빛이 된다. 화면 전체는 번쩍이지 않는다.
        private void UpdateGlareView()
        {
            if (!bossView || bossFight == null || !bossFight.Has(BossKind.Glare))
                return;
            bool alive = grid.HasBoss && bossEngaged;
            bool on = alive && bossFight.Glaring(bossTime);
            bossView.SetGlare(Battle.Info.Boss?.fragment, on, alive ? (float)bossFight.GlareWarning(bossTime) : 0f, bossFight.GlareRetreat);
            if (on == glareShown)
                return;
            glareShown = on;
            hud.SetBossNote(on ? "눈부심 · 먼 무기만" : null, LampColor);
            CleanupAudio.Play(on ? Sfx.ShieldUp : Sfx.ShieldDown);
        }

        private const int DustArt = 0;

        // 먼지 띠(에리다누스자리 엡실론): 둘레에 남은 먼지 덩이가 많을수록 보스가 두른 먼지가 짙다.
        private void UpdateDustView()
        {
            if (!bossView || bossFight == null || !bossFight.Has(BossKind.DustBelt))
                return;
            Sprite[] art = Battle.Info.Boss?.overlays;
            bossView.SetDust(art is { Length: > DustArt } ? art[DustArt] : null,
                grid.HasBoss ? Mathf.Lerp(0.3f, 1f, bossFight.DustsLeft / 6f) : 0f);
        }

        /// <summary>먼지를 치운 만큼 "+1.5초"가 시간 막대로 날아가고 막대가 잠깐 초록으로 빛난다.</summary>
        private void ShowDustTime(double gained, List<Vector2Int> cleared)
        {
            if (gained <= 0d || cleared.Count == 0)
                return;
            Vector3 center = Vector3.zero;
            foreach (Vector2Int dust in cleared)
                center += ToWorld(dust) / cleared.Count;
            hud.FlyBossTime(worldCamera.WorldToScreenPoint(center), $"+{gained:0.#}초");
            hud.SetBossTimer(BossTimeLimit - bossTime, BossTimerLength);
            CleanupAudio.Play(Sfx.MissionClaim, 0.5f);
        }

        private static readonly Color CloudColor = new(0.86f, 0.74f, 0.9f);

        private float glanceWait;
        private int glancesShown;

        // 두꺼운 문(바너드별): 줄어든 체력만큼 문에 금이 가고, 절반도 못 들어간 공격은 "팅" 하고 튕긴다.
        private void UpdateDoorView(float delta)
        {
            if (!bossView || bossFight == null || !bossFight.Has(BossKind.ThickDoor) || !grid.HasBoss)
                return;
            bossView.SetWear(Battle.Info.Boss?.fragment, 1f - (float)(grid.BossHealth / grid.BossMaxHealth));
            if (!bossEngaged)
                return;
            if (!doorShown)
            {
                doorShown = true;
                glancesShown = grid.BossGlances;
                hud.SetBossNote("두꺼운 문", LampColor);
            }
            glanceWait -= delta;
            if (grid.BossGlances == glancesShown || glanceWait > 0f)
                return;
            glancesShown = grid.BossGlances;
            glanceWait = 0.7f;
            Vector3 center = bossView.transform.position;
            Vector3 toRobot = (robot.position - center).normalized;
            Vector3 spot = center + toRobot * 1.15f + Vector3.Cross(toRobot, Vector3.forward) * UnityEngine.Random.Range(-0.7f, 0.7f);
            effects.PlayImpact(spot, -toRobot);
            effects.PlayLabel(spot, "팅", LampColor);
        }

        /// <summary>점이 꺼졌다. 남은 등불을 치우고 친구 로봇이 날아와 돕는다.</summary>
        private void ShowDotOut(IReadOnlyList<Vector2Int> cleared)
        {
            foreach (Vector2Int lamp in cleared)
            {
                RemoveDebrisView(lamp);
                effects.PlayBreak(ToWorld(lamp), CleanupBalance.DebrisKind.Light);
            }
            if (cleared.Count > 0)
                Battle.AddDebris(-cleared.Count);
            CallFriend();
            CleanupAudio.Play(Sfx.ShieldDown);
            shakeTime = 0.2f;
            if (!hud.QuietStrips)
                hud.ShowStrip("점이 꺼졌어요! 친구가 도와줘요", mint);
            hud.Refresh(run);
        }

        // 어둠(떠돌이 행성): 어두운 동안 보스를 그림자로 바꾸고 체력 바에 남은 등불을 적는다.
        private void UpdateDuskView()
        {
            if (!bossView || bossFight == null)
                return;
            int lamps = grid.HasBoss && bossFight.Dark ? bossFight.LampsLeft(grid) : 0;
            if (lamps == lampsShown)
                return;
            lampsShown = lamps;
            bossView.SetDark(lamps > 0);
            RuleNote(lamps > 0 ? $"어둠 · 등불 {lamps}개" : null, LampColor);
        }

        private static readonly Color LampColor = new(1f, 0.85f, 0.47f);

        // 폭발(프록시마): 폭발 1초 전 노랗게 부풀고, 열 단계만큼 달아오른다. 체력 바에 열 단계나 기회를 적는다.
        private void UpdateHeatView()
        {
            if (!bossView || bossFight == null || !Shows(BossKind.Flare))
                return;
            bool alive = grid.HasBoss && bossEngaged;
            bossView.SetFlareWarning(alive ? (float)bossFight.FlareWarning(bossTime) : 0f);
            int heat = alive ? bossFight.Heat : 0;
            bool resting = alive && bossFight.FlareResting(bossTime);
            int shown = resting ? -heat - 1 : heat;
            if (shown == heatShown)
                return;
            heatShown = shown;
            bossView.SetHeat(RuleArt(HeatArt), heat / (float)bossFight.MaxHeat);
            RuleNote(resting ? "지금 약해요" : heat > 0 ? $"열 {heat}단계" : null, resting ? mint : HeatColor);
        }

        // 새벽(프록시마 b): 낮인 쪽만 금빛이다. 새벽에는 진하고 그 뒤는 옅으며, 다음에 낮이 될 쪽이 조금 먼저 비친다.
        private void UpdateDawnView()
        {
            if (!bossView || bossFight == null || !Shows(BossKind.Dawn))
                return;
            bool alive = grid.HasBoss && bossEngaged && bossFight.Runs(BossKind.Dawn, bossTime);
            bool dawn = alive && bossFight.AtDawn(bossTime);
            Sprite art = RuleArt(DayArt);
            double left = CleanupBoss.DawnPeriod - bossFight.DayAge(bossTime);
            bossView.SetDay(art, bossFight.DaySide(bossTime), !alive ? 0f : dawn ? 1f : 0.62f, alive && left <= CleanupBoss.DawnPreview ? 0.28f : 0f);
            int shown = dawn ? 1 : 0;
            if (shown == dawnShown)
                return;
            dawnShown = shown;
            RuleNote(dawn ? $"새벽 · 피해 {CleanupBoss.DawnDamage:0}배" : null, LampColor);
        }

        private static readonly Color HeatColor = new(1f, 0.62f, 0.4f);

        // 공명(태양권 경계): 차례인 무기의 그림과 색을 보스 위에 보여 준다. 빈 칸 차례는 회색 고리만 남는다.
        private void UpdateResonanceView()
        {
            int slot = shots.TunedSlot;
            // 보스전 중에 무기를 바꿔 달아도 그림이 따라가게 칸과 무기를 함께 본다.
            int shown = slot < 0 ? -1 : slot * 100 + (int)Battle.WeaponAt(slot);
            if (shown == tunedShown || !bossView)
                return;
            tunedShown = shown;
            if (slot < 0)
            {
                bossView.SetResonance(null, null);
                hud.SetBossNote(null, default);
                return;
            }
            CleanupWeapon weapon = Battle.WeaponAt(slot);
            bool empty = slot == 0 ? Battle.LaserOff : weapon == CleanupWeapon.Laser;
            bossView.SetResonance(empty ? EmptyTune : TuneColors[slot], empty ? null : UiArt.WeaponIcon(weapon));
            hud.SetBossNote(empty ? "빈 칸 차례" : $"{CleanupCombat.Name(weapon)} {CleanupBoss.ResonanceDamage:0}배", empty ? EmptyTune : TuneColors[slot]);
            CleanupAudio.Play(Sfx.ShieldUp, 0.5f);
        }

        // 얼음 껍질(오르트 구름): 남은 겹만큼 껍질을 보이고 체력 바에 겹 수를 적는다.
        private void UpdateShellView()
        {
            int layers = grid.HasBoss ? grid.BossShell : 0;
            if (layers == shellShown || !bossView || bossFight == null)
                return;
            shellShown = layers;
            bossView.SetShell(Battle.Info.Boss?.fragment, layers / (float)bossFight.ShellLayers);
            hud.SetBossNote(layers > 0 ? $"껍질 {layers}겹" : null, ShellColor);
        }

        private static readonly Color ShellColor = new(0.62f, 0.9f, 1f);
        private static readonly Color[] TuneColors = { new(0.45f, 1f, 0.78f), new(1f, 0.82f, 0.4f), new(0.78f, 0.62f, 1f) };
        private static readonly Color EmptyTune = new(0.55f, 0.6f, 0.68f);

        // 언 보조 무기가 있는 동안 로봇 옆에 얼음을 붙인다(왼쪽 = 첫째 칸, 오른쪽 = 둘째 칸).
        private void UpdateFrostView()
        {
            int slot = shots.FrozenSlot;
            if (slot == 0 || !robot)
            {
                if (frost)
                    frost.enabled = false;
                return;
            }
            if (!frost)
            {
                frost = new GameObject("Frost").AddComponent<SpriteRenderer>();
                frost.transform.SetParent(robot, false);
                frost.sortingOrder = 8;
            }
            frost.sprite = Battle.Info.Boss?.fragment;
            frost.enabled = frost.sprite;
            float pulse = 1f + 0.06f * Mathf.Sin(Time.time * 6f);
            frost.transform.localPosition = new Vector3(slot == 1 ? -0.36f : 0.36f, 0f, 0f);
            frost.transform.localScale = Vector3.one * (0.5f * pulse);
        }

        // 보스가 옆으로 움직였다. 로봇이 밀렸거나 날아가던 길이 막혔으면 지금 칸으로 물러나 다시 조준한다.
        private void Reroute(Vector2Int? pushed)
        {
            if (pushed is Vector2Int moved)
                cell = moved;
            else if (phase != Phase.Flying || (!grid.IsBoss(waypoint) && !path.Any(grid.IsBoss)))
                return;
            path.Clear();
            phase = Phase.Departing;
            timer = CleanupBalance.DepartureTime;
        }

        // 조준하던 잔해가 사라졌거나(이동·폭발) 보스를 쏘던 중 주변이 바뀌면 다시 조준한다.
        private void RetargetIfLost()
        {
            if (phase != Phase.Cleaning)
                return;
            if (!grid.ContainsDebris(target) || (fragmentsLanded && grid.IsBoss(target)))
            {
                phase = Phase.Departing;
                timer = CleanupBalance.DepartureTime;
            }
        }

        /// <summary>보스가 새로 놓은 잔해(파편·드론·장벽·반사 파편)를 그리고 셈에 넣는다.</summary>
        private void ShowLanded(IReadOnlyList<Vector2Int> landed, Sfx sound)
        {
            foreach (Vector2Int fragment in landed)
            {
                foreach (var entry in grid.DebrisCells)
                    if (entry.Key == fragment)
                    {
                        CreateDebrisView(entry.Key, entry.Value);
                        break;
                    }
                effects.PlayBreak(ToWorld(fragment), CleanupBalance.DebrisKind.Light);
            }
            Battle.AddDebris(landed.Count);
            CleanupAudio.Play(sound);
            fragmentsLanded = true;
            hud.Refresh(run);
            hud.SetBossTimer(BossTimeLimit - bossTime, BossTimerLength);
        }

        // 파편이 떨어지면 안 되는 칸. 로봇이 있는 칸과 가는 길.
        private void UpdateForbidden()
        {
            forbidden.Clear();
            forbidden.Add(cell);
            if (phase == Phase.Flying)
                forbidden.Add(waypoint);
            foreach (Vector2Int step in path)
                forbidden.Add(step);
        }

        /// <summary>지금 보스전의 제한시간(초). 보스 도전의 시간 절반 조건까지 반영한다.</summary>
        // 시간 막대의 길이. 먼지 띠 보스는 시간이 늘어도 막대가 줄어 보이지 않게 처음 제한시간으로 잰다.
        private float BossTimerLength => (float)(bossFight?.StartLimit ?? Battle.Research.BossTimeLimit);

        private float BossTimeLimit => (float)(bossFight?.TimeLimit ?? Battle.Research.BossTimeLimit);

        private void FailBossFight()
        {
            if (challenge != null)
            {
                FailChallenge();
                return;
            }
            phase = Phase.StageClear;
            timer = CleanupBalance.StageClearPause;
            transition = Transition.Fail;
            engine.color = mint;
            hud.ShowStrip($"보스 도전 실패 · {Battle.Info.ChapterStartName}부터 다시 청소", Danger);
            // 보스가 아직 보이므로 실패 띠도 하단 패널 위에 띄운 뒤 타이머를 끈다.
            hud.EndBossTimer();
            run.Hints.NoteBossFail();
            CleanupAudio.Play(Sfx.BossFail);
            stalledGlow = true;
            hud.SetReturnGlow(run.CanReturn);
        }

        /// <summary>보스 균열(보스 화면)과 HUD 체력 바를 함께 고친다. 분열한 뒤에는 작은 보스마다 자기 체력, 쓰러진 쪽 화면은 치운다.</summary>
        private void SetBossHealth()
        {
            double ratio = grid.BossHealth / grid.BossMaxHealth;
            hud.SetBossHealth(ratio);
            if (!grid.IsSplit)
            {
                bossView.SetHealth(ratio);
                return;
            }
            if (twinView && !grid.IsBoss(twinViewCell))
            {
                BreakPartView(twinView);
                twinView = null;
            }
            if (bossView && !grid.IsBoss(bossViewCell) && twinView)
            {
                BreakPartView(bossView);
                bossView = twinView;
                bossViewCell = twinViewCell;
                twinView = null;
            }
            if (bossView && grid.IsBoss(bossViewCell))
                bossView.SetHealth(grid.PartHealthRatio(bossViewCell));
            if (twinView)
                twinView.SetHealth(grid.PartHealthRatio(twinViewCell));
        }

        private void BreakPartView(CleanupBossView view)
        {
            Vector3 center = view.transform.position;
            Destroy(view.gameObject);
            for (int i = 0; i < 3; i++)
                effects.PlayBreak(center + (Vector3)(UnityEngine.Random.insideUnitCircle * 0.5f), CleanupBalance.DebrisKind.Heavy);
            CleanupAudio.Play(Sfx.BreakHeavy);
            shakeTime = 0.15f;
        }

        private CleanupBossView CreateBossView(Vector2Int cell, float scale)
        {
            CleanupBossView view = new GameObject("Cleanup boss").AddComponent<CleanupBossView>();
            view.transform.SetParent(transform, false);
            view.Build(ToWorld(cell), Battle.Info, pixel, scale);
            return view;
        }

        /// <summary>쌍둥이(아로코트): 되살아난 덩어리를 다시 세운다. 살아 있는 쪽은 늘 bossView다(SetBossHealth가 옮긴다).</summary>
        private void ShowRevived(Vector2Int cell)
        {
            if (twinView)
                Destroy(twinView.gameObject);
            twinViewCell = cell;
            twinView = CreateBossView(cell, TwinViewScale);
            twinView.Mirror(bossView);
            effects.PlayBreak(ToWorld(cell), CleanupBalance.DebrisKind.Heavy);
            Battle.AddDebris(1);
            CleanupAudio.Play(Sfx.Heal);
            if (!hud.QuietStrips)
                hud.ShowStrip("덩어리가 되살아났어요! 함께 부숴요", Danger);
            SetBossHealth();
            hud.Refresh(run);
        }

        /// <summary>작은 보스마다 화면을 하나씩 세운다.</summary>
        private void CreatePartViews(float scale)
        {
            var parts = new List<Vector2Int>(grid.BossParts);
            bossViewCell = parts[0];
            bossView = CreateBossView(bossViewCell, scale);
            if (parts.Count < 2)
                return;
            twinViewCell = parts[1];
            twinView = CreateBossView(twinViewCell, scale);
            twinView.Mirror(bossView);
        }

        /// <summary>분열(토성 고리·해왕성): 큰 보스 화면을 깨고 작은 보스 둘을 그 자리에 세운다.</summary>
        private void ShowSplit()
        {
            Vector3 center = bossView.transform.position;
            Destroy(bossView.gameObject);
            for (int i = 0; i < 5; i++)
                effects.PlayBreak(center + (Vector3)(UnityEngine.Random.insideUnitCircle * 1.1f), CleanupBalance.DebrisKind.Heavy);
            CreatePartViews(SplitViewScale);
            Battle.AddDebris(1);
            CleanupAudio.Play(Sfx.Explosion);
            shakeTime = 0.3f;
            if (!hud.QuietStrips)
                hud.ShowStrip("보스 분열! 둘 다 부숴요", Danger);
            fragmentsLanded = true;
            hud.Refresh(run);
        }

        private void BossDefeated()
        {
            hud.EndBossTimer();
            Vector3 center = bossView.transform.position;
            Destroy(bossView.gameObject);
            bossView = null;
            if (twinView)
                Destroy(twinView.gameObject);
            twinView = null;
            hud.HideBossBar();
            for (int i = 0; i < 6; i++)
                effects.PlayBreak(center + (Vector3)(UnityEngine.Random.insideUnitCircle * 1.2f), CleanupBalance.DebrisKind.Heavy);
            effects.PlayCelebration(center);
            CleanupAudio.Play(Sfx.BossKill);
            shakeTime = 0.3f;
            // 창을 연 채 격파하면 배너는 띄우지 않는다(효과음·연출은 그대로, AND-T19).
            if (!hud.IsWindowOpen)
                celebration.Show(challenge != null ? "도전 성공!" : "보스 격파!",
                    challenge != null ? CleanupBoss.Name(Battle.Info) : $"{Battle.Info.Name}  {CleanupBoss.Name(Battle.Info)}", 1.6f);
            hud.Refresh(run);
        }

        private void UpdateStallGlow()
        {
            float average = 0f;
            foreach (float seconds in recentStages)
                average += seconds;
            average = recentStages.Count > 0 ? average / recentStages.Count : 0f;
            bool slow = stageElapsed > SlowStageSeconds || (recentStages.Count == 3 && stageElapsed > 2f * average);
            hud.SetReturnGlow(stalledGlow || slow);
        }
    }
}
