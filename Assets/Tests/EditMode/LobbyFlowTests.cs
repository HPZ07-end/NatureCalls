using NUnit.Framework;
using NatureCalls.Core;

namespace NatureCalls.Tests
{
    /// <summary>Pure state-machine coverage for LOBBY-FLOW-CONTRACT@1.0.0 (no Unity scene needed).</summary>
    public sealed class LobbyFlowTests
    {
        private static LobbyFlow Room(params ulong[] ids)
        {
            var flow = new LobbyFlow();
            foreach (var id in ids)
                Assert.That(flow.Join(id, out _), Is.EqualTo(LobbyRefusal.None));
            return flow;
        }

        [Test]
        public void FourPlayersConfirmColorsAndRecheckAfterDisconnect()
        {
            var flow = Room(1, 2, 3, 4);
            foreach (ulong id in new ulong[] { 2, 3, 4 }) flow.SetRoomReady(id, true);
            Assert.That(flow.Start(1), Is.EqualTo(LobbyRefusal.NotAllReady));
            flow.SetRoomReady(1, true);
            Assert.That(flow.Start(1), Is.EqualTo(LobbyRefusal.None));
            flow.SetMeetingReady(1, true);
            Assert.That(flow.SetColor(2, 0), Is.EqualTo(LobbyRefusal.ColorTaken));
            foreach (ulong id in new ulong[] { 2, 3, 4 }) flow.SetMeetingReady(id, true);
            Assert.That(flow.SelectMap(1, 6), Is.EqualTo(LobbyRefusal.None));
            flow.Leave(1);
            Assert.That(flow.SelectedMap, Is.EqualTo(LobbyFlow.NoMap));
            Assert.That(flow.Phase, Is.EqualTo(LobbyFlowPhase.MapDoorUnlocked));
            Assert.That(flow.OpenMapDoor(2), Is.EqualTo(LobbyRefusal.WrongPhase));
            Assert.That(flow.SelectMap(2, 6), Is.EqualTo(LobbyRefusal.None));
            Assert.That(flow.OpenMapDoor(2), Is.EqualTo(LobbyRefusal.None));
        }

        [Test]
        public void RoomHoldsFourPlayersAndRefusesTheFifth()
        {
            var flow = Room(1, 2, 3, 4);
            Assert.That(flow.Count, Is.EqualTo(4));
            Assert.That(flow.Phase, Is.EqualTo(LobbyFlowPhase.Waiting));
            Assert.That(flow.Slot(0).ClientId, Is.EqualTo(1));
            Assert.That(flow.Slot(3).ClientId, Is.EqualTo(4));
            Assert.That(flow.Join(5, out _), Is.EqualTo(LobbyRefusal.RoomFull));
        }

        [Test]
        public void HostAloneCannotStartAndGuestsCannotStartForTheHost()
        {
            var solo = Room(1);
            Assert.That(solo.Start(1), Is.EqualTo(LobbyRefusal.NotEnoughPlayers));

            var flow = Room(1, 2);
            Assert.That(flow.Start(2), Is.EqualTo(LobbyRefusal.NotHost));
            Assert.That(flow.Start(1), Is.EqualTo(LobbyRefusal.NotAllReady));
            Assert.That(flow.SetRoomReady(2, true), Is.EqualTo(LobbyRefusal.None));
            flow.SetRoomReady(1, true);
            Assert.That(flow.Find(1).Ready, Is.True);
            Assert.That(flow.Start(1), Is.EqualTo(LobbyRefusal.None));
            Assert.That(flow.Phase, Is.EqualTo(LobbyFlowPhase.Meeting));
        }

        [Test]
        public void TheHostAlsoPreparesAtTheMirror()
        {
            var flow = Room(1, 2);
            flow.SetRoomReady(2, true);
            flow.SetRoomReady(1, true);
            flow.Start(1);
            Assert.That(flow.MeetingReadyCount(), Is.Zero);
            Assert.That(flow.SetMeetingReady(1, true), Is.EqualTo(LobbyRefusal.None));
            Assert.That(flow.Phase, Is.EqualTo(LobbyFlowPhase.Meeting), "One mirror is not enough.");
            flow.SetMeetingReady(2, true);
            Assert.That(flow.Phase, Is.EqualTo(LobbyFlowPhase.MapDoorUnlocked));
        }

