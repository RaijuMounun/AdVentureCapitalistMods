using System.Collections.Generic;
using System.Linq;

namespace AC.Logic
{
    /// <summary>Spec 006: which finished goal to claim next, and the status line for the Auto tab.</summary>
    public static class GoalClaims
    {
        public sealed class Goal
        {
            public Goal(string id, bool done, bool chest)
            {
                Id = id;
                Done = done;
                Chest = chest;
            }

            public string Id { get; }

            /// <summary>Status is Completed: finished, not yet claimed.</summary>
            public bool Done { get; }

            /// <summary>The reward is a gacha chest, which needs the game's chest screen: left for Eren.</summary>
            public bool Chest { get; }
        }

        /// <summary>
        /// The goal popup's rule (GoalDetailsPopupViewModel): the claim button becomes "open chest" only when the goal
        /// has an item reward and a gacha id. A gacha id alone is a plain claim.
        /// </summary>
        public static bool IsChest(string? rewardInventoryId, string? rewardGachaId) =>
            !string.IsNullOrEmpty(rewardInventoryId) && !string.IsNullOrEmpty(rewardGachaId);

        /// <summary>The first finished goal without a chest, or null. One per tick: claiming changes the list.</summary>
        public static string? Pick(IReadOnlyList<Goal> goals) => goals.FirstOrDefault(g => g.Done && !g.Chest)?.Id;

        public static string Status(IReadOnlyList<Goal> goals)
        {
            int claimable = goals.Count(g => g.Done && !g.Chest);
            int chests = goals.Count(g => g.Done && g.Chest);
            string text = claimable > 0
                ? $"{claimable} to claim"
                : $"nothing to claim ({goals.Count(g => !g.Done)} in progress)";
            if (chests > 0)
                text += chests == 1 ? ", 1 with a chest waits for you" : $", {chests} with a chest wait for you";
            return text;
        }
    }
}
