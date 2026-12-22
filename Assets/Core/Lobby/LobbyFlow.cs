using System;
using System.Collections.Generic;

namespace NatureCalls.Core
{
    /// <summary>
    /// The seven lobby phases of LOBBY-FLOW-CONTRACT@1.0.0. Entry is local UI only (not inside a room);
    /// every later phase is shared room state.
    /// </summary>
    public enum LobbyFlowPhase : byte
    {
        Entry,
        Waiting,
        Meeting,
        MapDoorUnlocked,
        MapSelected,
        Departing,
        InGame
    }

    /// <summary>Why a lobby request was refused; the UI turns this into a concrete sentence.</summary>
    public enum LobbyRefusal : byte
    {
        None,
        NotInRoom,
        NotHost,
        HostDoesNotReady,
        WrongPhase,
        NotEnoughPlayers,
        TooManyPlayers,
        NotAllReady,
        RoomFull,
        ColorTaken,
        MapUnavailable,
        NoMapSelected,
        AlreadyReady,
        NotReady
    }

    public enum LobbyHoldKind : byte { None, Ready, MapOpen }

    /// <summary>
    /// One person in a lobby room. Slot (0–3) decides the compartment, the mirror and the identity color.
    /// Ready is the first preparation (room list); MeetingReady is the second one (mirror).
    /// </summary>
    public sealed class LobbyParticipant
    {
        public ulong ClientId;
        public int Slot;
        public int Color;
        public bool Ready;
        public bool MeetingReady;

        public LobbyParticipant Clone() => new()
        {
            ClientId = ClientId, Slot = Slot, Color = Color, Ready = Ready, MeetingReady = MeetingReady
        };
    }

    /// <summary>
    /// Pure lobby state machine: membership, both preparation stages, mirror colors, map choice and the
    /// map door. The server owns one instance; tests drive it without Unity. No UnityEngine dependency.
    /// </summary>
    public sealed class LobbyFlow
    {
        private readonly int minimumPlayers;
        public LobbyFlow(bool offline = false) => minimumPlayers = offline ? 1 : LobbyRules.MinPlayers;

        public const int SlotCount = 4;
        public const int ColorCount = 4;
        public const int NoMap = -1;

        private readonly List<LobbyParticipant> members = new();

        public LobbyFlowPhase Phase { get; private set; } = LobbyFlowPhase.Entry;
        public int SelectedMap { get; private set; } = NoMap;
        public IReadOnlyList<LobbyParticipant> Members => members;
        public int Count => members.Count;
        public ulong HostId => members.Count > 0 ? members[0].ClientId : 0;
        public bool IsHost(ulong clientId) => members.Count > 0 && members[0].ClientId == clientId;
        public bool AllMeetingReady => members.Count > 0 && members.TrueForAll(member => member.MeetingReady);
        /// <summary>Everyone prepares independently before the host starts.</summary>
        public bool AllRoomReady => members.Count > 0 && members.TrueForAll(member => member.Ready);
        public int RoomReadyCount => members.FindAll(member => member.Ready).Count;
        public int MeetingReadyCount() => members.FindAll(member => member.MeetingReady).Count;

        public LobbyParticipant Find(ulong clientId)
        {
            foreach (var member in members)
                if (member.ClientId == clientId) return member;
            return null;
        }

        public bool TryGet(ulong clientId, out LobbyParticipant participant)
        {
            participant = Find(clientId);
            return participant != null;
        }

        public LobbyParticipant Slot(int slot)
        {
            foreach (var member in members)
                if (member.Slot == slot) return member;
            return null;
        }

        public LobbyParticipant ColorOwner(int color)
        {
            foreach (var member in members)
                if (member.Color == color) return member;
            return null;
        }

        /// <summary>Checks a start request without changing anything; the reason is shown to the host.</summary>
        public LobbyRefusal CheckStart(ulong requester)
        {
            if (Phase != LobbyFlowPhase.Waiting) return LobbyRefusal.WrongPhase;
            if (!IsHost(requester)) return LobbyRefusal.NotHost;
            if (Count < minimumPlayers) return LobbyRefusal.NotEnoughPlayers;
            if (Count > LobbyRules.MaxPlayers) return LobbyRefusal.TooManyPlayers;
            if (!AllRoomReady) return LobbyRefusal.NotAllReady;
            return LobbyRefusal.None;
        }

        public LobbyRefusal Join(ulong clientId, out int slot) => Join(clientId, -1, out slot);

