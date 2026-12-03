#if MGSO4_READY
using System.Collections.Generic;

namespace MgSO4AR
{
    /// <summary>
    /// Display order of choice options per step id, chosen once per session so the correct answer is not
    /// always first. All answer state (multiSel, wrongSingle, singleFinal, scoring, records) stays in
    /// ORIGINAL option indices; only the on-screen order is permuted.
    /// </summary>
    public class OptionShuffle
    {
        readonly Dictionary<string, int[]> optionOrder = new Dictionary<string, int[]>();
        readonly System.Random optionRng = new System.Random();

        /// <summary>A new session reshuffles the options.</summary>
        public void Reset() => optionOrder.Clear();

        /// <summary>Options that must stay last when shuffled ("all of the above" style).</summary>
        static bool IsPinnedOption(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            var t = text.ToLowerInvariant();
            return t.Contains("all of the above") || t.Contains("none of the above") || t.Contains("both of the above");
        }

        /// <summary>
        /// Display order (original option indices) for a choice step: shuffled once per step id per session
        /// and reused on rebuilds, language changes and Replay step. Pinned options keep their relative order at the end.
        /// </summary>
        public int[] For(ScenarioStep step)
        {
            int n = step.Options != null ? step.Options.Length : 0;
            if (optionOrder.TryGetValue(step.Id, out var order) && order.Length == n) return order;
            var free = new List<int>();
            var pinned = new List<int>();
            for (int k = 0; k < n; k++) (IsPinnedOption(step.Options[k]) ? pinned : free).Add(k);
            for (int k = free.Count - 1; k > 0; k--)   // Fisher-Yates
            {
                int j = optionRng.Next(k + 1);
                int tmp = free[k]; free[k] = free[j]; free[j] = tmp;
            }
            free.AddRange(pinned);
            order = free.ToArray();
            optionOrder[step.Id] = order;
            return order;
        }
    }
}
#endif
