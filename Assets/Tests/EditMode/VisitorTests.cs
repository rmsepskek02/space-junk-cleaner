using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>떠돌이 손님 규칙(12-26).</summary>
    internal sealed class VisitorTests
    {
        private static CleanupRun Reload(CleanupRun run) => new(CleanupSave.Decode(JsonUtility.ToJson(
            CleanupSave.Capture(run, CleanupStage.Build(run.Stage), new List<Vector2Int>(), run.Info.StartCell, 1))), 10);

        [Test]
        public void EveryVisitorHasStoriesArtAndOwnEmblem()
        {
            Assert.AreEqual(6, CleanupVisitors.All.Length);
            Assert.AreEqual(6, CleanupVisitors.All.Select(v => v.Emblem).Distinct().Count());
            for (int i = 0; i < CleanupVisitors.All.Length; i++)
            {
                Visitor visitor = CleanupVisitors.All[i];
                Assert.AreEqual(3, visitor.Stories.Length);
                Assert.IsTrue(visitor.Stories.Append(visitor.Again).All(line => line.Length is > 0 and <= 24), visitor.Name);
                Assert.IsTrue(CleanupArt.Visitor(i), visitor.Name);
                CosmeticItem emblem = CleanupCosmetics.Find(visitor.Emblem);
                Assert.AreEqual(CosmeticSource.Visitor, emblem.Source);
                Assert.AreEqual($"{visitor.Name}의 이야기 끝까지 보기", CleanupCosmetics.HowToGet(emblem));
                Assert.AreEqual(0, CleanupCosmetics.FragmentPrice(emblem) + CleanupCosmetics.CellPrice(emblem), "사는 외형이 아니다.");
            }
        }

        [Test]
        public void ComesAfterOnlineTimeOrLongAbsence()
        {
            CleanupRun run = TestRuns.Run(1);
            run.Visitors.AddOnline(CleanupVisitors.Interval - 1d);
            Assert.IsFalse(run.Visitors.Ready);
            run = Reload(run);
            Assert.IsFalse(run.Visitors.Ready);
            run.Visitors.AddOnline(1d);
            Assert.IsTrue(run.Visitors.Ready, "짧게 여러 번 켜도 시간이 이어진다.");
            run.Visitors.Meet(0d, out _, out _);
            Assert.IsFalse(run.Visitors.Ready);
            run.Visitors.NoteAway(CleanupVisitors.WaitAfterAway - 1d);
            Assert.IsFalse(run.Visitors.Ready, "껐다 켜기만 해서는 나오지 않는다.");
            run.Visitors.NoteAway(CleanupVisitors.WaitAfterAway);
            Assert.IsTrue(run.Visitors.Ready);
        }

        [Test]
        public void StoriesContinueAndEveryRewardComesOnce()
        {
            CleanupRun run = TestRuns.Run(24);
            var random = new System.Random(7);
            int previous = -1, emblems = 0;
            for (int meeting = 0; meeting < 18; meeting++)
            {
                bool othersLeft = Enumerable.Range(0, 6).Count(i => !run.Visitors.Finished(i)) > 1;
                int[] before = Enumerable.Range(0, 6).Select(run.Visitors.Meetings).ToArray();
                int index = run.Visitors.Meet(random.NextDouble(), out string story, out CosmeticItem earned);
                if (othersLeft)
                    Assert.AreNotEqual(previous, index, "연달아 같은 손님이 나오지 않는다.");
                previous = index;
                Assert.Less(before[index], 3, "이야기가 남은 손님이 먼저 나온다.");
                Assert.AreEqual(CleanupVisitors.All[index].Stories[before[index]], story);
                Assert.AreEqual(before[index] == 2, earned != null);
                if (earned != null)
                {
                    emblems++;
                    Assert.IsTrue(run.Wardrobe.Equip(earned, run.BestStage));
                }
                if (meeting % 5 == 0)
                    run = Reload(run);
            }
            Assert.AreEqual(6, emblems);
            Assert.AreEqual(6, run.Collection.RegisteredCount(CollectionGroup.Visitor));
            int first = CleanupCollection.IndexOf(CleanupVisitors.All[0].Id);
            Assert.AreEqual(6 * 17, Enumerable.Range(first, 6).Sum(i => run.Collection.Claim(run, i)));

            int again = run.Visitors.Meet(0.999d, out string greeting, out CosmeticItem none);
            Assert.AreEqual(CleanupVisitors.All[again].Again, greeting);
            Assert.IsNull(none);
            Assert.IsFalse(run.Collection.CanClaim(first + again), "다 본 뒤에는 보상이 없다.");

            string worn = run.Wardrobe.Worn(CosmeticKind.Emblem, run.BestStage).Id;
            Assert.AreNotEqual("emblem.none", worn);
            Assert.AreEqual(worn, Reload(run).Wardrobe.Worn(CosmeticKind.Emblem, run.BestStage).Id, "입은 문양이 저장된다.");
        }

        [Test]
        public void NewAndOldSavesStartWithoutVisitors()
        {
            foreach (CleanupRun run in new[] { TestRuns.Run(1), TestRuns.Run(70) })
            {
                Assert.AreEqual(0, run.Collection.RegisteredCount(CollectionGroup.Visitor));
                Assert.IsFalse(run.Wardrobe.Owns(CleanupCosmetics.Find("emblem.whale"), run.BestStage));
            }
            Assert.AreEqual("", CleanupVisitors.StoriesSoFar(0, 0));
            Assert.AreEqual(2, CleanupVisitors.StoriesSoFar(0, 2).Split('\n').Length);
            Assert.AreEqual(3, CleanupVisitors.StoriesSoFar(0, 9).Split('\n').Length);
        }
    }
}
