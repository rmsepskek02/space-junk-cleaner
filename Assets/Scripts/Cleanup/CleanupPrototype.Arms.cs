using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 나중에 더한 보조 무기(12-14 유도 미사일·레일건·청소 드론·플라스마 장판, 12-26 냉각 빔·부메랑 톱날·낙뢰 폭풍)의 공격 연출. 규칙에는 관여하지 않는다.
    /// 연출 그림이 없으면 false를 돌려 기존 빔으로 그리게 한다.
    /// </summary>
    internal sealed partial class CleanupPrototype
    {
        private static readonly Color MissileColor = new(1f, 0.55f, 0.35f);
        private static readonly Color RailColor = new(0.45f, 0.95f, 1f);
        private static readonly Color DroneColor = new(0.55f, 1f, 0.48f);
        private static readonly Color PlasmaColor = new(0.84f, 0.5f, 1f);

        private static readonly Color CryoColor = new(0.55f, 0.88f, 1f);
        private static readonly Color BoomerangColor = new(1f, 0.83f, 0.3f);
        private static readonly Color StormColor = new(1f, 0.93f, 0.45f);

        private int sawFrame = -1;
        private readonly List<Vector2Int> sawDrawn = new();
        private int stormFrame = -1;
        private int stormStrikes;
        // 공격 속도가 높으면 번개가 이어져 눈이 부시다. 번개 묶음은 실제 시간으로 이만큼 띄우고 그 사이 명중은 작은 불꽃만 보인다.
        private const float StormShowGap = 0.7f;
        private float stormShownAt = float.NegativeInfinity;
        private bool stormShown;
        private readonly Dictionary<Vector2Int, SpriteRenderer> frostViews = new();
        private readonly List<Vector2Int> frostGone = new();
        private CleanupGrid frostGrid;
        private int frostVersion = -1;

        private int railFrame = -1;
        private readonly List<Vector2Int> railDrawn = new();
        private int plasmaFrame = -1;

        private Vector3 Muzzle => robot.position + robot.up * 0.36f;

        /// <summary>새 보조 무기의 명중 하나를 그린다. 그렸으면 true.</summary>
        private bool ShowArmsHit(CleanupWeapon weapon, Vector2Int from, Vector2Int coordinate)
        {
            Vector3 end = ToWorld(coordinate);
            switch (weapon)
            {
                case CleanupWeapon.Missile when effects.HasMissileArt:
                    effects.PlayMissile(Muzzle, end, MissileColor);
                    return true;
                case CleanupWeapon.Railgun when effects.HasRailArt:
                {
                    // 한 번 쏠 때 여러 잔해를 꿰뚫어도 빛줄기는 줄마다 한 번만 끝까지 긋고, 맞힌 곳마다 불꽃을 튀긴다.
                    // 특성 연구 5단계의 두 번째 줄은 이미 그은 줄 밖의 칸을 맞히므로 따로 긋는다.
                    Vector3 direction = (end - ToWorld(cell)).normalized;
                    if (railFrame != Time.frameCount || !railDrawn.Contains(coordinate))
                    {
                        railFrame = Time.frameCount;
                        int length = CleanupCombat.RailLength(Battle.TraitTier(weapon));
                        var cells = CleanupCombat.RailCells(grid, cell, coordinate, length);
                        railDrawn.Clear();
                        railDrawn.AddRange(cells);
                        Vector3 last = cells.Count > 0 ? ToWorld(cells[cells.Count - 1]) : end;
                        effects.PlayRail(Muzzle, last, RailColor);
                    }
                    effects.PlayImpact(end - direction * 0.2f, direction);
                    return true;
                }
                case CleanupWeapon.Drone when effects.HasDroneArt:
                    effects.PlayDrone(robot.position, end, DroneColor);
                    return true;
                case CleanupWeapon.Plasma when effects.HasPlasmaArt:
                    // 장판 중심(from)에 한 번만 깐다. 크기는 특성 단계에 맞춘다(3×3, 십자 2칸, 5×5, 7×7).
                    if (plasmaFrame != Time.frameCount)
                    {
                        plasmaFrame = Time.frameCount;
                        int tier = Battle.TraitTier(weapon);
                        effects.PlayPlasma(ToWorld(from), tier >= 4 ? 7.2f : tier >= 2 ? 5.2f : tier == 1 ? 4.4f : 3.2f, PlasmaColor);
                    }
                    return true;
                case CleanupWeapon.Cryo:
                    if (!effects.HasLaserArt)
                        return false;
                    effects.PlayCryo(Muzzle, end, CryoColor);
                    return true;
                case CleanupWeapon.Boomerang when effects.HasBoomerangArt:
                    // 톱날 하나가 여러 잔해를 베어도 길마다 한 번만 날린다(레일건과 같은 방식).
                    if (sawFrame != Time.frameCount || !sawDrawn.Contains(coordinate))
                    {
                        if (sawFrame != Time.frameCount)
                            sawDrawn.Clear();
                        sawFrame = Time.frameCount;
                        var path = CleanupCombat.RailCells(grid, cell, coordinate, CleanupCombat.BoomerangLength(Battle.TraitTier(weapon)));
                        sawDrawn.AddRange(path);
                        effects.PlayBoomerang(robot.position, path.Count > 0 ? ToWorld(path[path.Count - 1]) : end);
                    }
                    effects.PlayImpact(end, (end - robot.position).normalized);
                    return true;
                case CleanupWeapon.Storm when effects.HasBoltArt:
                    if (stormFrame != Time.frameCount)
                    {
                        stormFrame = Time.frameCount;
                        stormStrikes = 0;
                        stormShown = Time.unscaledTime - stormShownAt >= StormShowGap;
                        if (stormShown)
                            stormShownAt = Time.unscaledTime;
                    }
                    if (stormShown)
                        effects.PlayStrike(end, StormColor, 0.03f * stormStrikes++);
                    else
                        effects.PlayStrikeMark(end, StormColor);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 얼린 잔해 위에 서리를 씌우고, 녹거나 치운 잔해에서는 벗긴다. 서리는 잔해 그림의 자식이라 잔해가 사라지면 함께 사라진다.
        /// 얼림이 바뀐 프레임에만 훑는다.
        /// </summary>
        private void UpdateChilledDebris()
        {
            if (frostGrid == grid && frostVersion == grid.ChillVersion)
                return;
            frostGrid = grid;
            frostVersion = grid.ChillVersion;
            if (!CleanupArt.FxFrost)
                return;
            frostGone.Clear();
            foreach (var frost in frostViews)
                if (!frost.Value || !grid.IsChilled(frost.Key))
                    frostGone.Add(frost.Key);
            foreach (Vector2Int gone in frostGone)
            {
                if (frostViews[gone])
                    Destroy(frostViews[gone].gameObject);
                frostViews.Remove(gone);
            }
            foreach (var view in debrisViews)
            {
                if (!view.Value || frostViews.ContainsKey(view.Key) || !grid.IsChilled(view.Key))
                    continue;
                SpriteRenderer frost = CreateSprite("Frost", CleanupArt.FxFrost, ToWorld(view.Key), Vector2.one, Color.white, 4);
                frost.transform.SetParent(view.Value.transform, true);
                frostViews.Add(view.Key, frost);
            }
        }

        /// <summary>새 보조 무기의 기본 빔 색(연출 그림이 없을 때).</summary>
        private static Color? ArmsColor(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Missile => MissileColor,
            CleanupWeapon.Railgun => RailColor,
            CleanupWeapon.Drone => DroneColor,
            CleanupWeapon.Plasma => PlasmaColor,
            CleanupWeapon.Cryo => CryoColor,
            CleanupWeapon.Boomerang => BoomerangColor,
            CleanupWeapon.Storm => StormColor,
            _ => null
        };
    }
}
