using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>저장하는 한 줄. 치운 적이 있는 종류만 적는다.</summary>
    [Serializable]
    internal struct DebrisCount
    {
        public string id;
        public int count;
    }

    /// <summary>
    /// 치운 잔해와 이긴 보스의 종류별 누적 개수(12-26). 귀환해도 남는다. 화면에는 보이지 않고,
    /// 나중에 나올 잔해 도감이 그 전의 플레이를 인정하는 데 쓴다.
    /// 종류 이름은 저장에 쓰는 고정 문자열이라 바꾸지 않는다. 목적지 잔해는 그림 이름을 쓰므로 그림 파일 이름도 바꾸지 않는다.
    /// </summary>
    internal sealed class CleanupDebrisCounts
    {
        /// <summary>소형·금속·대형 잔해의 그림 수. 그림 배열(CleanupArt)과 같아야 한다.</summary>
        public const int Variants = 3;
        public const string Fuel = "special.fuel";
        public const string Crate = "special.crate";
        public const string DataChip = "special.datachip";
        private static readonly string[] Plain =
        {
            "light.1", "light.2", "light.3", "metal.1", "metal.2", "metal.3", "heavy.1", "heavy.2", "heavy.3"
        };

        private readonly Dictionary<string, int> counts = new();
        // 지금 스테이지만의 잔해 이름(종류별, 없으면 null). 스테이지가 바뀔 때만 다시 찾는다.
        private int ownStage;
        private int ownLayout;
        private readonly string[][] ownIds = new string[3][];

        public static string PlainId(CleanupBalance.DebrisKind kind, int variant) => Plain[(int)kind * Variants + variant];
        public static string PlaceId(string spriteName) => "place." + spriteName;
        public static string BossId(int chapter) => "boss." + chapter;

        public int Count(string id) => counts.TryGetValue(id, out int count) ? count : 0;

        /// <summary>처음 만난 종류를 알린다(도감 등록 띠).</summary>
        public Action<string> FirstSeen;

        /// <summary>기록이 생기기 전에 만난 것이 분명한 종류를 한 번으로 적는다.</summary>
        public void EnsureSeen(string id) => counts.TryAdd(id, 1);

        public void Restore(DebrisCount[] saved)
        {
            counts.Clear();
            if (saved == null)
                return;
            // 이 버전이 모르는 종류도 지우지 않고 그대로 둔다.
            foreach (DebrisCount line in saved)
                if (!string.IsNullOrEmpty(line.id) && line.count > 0)
                    counts[line.id] = line.count;
        }

        public DebrisCount[] Capture()
        {
            var lines = new DebrisCount[counts.Count];
            int i = 0;
            foreach (KeyValuePair<string, int> entry in counts)
                lines[i++] = new DebrisCount { id = entry.Key, count = entry.Value };
            Array.Sort(lines, (a, b) => string.CompareOrdinal(a.id, b.id));
            return lines;
        }

        /// <summary>잔해 하나를 치웠다. 보스와 보스전에서만 생기는 잔해는 세지 않는다.</summary>
        public void NoteCleared(CleanupRun run, CleanupGrid.Debris debris)
        {
            if (debris.IsBoss || debris.IsFragment || debris.IsDrone || debris.IsBarrier)
                return;
            string id = debris.Special switch
            {
                DebrisSpecial.Fuel => Fuel,
                DebrisSpecial.Crate => Crate,
                DebrisSpecial.DataChip => DataChip,
                DebrisSpecial.None => IdOf(run, debris),
                _ => null
            };
            if (id != null)
                Add(id);
        }

        /// <summary>보스를 이겼다. 순찰 보스는 빌려 온 원래 챕터의 보스로 센다.</summary>
        public void NoteBoss(int chapter) => Add(BossId(CleanupJourney.SourceChapter(chapter)));

        // 화면이 그림을 고르는 규칙(CleanupPrototype.CreateDebrisView)과 같다.
        private string IdOf(CleanupRun run, CleanupGrid.Debris debris)
        {
            if (ownStage != run.Stage || ownLayout != run.LayoutVersion)
            {
                ownStage = run.Stage;
                ownLayout = run.LayoutVersion;
                ChapterStage definition = run.Info.Definition;
                for (int kind = 0; kind < ownIds.Length; kind++)
                    ownIds[kind] = definition?.OwnDebris((CleanupBalance.DebrisKind)kind) is { } art
                        ? Array.ConvertAll(art, sprite => PlaceId(sprite.name))
                        : null;
            }
            if (ownIds[(int)debris.Kind] is { } own)
                return own[CleanupArt.VariantOf(debris.Origin, own.Length)];
            return PlainId(debris.Kind, CleanupArt.VariantOf(debris.Origin, Variants));
        }

        /// <summary>잔해가 아닌 만남(떠돌이 손님)도 같은 기록에 센다.</summary>
        public void Note(string id) => Add(id);

        private void Add(string id)
        {
            int count = Count(id);
            if (count < int.MaxValue)
                counts[id] = count + 1;
            if (count == 0)
                FirstSeen?.Invoke(id);
        }
    }
}
