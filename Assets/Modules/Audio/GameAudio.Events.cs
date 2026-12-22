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
        int lastSecond, ready, members, streak;
        LobbyRoom observed;
        LobbyPhase phase;
        ToiletLobby lobby;
        SpacePracticeRound practice;
        Movement local;
        PlayerNeeds needs;
        Gait gait;
        PlayerInput input;
        Input.ToiletingFx fx;
        int serial, paper;
        bool falling, cleaning, holding, alarm, dirty, stunned, pain;
        Prison.Cell cell;
        int wall, tunnel, pocket;
        bool spoon, escaped;
        float speed, release;

        void SceneChanged(Scene previous, Scene scene)
        {
            dressing = scene.name == "DressingRoom";
            arena = scene.name switch {
                "SpaceMapV2Prototype" => "Space", "Palace" => "Palace", "Prison" => "Prison", _ => null };
            lobby = dressing ? FindFirstObjectByType<ToiletLobby>() : null;
            view = dressing ? FindFirstObjectByType<LobbyView>() : null;
            practice = null;
            running = finished = panel = false;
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
            if (arena == "Space" && world && !room && !practice)
                practice = world.GetComponent<SpacePracticeRound>();
            bool ended = arena == "Space"
                ? (practice && practice.Result.Ended) || (room && Facilities.Current && Facilities.Current.Result.Ended)
                : Match.Frozen;
            // Results can still contain the previous round during network scene loading.
            if (ended)
            {
                if (room)
                {
                    for (int i=0; i<room.Results.Count; i++)
                    {
                        var row = room.Results[i];
                        if (row.Author.Id != room.LocalClientId) continue;
                        Change(Medal(row.Tiles, room.Results[0].Tiles));
                        finished = true;
                        break;
                    }
                    if (!finished) Change(null);
                }
                else if (Match.Mode != MatchMode.Networked)
                {
                    Change("Gold");
                    finished = true;
                }
                return;
            }
            double seconds = room ? room.RoundRemaining : arena switch {
                "Space" => practice ? practice.Remaining : -1,
                "Palace" => PalaceRound.Current && PalaceRound.Current.Phase == PalaceRoundPhase.Playing
                    ? PalaceRound.Current.Remaining : -1,
                "Prison" => Prison.Current && Match.IsPlaying ? Prison.Current.Config.Duration - MatchContext.Elapsed : -1,
                _ => -1 };
            if (seconds < 0) { if (!running) Change(null); return; }
            if (!running) { running = true; Change(arena); Play(Sound.Start); }
            int second = Mathf.CeilToInt((float)seconds);
            if (second < lastSecond && second is > 0 and <= 10)
                Play(Sound.Tick, null, second <= 3 ? 1.5f : 1);
            lastSecond = Mathf.Min(lastSecond,second);
            intensity = Mathf.Max(Mathf.InverseLerp(55, 7, (float)seconds),
                needs && (needs.IsOutOfControl || needs.Transit.Pain) ? .48f : 0);
            if (arena == "Prison" && Prison.Current && local) PrisonFeedback(Prison.Current);
        }

        void PrisonFeedback(Prison prison)
        {
            var next = prison.Find(local);
            if (next == null || !next.Wall || !prison.Main) return;
            if (prison.State.Calling) intensity = Mathf.Max(intensity, .4f);
            if (next == cell)
            {
                if (next.Wall.Progress.Hits > wall) Play(Sound.Chip);
                if (prison.Main.Progress.Hits > tunnel) Play(Sound.Chip, prison.Main.transform.position, .76f);
                if (next.Pocket.Count < pocket) Play(Sound.Rubble);
                if (next.Pocket.Count > pocket || (!spoon && next.Spoon)) Play(Sound.Pickup);
                if (!escaped && next.Escaped) Play(Sound.Task);
            }
            cell = next;
            wall = cell.Wall.Progress.Hits;
            tunnel = prison.Main.Progress.Hits;
            pocket = cell.Pocket.Count;
            spoon = cell.Spoon;
            escaped = cell.Escaped;
        }

        void Bind(Movement player)
        {
            if (fx) fx.Dropped -= Land;
            if (needs) needs.OnAccident -= Accident;
            local = player;
            fx = null;
            needs = null;
            cell = null;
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
                if (!cleaning && input.Phase == PlayerInput.Stage.Cleaning) Play(Sound.Scrub);
                cleaning = input.Phase == PlayerInput.Stage.Cleaning;
                if (!holding && input.HoldingBowel) Play(Sound.Charge, null, .72f);
                holding = input.HoldingBowel;
            }
            if (gait && gait.Falling && !falling) Play(Sound.Tumble);
            falling = gait && gait.Falling;
            if (local.Stunned && !stunned) Play(Sound.Tumble);
            stunned = local.Stunned;
            if (!needs) return;
            if (needs.PaperRequired < paper || (!dirty && needs.HandsDirty)) Play(Sound.Wipe);
            if (dirty && !needs.HandsDirty) Play(Sound.Splash);
            dirty = needs.HandsDirty;
            paper = needs.PaperRequired;
            bool danger = needs.IsOutOfControl || needs.Vomiting;
            if ((danger && !alarm) || (!pain && needs.Transit.Pain)) Play(Sound.Alarm);
            alarm = danger;
            pain = needs.Transit.Pain;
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
