using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>the loose wall. Every hold adds to the same tunnel, whoever is Condemned by then.</summary>
    public sealed class PrisonDig : PrisonFixture, IHoldInteractable
    {
        float next;
        public float HoldSeconds => Prison.Current.Config.DigStroke;
        public bool Repeats => true;
        public override string Prompt(InteractionContext context) =>
            $"按住 E  挖地道 {Prison.Current.Day.Tunnel / Prison.Current.Config.Dig:P0}";
        protected override bool Allowed(Prison prison, Movement player) => prison.Find(player) is { } p && prison.Day.MayDig(p.Slot) &&
            prison.InCell(PrisonDay.DeathCell, player.transform.position);
        protected override bool Act(Prison prison, Movement player)
        {
            if (Time.time < next) return false;
            next = Time.time + HoldSeconds * .8f;
            return prison.Dig(prison.Find(player).Slot);
        }
    }
}
