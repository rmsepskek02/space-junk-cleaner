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
        [SerializeField] private ChapterStage[] stages;

        private static CleanupChapter[] catalog;
        private static CleanupChapter[] homeCatalog;

        public string DisplayName => displayName;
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

        /// <summary>
        /// 그 스테이지에 보일 배경. 목적지 챕터는 챕터 데이터를, 지구 주변(1~3챕터)은 배경 값만 담은 CleanupHome 에셋을 쓴다.
        /// 1~3챕터를 CleanupChapters에 넣으면 저장에 배치 버전이 적혀 예전 앱이 그 저장을 읽지 못하므로 폴더를 나눈다.
        /// </summary>
        public static ChapterStage BackdropFor(StageInfo info)
        {
            if (info.Definition != null)
                return info.Definition;
            if (info.Chapter >= CleanupJourney.FirstDestinationChapter)
                return null;
            homeCatalog ??= Resources.LoadAll<CleanupChapter>("CleanupHome");
            foreach (CleanupChapter entry in homeCatalog)
                if (entry.chapter == info.Chapter)
                    return entry.StageAt(info.Sub);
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
        public DebrisLayout debris;
        public ChapterBoss boss;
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
