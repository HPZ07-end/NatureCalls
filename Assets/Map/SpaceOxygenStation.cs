using NatureCalls.Facility;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>Local prototype control for the space-map urine filtration station.</summary>
    public sealed class SpaceOxygenStation : InteractableComponent
    {
        public Collider Button;
        public Transform Indicator;
        private SpacePracticeRound round;
        private float confirmUntil;
        public bool Confirming => Time.unscaledTime < confirmUntil;
        public override Vector3 AimPoint => Button != null ? Button.bounds.center : transform.position;
        public override float Distance => 2f;
        private void Start() => round = FindFirstObjectByType<SpacePracticeRound>();
        private void Update()
        {
            if (round == null) round = FindFirstObjectByType<SpacePracticeRound>();
            if (Indicator != null && round != null && round.OxygenProcessing)
                Indicator.localRotation = Quaternion.Euler(0, 0, Time.time * 180f);
        }
        public override bool CanInteract(InteractionContext context) => !context.Online && !context.Busy && context.Player != null &&
            context.Player.GetComponent<SpacePracticeNeeds>() is SpacePracticeNeeds needs && !needs.Incapacitated &&
            Button != null && Vector3.Distance(context.Player.ViewOrigin, Button.ClosestPoint(context.Player.ViewOrigin)) <= Distance;
        public override string Prompt(InteractionContext context)
        {
            if (round == null) round = FindFirstObjectByType<SpacePracticeRound>();
            return round == null ? "" : round.OxygenProcessing ? "制氧中…" : Confirming ? "E  确认制氧" : "E  查看制氧";
        }
        public override bool Perform(InteractionContext context)
        {
            if (round == null) round = FindFirstObjectByType<SpacePracticeRound>();
            if (!CanInteract(context) || round == null || round.OxygenProcessing) return false;
            if (!Confirming) { confirmUntil = Time.unscaledTime + 8f; return true; }
            confirmUntil = 0f;
            if (round.StartOxygenProduction()) return true;
            context.Player.GetComponent<SpacePracticeNeeds>()?.Notify(round.CollectedUrine <= 0f ? "没有可用的尿液" : "空气已满或本局已结束");
            return false;
        }
    }
}