        [Test]
        public void OccupiedColorsAreRejectedWithoutChangingEitherPlayer()
        {
            var flow = Room(1, 2);
            flow.SetRoomReady(2, true);
            flow.SetRoomReady(1, true);
            flow.Start(1);
            Assert.That(flow.ColorOwner(0).ClientId, Is.EqualTo(1));
            Assert.That(flow.SetColor(2, 0), Is.EqualTo(LobbyRefusal.ColorTaken));
            Assert.That(flow.ColorOwner(0).ClientId, Is.EqualTo(1));
            Assert.That(flow.ColorOwner(1).ClientId, Is.EqualTo(2));
            Assert.That(flow.SetColor(2, 3), Is.EqualTo(LobbyRefusal.None));
            Assert.That(flow.ColorOwner(3).ClientId, Is.EqualTo(2));
            flow.SetMeetingReady(2, true);
            Assert.That(flow.SetColor(2, 3), Is.EqualTo(LobbyRefusal.AlreadyReady));
            Assert.That(flow.SetColor(5, 3), Is.EqualTo(LobbyRefusal.NotInRoom));
        }

        [Test]
        public void LeavingTheMirrorClearsTheLockAndThePendingMap()
        {
            var flow = Room(1, 2);
            flow.SetRoomReady(2, true);
            flow.SetRoomReady(1, true);
            flow.Start(1);
            flow.SetMeetingReady(1, true);
            flow.SetMeetingReady(2, true);
            Assert.That(flow.SelectMap(1, 6), Is.EqualTo(LobbyRefusal.None));
            Assert.That(flow.Phase, Is.EqualTo(LobbyFlowPhase.MapSelected));
            flow.SetMeetingReady(2, false);
            Assert.That(flow.Phase, Is.EqualTo(LobbyFlowPhase.Meeting));
            Assert.That(flow.SelectedMap, Is.EqualTo(LobbyFlow.NoMap));
        }

        [Test]
        public void OnlyTheHostChoosesAndOpensTheMapDoor()
        {
            var flow = Unlocked();
            Assert.That(flow.SelectMap(2, 6), Is.EqualTo(LobbyRefusal.NotHost));
            Assert.That(flow.OpenMapDoor(1), Is.EqualTo(LobbyRefusal.WrongPhase), "A map must be chosen first.");
            Assert.That(flow.SelectMap(1, 7), Is.EqualTo(LobbyRefusal.None));
            Assert.That(flow.OpenMapDoor(2), Is.EqualTo(LobbyRefusal.NotHost));
            Assert.That(flow.CancelMap(1), Is.EqualTo(LobbyRefusal.None));
            Assert.That(flow.Phase, Is.EqualTo(LobbyFlowPhase.MapDoorUnlocked));
            flow.SelectMap(1, 7);
            Assert.That(flow.OpenMapDoor(1), Is.EqualTo(LobbyRefusal.None));
            Assert.That(flow.Phase, Is.EqualTo(LobbyFlowPhase.Departing));
            Assert.That(flow.BeginGame(), Is.True);
            Assert.That(flow.Phase, Is.EqualTo(LobbyFlowPhase.InGame));
            flow.ReturnToWaiting();
            Assert.That(flow.Phase, Is.EqualTo(LobbyFlowPhase.Waiting));
            Assert.That(flow.SelectedMap, Is.EqualTo(LobbyFlow.NoMap));
            Assert.That(flow.MeetingReadyCount(), Is.Zero);
        }

        [Test]
        public void LosingPlayersFallsBackToWaitingInsteadOfDeadlocking()
        {
            var flow = Unlocked();
            flow.SetMeetingReady(2, false);
            flow.Leave(2);
            Assert.That(flow.Phase, Is.EqualTo(LobbyFlowPhase.Waiting), "One player cannot hold a meeting.");
            Assert.That(flow.Count, Is.EqualTo(1));
            Assert.That(flow.IsHost(1), Is.True);
        }

