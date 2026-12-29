using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>Hangs in the death cell and ruins the second toilet.</summary>
    public sealed class PrisonRope : PrisonFixture
    {
        public override string Prompt(InteractionContext context) => "E  拉绳 · 堵死二号坑";
        protected override bool Allowed(Prison prison, Movement player) => prison.MayPull(player);
        protected override bool Act(Prison prison, Movement player) => prison.Pull(player);
    }
}
