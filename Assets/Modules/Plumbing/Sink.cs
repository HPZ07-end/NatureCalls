using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class Sink : InteractableComponent, IWaterFixture, IInteractableProvider
    {
        internal Transform Basin { get; private set; }

        // Legacy Playground exports can contain several pipe entries at one bare
        // box. Share one visible basin without changing network fixture indices.
        internal void ShowBasin(Transform existing)
        {
            if (existing) { Basin = existing; return; }
            Basin = new GameObject("Basin").transform;
            Basin.SetParent(transform, false);
            var porcelain = new Color(.86f,.93f,.93f);
            var steel = new Color(.33f,.43f,.49f);
            var block = new MaterialPropertyBlock();
            void Part(string label, Vector3 position, Vector3 size, Color tint)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name = label;
                var shape = part.GetComponent<Collider>();
                shape.enabled = false;
                Destroy(shape);
                part.transform.SetParent(Basin, false);
                part.transform.localPosition = position;
                part.transform.localScale = size;
                block.SetColor("_BaseColor", tint);
                part.GetComponent<Renderer>().SetPropertyBlock(block);
            }
            Part("Pedestal",new(0,-.16f,0),new(.43f,.68f,.4f),porcelain);
            Part("Bowl",new(0,.2f,0),new(1.18f,.12f,.58f),porcelain);
            foreach(int side in new[]{-1,1})
            {
                Part("Rim",new(0,.34f,side*.25f),new(1.18f,.16f,.08f),porcelain);
                Part("Rim",new(side*.55f,.34f,0),new(.08f,.16f,.42f),porcelain);
            }
            Part("Drain",new(0,.26f,0),new(.09f,.01f,.09f),steel);
            Part("Tap",new(0,.52f,.25f),new(.06f,.2f,.06f),steel);
            Part("Spout",new(0,.62f,.14f),new(.06f,.05f,.28f),steel);
        }

        [SerializeField] private Pipe pipe;
        public Pipe ConnectedPipe => pipe;
        public PipeNode Plumbing;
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
        public override string Prompt(InteractionContext context) => Map.MapRules.Current.Network && Item.FindCarriedBy(context.Player) is Bucket fill ? $"按住 F 接水 · {fill.WaterLitres:0.0}/3 L" : Item.FindCarriedBy(context.Player) is Bucket bucket
            ? bucket.HasWater ? "E  倒入洗手台" : "E  用水桶接水"
            : RoleRegistry.IsSaboteur(context.Player) ? (HasWater(context.Player) ? "E  洒水" : "E  接水") : "E  洗手";
        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context)) return false;
            if (context.Online) return context.Requests != null && context.Requests.RequestInteract(this);
            if (Map.MapRules.Current.Network && Item.FindCarriedBy(context.Player) is Bucket) return false;
            Map.PalaceRound.Current?.RecordUse(this);
            if (Item.FindCarriedBy(context.Player) is Bucket bucket)
            {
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
            context.Player.GetComponent<PlayerNeeds>()?.WashHands(); return true;
        }
        public void Backflow() => MessSinkRegistry.Current?.AddMess(Core.MessKind.Backflow, transform.position);
    }
}
