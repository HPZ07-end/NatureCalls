using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class Mop : Item
    {
        internal const float SweepSpeed = 4f;

        internal static bool Finish(Map.Playground world, Mess primary, Movement player, bool sweep)
        {
            var center = primary.transform.position;
            if (!world.Clean(primary.Index, player)) return false;
            if (sweep)
            {
                // Each neighbour still goes through server-side tool, reach and dryness validation.
                for (int i = world.Messes.Count - 1; i >= 0; --i)
                {
                    var other = world.Messes[i];
                    if (!other || !other.gameObject.activeSelf || (other.transform.position - center).sqrMagnitude > 1.5f * 1.5f) continue;
                    if (world.Clean(i, player)) player.GetComponent<PlayerNeeds>()?.AddDisgust(Core.NeedsRules.CleaningDisgust);
                }
            }
            return true;
        }

        internal const float ScrapeSeconds = 2.5f;

        /// <summary>Held F cleans with it: a mop on fresh deposits, the scraper on dried ones.</summary>
        internal static bool IsCleaner(Item item) => IsMop(item) || PalaceItem.IsScraper(item);

        public static bool IsMop(Item item) => item is Mop ||
            item is Tasks.PalaceTaskTool { ToolId: "mop", Installed: false, Stored: false };
    }
}
