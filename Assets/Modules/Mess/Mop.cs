using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class Mop : Item
    {
        internal const float SweepSpeed = 4f;

        internal const float WideRadius = 2.5f;

        /// <summary>One stroke. The caller adds its disgust once, however many neighbours it takes along.</summary>
        internal static bool Finish(Map.Playground world, Mess primary, Movement player, bool sweep)
        {
            var center = primary.transform.position;
            if (!world.Clean(primary.Index, player)) return false;
            if (PalaceItem.IsWideMop(Item.FindInSlot(player, player.ActiveHand)))
            {
                for (int i = world.Messes.Count - 1; i >= 0; --i)
                {
                    var other = world.Messes[i];
                    if (!other || !other.Portion.Present || other.Dry) continue;
                    var way = other.transform.position - center;
                    if (Mathf.Abs(way.y) < .6f && way.sqrMagnitude <= WideRadius * WideRadius) world.FinishCleaning(other, player);
                }
                return true;
            }
            if (sweep)
            {
                // Each neighbour still goes through server-side tool, reach and dryness validation.
                for (int i = world.Messes.Count - 1; i >= 0; --i)
                {
                    var other = world.Messes[i];
                    if (!other || !other.gameObject.activeSelf || (other.transform.position - center).sqrMagnitude > 1.5f * 1.5f) continue;
                    world.Clean(i, player);
                }
            }
            return true;
        }

        internal const float ScrapeSeconds = 2.5f;

        /// <summary>Held F cleans with it: a mop on fresh deposits, the scraper on dried ones.</summary>
        internal static bool IsCleaner(Item item) => IsMop(item) || PalaceItem.IsScraper(item);

        public static bool IsMop(Item item) => item is Mop || PalaceItem.IsWideMop(item) ||
            item is Tasks.PalaceTaskTool { ToolId: "mop", Installed: false, Stored: false };
    }
}
