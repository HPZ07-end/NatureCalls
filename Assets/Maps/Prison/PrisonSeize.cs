using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>Follows whoever carries the mop, because the Detained may take it out of their hands.</summary>
    public sealed class PrisonSeize : PrisonFixture
    {
        static Movement Carrier => Prison.Current && Prison.Current.Mop ? Prison.Current.Mop.PickedUpBy : null;
        public override int Priority => 80;
        public override Transform Target => Carrier ? Carrier.transform : transform;
        public override Vector3 AimPoint => Target.position + Vector3.up;
        public override string Prompt(InteractionContext context) => "E  夺下拖把";
        protected override bool Allowed(Prison prison, Movement player) => prison.MaySeize(player);
        protected override bool Act(Prison prison, Movement player) => prison.Seize(player);
    }
}
