using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>On each toilet: a fuller Lifer takes the seat.</summary>
    public sealed class PrisonSqueeze : PrisonFixture
    {
        public override int Priority => 90;
        Toilet toilet;
        Toilet Toilet => toilet ? toilet : toilet = GetComponent<Toilet>();
        public override string Prompt(InteractionContext context) => "E  把人挤下去";
        protected override bool Allowed(Prison prison, Movement player) => prison.MaySqueeze(player, Toilet);
        protected override bool Act(Prison prison, Movement player) => prison.Squeeze(player, Toilet);
    }
}
