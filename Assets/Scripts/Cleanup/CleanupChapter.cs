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
        // 화면 위 스테이지 줄에 쓰는 짧은 이름(이름이 긴 곳만). 비어 있으면 displayName.
        [SerializeField] private string shortName;
        // 이 챕터에 처음 닿을 때 한 번 보이는 장면(12-27, 태양계 밖). 없으면 비워 둔다.
        [SerializeField] private string arrivalText;
        [SerializeField] private Sprite arrivalArt;
        [SerializeField] private Color arrivalTint = Color.white;
        [SerializeField] private ArrivalMotion arrivalMotion;
        // 이 챕터 보스를 처음 이긴 뒤 다음 챕터에 들어설 때 뜨는 한 줄(답장·엽서, 12-29). 마지막 챕터면 여행 지도에 적는다.
        [SerializeField, TextArea] private string letter;
        // 편지와 함께 로봇 곁에 찾아오는 이의 그림(알파 센타우리의 친구 로봇). 없으면 글만 뜬다.
        [SerializeField] private Sprite letterArt;
        // 이 챕터 보스를 처음 이긴 뒤의 장면에 쓰는 배경(여정의 끝, 불 켜진 마을). 자리와 크기는 마지막 스테이지와 같다.
        [SerializeField] private Sprite endingBackdrop;
        [SerializeField] private ChapterStage[] stages;

        private static CleanupChapter[] catalog;
        private static CleanupChapter[] homeCatalog;

        public string DisplayName => displayName;
        public string ShortName => string.IsNullOrEmpty(shortName) ? displayName : shortName;
        public Sprite EndingBackdrop => endingBackdrop;
        public string ArrivalText => arrivalText;
        public Sprite ArrivalArt => arrivalArt;
        public Color ArrivalTint => arrivalTint;
        public ArrivalMotion Motion => arrivalMotion;
        public string Letter => letter;
        public Sprite LetterArt => letterArt;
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

    /// <summary>도착 장면의 움직임. Brake는 돛이 부풀며 멈추고(프록시마), Glide는 낮과 밤의 경계를 미끄러지며(프록시마 b), TwinSuns는 양옆에서 두 해의 빛이 번갈아 비친다(알파 센타우리).</summary>
    internal enum ArrivalMotion { Open = 0, Brake = 1, Glide = 2, TwinSuns = 3, Shades = 4 }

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
        /// <summary>몸에 겹치는 그림들(12-29). 쓰는 차례는 보스마다 CleanupPrototype.Boss가 정한다.</summary>
        public Sprite[] overlays;
        [Min(0)] public int minimumFragments;
        [Min(0)] public int maximumFragments;
        public CleanupBalance.DebrisKind fragmentKind;
    }
}
