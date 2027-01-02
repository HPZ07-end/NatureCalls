using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NatureCalls.Network;
using NatureCalls.Player;
using NatureCalls.UI;
using Unity.Services.Vivox;
using Unity.Services.Vivox.AudioTaps;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NatureCalls.Audio
{
    // Owned by the persistent GameAudio instance. A single operation at a time owns the SDK.
    internal sealed partial class VoiceChat
    {
        internal const int Near = 2, Far = 12;
        internal const float PositionInterval = .25f;
        IVivoxService sdk;
        LobbyRoom room;
        readonly Dictionary<ulong, Movement> actors = new();
        readonly Dictionary<VivoxParticipant, VoiceAcoustics> streams = new();
        readonly Dictionary<VivoxParticipant, float> retryTapAt = new();
        readonly Predicate<ulong> departed;
        internal VoiceChat() => departed = id => !room.TryGetMember(id, out _);
        string joined, notice;
        bool busy, transmitting, recovering, stopped, registered, reset, paused;
        float nextPosition, nextAttempt, registeredAt, noticeUntil;
        float outputLevel;
        int failures;
#if UNITY_STANDALONE_OSX
        bool requestedMicrophone;
#endif
        internal bool Probe { get; set; }
        internal bool MissingConfiguration { get; private set; }
        // UGS serializes parallel arrays. A key alone does not configure the service.
        [Serializable] sealed class Settings
        {
            [Serializable] public sealed class Entry { public string m_Value = null; }
            public string[] Keys = null;
            public Entry[] Values = null;
            public bool Present(string name)
            {
                int index = Array.IndexOf(Keys, "com.unity.services.vivox." + name);
                return index >= 0 && !string.IsNullOrWhiteSpace(Values[index]?.m_Value);
            }
        }

        internal static bool HasSettings(string config)
        {
            if (string.IsNullOrWhiteSpace(config)) return false;
            try
            {
                var settings = JsonUtility.FromJson<Settings>(config);
                return settings?.Keys != null && settings.Values?.Length == settings.Keys.Length &&
                    settings.Present("server") && settings.Present("domain") && settings.Present("issuer");
            }
            catch (ArgumentException) { return false; }
        }

        // Desktop UGS builds omit unset keys. Calling SDK initialization without them
        // logs an exception for every retry. Editor configuration is supplied in memory.
        static bool MissingDesktopSettings()
        {
            if (Application.isEditor) return false;
            var path = Path.Combine(Application.streamingAssetsPath, "UnityServicesProjectConfiguration.json");
            return !File.Exists(path) || !HasSettings(File.ReadAllText(path));
        }
        internal bool HasPeer(bool spatial) => joined != null && joined.EndsWith(spatial ? "-near" : "-all") &&
            sdk.ActiveChannels.TryGetValue(joined, out var participants) && participants.Count == 2 &&
            sdk.IsInputDeviceMuted && (!spatial || (nextPosition > 0 && HasSpatialStream(participants)));

        bool HasSpatialStream(IReadOnlyList<VivoxParticipant> participants)
        {
            foreach (var peer in participants)
                if (!peer.IsSelf && streams.TryGetValue(peer, out var stream) && stream != null &&
                    stream.Owns(peer.ParticipantTapAudioSource)) return true;
            return false;
        }

        internal static bool Spatial(LobbyPhase phase, bool ended) =>
            phase != LobbyPhase.Waiting && !(phase == LobbyPhase.InGame && ended);

        internal static bool ShouldTalk(VoiceMode mode, bool held, bool focused, bool editing, bool mic) =>
            focused && !editing && mic && (mode == VoiceMode.Open || (mode == VoiceMode.PushToTalk && held));

        internal static bool InRange(bool spatial, Vector3 a, Vector3 b) =>
            !spatial || (a-b).sqrMagnitude < Far*Far;

        // A short fade on joining and unmuting. Privacy controls always silence immediately.
        internal static float NextLevel(float current, float volume, bool quiet, float delta) =>
            quiet ? 0 : Mathf.MoveTowards(current, Mathf.Clamp01(volume), delta / .15f);

        internal static Pose ListenerPose(Movement local, Camera.CameraController rig) =>
            new(local.ViewOrigin, rig && rig.Target == local && rig.Output && rig.Output.isActiveAndEnabled
                ? rig.Output.transform.rotation : local.ViewRotation);

        internal Movement Actor(ulong id)
        {
            if (!room || !room.IsSpawned) return null;
            if (actors.TryGetValue(id, out var cached) && cached &&
                cached.TryGetComponent<Network.Avatar>(out var avatar) && avatar.IsSpawned && avatar.OwnerClientId == id)
                return cached;
            // NGO restricts GetPlayerNetworkObject(otherId) to the server.
            foreach (var obj in room.NetworkManager.SpawnManager.SpawnedObjectsList)
                if (obj.IsPlayerObject && obj.OwnerClientId == id && obj.TryGetComponent<Movement>(out var actor))
                    return actors[id] = actor;
            actors.Remove(id);
            return null;
        }

        internal void Tick(bool globalMute)
        {
            if (stopped) return;
            try
            {
                var current = LobbyRoom.Current;
                if (!current || !current.IsSpawned || !current.IsClient || !current.NetworkManager.IsConnectedClient ||
                    !current.TryGetMember(current.LocalClientId, out _)) current = null;
                if (!ReferenceEquals(current, room))
                {
                    Silence();
                    room = current;
                    actors.Clear();
                    recovering = false;
                    muted.Clear();
                    speaking.Clear();
                    notice = null;
                    registered = false;
                    failures = 0;
                    nextAttempt = 0;
                }
                if (room && muted.Count > 0) muted.RemoveWhere(departed);
                if (Application.isBatchMode && !Probe) return;
                float now = Time.unscaledTime;
                if (now > noticeUntil) notice = null;
                if (busy || now < nextAttempt) return;
                if (!room)
                {
                    if (sdk != null && sdk.IsLoggedIn) _ = Connect(null, null, false);
                    return;
                }
                if (recovering) return;
                if (MissingConfiguration)
                {
                    if (Keyboard.current?.tKey.wasPressedThisFrame == true) Notify("此版本未配置联机语音");
                    return;
                }
                if (reset || sdk == null || !sdk.IsLoggedIn || !registered)
                {
                    _ = Connect(room, null, false);
                    return;
                }
                if (room.VoiceKey == null)
                {
                    if (now - registeredAt > 10)
                    {
                        Notify("服务器未提供语音");
                        registeredAt = float.PositiveInfinity;
                    }
                    return;
                }
                bool spatial = Spatial(room.Phase.Value, room.VersusPhase.Value == MatchPhase.Ended ||
                    Map.Match.Frozen || Hud.SpaceEnded);
                string channel = room.VoiceChannel(spatial);
                if (joined != channel || !sdk.ActiveChannels.ContainsKey(channel))
                {
                    _ = Connect(room, channel, spatial);
                    return;
                }
                var local = spatial ? Actor(room.LocalClientId) : null;
                if (spatial && !local) { Silence(); return; }
                if (spatial && now >= nextPosition)
                {
                    var listener = ListenerPose(local, Hud.World ? Hud.World.Camera : null);
                    sdk.Set3DPosition(listener.position, listener.position, listener.forward, listener.up, channel);
                    nextPosition = now + PositionInterval;
                }

                var selection = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
                bool editing = selection && selection.TryGetComponent<InputField>(out var field) && field.isFocused;
                bool held = Keyboard.current?.tKey.isPressed == true;
                bool mic = sdk.AvailableInputDevices.Count > 0 && Application.HasUserAuthorization(UserAuthorization.Microphone);
                if (!Probe && !mic && (held || Mode == VoiceMode.Open))
                {
#if UNITY_STANDALONE_OSX
                    if (!requestedMicrophone)
                    {
                        requestedMicrophone = true;
                        Application.RequestUserAuthorization(UserAuthorization.Microphone);
                    }
#endif
                    if (Keyboard.current?.tKey.wasPressedThisFrame == true) Notify("请检查麦克风和系统权限");
                }
                bool talk = !Probe && !paused && ShouldTalk(Mode, held, Application.isFocused, editing, mic);
                if (talk && sdk.IsInputDeviceMuted) sdk.UnmuteInputDevice();
                if (!talk && !sdk.IsInputDeviceMuted) sdk.MuteInputDevice();
                transmitting = talk && !sdk.IsInputDeviceMuted;
                bool quiet = paused || Probe || globalMute || Volume <= 0;
                outputLevel = NextLevel(outputLevel, Volume, quiet, Time.unscaledDeltaTime);
                int gain = Mathf.RoundToInt((outputLevel - 1) * 50);
                if (sdk.OutputDeviceVolume != gain) sdk.SetOutputDeviceVolume(gain);
                (previousLevels, speaking) = (speaking, previousLevels);
                speaking.Clear();
                foreach (var peer in sdk.ActiveChannels[channel])
                {
                    if (peer.IsSelf) continue;
                    ulong id = ulong.MaxValue;
                    foreach (var member in room.Members)
                        if (room.VoiceId(member.ClientId) == peer.PlayerId) { id = member.ClientId; break; }
                    bool block = id == ulong.MaxValue || muted.Contains(id);
                    if (block && !peer.IsMuted) peer.MutePlayerLocally();
                    if (!block && peer.IsMuted) peer.UnmutePlayerLocally();
                    if ((quiet && !Probe) || block || peer.IsMuted)
                    {
                        if (streams.TryGetValue(peer, out var mutedStream)) mutedStream?.Silence();
                        continue;
                    }
                    var other = Actor(id);
                    if (spatial) Spatialize(peer, local, other, now);
                    if (quiet || !peer.SpeechDetected) continue;
                    if (!other || (spatial && !InRange(true, local.ViewOrigin, other.ViewOrigin))) continue;
                    previousLevels.TryGetValue(id, out var meter);
                    meter.Update((float)peer.AudioEnergy, Time.unscaledDeltaTime);
                    speaking[id] = meter;
                }
                if (quiet && !sdk.IsOutputDeviceMuted) sdk.MuteOutputDevice();
                if (!quiet && sdk.IsOutputDeviceMuted) sdk.UnmuteOutputDevice();
            }
            catch (Exception error) { Failed(error); }
        }

        void Spatialize(VivoxParticipant peer, Movement listener, Movement speaker, float now)
        {
            if (retryTapAt.TryGetValue(peer, out float retry) && now < retry) return;
            if (!streams.TryGetValue(peer, out var stream) || !stream.Owns(peer.ParticipantTapAudioSource))
            {
                stream?.Silence();
                streams.Remove(peer);
                // One active voice channel. Exclude each tapped participant from the SDK mix.
                // If this device cannot supply a tap, retain Vivox's native positional mix.
                try
                {
                    var tap = peer.CreateVivoxParticipantTap("Remote voice", true);
                    if (!tap || !tap.TryGetComponent<VivoxParticipantTap>(out var input) || !input.IsRunning)
                        throw new InvalidOperationException("Participant audio unavailable");
                    streams[peer] = stream = new VoiceAcoustics(peer.ParticipantTapAudioSource);
                    retryTapAt.Remove(peer);
                }
                catch (Exception error)
                {
                    peer.DestroyVivoxParticipantTap();
                    if (!retryTapAt.ContainsKey(peer))
                        Debug.LogWarning("Using native Vivox audio: " + error.GetType().Name);
                    retryTapAt[peer] = now + 5;
                    return;
                }
            }
            if (!speaker) { stream.Silence(); return; }
            var rig = Hud.World ? Hud.World.Camera : null;
            var origin = listener.ViewOrigin;
            var camera = rig && rig.Output ? rig.Output.transform.position : origin;
            stream.Apply(origin, speaker.ViewOrigin, camera, Map.MapRules.Current.Space,
                outputLevel, now, Time.unscaledDeltaTime);
        }

        void RemoveStream(VivoxParticipant peer)
        {
            // Vivox owns and destroys the tap on departure, including out-of-range removal.
            if (streams.TryGetValue(peer, out var stream)) stream?.Silence();
            streams.Remove(peer);
            retryTapAt.Remove(peer);
        }

        async Task Connect(LobbyRoom target, string channel, bool spatial)
        {
            busy = true;
            try
            {
                Silence();
                streams.Clear();
                retryTapAt.Clear();
                joined = null;
                if (sdk != null && sdk.IsLoggedIn)
                {
                    if (!target || reset) await sdk.LogoutAsync();
                    else if (sdk.ActiveChannels.Count > 0)
                    {
                        await sdk.LeaveAllChannelsAsync();
                        if (stopped && sdk.IsLoggedIn) await sdk.LogoutAsync();
                    }
                }
                reset = false;
                if (!target || stopped || target != room || !target.IsSpawned) return;
                if (sdk == null || !sdk.IsLoggedIn)
                {
                    if (MissingDesktopSettings())
                    {
                        MissingConfiguration = true;
                        Notify("此版本未配置联机语音");
                        Debug.LogWarning("Voice unavailable. Configure Vivox server, domain and issuer before building.");
                        return;
                    }
                    await Session.Instance.Authenticate();
                    if (stopped || !target || target != room) return;
                    if (sdk == null)
                    {
                        var service = VivoxService.Instance;
                        await service.InitializeAsync();
                        if (stopped) return;
                        sdk = service;
                        sdk.ConnectionRecovering += Recovering;
                        sdk.ConnectionRecovered += Recovered;
                        sdk.ConnectionFailedToRecover += Lost;
                        sdk.ParticipantRemovedFromChannel += RemoveStream;
                    }
                    if (!target || target != room || !target.IsSpawned) return;
                    sdk.MuteInputDevice();
                    sdk.MuteOutputDevice();
                    await sdk.LoginAsync(new LoginOptions
                    {
                        ParticipantUpdateFrequency = ParticipantPropertyUpdateFrequency.TenPerSecond
                    });
                    if (stopped || !target || target != room)
                    {
                        await sdk.LogoutAsync();
                        return;
                    }
                }
                if (!registered)
                {
                    target.RegisterVoiceRpc(sdk.SignedInPlayerId);
                    registered = true;
                    registeredAt = Time.unscaledTime;
                    return;
                }
                if (channel == null) return;
                sdk.MuteInputDevice();
                sdk.MuteOutputDevice();
                if (spatial)
                    await sdk.JoinPositionalChannelAsync(channel, ChatCapability.AudioOnly,
                        new Channel3DProperties(Far, Near, 1f, AudioFadeModel.InverseByDistance));
                else await sdk.JoinGroupChannelAsync(channel, ChatCapability.AudioOnly);
                if (stopped || !target || target != room || !target.IsSpawned)
                {
                    await sdk.LogoutAsync();
                    return;
                }
                if (channel != target.VoiceChannel(spatial))
                {
                    await sdk.LeaveAllChannelsAsync();
                    if (stopped && sdk.IsLoggedIn) await sdk.LogoutAsync();
                    return;
                }
                joined = channel;
                nextPosition = 0;
                failures = 0;
                notice = null;
                if (sdk.AvailableInputDevices.Count == 0) Notify("没有可用的麦克风");
            }
            catch (Exception error) { Failed(error); }
            finally { busy = false; }
        }

        void Notify(string message)
        {
            notice = message;
            noticeUntil = Time.unscaledTime + 4;
        }

        void Recovering() { recovering = true; Silence(); Notify("语音正在重连"); }
        void Recovered() { recovering = false; nextPosition = 0; }
        void Lost() { recovering = false; reset = true; Silence(); }

        void Failed(Exception error)
        {
            Silence();
            reset = true;
            nextAttempt = Time.unscaledTime + Mathf.Min(60, 2 << Mathf.Min(5, failures++));
            if (failures == 1)
            {
                Notify("语音暂不可用，稍后自动重试");
                Debug.LogWarning("Voice connection failed: " + error.GetType().Name);
            }
        }

        internal void Pause(bool value)
        {
            paused = value;
            if (paused) Silence();
        }

        internal void Silence()
        {
            outputLevel = 0;
            transmitting = false;
            speaking.Clear();
            previousLevels.Clear();
            foreach (var stream in streams.Values) stream?.Silence();
            if (sdk == null) return;
            try
            {
                if (!sdk.IsInputDeviceMuted) sdk.MuteInputDevice();
            }
            catch (Exception error) { Debug.LogWarning("Voice input mute failed: " + error.GetType().Name); }
            try
            {
                if (!sdk.IsOutputDeviceMuted) sdk.MuteOutputDevice();
            }
            catch (Exception error) { Debug.LogWarning("Voice output mute failed: " + error.GetType().Name); }
        }

        internal void Stop()
        {
            stopped = true;
            Silence();
            if (sdk == null) return;
            sdk.ConnectionRecovering -= Recovering;
            sdk.ConnectionRecovered -= Recovered;
            sdk.ConnectionFailedToRecover -= Lost;
            sdk.ParticipantRemovedFromChannel -= RemoveStream;
            if (!busy && sdk.IsLoggedIn) _ = Connect(null, null, false);
        }
    }
}
