using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 게임 화면에 쓰는 스프라이트 묶음. 비어 있는 항목은 기존 도형으로 그린다.
    /// 스프라이트 원본은 ArtSource/Sprites의 SVG이며 Assets/Art/Sprites에 PNG로 렌더링한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Space Junk Cleaner/Cleanup Art", fileName = "CleanupArt")]
    internal sealed class CleanupArt : ScriptableObject
    {
        // 종류별 변형 그림. 잔해 좌표로 하나를 고르므로 같은 자리에는 항상 같은 그림이 나온다.
        [SerializeField] private Sprite[] debrisLight;
        [SerializeField] private Sprite[] debrisMetal;
        [SerializeField] private Sprite[] debrisHeavy;
        [SerializeField] private Sprite robotBody;
        [SerializeField] private Sprite robotThruster;
        [SerializeField] private Sprite fxShard;
        [SerializeField] private Sprite fxBurst;
        [SerializeField] private Sprite fxBeam;
        [SerializeField] private Sprite fxMuzzle;
        [SerializeField] private Sprite fxImpact;
        [SerializeField] private Sprite fxSpark;
        [SerializeField] private Sprite fxConfetti;
        [SerializeField] private Sprite fxRing;
        [SerializeField] private Sprite fxWarp;
        [SerializeField] private Sprite fxBolt;
        [SerializeField] private Sprite fxCutter;
        [SerializeField] private Sprite fxSlash;
        // 보조 무기 4종(12-14) 연출. 미사일·드론은 원색, 레일·플라스마는 흰색에 색을 입힌다.
        [SerializeField] private Sprite fxMissile;
        [SerializeField] private Sprite fxRail;
        [SerializeField] private Sprite fxDrone;
        [SerializeField] private Sprite fxPlasma;
        // 보조 무기 3종(12-26) 연출. 둘 다 원색. 낙뢰는 fxBolt를 함께 쓴다.
        [SerializeField] private Sprite fxBoomerang;
        [SerializeField] private Sprite fxFrost;
        [SerializeField] private Sprite bossBody;
        [SerializeField] private Sprite[] bossCracks;
        // 보스 종류별 본체(정거장 모듈, 화물선)와 화물선 수리 드론. 균열은 모든 보스가 함께 쓴다.
        [SerializeField] private Sprite bossStationBody;
        [SerializeField] private Sprite bossCargoBody;
        [SerializeField] private Sprite bossDrone;
        // 특수 잔해(연료통, 보급 상자).
        [SerializeField] private Sprite debrisFuel;
        [SerializeField] private Sprite debrisCrate;
        [SerializeField] private Sprite debrisDataChip;
        // 보스 패턴 잔해(12-15): 화성 시한 폭탄, 달 암석 장벽.
        [SerializeField] private Sprite debrisBomb;
        [SerializeField] private Sprite debrisBarrier;
        [SerializeField] private Sprite[] backdropNebulae;
        [SerializeField] private Sprite backdropStarDot;
        [SerializeField] private Sprite backdropStarGlint;
        // 외형 부품(12-14). CleanupCosmetics의 종류별 순서와 같다. 문양·무늬·오라의 0번(없음)은 비워 둔다.
        [SerializeField] private Sprite[] robotColors;
        [SerializeField] private Sprite[] cosmeticEmblems;
        [SerializeField] private Sprite[] cosmeticPatterns;
        [SerializeField] private Sprite[] cosmeticAuras;
        // 떠돌이 손님(12-26). CleanupVisitors.All의 순서와 같다.
        [SerializeField] private Sprite[] visitors;

        private static CleanupArt instance;
        private static bool loaded;

        public static Sprite RobotBody => Instance ? Instance.robotBody : null;
        public static Sprite RobotThruster => Instance ? Instance.robotThruster : null;
        public static Sprite FxShard => Instance ? Instance.fxShard : null;
        public static Sprite FxBurst => Instance ? Instance.fxBurst : null;
        public static Sprite FxBeam => Instance ? Instance.fxBeam : null;
        public static Sprite FxMuzzle => Instance ? Instance.fxMuzzle : null;
        public static Sprite FxImpact => Instance ? Instance.fxImpact : null;
        public static Sprite FxSpark => Instance ? Instance.fxSpark : null;
        public static Sprite FxConfetti => Instance ? Instance.fxConfetti : null;
        public static Sprite FxRing => Instance ? Instance.fxRing : null;
        public static Sprite FxWarp => Instance ? Instance.fxWarp : null;
        public static Sprite FxBolt => Instance ? Instance.fxBolt : null;
        public static Sprite FxCutter => Instance ? Instance.fxCutter : null;
        public static Sprite FxSlash => Instance ? Instance.fxSlash : null;
        public static Sprite FxMissile => Instance ? Instance.fxMissile : null;
        public static Sprite FxRail => Instance ? Instance.fxRail : null;
        public static Sprite FxDrone => Instance ? Instance.fxDrone : null;
        public static Sprite FxPlasma => Instance ? Instance.fxPlasma : null;
        public static Sprite FxBoomerang => Instance ? Instance.fxBoomerang : null;
        public static Sprite FxFrost => Instance ? Instance.fxFrost : null;
        public static Sprite BossBody => Instance ? Instance.bossBody : null;
        public static Sprite[] BossCracks => Instance ? Instance.bossCracks : null;
        public static Sprite BossDrone => Instance ? Instance.bossDrone : null;
        public static Sprite DebrisFuel => Instance ? Instance.debrisFuel : null;
        public static Sprite DebrisCrate => Instance ? Instance.debrisCrate : null;
        public static Sprite DebrisDataChip => Instance ? Instance.debrisDataChip : null;
        public static Sprite DebrisBomb => Instance ? Instance.debrisBomb : null;
        public static Sprite Visitor(int index) => Instance && Instance.visitors != null && index < Instance.visitors.Length ? Instance.visitors[index] : null;
        public static Sprite DebrisBarrier => Instance ? Instance.debrisBarrier : null;

        /// <summary>외형 그림. 색상은 로봇 몸체 전체, 문양·무늬는 몸체 위 겹침(1칸), 오라는 로봇 뒤 2칸 그림.</summary>
        public static Sprite Cosmetic(CosmeticItem item)
        {
            if (!Instance || item == null)
                return null;
            Sprite[] list = item.Kind switch
            {
                CosmeticKind.Color => Instance.robotColors,
                CosmeticKind.Emblem => Instance.cosmeticEmblems,
                CosmeticKind.Pattern => Instance.cosmeticPatterns,
                _ => Instance.cosmeticAuras
            };
            Sprite sprite = list != null && item.Index < list.Length ? list[item.Index] : null;
            return item.Kind == CosmeticKind.Color && !sprite ? Instance.robotBody : sprite;
        }

        public static Sprite BossBodyFor(BossKind kind) => !Instance ? null : kind switch
        {
            BossKind.Station => Instance.bossStationBody,
            BossKind.Cargo => Instance.bossCargoBody,
            _ => Instance.bossBody
        };
        public static Sprite[] BackdropNebulae => Instance ? Instance.backdropNebulae : null;
        public static Sprite BackdropStarDot => Instance ? Instance.backdropStarDot : null;
        public static Sprite BackdropStarGlint => Instance ? Instance.backdropStarGlint : null;

        /// <summary>배경 그림이 모두 있으면 true. 없으면 기존 점 별 배경을 쓴다.</summary>
        public static bool HasBackdrop => BackdropNebulae is { Length: > 0 } && BackdropStarDot && BackdropStarGlint;

        private static CleanupArt Instance
        {
            get
            {
                if (!loaded)
                {
                    instance = Resources.Load<CleanupArt>("CleanupArt");
                    loaded = true;
                }
                return instance;
            }
        }

        public static Sprite Debris(CleanupBalance.DebrisKind kind, Vector2Int cell)
        {
            Sprite[] variants = Variants(kind);
            return variants is { Length: > 0 } ? variants[VariantOf(cell, variants.Length)] : null;
        }

        /// <summary>그 칸의 잔해가 쓰는 그림 번호. 종류별 개수 기록도 같은 규칙으로 센다.</summary>
        public static int VariantOf(Vector2Int cell, int count)
        {
            int hash = (cell.x * 73856093) ^ (cell.y * 19349663);
            return (hash & int.MaxValue) % count;
        }

        public static Sprite DebrisVariant(CleanupBalance.DebrisKind kind, int index)
        {
            Sprite[] variants = Variants(kind);
            return variants != null && index < variants.Length ? variants[index] : null;
        }

        private static Sprite[] Variants(CleanupBalance.DebrisKind kind)
        {
            if (!Instance)
                return null;
            return kind switch
            {
                CleanupBalance.DebrisKind.Light => Instance.debrisLight,
                CleanupBalance.DebrisKind.Metal => Instance.debrisMetal,
                _ => Instance.debrisHeavy
            };
        }

        /// <summary>보스 본체 그림. 챕터 전용 그림이 없으면 패턴별 기본 그림.</summary>
        public static Sprite BossArt(StageInfo stage) => stage.Boss?.body ? stage.Boss.body : BossBodyFor(CleanupBoss.Kind(stage));
    }
}
