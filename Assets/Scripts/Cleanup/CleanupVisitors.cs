using System;
using System.Collections.Generic;

namespace SpaceJunkCleaner
{
    /// <summary>떠돌이 손님 하나. Id는 저장에 쓰는 고정 문자열이라 바꾸지 않는다.</summary>
    internal sealed class Visitor
    {
        public string Id;
        public string Name;
        /// <summary>만날 때마다 한 편씩 이어지는 이야기.</summary>
        public string[] Stories;
        /// <summary>이야기를 다 본 뒤 다시 만났을 때의 인사.</summary>
        public string Again;
        /// <summary>이야기를 끝까지 보면 얻는 문양.</summary>
        public string Emblem;
    }

    /// <summary>
    /// 떠돌이 손님(12-26, 첫 출시에는 넣지 않음). 게임을 켜 두고 청소하는 동안 가끔 지나간다. 능력치와 성장 재화에는 영향이 없다.
    /// 만난 횟수는 <see cref="CleanupDebrisCounts"/>에 함께 저장하고, 이야기 다시 보기와 조각 받기는 도감의 "떠돌이 손님" 묶음이 맡는다.
    /// 수치는 임시 값이다.
    /// </summary>
    internal sealed class CleanupVisitors
    {
        /// <summary>손님 사이의 간격(초). 켜 둔 시간만 센다.</summary>
        public const double Interval = 15d * 60d;
        /// <summary>이만큼(초) 자리를 비웠다 돌아오면 손님이 기다린다.</summary>
        public const double WaitAfterAway = 60d * 60d;

        /// <summary>목록 순서는 CleanupArt의 손님 그림 순서와 같다.</summary>
        public static readonly Visitor[] All =
        {
            Make("visitor.whale", "길 잃은 우주 고래", "emblem.whale", "멀리서 반가운 노랫소리가 들려요.",
                "별자리를 잘못 읽고 길을 잃었대요.", "로봇이 알려 준 길로 신나게 헤엄쳤어요.", "친구 고래를 찾았다며 노래를 들려줬어요."),
            Make("visitor.delivery", "고장 난 배달 로봇", "emblem.parcel", "새 소포를 안고 씩씩하게 지나가요.",
                "받는 곳 주소가 지워져 곤란해해요.", "로봇이 나사를 조여 주자 다시 날아요.", "마침내 배달을 마쳤대요. 백 년 만에요!"),
            Make("visitor.doll", "잠든 우주 비행사 인형", "emblem.sleep", "오늘도 좋은 꿈을 꾸고 있어요.",
                "누가 잃어버렸는지 쿨쿨 자고 있어요.", "로봇이 별빛 담요를 덮어 줬어요.", "꿈에서 주인을 만났는지 웃고 있어요."),
            Make("visitor.comet", "꼬리가 긴 혜성", "emblem.comet", "약속대로 또 들러서 인사해요.",
                "꼬리에 잔해가 엉켜 간지럽대요.", "로봇이 빗질하자 꼬리가 반짝였어요.", "다음 바퀴에도 꼭 들르겠대요."),
            Make("visitor.peddler", "떠돌이 고물상", "emblem.button", "오늘은 자루가 가볍다며 손을 흔들어요.",
                "고물 자루가 너무 무거워 쉬고 있어요.", "로봇이 자루를 함께 밀어 줬어요.", "가장 아끼는 별 단추를 보여 줬어요."),
            Make("visitor.golden", "반짝이는 황금 위성", "emblem.golden", "지나는 곳마다 금빛 인사를 남겨요.",
                "너무 반짝여서 잔해인 줄 알았어요.", "로봇이 먼지를 닦자 더 환해졌어요.", "사실은 오래된 인사말을 싣고 있었어요."),
        };

        private readonly CleanupDebrisCounts counts;
        private readonly CleanupWardrobe wardrobe;
        private int last = -1;

        /// <summary>마지막 손님 뒤로 켜 둔 시간(초). 저장해서 짧게 여러 번 켜도 이어진다.</summary>
        public double Seconds { get; private set; }
        public bool Ready => Seconds >= Interval;

        public CleanupVisitors(CleanupDebrisCounts counts, CleanupWardrobe wardrobe, double seconds)
        {
            this.counts = counts;
            this.wardrobe = wardrobe;
            Seconds = double.IsNaN(seconds) ? 0d : Math.Clamp(seconds, 0d, Interval);
            // 문양은 따로 저장하지 않고 만난 횟수로 계산한다.
            for (int i = 0; i < All.Length; i++)
                if (Finished(i))
                    wardrobe.Grant(All[i].Emblem);
        }

        private static Visitor Make(string id, string name, string emblem, string again, params string[] stories) =>
            new() { Id = id, Name = name, Emblem = emblem, Again = again, Stories = stories };

        public int Meetings(int index) => counts.Count(All[index].Id);
        public bool Finished(int index) => Meetings(index) >= All[index].Stories.Length;

        public void AddOnline(double delta) => Seconds = Math.Min(Interval, Seconds + delta);

        /// <summary>자리를 비웠다 돌아왔다. 충분히 오래 비웠으면 손님이 바로 기다린다.</summary>
        public void NoteAway(double seconds)
        {
            if (seconds >= WaitAfterAway)
                Seconds = Interval;
        }

        /// <summary>
        /// 다음 손님을 골라 만난 것으로 적고 시간을 처음부터 센다. 이야기가 남은 손님이 먼저이고, 고를 수 있으면 직전 손님은 피한다.
        /// roll은 0 이상 1 미만의 무작위 값. earned는 이번에 이야기를 끝까지 보아 얻은 문양(없으면 null).
        /// </summary>
        public int Meet(double roll, out string story, out CosmeticItem earned)
        {
            var pool = new List<int>();
            for (int i = 0; i < All.Length; i++)
                if (!Finished(i))
                    pool.Add(i);
            if (pool.Count == 0)
                for (int i = 0; i < All.Length; i++)
                    pool.Add(i);
            if (pool.Count > 1)
                pool.Remove(last);
            int index = pool[Math.Min(pool.Count - 1, (int)(roll * pool.Count))];
            Visitor visitor = All[index];
            int before = Meetings(index);
            story = before < visitor.Stories.Length ? visitor.Stories[before] : visitor.Again;
            counts.Note(visitor.Id);
            earned = before + 1 == visitor.Stories.Length ? wardrobe.Grant(visitor.Emblem) : null;
            last = index;
            Seconds = 0d;
            return index;
        }

        /// <summary>지금까지 본 이야기를 한 줄씩(도감 설명).</summary>
        public static string StoriesSoFar(int index, int meetings) =>
            string.Join("\n", All[index].Stories, 0, Math.Clamp(meetings, 0, All[index].Stories.Length));
    }
}
