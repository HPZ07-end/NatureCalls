using System.Collections.Generic;
using NatureCalls.Core;
using NatureCalls.Map;
using NatureCalls.Player;
using Unity.Netcode;
using UnityEngine;

namespace NatureCalls.Network
{
    public sealed partial class Facilities
    {
        internal SpacePower Power { get; private set; } = new();
        private SpaceAirSupply supply;

        internal string RoutePower(Movement pilot, SpaceDevice from, SpaceDevice to)
        {
            var panel = SpacePowerConsole.Current;
            if (supply == null || Result.Ended || !panel || !panel.InReach(pilot))
                return "请靠近 B 舱配电盘";
            TickAir(NetworkManager.ServerTime.Time);
            var error = Power.Transfer(from,to,SpacePracticeRound.Duration - LobbyRoom.Current.RoundRemaining,
                SpacePower.Occupied(),supply.OxygenProcessing);
            if (error == null)
            {
                Archive.ArchiveTracker.Report(pilot, "spacePanel");
                if (to == SpaceDevice.Purifier) Archive.ArchiveTracker.Report(pilot, "spaceFilter");
            }
            if (error != null || to >= SpaceDevice.Oxygen) return error;
            foreach (var id in new List<int>(pieces.Keys))
            {
                var body = pieces[id];
                if (!body) continue;
                var waste = body.GetComponentInParent<SpaceWaste>();
                if (!waste || !waste.CanFlush(body, to, out var drain)) continue;
                float amount = waste.Share(body.transform);
                if (!waste.Flush(body.transform, drain)) continue;
                pieces.Remove(id);
                CollectSpaceUrine(amount);
                FlushCapsulePieceRpc(id, drain);
            }
            return null;
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void FlushCapsulePieceRpc(int id, Vector3 drain)
        {
            if (pieces != null && pieces.Remove(id, out var body) && body)
                body.GetComponentInParent<SpaceWaste>().Flush(body.transform, drain, true);
        }
        private Dictionary<int, Rigidbody> pieces;
        private int nextPiece;
        private double lastAirTick, nextSpaceSnapshot;
        private Vector3[] positions;
        private int[] ids;
        public float SpaceAir { get; private set; } = SpacePracticeRound.MaximumAir;
        public float SpaceUrine { get; private set; }
        public float SpaceProcessing { get; private set; }
        public float PollutionWeight { get; private set; }
        public int SpacePollution { get; private set; }
        internal Facility.SpaceAED AED { get; private set; }
        internal SpaceVacuum Vacuum { get; private set; }
        internal SpaceOxygenStation Station { get; private set; }

        internal Facility.Door ShelterDoor { get; private set; }
        internal enum Hazard { None, Radiation, Meteor }
        private readonly SpaceHazardSchedule schedule = new();
        internal Hazard CurrentHazard { get; private set; }
        private double warningEnd, hazardEnd, damageThrough, noticeEnd;
        private string result;
        internal bool Warning => CurrentHazard != Hazard.None && NetworkManager.ServerTime.Time < warningEnd;
        internal string EventText(Movement pilot)
        {
            double now = NetworkManager.ServerTime.Time;
            if (CurrentHazard == Hazard.None) return now < noticeEnd ? result : null;
            string title = CurrentHazard == Hazard.Meteor ? "陨石撞击" : "辐射风暴";
            if (Warning) return $"{title}倒计时 {System.Math.Ceiling(warningEnd - now)} 秒 · 前往 B 舱屏蔽舱并关门";
            string status = SpacePracticeRound.IsSheltered(pilot, ShelterDoor) ? "已受保护" : "危险！请进入屏蔽舱并关门";
            return $"{title}中 · {status} · {System.Math.Max(0, System.Math.Ceiling(hazardEnd - now))} 秒";
        }

        internal bool StartSpaceHazard(Hazard kind)
        {
            if (!IsServer || supply == null || !ShelterDoor || !LobbyRoom.Current || LobbyRoom.Current.RoundRemaining <= 0 ||
                CurrentHazard != Hazard.None || kind == Hazard.None ||
                kind == Hazard.Meteor && !SpaceWallDamagePreview.CanTriggerRandom()) return false;
            schedule.RecordStart(Match.RoundSeconds - LobbyRoom.Current.RoundRemaining);
            bool meteor = kind == Hazard.Meteor;
            double start = NetworkManager.ServerTime.Time +
                (meteor ? SpacePracticeRound.MeteorWarningSeconds : SpacePracticeRound.RadiationWarningSeconds);
            damageThrough = start;
            SetHazardRpc(kind, start, start + (meteor ? SpacePracticeRound.MeteorImpactSeconds : SpacePracticeRound.RadiationStormSeconds), "");
            return true;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void SetHazardRpc(Hazard kind, double start, double end, string message)
        {
            CurrentHazard = kind;
            warningEnd = start;
            hazardEnd = end;
            result = message;
            noticeEnd = end + 6;
        }

        private void AdvanceHazard(double now)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (IsHost && UnityEngine.InputSystem.Keyboard.current is { } keyboard)
            {
                if (keyboard.f9Key.wasPressedThisFrame) StartSpaceHazard(Hazard.Radiation);
                if (keyboard.f10Key.wasPressedThisFrame && !StartSpaceHazard(Hazard.Meteor))
                    MovementOf(NetworkManager.LocalClientId)?.GetComponent<SpacePracticeNeeds>()?.Notify("请等待事件结束，确认无破洞且钢板未消耗");
            }
#endif
            var remaining = LobbyRoom.Current.RoundRemaining;
            var due = schedule.TakeDue(Match.RoundSeconds - remaining, remaining);
            if (due != Hazard.None) StartSpaceHazard(due);
            if (CurrentHazard == Hazard.None || now <= damageThrough || now < hazardEnd && now - damageThrough < .1) return;
            double through = System.Math.Min(now, hazardEnd);
            bool meteor = CurrentHazard == Hazard.Meteor;
            float damage = (float)(through - damageThrough) *
                (meteor ? SpacePracticeRound.MeteorDamagePerSecond : SpacePracticeRound.RadiationDamagePerSecond);
            damageThrough = through;
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var avatar = client.PlayerObject;
                if (avatar && !SpacePracticeRound.IsSheltered(avatar.GetComponent<Movement>(), ShelterDoor))
                    avatar.GetComponent<NeedsSync>().ApplySpaceDamage(damage);
            }
            if (now < hazardEnd) return;
            string message = "辐射风暴结束，警报解除";
            if (meteor)
            {
                TickAir(hazardEnd);
                message = SpaceWallDamagePreview.TryTriggerRandom(out var cabin)
                    ? $"撞击结束，{cabin} 舱损坏！请前往维修" : "撞击结束，未产生新破洞";
                PublishShared();
            }
            SetHazardRpc(Hazard.None, 0, hazardEnd, message);
        }

