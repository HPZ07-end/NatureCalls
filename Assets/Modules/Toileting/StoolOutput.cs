using NatureCalls.Core;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>
    /// Authority-side entry for a bowel movement's result (GLOSSARY Mess/StoolKind): draws the kind, then puts it on the
    /// floor (shared mess or hard-stool item) or into a toilet (pipe load, loose backflow). Called by toileting and loss of control.
    /// </summary>
    public static class StoolOutput
    {
        /// <summary>Tests: forces every draw to this kind. Null draws from StoolRules.</summary>
        public static StoolKind? Forced;

        public static StoolKind Roll(Movement player, bool lossOfControl = false)
        {
            if (Forced.HasValue) return Forced.Value;
            var needs = player != null ? player.GetComponent<PlayerNeeds>() : null;
            if (needs != null && !lossOfControl) return needs.NextStoolKind;
            // Versus: bowel urge (0–100); otherwise the single M1 urgency.
            float urgency01 = needs == null ? 0 : (MatchContext.Versus ? needs.Bowel : needs.Urgency) / NeedsRules.UrgencyMax;
            bool lost = lossOfControl || (needs != null && (needs.IsOutOfControl || needs.InEndurance));
            return StoolRules.Roll(RoleRegistry.IsSaboteur(player), urgency01, lost, needs != null ? needs.ComfortIntensity : 0, Random.value);
        }

        public static Author AuthorOf(Movement player)
        {
            if (!player) return default;
            var identity = player.GetComponentInParent<IClientOwner>();
            return new Author(identity != null ? identity.ClientId : unchecked((ulong)player.GetInstanceID()));
        }

        public static Portion Released(Movement player, StoolKind kind) =>
            new(AuthorOf(player), kind, player.GetComponent<PlayerNeeds>().ReleasedAmount);

        // Sampled by the authority, never supplied by the client. Divide the original amount exactly.
        internal static void Trail(Movement player, Vector3 landing, StoolKind kind)
        {
            var points = player.GetComponent<PlayerNeeds>().Trail;
            var portion = Released(player, kind);
            int count = Mathf.Min(portion.Amount, points.Count, 8);
            if (count < 2) { Floor(player, landing, kind); return; }
            var mess = kind == StoolKind.Loose ? MessKind.LooseStool : MessKind.Dropping;
            for (int i = 0; i < count; i++)
            {
                int amount = portion.Amount / count + (i < portion.Amount % count ? 1 : 0);
                var point = i == count - 1 ? landing : points[i * (points.Count - 1) / (count - 1)];
                MessSinkRegistry.Current?.AddPortion(mess, point, -1, player, new Core.Portion(portion.Author, kind, amount));
            }
        }

        public static void Floor(Movement player, Vector3 position, StoolKind kind)
        {
            if (player && player.TryGetComponent<PlayerNeeds>(out var needs) && needs.ReleasedAmount > 0)
            {
                var portion = Released(player, kind);
                var mess = kind == StoolKind.Loose ? MessKind.LooseStool : MessKind.Dropping;
                MessSinkRegistry.Current?.AddPortion(mess, position, -1, player, portion);
                return;
            }
            // Legacy hard-stool props, removed when all authored scenes use portions.
            if (kind == StoolKind.Hard && HardStool.Spawn(position, player)) return;
            MessSinkRegistry.Current?.AddMess(kind == StoolKind.Hard ? MessKind.Dropping : StoolRules.FloorMess(kind), position, -1, player);
        }

        /// <summary>A stool goes into a toilet: pipe load by kind; loose stool into an already blocked pipe backflows.</summary>
        public static void Bowl(Toilet toilet, StoolKind kind)
        {
            var pipe = toilet != null ? toilet.ConnectedPipe : null;
            if (pipe == null) return;
            bool wasBlocked = pipe.IsBlocked;
            pipe.AddLoad(StoolRules.PipeLoad(kind));
            if (StoolRules.Backflows(kind, wasBlocked)) pipe.TriggerBackflow(toilet);
        }
    }
}