        /// <param name="preferredSlot">The connection slot already assigned by the session; -1 picks the first free one.</param>
        public LobbyRefusal Join(ulong clientId, int preferredSlot, out int slot)
        {
            slot = -1;
            if (Find(clientId) is { } existing)
            {
                slot = existing.Slot;
                return LobbyRefusal.None;
            }
            if (Phase != LobbyFlowPhase.Entry && Phase != LobbyFlowPhase.Waiting)
                return LobbyRefusal.WrongPhase;
            if (Count >= SlotCount) return LobbyRefusal.RoomFull;
            slot = preferredSlot >= 0 && preferredSlot < SlotCount && Slot(preferredSlot) == null
                ? preferredSlot : FirstFreeSlot();
            members.Add(new LobbyParticipant { ClientId = clientId, Slot = slot, Color = FirstFreeColor() });
            if (Phase == LobbyFlowPhase.Entry) Phase = LobbyFlowPhase.Waiting;
            return LobbyRefusal.None;
        }

        /// <summary>Removes a person. The next one becomes host; a room that can no longer start falls back to Waiting.</summary>
        public bool Leave(ulong clientId)
        {
            var index = members.FindIndex(member => member.ClientId == clientId);
            if (index < 0) return false;
            members.RemoveAt(index);
            if (members.Count == 0)
            {
                Reset(LobbyFlowPhase.Entry);
                return true;
            }
            if (index == 0)
            {
                // A new host invalidates the old room list: everyone prepares again for the new host.
                foreach (var member in members) member.Ready = false;
            }
            // A departure that already started finishes with whoever is left; every other stage falls back.
            if (Phase == LobbyFlowPhase.Departing) return true;
            if (Phase == LobbyFlowPhase.Meeting || Phase == LobbyFlowPhase.MapDoorUnlocked ||
                Phase == LobbyFlowPhase.MapSelected)
            {
                if (Count < minimumPlayers) Reset(LobbyFlowPhase.Waiting);
                else
                {
                    SelectedMap = NoMap;
                    Phase = AllMeetingReady ? LobbyFlowPhase.MapDoorUnlocked : LobbyFlowPhase.Meeting;
                }
            }
            return true;
        }

        public LobbyRefusal SetRoomReady(ulong clientId, bool ready)
        {
            if (Phase != LobbyFlowPhase.Waiting) return LobbyRefusal.WrongPhase;
            var member = Find(clientId);
            if (member == null) return LobbyRefusal.NotInRoom;
            member.Ready = ready;
            return LobbyRefusal.None;
        }

        public LobbyRefusal Start(ulong requester)
        {
            var refusal = CheckStart(requester);
            if (refusal != LobbyRefusal.None) return refusal;
            SelectedMap = NoMap;
            foreach (var member in members) member.MeetingReady = false;
            Phase = LobbyFlowPhase.Meeting;
            return LobbyRefusal.None;
        }

        /// <summary>
        /// Picks a mirror color. Choosing a color another person owns swaps the two, so four people can
        /// reach four distinct colors without ever deadlocking.
        /// </summary>
        public LobbyRefusal SetColor(ulong clientId, int color)
        {
            var member = Find(clientId);
            if (member == null) return LobbyRefusal.NotInRoom;
            if (Phase != LobbyFlowPhase.Meeting) return LobbyRefusal.WrongPhase;
            if (member.MeetingReady) return LobbyRefusal.AlreadyReady;
            if (color < 0 || color >= ColorCount) return LobbyRefusal.ColorTaken;
            var owner = ColorOwner(color);
            if (owner != member && owner?.MeetingReady == true) return LobbyRefusal.ColorTaken;
            if (owner != null && owner != member) owner.Color = member.Color;
            member.Color = color;
            return LobbyRefusal.None;
        }

        /// <summary>Second preparation at the mirror. Completing everyone unlocks the map door.</summary>
        public LobbyRefusal SetMeetingReady(ulong clientId, bool ready)
        {
            var member = Find(clientId);
            if (member == null) return LobbyRefusal.NotInRoom;
            if (Phase != LobbyFlowPhase.Meeting && Phase != LobbyFlowPhase.MapDoorUnlocked &&
                Phase != LobbyFlowPhase.MapSelected)
                return LobbyRefusal.WrongPhase;
            if (ready && Count < minimumPlayers) return LobbyRefusal.NotEnoughPlayers;
            if (!ready)
            {
                member.MeetingReady = false;
                // Leaving the mirror after a map was chosen also drops the choice: the room must re-confirm.
                if (Phase == LobbyFlowPhase.MapDoorUnlocked || Phase == LobbyFlowPhase.MapSelected)
                {
                    SelectedMap = NoMap;
                    Phase = LobbyFlowPhase.Meeting;
                }
                return LobbyRefusal.None;
            }
            member.MeetingReady = true;
            if (Phase == LobbyFlowPhase.Meeting && AllMeetingReady) Phase = LobbyFlowPhase.MapDoorUnlocked;
            return LobbyRefusal.None;
        }