        [Test]
        public void TheNewHostDoesNotInheritRoomReadiness()
        {
            var flow = Room(1, 2, 3);
            flow.SetRoomReady(2, true);
            flow.SetRoomReady(3, true);
            flow.Leave(1);
            Assert.That(flow.IsHost(2), Is.True);
            Assert.That(flow.Find(2).Ready, Is.False);
            Assert.That(flow.AllRoomReady, Is.False);
            Assert.That(flow.Start(2), Is.EqualTo(LobbyRefusal.NotAllReady));
        }

        [Test]
        public void AStartedDepartureFinishesWithThePlayersLeft()
        {
            var flow = Unlocked();
            flow.SelectMap(1, 6);
            flow.OpenMapDoor(1);
            flow.Leave(2);
            Assert.That(flow.Phase, Is.EqualTo(LobbyFlowPhase.Departing));
            Assert.That(flow.BeginGame(), Is.True);
        }

        [Test]
        public void JoinIsRefusedOnceTheMeetingStarted()
        {
            var flow = Unlocked();
            Assert.That(flow.Join(9, out _), Is.EqualTo(LobbyRefusal.WrongPhase));
        }

        [Test]
        public void HoldProgressCompletesOnlyAtTheConfiguredDuration()
        {
            Assert.That(LobbyHold.Progress(0f, 1f), Is.EqualTo(0f));
            Assert.That(LobbyHold.Progress(.5f, 1f), Is.EqualTo(.5f).Within(.0001f));
            Assert.That(LobbyHold.Progress(2f, 1f), Is.EqualTo(1f));
            Assert.That(LobbyHold.Completed(.99f, 1f), Is.False, "An early release cancels.");
            Assert.That(LobbyHold.Completed(1f, 1f), Is.True);
            Assert.That(LobbyHold.Duration(LobbyHoldKind.Ready), Is.EqualTo(1f));
            Assert.That(LobbyHold.Duration(LobbyHoldKind.MapOpen), Is.EqualTo(1f));
        }

        [Test]
        public void OnlyPalacePrisonAndSpaceAreOffered()
        {
            Assert.That(LobbyMapGate.Options, Has.Length.EqualTo(3));
            Assert.That(LobbyMapGate.IsOfferedPath("Assets/Scenes/Palace.unity"), Is.True);
            Assert.That(LobbyMapGate.IsOfferedPath("Assets/Scenes/Prison.unity"), Is.True);
            Assert.That(LobbyMapGate.IsOfferedPath("Assets/Scenes/SpaceMapV2Prototype.unity"), Is.True);
            Assert.That(LobbyMapGate.IsOfferedPath("Assets/Scenes/Gallery.unity"), Is.False);
            Assert.That(LobbyMapGate.IsOfferedPath("Assets/Scenes/Map1.unity"), Is.False);
            var paths = new[] { "Assets/Scenes/Playground.unity", "Assets/Scenes/Palace.unity", "Assets/Scenes/Prison.unity", "Assets/Scenes/SpaceMapV2Prototype.unity" };
            Assert.That(LobbyMapGate.CatalogIndex(0, paths.Length, index => paths[index]), Is.EqualTo(1));
            Assert.That(LobbyMapGate.CatalogIndex(2, paths.Length, index => paths[index]), Is.EqualTo(3));
            Assert.That(LobbyMapGate.CatalogIndex(1, 2, index => paths[index]), Is.EqualTo(-1), "A missing map is unavailable, not a crash.");
        }

        private static LobbyFlow Unlocked()
        {
            var flow = Room(1, 2);
            flow.SetRoomReady(2, true);
            flow.SetRoomReady(1, true);
            flow.Start(1);
            flow.SetMeetingReady(1, true);
            flow.SetMeetingReady(2, true);
            Assert.That(flow.Phase, Is.EqualTo(LobbyFlowPhase.MapDoorUnlocked));
            return flow;
        }
    }
}
