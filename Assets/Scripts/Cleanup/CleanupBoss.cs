using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 보스 공격 방식(패턴). 기초 3종(0~2)은 1~3챕터, 목적지 보스는 챕터 에셋 `ChapterBoss.pattern`으로 정한다(12-15).
    /// 챕터 에셋에 숫자로 저장되므로 값을 바꾸지 않고 뒤에 붙인다.
    /// </summary>
    internal enum BossKind
    {
        Satellite = 0, Station = 1, Cargo = 2,
        // 12-15 목적지 보스 전용 패턴.
        Barrier = 3, Reflect = 4, Rampage = 5, TimeBomb = 6, Gravity = 7, Sway = 8, Split = 9, Charge = 10,
        // 12-26 카이퍼대. 명왕성(빙결), 아로코트(쌍둥이).
        Freeze = 11, Twin = 12,
        // 12-27 카이퍼대 너머. 태양권 경계(공명), 오르트 구름(얼음 껍질).
        Resonance = 13, IceShell = 14,
        // 12-27 태양계 밖. 떠돌이 행성(어둠).
        // 12-28 프록시마(폭발).
        Darkness = 15, Flare = 16,
        // 12-29 프록시마 b(새벽).
        Dawn = 17,
        // 12-29 알파 센타우리(세 점: 어둠, 폭발, 새벽이 차례로).
        ThreeDots = 18,
        // 12-29 바너드별(두꺼운 문).
        ThickDoor = 19,
        // 12-29 루만 16(구름 옷).
        CloudCoat = 20,
        // 12-29 시리우스(눈부심).
        Glare = 21,
        // 12-29 에리다누스자리 엡실론(먼지 띠).
        DustBelt = 22
    }

    /// <summary>
    /// 보스전 규칙(F6). 60초 제한. 종류마다 공격 방식이 다르다.
    /// - 폭주 폐위성: 6초마다 1초 예고 뒤 둘레 공격 자리에 파편 2~3개.
    /// - 고장 난 정거장 모듈: 8초마다 2.5초 보호막, 그동안 받는 피해 80% 감소.
    /// - 화물선 잔해: 7초마다 1초 예고 뒤 수리 드론 2개(최대 4개). 드론 하나마다 초당 최대 체력 0.5% 회복.
    /// 온라인과 오프라인이 같은 함수를 써서 결과가 어긋나지 않게 한다. 화면 연출은 CleanupBossView가 맡는다.
    /// </summary>
    internal static class CleanupBoss
    {
        public const float TimeLimit = 60f;
        public const float Telegraph = 1f;
        public const int MaxFragments = 8;
        public const int MaxDrones = 4;
        public const float ShieldPeriod = 8f;
        public const float ShieldDuration = 2.5f;
        public const double ShieldDamageScale = 0.2d;
        /// <summary>드론 하나가 초당 회복시키는 최대 체력 비율.</summary>
        public const double HealPerDrone = 0.005d;

        // ---- 목적지 보스 전용 패턴(12-15). 모두 임시 값, 밸런싱에서 정한다. ----
        /// <summary>암석 장벽: 10초마다 1초 예고 뒤 공격 자리에 장벽 잔해 3개(남은 장벽 6개 이하). 체력은 같은 스테이지 무거운 파편의 4배.</summary>
        public const float BarrierInterval = 10f;
        public const int BarrierPerVolley = 3;
        public const int MaxBarriers = 6;
        public const double BarrierHealth = 2.5d;
        /// <summary>반사막: 9초마다 3초. 그동안 보스를 3번 맞힐 때마다 공격 자리에 파편 1개.</summary>
        public const float ReflectPeriod = 9f;
        public const float ReflectDuration = 3f;
        public const double HitsPerReflectFragment = 3d;
        /// <summary>폭주: 남은 시간 20초부터 초당 최대 체력 2% 회복.</summary>
        public const float RampageSeconds = 20f;
        public const double RampageHeal = 0.02d;
        /// <summary>시한 폭탄: 7초마다 1초 예고 뒤 보스 둘레 바깥(보스 칸에서 2~3칸)에 폭탄 2개(최대 4). 시간 안에 터뜨리면 주변 8칸에 대형 잔해 체력 2배 피해.
        /// 못 터뜨리면 그 자리와 옆 빈 칸 2곳에 대형 잔해가 생기고 보스가 최대 체력 5% 회복.</summary>
        public const float BombInterval = 7f;
        public const int BombsPerVolley = 2;
        public const int MaxBombs = 4;
        public const double BombBlastRatio = 2d;
        public const double BombHeal = 0.05d;
        public const int BombPileExtra = 2;
        /// <summary>중력 끌어당김: 8초마다 1초 예고 뒤 보스에서 가까운 잔해 3개를 공격 자리로 끌어온다(중력 안정기로 줄어든다).
        /// 남은 잔해가 모자라면 그만큼 새 파편이 화면 밖에서 날아온다(AND-T32).</summary>
        public const float GravityInterval = 8f;
        public const int GravityPull = 3;
        /// <summary>좌우 이동: 1.5초마다 한 칸 옆으로(추적 조준으로 느려진다). 로봇은 밀고 지나가고(AND-T33), 막히거나 끝이면 방향을 바꾼다.</summary>
        public const float SwayStep = 1.5f;
        /// <summary>분열: 체력 50%에서 작은 보스 둘로 나뉜다. 둘의 체력 합은 나뉠 때 남은 체력(분열 억제 연구로 줄어든다).</summary>
        public const double SplitAt = 0.5d;
        /// <summary>충전 공격: 8초에 처음, 12초마다 3초 동안 핵을 충전한다. 그사이 보스 최대 체력의 8%만큼 피해를 주면 끊기고
        /// 3초 동안 받는 피해 ×2. 못 끊으면 최대 체력 10% 회복 + 파편 3개.</summary>
        public const float ChargeFirst = 8f;
        public const float ChargePeriod = 12f;
        public const float ChargeDuration = 3f;
        public const double ChargeBreak = 0.08d;
        public const float ChargeBrokenSeconds = 3f;
        public const double ChargeBrokenDamage = 2d;
        public const double ChargeHeal = 0.1d;
        public const int ChargeFragments = 3;
        /// <summary>빙결(명왕성, 12-26 임시 값): 5초에 처음, 10초마다 장착한 보조 무기 한 칸을 최대 8초 얼리고(해빙 장치로 줄어든다)
        /// 공격 자리에 얼음 조각 하나(대형 파편 체력의 2배)를 놓는다. 얼음 조각을 부수면 바로 풀린다.</summary>
        public const float FreezeFirst = 5f;
        public const float FreezePeriod = 10f;
        public const float FreezeDuration = 8f;
        public const double IceHealth = 2d;
        /// <summary>쌍둥이(아로코트, 12-26 임시 값): 처음부터 두 덩어리. 하나를 부수고 8초 안에 나머지를 못 부수면 부순 쪽이
        /// 최대 체력 30%로 되살아난다(재생 차단으로 줄어든다). 되살아날 칸이 막혀 있으면 0.5초씩 미룬다.</summary>
        public const float TwinWindow = 8f;
        public const double TwinRevive = 0.3d;
        public const float TwinRetry = 0.5f;
        /// <summary>공명(태양권 경계, 12-27 임시 값): 기본 레이저, 보조 1, 보조 2 차례를 6초마다 넘긴다. 차례인 칸은 보스 피해 ×2,
        /// 나머지는 ×0.5(공명 조율기로 오른다). 빈 칸 차례도 건너뛰지 않아, 세 칸이 고르게 돌면 어느 무기든 평균은 ×1이다.</summary>
        public const float ResonancePeriod = 6f;
        public const double ResonanceDamage = 2d;
        public const double DetunedDamage = 0.5d;
        /// <summary>얼음 껍질(오르트 구름, 12-27 임시 값): 5초에 처음 20겹(쇄빙 탄두로 줄어든다). 껍질이 있는 동안 보스는 피해를 입지 않고,
        /// 피해량과 관계없이 한 번 맞을 때마다 한 겹 벗겨진다. 다음 껍질은 다 벗긴 때부터 12초 뒤라, 느린 무기도 때릴 틈이 늘 있다.</summary>
        public const float ShellFirst = 5f;
        public const float ShellRest = 12f;
        public const int ShellLayers = 20;
        /// <summary>어둠(떠돌이 행성, 12-27 임시 값): 6초에 처음 어두워지며 공격 자리에 등불 3개(대형 잔해 체력, 야간 투시경으로 준다)를 놓는다. 어두운 동안 보스가 받는 피해는
        /// 30%(야간 투시경으로 오른다). 등불을 모두 부수면 밝아지고, 밝아진 때부터 10초 뒤에 다시 어두워진다.</summary>
        public const float DuskFirst = 6f;
        public const float DuskRest = 10f;
        public const int DuskLamps = 3;
        public const double LampHealth = 1d;
        public const double DarkDamage = 0.3d;
        /// <summary>폭발(프록시마, 12-28 임시 값): 8초에 처음, 10초마다 폭발한다(1초 예고). 폭발마다 열이 1단계 오르고(최대 5) 한 단계마다
        /// 보스가 받는 피해가 10% 줄어든다(방열판으로 덜 준다). 폭발 직후 3초(방열판으로 늘어난다)는 열과 상관없이 피해 1.5배. 냉각 빔으로 10번 맞히면 열이 1단계 내려간다.</summary>
        public const float FlareFirst = 8f;
        public const float FlarePeriod = 10f;
        public const float FlareRest = 3f;
        public const double FlareRestDamage = 1.5d;
        public const int MaxHeat = 5;
        public const double HeatDamageCut = 0.1d;
        public const int CoolHitsPerHeat = 10;
        /// <summary>새벽(프록시마 b, 12-29 임시 값): 네 쪽 가운데 한 쪽만 낮이고 2.5초마다 옆쪽으로 넘어간다. 로봇이 낮인 쪽으로 따라간다.
        /// 낮이 된 뒤 1초(여명 나침반으로 늘어난다)는 피해 2배, 밤인 쪽에서는 30%.</summary>
        public const double DawnPeriod = 2.5d;
        public const double DawnSeconds = 1d;
        public const double DawnDamage = 2d;
        public const double NightDamage = 0.3d;
        /// <summary>다음에 낮이 될 쪽을 희미하게 미리 보여 주는 시간.</summary>
        public const double DawnPreview = 0.5d;
        /// <summary>낮이 도는 차례. 로봇이 오는 아래쪽에서 시작해 시계 방향.</summary>
        public static readonly Vector2Int[] DaySides = { Vector2Int.down, Vector2Int.left, Vector2Int.up, Vector2Int.right };

        /// <summary>세 점(알파 센타우리, 12-29 임시 값): 체력이 3분의 1 줄 때마다 점이 하나 꺼지고, 점마다 어둠 → 폭발 → 새벽 규칙이 나온다.
        /// 점이 꺼지면 친구 로봇이 3초(손발 맞추기로 늘어난다) 돕는다. 그동안 규칙이 멈추고 피해 1.5배. 규칙마다 짧게 싸우므로 첫 어둠과 첫 폭발을 당기고 열은 3단계까지만 오른다.</summary>
        public const int Dots = 3;
        public const double HelpSeconds = 3d;
        public const double HelpDamage = 1.5d;
        public const double DotsDuskFirst = 2d;
        public const double DotsFlareFirst = 4d;
        public const int DotsMaxHeat = 3;
        /// <summary>점마다 나오는 규칙.</summary>
        public static readonly BossKind[] DotRules = { BossKind.Darkness, BossKind.Flare, BossKind.Dawn };

        /// <summary>두꺼운 문(바너드별, 12-29 임시 값): 모든 공격에서 보스 최대 체력의 일정 비율(만능 열쇠로 줄어든다)을 똑같이 덜어 낸다. 아무리 약해도 10%는 들어간다.
        /// 센 한 방은 거의 그대로 들어가고, 공격력이 오르면 깎이는 몫이 저절로 작아져 막히지 않는다.</summary>
        public const double DoorCut = 0.001d;
        public const double DoorMinimum = 0.1d;

        /// <summary>구름 옷(루만 16, 12-29 임시 값): 10초마다 바람이 바뀐다. 직전 10초 동안 보스를 가장 아프게 한 무기 칸의 피해가 다음 10초 동안 절반(바람개비로 덜 준다)이 된다.
        /// 첫 10초에는 구름이 없다. 무기 셋을 고르게 키우면 덜 막힌다.</summary>
        public const double CloudPeriod = 10d;
        public const double CloudDamage = 0.5d;

        /// <summary>눈부심(시리우스, 12-29 임시 값): 7초에 처음, 그 뒤 10초마다 4초 동안 빛난다. 로봇은 보스에서 4칸(색안경으로 줄어든다) 물러나고
        /// 그 거리에 닿는 무기만 1.5배로 때린다. 빛이 꺼지면 다시 다가간다.</summary>
        public const double GlareFirst = 7d;
        public const double GlarePeriod = 10d;
        public const double GlareSeconds = 4d;
        public const double GlareDamage = 1.5d;
        public const int GlareRetreat = 4;

        /// <summary>먼지 띠(에리다누스자리 엡실론, 12-29 임시 값): 제한시간이 40초로 시작한다(보스 분석 연구는 그대로 더한다). 5초마다 먼지 덩이 셋을 날리고,
        /// 하나를 치울 때마다 1.5초씩 80초까지 는다. 먼지떨이는 둘 다 늘린다(80초에는 누구나 닿아 하나당 시간만으로는 효과가 없었다).</summary>
        public const float DustTimeLimit = 40f;
        public const double DustLongest = 80d;
        public const double DustPeriod = 5d;
        public const int DustBalls = 3;
        public const int DustMost = 8;
        public const double DustTime = 1.5d;

        private static readonly Dictionary<BossKind, int> firstChapters = new();

        /// <summary>그 패턴을 쓰는 첫 여정 챕터(목적지 보스). 없으면 0. 약점 연구의 해금과 가격에 쓴다.</summary>
        public static int FirstChapter(BossKind kind)
        {
            if (firstChapters.TryGetValue(kind, out int found))
                return found;
            int first = 0;
            for (int chapter = CleanupJourney.FirstDestinationChapter; chapter <= CleanupJourney.FinalChapter && first == 0; chapter++)
                if (Patterns(new StageInfo(chapter * CleanupStage.StagesPerChapter)).Contains(kind))
                    first = chapter;
            firstChapters[kind] = first;
            return first;
        }

        /// <summary>그 보스 스테이지의 패턴들. 조합 보스(토성 관측 구역·해왕성)는 둘, 나머지는 하나.</summary>
        public static IReadOnlyList<BossKind> Patterns(StageInfo stage) =>
            stage.Boss is { hasSecondPattern: true } boss && boss.secondPattern != boss.pattern
                ? new[] { boss.pattern, boss.secondPattern }
                : new[] { Kind(stage) };

        public static BossKind Kind(StageInfo stage) => stage.Boss?.pattern ?? (BossKind)((stage.Chapter - 1) % 3);

        public static string Name(StageInfo stage) => stage.Boss?.displayName ?? Name(Kind(stage));

        public static string Name(BossKind kind) => kind switch
        {
            BossKind.Station => "고장 난 정거장 모듈",
            BossKind.Cargo => "화물선 잔해",
            _ => "폭주 폐위성"
        };

        /// <summary>보스 도전 띠 아래에 붙이는 한 줄 안내.</summary>
        public static string Hint(BossKind kind) => kind switch
        {
            BossKind.Station => "보호막 주의",
            BossKind.Cargo => "수리 드론 먼저",
            BossKind.Barrier => "암석 장벽 주의",
            BossKind.Reflect => "반사막 동안 파편",
            BossKind.Rampage => $"남은 {RampageSeconds:0}초부터 폭주",
            BossKind.TimeBomb => "폭탄을 먼저",
            BossKind.Gravity => "끌려오는 잔해 주의",
            BossKind.Sway => "좌우로 움직여요",
            BossKind.Split => "절반에서 둘로 나뉘어요",
            BossKind.Charge => "충전을 끊으세요",
            BossKind.Freeze => "얼음 조각을 부숴요",
            BossKind.Twin => "둘을 함께 부숴요",
            BossKind.Resonance => "차례인 무기가 강해져요",
            BossKind.IceShell => "껍질부터 벗겨요",
            BossKind.Darkness => "등불을 부숴 밝혀요",
            BossKind.Flare => "터진 직후를 노려요",
            BossKind.Dawn => "낮인 쪽을 따라가요",
            BossKind.ThreeDots => "점 셋을 차례로 꺼요",
            BossKind.ThickDoor => "한 방을 세게 때려요",
            BossKind.CloudCoat => "무기를 고르게 써요",
            BossKind.Glare => "멀리 닿는 무기를 써요",
            BossKind.DustBelt => "먼지를 치워 시간을 벌어요",
            _ => "파편 주의"
        };

        /// <summary>처음 만날 때 보스 시작 띠 아래에 붙이는 패턴 설명(12-15). 기초 3종은 없다.</summary>
        public static string Explain(BossKind kind) => kind switch
        {
            BossKind.Barrier => "암석 장벽: 단단한 장벽이 보스를 가려요. 관통 무기가 유리해요",
            BossKind.Reflect => "반사막: 막이 켜진 동안 때릴수록 파편이 튀어요",
            BossKind.Rampage => $"폭주: 남은 시간 {RampageSeconds:0}초부터 체력을 회복해요. 초반에 몰아치세요",
            BossKind.TimeBomb => "시한 폭탄: 제때 터뜨리면 주변이 청소되고, 놓치면 잔해가 쌓이고 보스가 회복해요",
            BossKind.Gravity => "중력: 주변 잔해를 끌어와 방패로 써요. 여러 곳을 치는 무기가 유리해요",
            BossKind.Sway => "좌우 이동: 보스가 옆으로 움직여요. 멀리 닿는 무기가 유리해요",
            BossKind.Split => "분열: 체력 절반에서 작은 보스 둘로 나뉘어요. 둘 다 부숴야 이겨요",
            BossKind.Charge => "충전 공격: 핵이 빛날 때 세게 때려 끊어요. 못 끊으면 회복해요",
            BossKind.Freeze => "빙결: 보조 무기 한 칸을 얼려요. 함께 떨어진 얼음 조각을 부수면 바로 풀려요",
            BossKind.Twin => $"쌍둥이: 하나를 부수면 {TwinWindow:0}초 안에 나머지도 부숴요. 늦으면 되살아나요",
            BossKind.Resonance => $"공명: {ResonancePeriod:0}초마다 무기 하나씩 차례로 강해지고 나머지는 약해져요. 고르게 키운 조합이 유리해요",
            BossKind.IceShell => "얼음 껍질: 세게 때려도 한 번에 한 겹만 벗겨져요. 자주 맞히는 무기가 유리해요",
            BossKind.Darkness => "어둠: 어두울 때는 피해가 줄어요. 등불을 모두 부수면 밝아져요. 여러 곳을 치는 무기가 유리해요",
            BossKind.Flare => "폭발: 터질 때마다 단단해져요. 터진 직후가 기회예요. 냉각 빔으로 식힐 수 있어요",
            BossKind.Dawn => "새벽: 낮인 쪽이 돌고 돌아요. 낮이 막 되었을 때 피해가 2배예요. 이동 속도가 빠를수록 유리해요",
            BossKind.ThreeDots => "세 점: 점마다 어둠, 폭발, 새벽이 차례로 나와요. 점이 꺼지면 친구가 잠깐 도와줘요",
            BossKind.ThickDoor => "두꺼운 문: 모든 공격을 똑같은 양만큼 막아요. 여러 번보다 센 한 방이 유리해요",
            BossKind.CloudCoat => "구름 옷: 10초마다 가장 아프게 때린 무기를 구름이 막아요. 무기 셋을 고르게 키우면 유리해요",
            BossKind.Glare => "눈부심: 빛나는 동안 로봇이 물러나요. 멀리 닿는 무기만 때리고 피해가 1.5배예요",
            BossKind.DustBelt => "먼지 띠: 시간이 짧은 대신 먼지 덩이를 치우면 늘어나요. 여러 곳을 치는 무기가 유리해요",
            _ => null
        };

        /// <summary>
        /// 그 보스 스테이지의 체력 배율. 챕터 보스 데이터의 healthScale(목적지별 난이도, 12-15 시뮬레이터로 맞춤)이 있으면 그것,
        /// 없으면 패턴 기본값.
        /// </summary>
        public static double HealthScale(StageInfo stage) =>
            CleanupTuning.BossScaleOverrides.Count > 0 && CleanupTuning.BossScaleOverrides.TryGetValue(stage.Chapter, out double tuned)
                ? tuned
                : stage.Boss is { healthScale: > 0f } boss ? boss.healthScale : HealthScale(Kind(stage));

        /// <summary>같은 강화에서 잡는 시간이 비슷하도록 맞춘 체력 배율(폐위성 기준). 새 패턴은 임시 값.</summary>
        public static double HealthScale(BossKind kind) => kind switch
        {
            BossKind.Station => 0.8d,
            BossKind.Cargo => 0.85d,
            BossKind.Barrier or BossKind.Reflect or BossKind.Rampage => 0.9d,
            BossKind.TimeBomb or BossKind.Gravity or BossKind.Sway => 0.9d,
            BossKind.Split or BossKind.Charge or BossKind.Freeze or BossKind.Twin or BossKind.Resonance or BossKind.IceShell or BossKind.Darkness or BossKind.Flare or BossKind.Dawn or BossKind.ThreeDots or BossKind.ThickDoor or BossKind.CloudCoat or BossKind.Glare or BossKind.DustBelt => 0.9d,
            _ => 1d
        };

        /// <summary>파편·드론·장벽을 예고 뒤 떨어뜨리는 보스인가.</summary>
        public static bool HasVolleys(BossKind kind) =>
            kind is BossKind.Satellite or BossKind.Cargo or BossKind.Barrier or BossKind.TimeBomb or BossKind.Gravity;

        private static float VolleyInterval(BossKind kind) => kind switch
        {
            BossKind.Cargo => 7f,
            BossKind.Barrier => BarrierInterval,
            BossKind.TimeBomb => BombInterval,
            BossKind.Gravity => GravityInterval,
            _ => 6f
        };

        /// <summary>그 패턴의 낙하 수를 줄이는 연구 단계(폐위성 파편 방호, 중력 안정기).</summary>
        public static int VolleyReduction(BossKind kind, CleanupResearch research) =>
            kind == BossKind.Gravity ? research.GravityReduction : research.FragmentReduction;

        /// <summary>k번째(1부터) 낙하가 일어나는 보스전 경과 시간. 예고는 그보다 1초 앞선다. 낙하가 없는 보스는 무한대.</summary>
        public static float LandingTime(BossKind kind, int volley) =>
            HasVolleys(kind) ? volley * VolleyInterval(kind) + Telegraph : float.PositiveInfinity;

        /// <summary>보스전 경과 시간 t에 보호막이 켜져 있는가. 주기의 끝 2.5초 동안 켜진다(처음 켜지는 때 5.5초).</summary>
        public static bool ShieldUp(BossKind kind, double t) =>
            kind == BossKind.Station && t >= 0d && t % ShieldPeriod >= ShieldPeriod - ShieldDuration;

        /// <summary>보스전 경과 시간 t에 보스가 받는 피해 배율. 보호막 동안 shieldScale(기본 0.2, 보호막 파쇄 연구로 오른다).</summary>
        public static double DamageScale(BossKind kind, double t, double shieldScale) => ShieldUp(kind, t) ? shieldScale : 1d;

        /// <summary>드론 수에 따른 초당 회복량. scale은 드론 교란 연구 배율.</summary>
        public static double HealRate(CleanupGrid grid, double scale) => grid.BossMaxHealth * HealPerDrone * grid.DroneCount * scale;

        /// <summary>
        /// 떨어질 칸을 고른다. 보스 둘레의 빈 공격 자리 가운데 forbidden(로봇 칸과 가는 길)을 뺀 곳에서 고르되,
        /// 빈 공격 자리를 하나 이상 남긴다. 폐위성은 파편 2~3개(남은 파편 8개 이하), 화물선은 드론 2개(남은 드론 4개 이하, 작은 잔해 체력).
        /// </summary>
        public static List<(Vector2Int Cell, CleanupBalance.DebrisKind Kind)> PickVolley(
            StageInfo stage, CleanupGrid grid, ICollection<Vector2Int> forbidden, System.Random random, int fragmentReduction = 0)
        {
            BossKind boss = Kind(stage);
            ChapterBoss definition = stage.Boss;
            var picks = new List<(Vector2Int, CleanupBalance.DebrisKind)>();
            if (!grid.HasBoss || !HasVolleys(boss))
                return picks;
            var empty = new List<Vector2Int>();
            int ringOpen = 0;
            foreach (Vector2Int cell in AttackRing(grid))
                if (grid.IsEmpty(cell))
                    ringOpen++;
            bool drones = boss == BossKind.Cargo;
            bool barrier = boss == BossKind.Barrier;
            bool bombs = boss == BossKind.TimeBomb;
            bool gravity = boss == BossKind.Gravity;
            // 폭탄은 공격 자리 바깥 둘레에, 나머지는 공격 자리에 떨어진다.
            foreach (Vector2Int cell in bombs ? BombArea(grid) : AttackRing(grid))
                if (grid.IsEmpty(cell) && !forbidden.Contains(cell))
                    empty.Add(cell);
            int room = drones ? MaxDrones - grid.DroneCount
                : barrier ? MaxBarriers - grid.BarrierCount
                : bombs ? MaxBombs - grid.BombCount
                : gravity ? GravityPull
                : MaxFragments - grid.FragmentCount;
            int capacity = Mathf.Min(room, Mathf.Min(empty.Count, bombs ? empty.Count : ringOpen - 1));
            // 폐위성 파편 수는 파편 방호 연구만큼 줄어든다(난수는 같은 순서로 뽑는다).
            int min = definition?.minimumFragments ?? 2;
            int max = Mathf.Max(min, definition?.maximumFragments ?? 3);
            int wanted = drones ? 2 : barrier ? BarrierPerVolley : bombs ? BombsPerVolley
                : gravity ? Mathf.Max(0, GravityPull - fragmentReduction)
                : Mathf.Max(0, random.Next(min, max + 1) - fragmentReduction);
            int count = Mathf.Min(wanted, capacity);
            for (int i = 0; i < count; i++)
            {
                int index = random.Next(i, empty.Count);
                (empty[i], empty[index]) = (empty[index], empty[i]);
                var kind = drones || bombs ? CleanupBalance.DebrisKind.Light
                    : gravity ? definition?.fragmentKind ?? CleanupBalance.DebrisKind.Light
                    : barrier ? CleanupBalance.DebrisKind.Heavy
                    : definition?.fragmentKind ?? (random.Next(0, 2) == 0 ? CleanupBalance.DebrisKind.Light : CleanupBalance.DebrisKind.Metal);
                picks.Add((empty[i], kind));
            }
            return picks;
        }

        /// <summary>
        /// 예고한 칸에 파편·드론·장벽을 떨어뜨린다. 그 사이 막힌 칸은 건너뛴다. 실제로 생긴 칸을 돌려준다.
        /// barrierHealthScale은 장벽 분쇄 연구 배율(장벽 체력).
        /// </summary>
        public static List<Vector2Int> Land(BossKind boss, CleanupGrid grid, StageInfo stage,
            List<(Vector2Int Cell, CleanupBalance.DebrisKind Kind)> picks, ICollection<Vector2Int> forbidden,
            double barrierHealthScale = 1d)
        {
            var landed = new List<Vector2Int>();
            if (!grid.HasBoss)
                return landed;
            bool drones = boss == BossKind.Cargo;
            bool barrier = boss == BossKind.Barrier;
            bool bombs = boss == BossKind.TimeBomb;
            if (boss == BossKind.Gravity)
                return landed;
            foreach ((Vector2Int cell, CleanupBalance.DebrisKind kind) in picks)
            {
                if (!grid.IsEmpty(cell) || forbidden.Contains(cell))
                    continue;
                if (drones ? grid.DroneCount >= MaxDrones
                    : barrier ? grid.BarrierCount >= MaxBarriers
                    : bombs ? grid.BombCount >= MaxBombs
                    : grid.FragmentCount >= MaxFragments)
                    continue;
                (double health, double reward) = CleanupStage.FragmentStats(kind, stage);
                if (barrier)
                    health *= BarrierHealth * barrierHealthScale;
                grid.Add(cell, kind, health, reward, fragment: !barrier && !bombs, drone: drones, barrier: barrier,
                    special: bombs ? DebrisSpecial.Bomb : DebrisSpecial.None);
                landed.Add(cell);
            }
            return landed;
        }

        /// <summary>
        /// 시한 폭탄을 던지는 칸: 보스 가운데에서 가로·세로 2~4칸 안의 격자 칸 가운데 공격 자리가 아닌 곳.
        /// 보스 모서리에 붙은 칸(2,2)의 폭탄은 터질 때 보스도 맞힌다.
        /// </summary>
        public static IEnumerable<Vector2Int> BombArea(CleanupGrid grid)
        {
            var ring = new HashSet<Vector2Int>(AttackRing(grid));
            Vector2Int center = grid.BossCenter;
            for (int y = -4; y <= 4; y++)
                for (int x = -4; x <= 4; x++)
                {
                    var cell = center + new Vector2Int(x, y);
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) >= 2 && !ring.Contains(cell) && grid.IsOpen(cell))
                        yield return cell;
                }
        }

        /// <summary>
        /// 중력 끌어당김. 예고한 공격 자리(picks)마다 보스에서 가장 가까운 잔해(보스·공격 자리·forbidden 제외)를 옮겨 온다.
        /// 옮길 잔해가 모자라면 남은 자리에 새 파편을 놓는다(남은 파편 8개 이하). 보스전은 로봇이 주변을 다 치운 뒤 시작하므로
        /// 보통은 새 파편이 온다(AND-T32). 빈 공격 자리를 하나 이상 남긴다. 옮긴 (원래 칸, 새 칸)과 새로 생긴 칸을 돌려준다.
        /// </summary>
        public static (List<(Vector2Int From, Vector2Int To)> Moves, List<Vector2Int> Added) Pull(CleanupGrid grid, StageInfo stage,
            List<(Vector2Int Cell, CleanupBalance.DebrisKind Kind)> picks, ICollection<Vector2Int> forbidden)
        {
            var moves = new List<(Vector2Int, Vector2Int)>();
            var added = new List<Vector2Int>();
            if (!grid.HasBoss)
                return (moves, added);
            var ring = new HashSet<Vector2Int>(AttackRing(grid));
            List<Vector2Int> sources = PullSources(grid, forbidden);
            int next = 0;
            foreach ((Vector2Int to, CleanupBalance.DebrisKind kind) in picks)
            {
                int open = 0;
                foreach (Vector2Int cell in ring)
                    if (grid.IsEmpty(cell))
                        open++;
                if (open <= 1 || !grid.IsEmpty(to) || forbidden.Contains(to))
                    continue;
                if (next < sources.Count)
                {
                    Vector2Int from = sources[next++];
                    if (grid.MoveDebris(from, to))
                        moves.Add((from, to));
                }
                else if (grid.FragmentCount < MaxFragments)
                {
                    (double health, double reward) = CleanupStage.FragmentStats(kind, stage);
                    grid.Add(to, kind, health, reward, fragment: true);
                    added.Add(to);
                }
            }
            return (moves, added);
        }

        /// <summary>중력장이 옮길 수 있는 잔해(보스·공격 자리·forbidden 제외). 보스에서 가까운 순서.</summary>
        public static List<Vector2Int> PullSources(CleanupGrid grid, ICollection<Vector2Int> forbidden)
        {
            var ring = new HashSet<Vector2Int>(AttackRing(grid));
            Vector2Int center = grid.BossCenter;
            var sources = new List<Vector2Int>();
            foreach (var entry in grid.DebrisCells)
                if (!entry.Value.IsBoss && !ring.Contains(entry.Key) && !forbidden.Contains(entry.Key))
                    sources.Add(entry.Key);
            sources.Sort((a, b) =>
            {
                int da = Mathf.Max(Mathf.Abs(a.x - center.x), Mathf.Abs(a.y - center.y));
                int db = Mathf.Max(Mathf.Abs(b.x - center.x), Mathf.Abs(b.y - center.y));
                return da != db ? da.CompareTo(db) : a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x);
            });
            return sources;
        }

        /// <summary>
        /// 반사막 파편을 바로 놓는다(예고 없음). 보스 둘레의 빈 공격 자리에서 forbidden을 빼고 고르며,
        /// 빈 공격 자리를 하나 이상 남기고 남은 파편 8개를 넘지 않는다. 실제로 생긴 칸을 돌려준다.
        /// </summary>
        public static List<Vector2Int> Scatter(CleanupGrid grid, StageInfo stage, int count, ICollection<Vector2Int> forbidden,
            System.Random random)
        {
            var landed = new List<Vector2Int>();
            if (!grid.HasBoss || count <= 0)
                return landed;
            var empty = new List<Vector2Int>();
            int ringOpen = 0;
            foreach (Vector2Int cell in AttackRing(grid))
            {
                if (!grid.IsEmpty(cell))
                    continue;
                ringOpen++;
                if (!forbidden.Contains(cell))
                    empty.Add(cell);
            }
            count = Mathf.Min(count, Mathf.Min(MaxFragments - grid.FragmentCount, Mathf.Min(empty.Count, ringOpen - 1)));
            CleanupBalance.DebrisKind kind = stage.Boss?.fragmentKind ?? CleanupBalance.DebrisKind.Light;
            (double health, double reward) = CleanupStage.FragmentStats(kind, stage);
            for (int i = 0; i < count; i++)
            {
                int index = random.Next(i, empty.Count);
                (empty[i], empty[index]) = (empty[index], empty[i]);
                grid.Add(empty[i], kind, health, reward, fragment: true);
                landed.Add(empty[i]);
            }
            return landed;
        }

        /// <summary>빙결 보스의 얼음 조각 하나를 빈 공격 자리에 놓는다(빈 자리를 하나 이상 남긴다). 놓았으면 true와 칸.</summary>
        public static bool DropIce(CleanupGrid grid, StageInfo stage, ICollection<Vector2Int> forbidden, System.Random random,
            out Vector2Int cell) => DropInRing(grid, stage, forbidden, random, CleanupBalance.DebrisKind.Heavy, IceHealth, DebrisSpecial.Ice, out cell);

        /// <summary>어둠 보스의 등불 하나를 빈 공격 자리에 놓는다. 규칙은 얼음 조각과 같다. healthScale은 야간 투시경 연구 배율.</summary>
        public static bool DropLamp(CleanupGrid grid, StageInfo stage, ICollection<Vector2Int> forbidden, System.Random random,
            double healthScale, out Vector2Int cell) => DropInRing(grid, stage, forbidden, random, CleanupBalance.DebrisKind.Heavy, LampHealth * healthScale, DebrisSpecial.Lamp, out cell);

        /// <summary>먼지 띠 보스의 먼지 덩이 하나(작은 잔해 체력)를 빈 공격 자리에 놓는다. 규칙은 얼음 조각과 같다.</summary>
        public static bool DropDust(CleanupGrid grid, StageInfo stage, ICollection<Vector2Int> forbidden, System.Random random,
            out Vector2Int cell) => DropInRing(grid, stage, forbidden, random, CleanupBalance.DebrisKind.Light, 1d, DebrisSpecial.Dust, out cell);

        private static bool DropInRing(CleanupGrid grid, StageInfo stage, ICollection<Vector2Int> forbidden, System.Random random,
            CleanupBalance.DebrisKind kind, double healthScale, DebrisSpecial special, out Vector2Int cell)
        {
            cell = default;
            var empty = new List<Vector2Int>();
            int ringOpen = 0;
            foreach (Vector2Int next in AttackRing(grid))
            {
                if (!grid.IsEmpty(next))
                    continue;
                ringOpen++;
                if (!forbidden.Contains(next))
                    empty.Add(next);
            }
            if (empty.Count == 0 || ringOpen < 2)
                return false;
            cell = empty[random.Next(empty.Count)];
            (double health, double reward) = CleanupStage.FragmentStats(kind, stage);
            grid.Add(cell, kind, health * healthScale, reward, special: special);
            return true;
        }

        /// <summary>보스 칸과 상하좌우로 맞닿은 격자 안 칸(공격 자리).</summary>
        public static IEnumerable<Vector2Int> AttackRing(CleanupGrid grid)
        {
            if (grid.IsSplit)
            {
                // 분열한 뒤에는 작은 보스(한 칸)마다 상하좌우 칸.
                var seen = new HashSet<Vector2Int>();
                foreach (Vector2Int part in grid.BossParts)
                    foreach (Vector2Int offset in CleanupGrid.NeighborOffsets)
                    {
                        Vector2Int cell = part + offset;
                        if (grid.IsOpen(cell) && !grid.IsBoss(cell) && seen.Add(cell))
                            yield return cell;
                    }
                yield break;
            }
            Vector2Int center = grid.BossCenter;
            for (int i = -1; i <= 1; i++)
            {
                foreach (Vector2Int cell in new[]
                         {
                             center + new Vector2Int(i, 2), center + new Vector2Int(i, -2),
                             center + new Vector2Int(-2, i), center + new Vector2Int(2, i)
                         })
                    if (grid.IsOpen(cell))
                        yield return cell;
            }
        }
    }
}