        private SpaceWallRepair[] walls;
        public SpaceWallRepair LeakingWall => walls == null ? null : System.Array.Find(walls, wall => wall && wall.Leaking);

        internal bool TriggerSpaceLeak()
        {
            if (CurrentHazard != Hazard.None || supply == null || !LobbyRoom.Current || LobbyRoom.Current.RoundRemaining <= 0) return false;
            TickAir(NetworkManager.ServerTime.Time);
            if (!SpaceWallDamagePreview.TryTriggerRandom(out _)) return false;
            PublishShared();
            return true;
        }

        internal void SpaceWallChanged()
        {
            PublishItemTransfers();
            PublishShared();
        }

        internal void TickBeforeRepair() => TickAir(NetworkManager.ServerTime.Time);

        // compat: remove fallback once all room servers publish SpacePowerRpc.
        internal bool HasSpacePower { get; private set; }

        private void InitSpace()
        {
            ShelterDoor = GameObject.Find("Emergency shelter")?.GetComponent<Facility.Door>();
            walls = FindObjectsByType<SpaceWallRepair>(FindObjectsSortMode.None);
            pieces = new();
            Power = new SpacePower();
            HasSpacePower = IsServer;
            if (!IsServer) Power.Receive(SpacePower.Initial | (1 << (int)SpaceDevice.Oxygen), 0);
            AED = FindFirstObjectByType<Facility.SpaceAED>();
            Vacuum = FindFirstObjectByType<SpaceVacuum>();
            Station = FindFirstObjectByType<SpaceOxygenStation>();
            if (!IsServer) return;
            supply = new SpaceAirSupply();
            lastAirTick = NetworkManager.ServerTime.Time;
            ids = new int[32];
            positions = new Vector3[32];
        }

        internal int ThrustCount { get; private set; }
        internal void TickBeforeThrustChange(double now)
        {
            if (supply != null && !Result.Ended) TickAir(now);
        }

