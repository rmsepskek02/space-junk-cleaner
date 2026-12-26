namespace SpaceJunkCleaner
{
    /// <summary>잔해 도감 보상 받기와 등록 알림(12-26).</summary>
    internal sealed partial class CleanupPrototype
    {
        private void HookCollection() => hud.CollectionClaimed += ClaimCollection;

        /// <summary>도감 단계 보상을 받는다. index가 음수면 모두 받는다. 받은 조각 수를 돌려준다.</summary>
        private int ClaimCollection(int index)
        {
            int fragments = index < 0 ? run.Collection.ClaimAll(run) : run.Collection.Claim(run, index);
            if (fragments == 0)
                return 0;
            CleanupAudio.Play(Sfx.MissionClaim);
            SaveProgress(UtcNow());
            hud.Refresh(run);
            return fragments;
        }

        /// <summary>목적지 잔해를 처음 치우면 띠로 알린다. 보스는 격파 배너가, 흔한 잔해는 도감 창이 알려 준다.</summary>
        private void NoteCollection(string id)
        {
            int index = CleanupCollection.IndexOf(id);
            if (index < 0)
                return;
            CollectionEntry entry = CleanupCollection.All[index];
            if (settling == null && entry.Group == CollectionGroup.Destination)
                Notify($"도감 등록 · {entry.Name}", DailyDoneColor);
        }
    }
}
