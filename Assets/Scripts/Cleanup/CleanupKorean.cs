namespace SpaceJunkCleaner
{
    /// <summary>한국어 조사. 앞 낱말의 마지막 글자 받침에 맞춰 붙인다.</summary>
    internal static class CleanupKorean
    {
        /// <summary>마지막 글자의 받침 번호(0 = 없음, 8 = ㄹ). 한글 음절이 아니면 0.</summary>
        private static int FinalConsonant(string word)
        {
            if (string.IsNullOrEmpty(word))
                return 0;
            char last = word[word.Length - 1];
            return last >= '가' && last <= '힣' ? (last - '가') % 28 : 0;
        }

        /// <summary>"로/으로". 받침이 없거나 ㄹ이면 "로", 그 밖의 받침이면 "으로"(예: 레일건으로, 회전 커터로, 드릴로).</summary>
        public static string WithRo(string word)
        {
            int final = FinalConsonant(word);
            return word + (final == 0 || final == 8 ? "로" : "으로");
        }
    }
}
