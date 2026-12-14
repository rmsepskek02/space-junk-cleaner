using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 보조 무기 4종(12-14: 유도 미사일, 레일건, 청소 드론, 플라스마 장판)의 공격 연출. 규칙에는 관여하지 않는다.
    /// 연출 그림이 없으면 false를 돌려 기존 빔으로 그리게 한다.
    /// </summary>
    internal sealed partial class CleanupPrototype
    {
        private static readonly Color MissileColor = new(1f, 0.55f, 0.35f);
        private static readonly Color RailColor = new(0.45f, 0.95f, 1f);
        private static readonly Color DroneColor = new(0.55f, 1f, 0.48f);
        private static readonly Color PlasmaColor = new(0.84f, 0.5f, 1f);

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
                        int length = CleanupCombat.RailLength(run.TraitTier(weapon));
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
                        int tier = run.TraitTier(weapon);
                        effects.PlayPlasma(ToWorld(from), tier >= 4 ? 7.2f : tier >= 2 ? 5.2f : tier == 1 ? 4.4f : 3.2f, PlasmaColor);
                    }
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>새 보조 무기의 기본 빔 색(연출 그림이 없을 때).</summary>
        private static Color? ArmsColor(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Missile => MissileColor,
            CleanupWeapon.Railgun => RailColor,
            CleanupWeapon.Drone => DroneColor,
            CleanupWeapon.Plasma => PlasmaColor,
            _ => null
        };
    }
}
