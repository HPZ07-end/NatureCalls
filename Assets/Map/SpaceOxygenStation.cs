using NatureCalls.Facility;
using NatureCalls.Network;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>Control for the space-map urine filtration station.</summary>
    public sealed class SpaceOxygenStation : InteractableComponent
    {
        public Collider Button;
        public Transform Indicator;
        private SpacePracticeRound round;
        private float confirmUntil;
        public bool Confirming => Time.unscaledTime < confirmUntil;
        public override Vector3 AimPoint => Button != null ? Button.bounds.center : transform.position;
        public override float Distance => 2f;
        private bool Processing => MapRules.Current.Space ? Facilities.Current && Facilities.Current.SpaceProcessing > 0 :
            round != null && round.OxygenProcessing;
        private void Start() { if (!MapRules.Current.Space) round = FindFirstObjectByType<SpacePracticeRound>(); }
        private void Update()
        {
            if (Indicator != null && Processing)
                Indicator.localRotation = Quaternion.Euler(0, 0, Time.time * 180f);
        }
        public override bool CanInteract(InteractionContext context) => (!context.Online || MapRules.Current.Space) && !context.Busy && context.Player != null &&
            context.Player.GetComponent<SpacePracticeNeeds>() is SpacePracticeNeeds needs && !needs.Incapacitated &&
            Button != null && Vector3.Distance(context.Player.ViewOrigin, Button.ClosestPoint(context.Player.ViewOrigin)) <= Distance;
        public override string Prompt(InteractionContext context)
        {
            return Processing ? "制氧中…" : Confirming ? "E  确认制氧" : "E  查看制氧";
        }
        public override bool Perform(InteractionContext context)
        {
            if (!context.Online && round == null) round = FindFirstObjectByType<SpacePracticeRound>();
            if (!CanInteract(context) || Processing || (context.Online ? !Facilities.Current : !round)) return false;
            if (!Confirming) { confirmUntil = Time.unscaledTime + 8f; return true; }
            confirmUntil = 0f;
            if (context.Online)
            {
                var host = Facilities.Current;
                if (host.SpaceUrine <= 0 || host.SpaceAir >= SpacePracticeRound.MaximumAir)
                {
                    context.Player.GetComponent<SpacePracticeNeeds>().Notify(host.SpaceUrine <= 0 ? "没有可用的尿液" : "空气已满");
                    return false;
                }
                context.Player.GetComponent<ItemSync>().RequestSpaceOxygen();
                return true;
            }
            if (round.StartOxygenProduction()) return true;
            context.Player.GetComponent<SpacePracticeNeeds>()?.Notify(round.CollectedUrine <= 0f ? "没有可用的尿液" : "空气已满或本局已结束");
            return false;
        }
    }
}
