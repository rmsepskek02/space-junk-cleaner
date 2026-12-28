using System;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>출시된 배치 에셋은 수정하지 않고 새 버전을 추가해 중간 저장을 재현한다.</summary>
    [CreateAssetMenu(menuName = "Space Junk Cleaner/Chapter")]
    internal sealed class CleanupChapter : ScriptableObject
    {
        [SerializeField, Min(1)] private int chapter = 1;
        [SerializeField, Min(1)] private int layoutVersion = 1;
        [SerializeField] private string displayName;
        // 이 챕터에 처음 닿을 때 한 번 보이는 장면(12-27, 태양계 밖). 없으면 비워 둔다.
        [SerializeField] private string arrivalText;
        [SerializeField] private Sprite arrivalArt;
        [SerializeField] private Color arrivalTint = Color.white;
        // 별빛을 받아 멈추는 도착(프록시마): 돛이 점점 부푼다.
        [SerializeField] private bool arrivalBrake;
        [SerializeField] private ChapterStage[] stages;

        private static CleanupChapter[] catalog;

        public string DisplayName => displayName;
        public string ArrivalText => arrivalText;
        public Sprite ArrivalArt => arrivalArt;
        public Color ArrivalTint => arrivalTint;
        public bool ArrivalBrake => arrivalBrake;
        public ChapterStage StageAt(int sub) =>
            stages != null && sub > 0 && sub <= stages.Length ? stages[sub - 1] : null;

        /// <summary>그 챕터의 최신 배치 버전. 태양계 순찰 챕터는 빌려 쓰는 원본 챕터의 버전이다.</summary>
        public static int LatestLayout(int chapter)
        {
            chapter = CleanupJourney.SourceChapter(chapter);
            int version = 0;
            foreach (CleanupChapter entry in Catalog)
                if (entry.chapter == chapter)
                    version = Mathf.Max(version, entry.layoutVersion);
            return version;
        }

        public static CleanupChapter Find(int chapter, int version)
        {
            if (version == 0)
                return null;
            chapter = CleanupJourney.SourceChapter(chapter);
            foreach (CleanupChapter entry in Catalog)
                if (entry.chapter == chapter && entry.layoutVersion == version)
                    return entry;
            return null;
        }

        private static CleanupChapter[] Catalog => catalog ??= Resources.LoadAll<CleanupChapter>("CleanupChapters");
    }

    [Serializable]
    internal sealed class ChapterStage
    {
        public Sprite backdrop;
        [Min(0.1f)] public float backdropHeight = 1f;
        public Vector2 backdropOffset;
        public Sprite heavyDebris;
        /// <summary>이 스테이지만의 소형·금속 잔해 그림(12-27, 태양계 밖). 비어 있으면 어디서나 쓰는 그림을 쓴다.</summary>
        public Sprite[] smallDebris;
        public Sprite[] metalDebris;
        public DebrisLayout debris;
        public ChapterBoss boss;

        /// <summary>이 스테이지만의 잔해 그림들. 없으면 null.</summary>
        public Sprite[] OwnDebris(CleanupBalance.DebrisKind kind)
        {
            Sprite[] own = kind switch
            {
                CleanupBalance.DebrisKind.Light => smallDebris,
                CleanupBalance.DebrisKind.Metal => metalDebris,
                _ => heavyDebris ? new[] { heavyDebris } : null
            };
            return own is { Length: > 0 } ? own : null;
        }
    }

    [Serializable]
    internal sealed class DebrisLayout
    {
        public Vector3Int weights;
        [Min(1)] public int firstRow = CleanupStage.FirstRowY;
        [Min(4)] public int rowSpacing = CleanupStage.RowSpacing;
        public bool adjacentFuel;
        public bool startWithCrate;
    }

    [Serializable]
    internal sealed class ChapterBoss
    {
        public string displayName;
        public BossKind pattern;
        /// <summary>조합 보스(토성 관측 구역·해왕성)의 두 번째 패턴(12-15). hasSecondPattern이 꺼져 있으면 없다.</summary>
        public bool hasSecondPattern;
        public BossKind secondPattern;
        /// <summary>보스 체력 배율(12-15). 0이면 패턴 기본값(CleanupBoss.HealthScale). 목적지별 난이도를 맞출 때 쓴다.</summary>
        [Min(0f)] public float healthScale;
        public Sprite body;
        public Sprite drill;
        public Sprite fragment;
        [Min(0)] public int minimumFragments;
        [Min(0)] public int maximumFragments;
        public CleanupBalance.DebrisKind fragmentKind;
    }
}
