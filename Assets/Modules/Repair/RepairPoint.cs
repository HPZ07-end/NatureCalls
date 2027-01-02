using System;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Player;
using UnityEngine;
using UnityEngine.Events;

namespace NatureCalls.Facility
{
    public sealed class RepairPoint : InteractableComponent, ISharedState,
        ISharedStateAuthority, IInteractableProvider, IDirtSource
    {
        public RepairConfig Config;
        public PipeNode Plumbing;
        public Collider HitArea;
        public bool InitiallyBroken;
        public GameObject FaultVisual;
        public GameObject NormalVisual;
        public GameObject CompletionVisual;
        public Behaviour[] FunctionTargets = Array.Empty<Behaviour>();
        public Toilet AffectedToilet;
        public Sink AffectedSink;
        public UnityEvent Repaired = new UnityEvent();
        public RepairState State { get; private set; }
        public float Progress { get; private set; }
        public ulong Repairer { get; private set; }
        public ushort CompletionCount { get; private set; }
        public bool IsAuthority { get; private set; } = true;
        private Movement worker;
        private ushort shownCompletions;
        // Ordered operations are shared by all workers. The map supplies stations and their visual feedback.
        public readonly struct Step
        {
            public readonly int Action;
            public readonly Transform Target;
            public readonly Type Tool;
            public Step(int action, Transform target, Type tool = null)
            { Action = action; Target = target; Tool = tool; }
        }
        private Step[] steps;
        public int StepIndex { get; private set; }
        public event Action<int> StepChanged;
        public void ConfigureSteps(params Step[] sequence)
        {
            if (sequence == null || sequence.Length == 0) throw new ArgumentException(nameof(sequence));
            steps = sequence;
            SetStep(0);
        }
        public bool AcceptsStep(int action) => steps != null && StepIndex < steps.Length && steps[StepIndex].Action == action;
        public bool TryStep(int action, Movement player)
        {
            if (!IsAuthority || player == null || !AcceptsStep(action)) return false;
            var step = steps[StepIndex];
            if (!Interaction.InReach(player, step.Target) ||
                step.Tool != null && !step.Tool.IsInstanceOfType(Item.FindCarriedBy(player))) return false;
            SetStep(StepIndex + 1);
            if (StepIndex == steps.Length) { Archive.ArchiveTracker.Report(player, Archive.ArchiveTracker.Key(Item.FindCarriedBy(player))); Repaired.Invoke(); Completed?.Invoke(this); }
            return true;
        }
        private void SetStep(int index)
        {
            StepIndex = Mathf.Clamp(index, 0, steps.Length);
            Progress = (float)StepIndex / steps.Length;
            State = StepIndex == steps.Length ? RepairState.Normal : RepairState.Broken;
            CompletionCount = (ushort)(State == RepairState.Normal ? 1 : 0);
            StepChanged?.Invoke(StepIndex);
        }
        public int SharedEntryCount => steps == null ? 3 : 1;
        public IEnumerable<IInteractable> Interactables { get { yield return this; } }
        public float DirtWeight => steps != null || State == RepairState.Normal ? 0 : 1;
        public Vector3 DirtPosition => transform.position;
        public override Vector3 AimPoint => HitArea != null ? HitArea.bounds.center : transform.position;
        public override float Distance => Config != null ? Config.Reach : 1.5f;
        public override int Priority => -10;
        public event Action<RepairPoint> Completed;

        private void Awake() => State = InitiallyBroken ? RepairState.Broken : RepairState.Normal;
        private void Start()
        {
            // Existing Palace exports disabled the only mesh at the bulb hit area.
            if (name == "BulbPoint" && FaultVisual && FaultVisual.TryGetComponent<MeshRenderer>(out var bulb))
                bulb.enabled = true;
            RefreshVisuals();
        }
        protected override void OnEnable() { base.OnEnable(); DirtField.Register(this); }
        protected override void OnDisable() { if (IsAuthority) Interrupt(); DirtField.Unregister(this); base.OnDisable(); }
        public void SetAuthority(bool value) => IsAuthority = value;

        private bool InReach(Movement player) => player != null && Config != null && HitArea != null &&
            Vector3.Distance(player.ViewOrigin, HitArea.ClosestPoint(player.ViewOrigin)) <= Distance;
        private bool CanWork(Movement player) => (Plumbing == null || !Plumbing.Supplied && Plumbing.Repairer==0) && InReach(player) && Config.Accepts(Item.FindCarriedBy(player)) &&
            player.gameObject.activeInHierarchy && player.GetComponent<PlayerNeeds>()?.Vomiting != true &&
            player.GetComponent<PlayerNeeds>()?.Toileting != true && !player.IsTraversing && !player.GaitFalling;
        public override bool CanInteract(InteractionContext context) => !context.Busy && (Plumbing==null || Plumbing.Progress<=0 && Plumbing.FloatRepair!=this) && HitArea!=null && HitArea.enabled && State != RepairState.Normal && InReach(context.Player);
        public override string Prompt(InteractionContext context) => State == RepairState.Repairing ? "正在维修" :
            !Config.Accepts(Item.FindCarriedBy(context.Player)) ? "需要工具：" + Config.RequiredTool : (Item.FindCarriedBy(context.Player) == null ? "E  " : "F  ") + Config.ActionLabel;
        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context) || State != RepairState.Broken || !CanWork(context.Player)) return false;
            if (context.Online) return context.Requests != null && context.Requests.RequestInteract(this);
            if (!IsAuthority) return false;
            worker = context.Player;
            Repairer = context.ClientId + 1;
            State = RepairState.Repairing;
            Progress = 0;
            RefreshVisuals();
            return true;
        }

        public void CompleteFromPipe()
        {
            if (!IsAuthority || State == RepairState.Normal) return;
            worker=null; Repairer=0; Progress=0; State=RepairState.Normal;
            if(CompletionCount<ushort.MaxValue)CompletionCount++;
            RefreshVisuals(); Repaired.Invoke(); Completed?.Invoke(this);
        }
        public bool Break()
        {
            if (!IsAuthority || State != RepairState.Normal) return false;
            State = RepairState.Broken;
            Progress = 0;
            RefreshVisuals();
            return true;
        }
        public void Interrupt()
        {
            if (!IsAuthority || State != RepairState.Repairing) return;
            worker = null; Repairer = 0; Progress = 0; State = RepairState.Broken;
            RefreshVisuals();
        }
        private void Update() => Advance(Time.deltaTime);
        public void Advance(float seconds)
        {
            if (!IsAuthority || State != RepairState.Repairing) return;
            if(NatureCalls.Map.Match.Frozen || worker!=null && worker.GetComponent<Posture>().IsResting){Interrupt();return;}
            if (!CanWork(worker)) { Interrupt(); return; }
            Progress = Mathf.Clamp01(Progress + Mathf.Max(0, seconds) / Mathf.Max(.1f, Config.Duration));
            if (Progress < 1) return;
            Archive.ArchiveTracker.Report(worker, Archive.ArchiveTracker.Key(Item.FindCarriedBy(worker)));
            worker = null; Repairer = 0; State = RepairState.Normal;
            if (CompletionCount < ushort.MaxValue) CompletionCount++;
            RefreshVisuals();
            Repaired.Invoke(); Completed?.Invoke(this);
        }
        public void ReleaseOwner(ulong clientId) { if (Repairer == clientId + 1) Interrupt(); }
        public SharedFacilityValue ReadShared(int index) => steps != null ? new((ushort)StepIndex) : index == 0 ? new((ushort)State, Repairer) :
            index == 1 ? new((ushort)Mathf.RoundToInt(Progress * ushort.MaxValue)) : new(CompletionCount);
        public void ApplyShared(int index, SharedFacilityValue value)
        {
            if (steps != null) { SetStep(value.State); return; }
            if (index == 0) { State = (RepairState)value.State; Repairer = value.Owner; }
            else if (index == 1) Progress = value.State / (float)ushort.MaxValue;
            else CompletionCount = value.State;
            RefreshVisuals();
        }
        private void RefreshVisuals()
        {
            if (FaultVisual != null) FaultVisual.SetActive(State != RepairState.Normal);
            if (NormalVisual != null) NormalVisual.SetActive(State == RepairState.Normal);
            if (CompletionCount > shownCompletions) Audio.GameAudio.Play(Audio.Sound.Task, transform.position);
            if (CompletionVisual != null && CompletionCount > shownCompletions) CompletionVisual.SetActive(true);
            shownCompletions = CompletionCount;
            // A shared function stays unavailable until every point affecting it is normal.
            if (FunctionTargets.Length == 0 && (Plumbing != null || (AffectedToilet == null && AffectedSink == null))) return;
            var peers = transform.root.GetComponentsInChildren<RepairPoint>(true);
            if (AffectedToilet != null && Plumbing == null) AffectedToilet.IsBroken = peers.Any(p => p.State != RepairState.Normal && p.AffectedToilet == AffectedToilet);
            if (AffectedSink != null && Plumbing == null) AffectedSink.IsBroken = peers.Any(p => p.State != RepairState.Normal && p.AffectedSink == AffectedSink);
            foreach (var target in FunctionTargets)
                if (target != null) target.enabled = !peers.Any(p => p.State != RepairState.Normal && p.FunctionTargets.Contains(target));
        }
    }
}
