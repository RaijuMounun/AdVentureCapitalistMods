using System;
using System.Collections.Generic;
using System.Linq;

namespace AC.Logic
{
    public enum ItemGoalKind { TimeWarp, ProfitJuicer }

    /// <summary>One consumable the inventory may hold. Seconds: a time warp's skip, a juicer's lifetime.</summary>
    public sealed class ItemOption
    {
        public ItemOption(string inventoryId, string consumableId, double power, double seconds, double owned)
        {
            InventoryId = inventoryId;
            ConsumableId = consumableId;
            Power = power;
            Seconds = seconds;
            Owned = owned;
        }

        public string InventoryId { get; }
        public string ConsumableId { get; }
        public double Power { get; }
        public double Seconds { get; }
        public double Owned { get; }

        public override string ToString() => ConsumableId;
    }

    /// <summary>
    /// Spec 010 part B: which inventory item to use for a "use a time warp / profit juicer" goal. Only items that
    /// count for the goal (the game's InventoryItemConsumedConditionHandler rule), are owned and are allowed now;
    /// of those the least valuable. Free, ad and express time warps are never used.
    /// </summary>
    public static class ItemGoals
    {
        public const string TimeWarp = "time.warp";
        public const string ProfitJuicer = "profit.juicer.x";

        /// <summary>The game's consumable family; null for anything else (multiplier.x, angel.claim, ...).</summary>
        public static ItemGoalKind? KindOf(string consumableId)
        {
            if (consumableId.Contains(ProfitJuicer))
                return ItemGoalKind.ProfitJuicer;
            if (consumableId.Contains(TimeWarp))
                return ItemGoalKind.TimeWarp;
            return null;
        }

        /// <summary>Never spent by the bot: the free and ad time warps are buttons, express is a special item.</summary>
        public static bool IsExcluded(string consumableId) =>
            consumableId.Contains(".free") || consumableId.Contains("ad.watch") || consumableId.Contains("express");

        /// <summary>
        /// InventoryItemConsumedConditionHandler.IsTargetedConsumableItem: the target names the family ("time.warp",
        /// "profit.juicer"), then "any" or the consumable id itself.
        /// </summary>
        public static bool Counts(string targetId, ItemGoalKind kind, string consumableId)
        {
            string family = kind == ItemGoalKind.TimeWarp ? TimeWarp : "profit.juicer";
            if (!targetId.Contains(family) || KindOf(consumableId) != kind)
                return false;
            return targetId.Contains("any") || targetId.Contains(consumableId);
        }

        /// <summary>Time warp: shortest skip first. Juicer: lowest strength, then shortest lifetime.</summary>
        public static ItemOption? Pick(ItemGoalKind kind, string targetId, IEnumerable<ItemOption> options, Func<ItemOption, bool> allowed)
        {
            // An unknown time (NaN) would sort first; it is never "least valuable" (PR 30 review).
            var usable = options.Where(o => o.Owned >= 1 && !double.IsNaN(o.Seconds) && !IsExcluded(o.ConsumableId)
                                            && Counts(targetId, kind, o.ConsumableId) && allowed(o));
            var ordered = kind == ItemGoalKind.TimeWarp
                ? usable.OrderBy(o => o.Seconds)
                : usable.OrderBy(o => o.Power).ThenBy(o => o.Seconds);
            return ordered.ThenBy(o => o.ConsumableId, StringComparer.Ordinal).FirstOrDefault();
        }

        /// <summary>A consumable's time in seconds; unit is the game's TimeUnit name (Minutes, Hours, Days).</summary>
        public static double Seconds(double power, string unit)
        {
            switch (unit)
            {
                case "Minutes": return power * 60;
                case "Hours": return power * 3600;
                case "Days": return power * 86400;
                default: return double.NaN;
            }
        }
    }
}
