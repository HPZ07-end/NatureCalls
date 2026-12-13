using System;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Player;
using UnityEngine;
using UnityEngine.Events;

namespace NatureCalls.Facility
{
    public sealed class RepairPoint : InteractableComponent, ISharedFacilityState,
        ISharedFacilityAuthority, IInteractableProvider, IDirtSource
    {
        public RepairConfig Config;
        public PalacePipe Plumbing;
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
        public int SharedEntryCount => 3;
        public IEnumerable<IInteractable> Interactables { get { yield return this; } }
        public float DirtWeight => State == RepairState.Normal ? 0 : 1;
        public Vector3 DirtPosition => transform.position;
        public override Vector3 AimPoint => HitArea != null ? HitArea.bounds.center : transform.position;
        public override float Distance => Config != null ? Config.Reach : 1.5f;
        public override int Priority => -10;
        public event Action<RepairPoint> Completed;

        private void Awake() => State = InitiallyBroken ? RepairState.Broken : RepairState.Normal;
        private void Start() => RefreshVisuals();
        protected override void OnEnable() { base.OnEnable(); DirtField.Register(this); }
        protected override void OnDisable() { if (IsAuthority) Interrupt(); DirtField.Unregister(this); base.OnDisable(); }
        public void SetAuthority(bool value) => IsAuthority = value;

        private bool InReach(Movement player) => player != null && Config != null && HitArea != null &&
            Vector3.Distance(player.ViewOrigin, HitArea.ClosestPoint(player.ViewOrigin)) <= Distance;
        private bool CanWork(Movement player) => (Plumbing == null || !Plumbing.Supplied && Plumbing.Repairer==0) && InReach(player) && Config.Accepts(Item.FindCarriedBy(player)) &&
            player.gameObject.activeInHierarchy && player.GetComponent<PlayerNeeds>()?.Vomiting != true &&
            player.GetComponent<PlayerNeeds>()?.Toileting != true && !player.IsTraversing && !player.GaitFalling;
        public override bool CanInteract(InteractionContext context) => !context.Busy && (Plumbing==null || Plumbing.Progress<=0 && Plumbing.FloatRepair!=this && Plumbing.DrainRepair!=this) && HitArea!=null && HitArea.enabled && State != RepairState.Normal && InReach(context.Player);
        public override string Prompt(InteractionContext context) => State == RepairState.Repairing ? "正在维修" :
            !Config.Accepts(Item.FindCarriedBy(context.Player)) ? "需要工具：" + Config.RequiredTool : "E  " + Config.ActionLabel;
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
            if(Map.PalaceRound.Current?.Ended==true || worker!=null && worker.GetComponent<Posture>().IsResting){Interrupt();return;}
            if (!CanWork(worker)) { Interrupt(); return; }
            Progress = Mathf.Clamp01(Progress + Mathf.Max(0, seconds) / Mathf.Max(.1f, Config.Duration));
            if (Progress < 1) return;
            worker = null; Repairer = 0; State = RepairState.Normal;
            if (CompletionCount < ushort.MaxValue) CompletionCount++;
            RefreshVisuals();
            if(Plumbing!=null && Plumbing.DrainRepair==this)Plumbing.Water.Clear();
            Repaired.Invoke(); Completed?.Invoke(this);
        }
        public void ReleaseOwner(ulong clientId) { if (Repairer == clientId + 1) Interrupt(); }
        public SharedFacilityValue ReadShared(int index) => index == 0 ? new((ushort)State, Repairer) :
            index == 1 ? new((ushort)Mathf.RoundToInt(Progress * ushort.MaxValue)) : new(CompletionCount);
        public void ApplyShared(int index, SharedFacilityValue value)
        {
            if (index == 0) { State = (RepairState)value.State; Repairer = value.Owner; }
            else if (index == 1) Progress = value.State / (float)ushort.MaxValue;
            else CompletionCount = value.State;
            RefreshVisuals();
        }
        private void RefreshVisuals()
        {
            if (FaultVisual != null) FaultVisual.SetActive(State != RepairState.Normal);
            if (NormalVisual != null) NormalVisual.SetActive(State == RepairState.Normal);
            if (CompletionVisual != null && CompletionCount > shownCompletions) CompletionVisual.SetActive(true);
            shownCompletions = CompletionCount;
            // A shared function stays unavailable until every point affecting it is normal.
            var peers = transform.root.GetComponentsInChildren<RepairPoint>(true);
            if (AffectedToilet != null && Plumbing == null) AffectedToilet.IsBroken = peers.Any(p => p.State != RepairState.Normal && p.AffectedToilet == AffectedToilet);
            if (AffectedSink != null && Plumbing == null) AffectedSink.IsBroken = peers.Any(p => p.State != RepairState.Normal && p.AffectedSink == AffectedSink);
            foreach (var target in FunctionTargets)
                if (target != null) target.enabled = !peers.Any(p => p.State != RepairState.Normal && p.FunctionTargets.Contains(target));
        }
    }
}