        private void TickAir(double now)
        {
            if (now <= lastAirTick) return;
            float weight = 0;
            foreach (var piece in pieces.Values)
                if (piece) weight += piece.GetComponent<SpaceWasteBounce>().Pollution;
            PollutionWeight = weight;
            int jets = 0;
            foreach (var client in NetworkManager.ConnectedClientsList)
                if (client.PlayerObject && client.PlayerObject.TryGetComponent<NeedsSync>(out var needs) &&
                    needs.ThrustingAt(lastAirTick)) jets++;
            ThrustCount = jets;
            supply.Advance((float)(now - lastAirTick), Power.Filter(weight), LeakingWall ? 1 : 0, jets);
            lastAirTick = now;
        }

        internal SpaceResult Result { get; private set; }
        internal double ReturnIn => Result.ReturnAt - NetworkManager.ServerTime.Time;

        internal void CheckSpaceResult(double now, double remaining)
        {
            int total = 0, active = 0;
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var avatar = client.PlayerObject;
                if (!avatar || !avatar.TryGetComponent<NeedsSync>(out var needs)) continue;
                total++;
                if (needs.SpaceHealth > 0) active++;
            }
            var outcome = SpaceResult.Evaluate(supply.Air, active, total, remaining);
            if (outcome == SpaceOutcome.Playing) return;
            FinishSpaceRpc(outcome, active, total, supply.Air, Match.RoundSeconds - (float)remaining,
                now + LobbyRoom.SettlementDurationSeconds);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void FinishSpaceRpc(SpaceOutcome outcome, int active, int total, float air, float elapsed, double returnAt)
        {
            Result = new SpaceResult(outcome, active, total, air, elapsed, returnAt);
            foreach (var needs in FindObjectsByType<SpacePracticeNeeds>(FindObjectsSortMode.None))
                needs.FinishRound();
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsServer || supply == null || Result.Ended || !LobbyRoom.Current) return;
            var maneuver = SpaceManeuver.At(LobbyRoom.Current.RoundRemaining);
            var pull = new SpaceLeakPull(LeakingWall);
            if (!maneuver.Active && !pull.Active) return;
            foreach (var piece in pieces.Values)
            {
                if (!piece || !piece.TryGetComponent<SpaceWasteBounce>(out var waste)) continue;
                if (maneuver.Active) waste.Push(maneuver.Direction);
                else pull.Pull(waste);
            }
            for (int i = 0; i < items.Length; i++)
                if (items[i] is Facility.SpaceRepairItem or Facility.SpaceAED &&
                    SharedItems[i].Mode is ItemSnapshot.Landed or ItemSnapshot.Flying)
                {
                    if (maneuver.Active) maneuver.PushTool(items[i], Time.fixedDeltaTime);
                    else pull.Pull(items[i]);
                }
        }

