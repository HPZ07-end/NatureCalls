using NatureCalls.Map;
using NatureCalls.Network;
using NatureCalls.Player;
using NatureCalls.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Audio
{
    public sealed partial class GameAudio
    {
        string arena;
        bool dressing, running, finished;
        int lastSecond, ready, members, streak, rung;
        LobbyRoom observed;
        LobbyPhase phase;
        ToiletLobby lobby;
        Movement local;
        PlayerNeeds needs;
        Gait gait;
        PlayerInput input;
        Input.ToiletingFx fx;
        int serial, paper;
        bool falling, cleaning, holding, alarm, dirty, stunned, pain;
        Prison prison;
        float tunnel;
        float speed, release;

        void SceneChanged(Scene previous, Scene scene)
        {
            dressing = scene.name == "DressingRoom";
            arena = scene.name switch {
                "SpaceMapV2Prototype" => "Space", "Palace" => "Palace", "Prison" => "Prison", _ => null };
            if (arena == "Space") Change(arena);
            lobby = dressing ? FindFirstObjectByType<ToiletLobby>() : null;
            view = dressing ? FindFirstObjectByType<LobbyView>() : null;
            running = finished = false;
            SetPanel(false);
            lastSecond = int.MaxValue;
            streak = 0;
            observed = null;
            members = 0;
            duckUntil = 0;
            Bind(null);
            foreach (var voice in voices) voice.Stop();
        }

        void LateUpdate()
        {
            UpdateVoice();
            var world = Hud.World;
            var target = world && world.Camera ? world.Camera.Target : null;
            if (target != local) Bind(target);
            var room = LobbyRoom.Current;
            if (!room || !room.IsSpawned) room = null;
            if (dressing) Lobby(room);
            else if (arena != null) Round(room, world);
            else Change(null);
            if (local && !finished) Body();
            Buttons();
            Mix();
        }

        void Lobby(LobbyRoom room)
        {
            Change(room || (lobby && (lobby.Inside || lobby.Focused)) ? "Room" : "Menu");
            if (!room)
            {
                if (members > 0) Play(Sound.Leave);
                observed = null;
                members = 0;
                return;
            }
            int count = room.Members.Count, flags = 0;
            for (int i=0; i<count; i++)
            {
                var member = room.Members[i];
                if (member.Ready) flags |= 1 << member.Slot;
                if (member.MeetingReady) flags |= 1 << (member.Slot+8);
            }
            var next = room.Phase.Value;
            if (room != observed || count > members) Play(Sound.Join);
            else if (count < members) Play(Sound.Leave);
            else if (next != phase && next is LobbyPhase.MapDoorUnlocked or LobbyPhase.Departing) Play(Sound.Start);
            else if (flags != ready) Play((flags & ~ready) != 0 ? Sound.Ready : Sound.Back);
            phase = next;
            members = count;
            ready = flags;
            observed = room;
        }

        internal static string Medal(int mine, int best) => mine == best ? "Gold" : "Silver";

        void Round(LobbyRoom room, Playground world)
        {
            if (finished) return;
            if (arena == "Space" ? Hud.SpaceEnded : Match.Frozen) { Finish(room); return; }
            double seconds = Remaining(room, world);
            if (seconds < 0) { if (!running) Change(null); return; }
            int bells = arena == "Palace" && PalaceRound.Current ? PalaceRound.Current.BellsRung : 0;
            if (!running) { running = true; rung = bells; Change(arena); Play(Sound.Start); }
            if (bells > rung) Play(Sound.Bell);
            rung = bells;
            int second = Mathf.CeilToInt((float)seconds);
            if (second < lastSecond && second is > 0 and <= 10)
                Play(Sound.Tick, null, second <= 3 ? 1.5f : 1);
            lastSecond = Mathf.Min(lastSecond,second);
            intensity = Mathf.Max(Mathf.InverseLerp(55, 7, (float)seconds),
                needs && (needs.IsOutOfControl || needs.Transit.Pain) ? .48f : 0);
            // After the last bell the Palace is one long scramble with mops.
            if (bells == PalaceRound.Bells) intensity = Mathf.Max(intensity, .6f);
            if (arena == "Prison" && Prison.Current && local) PrisonFeedback(Prison.Current);
        }

        // Results can still contain the previous round during network scene loading, so an
        // online ending waits in silence for the local player's row.
        void Finish(LobbyRoom room)
        {
            if (!room)
            {
                if (Match.Mode == MatchMode.Networked) return;
                Change("Gold");
                finished = true;
                return;
            }
            for (int i=0; i<room.Results.Count; i++)
            {
                var row = room.Results[i];
                if (row.Author.Id != room.LocalClientId) continue;
                Change(Medal(row.Tiles, room.Results[0].Tiles));
                finished = true;
                return;
            }
            Change(null);
        }

        /// <summary>Seconds left on the current map's own clock, or -1 before the round starts.</summary>
        double Remaining(LobbyRoom room, Playground world)
        {
            if (room) return room.RoundRemaining;
            switch (arena)
            {
                case "Space":
                    return world && world.TryGetComponent<SpacePracticeRound>(out var practice) ? practice.Remaining : -1;
                case "Palace":
                    var palace = PalaceRound.Current;
                    return palace && palace.Phase == PalaceRoundPhase.Playing ? palace.Remaining : -1;
                case "Prison":
                    return Prison.Current && Prison.Current.Day.Running ? Prison.Current.Config.Duration - MatchContext.Elapsed : -1;
                default:
                    return -1;
            }
        }

        void PrisonFeedback(Prison current)
        {
            if (prison != current)
            {
                if (prison) prison.Announced -= Announce;
                prison = current;
                prison.Announced += Announce;
                tunnel = prison.Day.Tunnel;
            }
            if (prison.Find(local) is { } me && prison.Day.Wanted(me.Slot) && !prison.OnPost(me.Slot))
                intensity = Mathf.Max(intensity, Mathf.InverseLerp(15, 3, prison.Day.CheckIn) * .5f);
            if (prison.Day.Tunnel > tunnel) Play(Sound.Chip, prison.TunnelMouth.transform.position);
            tunnel = prison.Day.Tunnel;
        }

        // The same bell and signals as in the Palace.
        void Announce(Prison.Announcement a)
        {
            switch (a.Kind)
            {
                case Notice.Segment: case Notice.Check: Play(Sound.Bell); break;
                case Notice.Served: Play(Sound.Task); break;
                case Notice.SwapDirt: case Notice.SwapMerit: case Notice.SwapRope: case Notice.SwapNamed: Play(Sound.Royal); break;
                case Notice.Absent: case Notice.Caught: case Notice.Whistle: Play(Sound.Alarm); break;
                case Notice.TunnelOpen: case Notice.TunnelFound: Play(Sound.Rubble); break;
                case Notice.Rope: Play(Sound.Jam); break;
                case Notice.BucketBurst: case Notice.ToiletBurst: Play(Sound.Spray); break;
            }
        }

        void Bind(Movement player)
        {
            if (fx) fx.Dropped -= Land;
            if (needs) needs.OnAccident -= Accident;
            local = player;
            fx = null;
            needs = null;
            if (!player) return;
            speed = player.PalaceEffects.Move(Time.time);
            release = player.PalaceEffects.Release(Time.time);
            fx = player.GetComponent<Input.ToiletingFx>();
            if (fx) fx.Dropped += Land;
            input = player.GetComponent<PlayerInput>();
            needs = player.GetComponent<PlayerNeeds>();
            if (needs && arena != "Space") needs.OnAccident += Accident;
            gait = player.GetComponent<Gait>();
            serial = input ? input.DropSerial : 0;
            paper = needs ? needs.PaperRequired : 0;
            dirty = needs && needs.HandsDirty;
            falling = cleaning = holding = alarm = pain = stunned = false;
        }

        /// <summary>Stores the new state and reports whether it just became true.</summary>
        static bool Rose(ref bool state, bool now)
        {
            bool rose = now && !state;
            state = now;
            return rose;
        }

        void Body()
        {
            if (arena == "Palace")
            {
                float move = local.PalaceEffects.Move(Time.time), rate = local.PalaceEffects.Release(Time.time);
                if ((move != speed && move != 1) || (rate != release && rate != 1))
                    Play(Sound.Dose, null, move < 1 || rate < 1 ? .78f : 1);
                speed = move;
                release = rate;
            }
            if (input)
            {
                if (serial != input.DropSerial) Play(Sound.Charge);
                serial = input.DropSerial;
                if (Rose(ref cleaning, input.Phase == PlayerInput.Stage.Cleaning)) Play(Sound.Scrub);
                if (Rose(ref holding, input.HoldingBowel)) Play(Sound.Charge, null, .72f);
            }
            if (Rose(ref falling, gait && gait.Falling)) Play(Sound.Tumble);
            if (Rose(ref stunned, local.Stunned)) Play(Sound.Tumble);
            if (!needs) return;
            if (needs.PaperRequired < paper || (!dirty && needs.HandsDirty)) Play(Sound.Wipe);
            if (dirty && !needs.HandsDirty) Play(Sound.Splash);
            dirty = needs.HandsDirty;
            paper = needs.PaperRequired;
            // Not short-circuited: both states must be recorded every frame.
            if (Rose(ref alarm, needs.IsOutOfControl || needs.Vomiting) | Rose(ref pain, needs.Transit.Pain))
                Play(Sound.Alarm);
        }

        void Accident(Core.MessKind kind) => Land(false, false);
        void Knock(Movement who) { if (local && who == local) Play(Sound.Tumble); }
        void Splash(Movement who, BodyEvents.SplashKind kind) { if (local && who == local) Play(Sound.Splash); }

        internal static void SpaceDrop(Movement who, bool safe)
        {
            if (Current && who == Current.local) Current.Land(safe, false);
        }

        void Land(bool inside, bool splash)
        {
            if (finished) return;
            if (!inside) { streak = 0; Play(Sound.Miss); return; }
            Play(Sound.Bullseye, null, Mathf.Pow(2, streak/12f));
            streak = Mathf.Min(5, streak+1);
            if (splash) Play(Sound.Splash);
        }
    }
}