        public LobbyRefusal SelectMap(ulong requester, int map)
        {
            if (Phase != LobbyFlowPhase.MapDoorUnlocked && Phase != LobbyFlowPhase.MapSelected)
                return LobbyRefusal.WrongPhase;
            if (!IsHost(requester)) return LobbyRefusal.NotHost;
            if (map < 0) return LobbyRefusal.MapUnavailable;
            SelectedMap = map;
            Phase = LobbyFlowPhase.MapSelected;
            return LobbyRefusal.None;
        }

        public LobbyRefusal CancelMap(ulong requester)
        {
            if (Phase != LobbyFlowPhase.MapSelected) return LobbyRefusal.WrongPhase;
            if (!IsHost(requester)) return LobbyRefusal.NotHost;
            SelectedMap = NoMap;
            Phase = LobbyFlowPhase.MapDoorUnlocked;
            return LobbyRefusal.None;
        }

        /// <summary>The host turns the map-door handle and the room departs.</summary>
        public LobbyRefusal OpenMapDoor(ulong requester)
        {
            if (Phase != LobbyFlowPhase.MapSelected) return LobbyRefusal.WrongPhase;
            if (!IsHost(requester)) return LobbyRefusal.NotHost;
            if (SelectedMap == NoMap) return LobbyRefusal.NoMapSelected;
            if (Count < minimumPlayers) return LobbyRefusal.NotEnoughPlayers;
            if (!AllMeetingReady) return LobbyRefusal.NotReady;
            Phase = LobbyFlowPhase.Departing;
            return LobbyRefusal.None;
        }

        public bool BeginGame()
        {
            if (Phase != LobbyFlowPhase.Departing) return false;
            Phase = LobbyFlowPhase.InGame;
            return true;
        }

        /// <summary>Everyone is back from a map: keep the room, drop both preparation stages and the map choice.</summary>
        public void ReturnToWaiting() => Reset(Count == 0 ? LobbyFlowPhase.Entry : LobbyFlowPhase.Waiting);

        /// <summary>Server safety valve for a room that lost a member mid-transition.</summary>
        public void AbortDeparture() => Reset(LobbyFlowPhase.Waiting);

        private void Reset(LobbyFlowPhase phase)
        {
            Phase = phase;
            SelectedMap = NoMap;
            foreach (var member in members)
            {
                member.Ready = false;
                member.MeetingReady = false;
            }
        }

        private int FirstFreeSlot()
        {
            for (int slot = 0; slot < SlotCount; slot++)
                if (Slot(slot) == null) return slot;
            return 0;
        }

        private int FirstFreeColor()
        {
            for (int color = 0; color < ColorCount; color++)
                if (ColorOwner(color) == null) return color;
            return 0;
        }
    }

    /// <summary>Long-press timing shared by the mirror preparation and the map-door handle.</summary>
    public static class LobbyHold
    {
        public const float ReadySeconds = 1f;
        public const float MapOpenSeconds = 1f;

        public static float Progress(float heldSeconds, float duration) =>
            duration <= 0 ? 1 : Math.Clamp(heldSeconds / duration, 0, 1);

        public static bool Completed(float heldSeconds, float duration) => heldSeconds >= duration;

        public static float Duration(LobbyHoldKind kind) => kind switch
        {
            LobbyHoldKind.Ready => ReadySeconds,
            LobbyHoldKind.MapOpen => MapOpenSeconds,
            _ => 0
        };
    }

    /// <summary>The three maps the lobby offers, from LOBBY-FLOW-CONTRACT@1.0.0.</summary>
    public static class LobbyMapGate
    {
        public readonly struct Option
        {
            public readonly string DisplayName;
            public readonly string ScenePath;
            public Option(string displayName, string scenePath) { DisplayName = displayName; ScenePath = scenePath; }
        }

        public static readonly Option[] Options =
        {
            new("白金汉宫", "Assets/Scenes/Palace.unity"),
            new("监狱", "Assets/Scenes/Prison.unity"),
            new("太空", "Assets/Scenes/SpaceMapV2Prototype.unity")
        };

        public static bool IsOffered(int index) => index >= 0 && index < Options.Length;

        public static bool IsOfferedPath(string scenePath)
        {
            if (string.IsNullOrEmpty(scenePath)) return false;
            foreach (var option in Options)
                if (string.Equals(option.ScenePath, scenePath, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Maps the catalog index of an offered scene, or -1 when the catalog does not contain it.</summary>
        public static int CatalogIndex(int offeredIndex, int catalogCount, Func<int, string> scenePathAt)
        {
            if (!IsOffered(offeredIndex) || scenePathAt == null) return -1;
            for (int index = 0; index < catalogCount; index++)
                if (string.Equals(scenePathAt(index), Options[offeredIndex].ScenePath, StringComparison.OrdinalIgnoreCase))
                    return index;
            return -1;
        }
    }
}