        internal void AdvanceSpace(double now)
        {
            if (supply == null) return;
            AdvanceHazard(now);
            TickAir(now);
            if (now < nextSpaceSnapshot) return;
            nextSpaceSnapshot = now + .1;
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] is Facility.SpaceRepairItem or Facility.SpaceAED && SharedItems[i].Mode == ItemSnapshot.Landed &&
                    items[i].transform.position != SharedItems[i].Position)
                    SharedItems[i] = Snapshot(items[i], ItemSnapshot.Landed, 0);
                if (items[i] is not Facility.SpaceRepairItem tool || SharedItems[i].Mode != ItemSnapshot.Flying) continue;
                SharedItems[i] = Snapshot(tool, tool.InFlight ? ItemSnapshot.Flying : ItemSnapshot.Landed, 0);
            }
            SpaceAir = supply.Air;
            SpaceUrine = supply.CollectedUrine;
            SpaceProcessing = supply.OxygenProcessRemaining;
            SpacePollution = pieces.Count;
            SpaceStatusRpc(SpaceAir, SpaceUrine, SpaceProcessing, SpacePollution, PollutionWeight, ThrustCount);
            SpacePowerRpc(Power.Mask, Power.ReadyAt);
            // Bound each datagram independently of the amount of waste in the round.
            int count = 0;
            foreach (var pair in pieces)
            {
                ids[count] = pair.Key;
                positions[count++] = pair.Value.position;
                if (count < ids.Length) continue;
                DriftRpc(ids, positions, count);
                count = 0;
            }
            if (count > 0) DriftRpc(ids, positions, count);
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void SpacePowerRpc(int powerMask, double powerReady)
        {
            Power.Receive(powerMask, powerReady);
            HasSpacePower = true;
        }

        // Keep the original room protocol. Netcode derives the message ID from the full signature.
        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void SpaceStatusRpc(float air, float urine, float processing, int pollution, float weight, int jets)
        {
            SpaceAir = air;
            SpaceUrine = urine;
            SpaceProcessing = processing;
            SpacePollution = pollution;
            PollutionWeight = weight;
            ThrustCount = jets;
        }

        internal void CollectSpaceUrine(float amount) => supply?.AddCollectedUrine(amount);

        internal void AttachSpacePiece(Transform target, Vector3 point, Vector3 normal)
        {
            if (!IsServer || pieces == null) return;
            foreach (var pair in pieces)
            {
                if (pair.Value.transform != target) continue;
                double started = NetworkManager.ServerTime.Time;
                TickAir(started);
                pair.Value.GetComponent<SpaceWasteBounce>().Attach(point, normal, started);
                AttachSpacePieceRpc(pair.Key, point, normal, started);
                return;
            }
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void AttachSpacePieceRpc(int id, Vector3 point, Vector3 normal, double started)
        {
            if (pieces != null && pieces.TryGetValue(id, out var body))
                body.GetComponent<SpaceWasteBounce>().Attach(point, normal, started);
        }

        internal void ProduceSpaceOxygen(Movement player)
        {
            if (supply == null || !Power.On(SpaceDevice.Oxygen) || !Station || !Station.CanInteract(new Facility.InteractionContext(player, 0, false, null))) return;
            TickAir(NetworkManager.ServerTime.Time);
            if (supply.StartOxygenProduction()) supply.Operator = player;
        }

        internal void SpawnWaste(ulong owner, bool urine, StoolKind kind, float amount)
        {
            if (supply == null) return;
            var pilot = MovementOf(owner);
            if (!pilot) return;
            TickAir(NetworkManager.ServerTime.Time);
            var group = SpaceWaste.Spawn(pilot, urine, kind, amount);
            int first = nextPiece;
            foreach (Transform piece in group.transform) pieces.Add(nextPiece++, piece.GetComponent<Rigidbody>());
            WasteRpc(owner, urine, kind, amount, first);
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void WasteRpc(ulong owner, bool urine, StoolKind kind, float amount, int first)
        {
            var pilot = MovementOf(owner);
            if (!pilot || pieces == null) return;
            var group = SpaceWaste.Spawn(pilot, urine, kind, amount);
            foreach (Transform piece in group.transform)
            {
                var body = piece.GetComponent<Rigidbody>();
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.GetComponent<Collider>().isTrigger = true;
                pieces.Add(first++, body);
            }
        }

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Server)]
        private void DriftRpc(int[] keys, Vector3[] points, int count)
        {
            if (pieces == null) return;
            for (int i = 0; i < count; i++)
                if (pieces.TryGetValue(keys[i], out var body)) body.MovePosition(points[i]);
        }

        internal bool CleanSpacePiece(Transform target, Movement pilot)
        {
            if (supply == null || !target) return false;
            int id = -1;
            foreach (var pair in pieces)
                if (pair.Value.transform == target) { id = pair.Key; break; }
            if (id < 0) return false;
            var waste = target.GetComponentInParent<SpaceWaste>();
            float amount = waste.Share(target);
            TickAir(NetworkManager.ServerTime.Time);
            if (!waste.SuctionPiece(target, pilot))
            {
                var stain = target.GetComponent<SpaceWasteBounce>();
                if (stain && stain.Attached && stain.CleaningProgress(pilot, out float progress))
                    BrushProgressRpc(id, pilot.GetComponent<DoorSync>().OwnerClientId, progress);
                return false;
            }
            pieces.Remove(id);
            CollectSpaceUrine(amount);
            CleanedRpc(id, pilot.GetComponent<DoorSync>().OwnerClientId);
            return true;
        }

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Server)]
        private void BrushProgressRpc(int id, ulong cleaner, float progress)
        {
            if (NetworkManager.LocalClientId != cleaner || pieces == null || !pieces.TryGetValue(id, out var body)) return;
            var pilot = MovementOf(cleaner);
            if (pilot && body) body.GetComponent<SpaceWasteBounce>().ShowCleaning(pilot, progress);
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void CleanedRpc(int id, ulong cleaner)
        {
            if (pieces == null || !pieces.Remove(id, out var body)) return;
            var pilot = MovementOf(cleaner);
            if (pilot) body.GetComponentInParent<SpaceWaste>().SuctionPiece(body.transform, pilot, true);
            else Destroy(body.gameObject);
        }
    }
}
