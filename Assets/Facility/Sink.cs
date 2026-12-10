using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class Sink : InteractableComponent, IWaterFixture, IInteractableProvider
    {
        [SerializeField] private Pipe pipe;
        public Pipe ConnectedPipe => pipe;
        public PalacePipe Plumbing;
        public void SetPipe(Pipe value) => pipe = value;
        public bool IsBroken { get; set; }
        public FixtureSwitch SupplySwitch;
        private static readonly System.Collections.Generic.HashSet<Movement> water = new();
        public bool HasWater(Movement player) => water.Contains(player);
        public override float Distance => Interaction.ReachDistance;
        public System.Collections.Generic.IEnumerable<IInteractable> Interactables { get { yield return this; } }
        public override bool CanInteract(InteractionContext context) => Interaction.InReach(context, transform) && !IsBroken && (Plumbing==null || Plumbing.Supplied && !Plumbing.InletFault) &&
            (pipe == null || pipe.HasSupply) && (SupplySwitch == null || SupplySwitch.IsOn) && (Item.FindCarriedBy(context.Player) is Bucket ||
                RoleRegistry.IsSaboteur(context.Player) || context.Player.GetComponent<PlayerNeeds>()?.HandsDirty == true);
        public override string Prompt(InteractionContext context) => Map.PalaceRound.Current != null && Item.FindCarriedBy(context.Player) is Bucket fill ? $"按住接水 · {fill.WaterLitres:0.0}/3 L" : Item.FindCarriedBy(context.Player) is Bucket bucket
            ? bucket.HasWater ? "E  倒入洗手台" : "E  用水桶接水"
            : RoleRegistry.IsSaboteur(context.Player) ? (HasWater(context.Player) ? "E  洒水" : "E  接水") : "E  洗手";
        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context)) return false;
            if (context.Online) return context.Requests != null && context.Requests.RequestInteract(this);
            if (Map.PalaceRound.Current != null && Item.FindCarriedBy(context.Player) is Bucket) return false;
            Map.PalaceRound.Current?.RecordUse(this);
            if (Item.FindCarriedBy(context.Player) is Bucket bucket)
            {
                if (pipe != null && pipe.IsBlocked) { Backflow(); return true; }
                bucket.SetFilled(!bucket.HasWater);
                return true;
            }
            if (RoleRegistry.IsSaboteur(context.Player))
            {
                if (HasWater(context.Player))
                {
                    if (!Cooldown.Claim(context.Player, this, 15f)) return false;
                    water.Remove(context.Player);
                    MessSinkRegistry.Current?.AddMess(Core.MessKind.Puddle, context.Player.transform.position + context.Player.transform.forward * 1.5f, -1, context.Player);
                }
                else water.Add(context.Player);
                return true;
            }
            if(Plumbing!=null) Plumbing.AddWaste(NatureCalls.Plumbing.PlumbingConstants.SinkWasteLoad, true);
            context.Player.GetComponent<PlayerNeeds>()?.WashHands(); return true;
        }
        public void Backflow() => MessSinkRegistry.Current?.AddMess(Core.MessKind.Backflow, transform.position);
    }
}
