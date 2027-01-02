using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NatureCalls.Audio
{
    // Each name is also the file name under Resources/Audio/Orchestra.
    internal enum Sound
    {
        Cabinet, Flush, Pickup, Door, Release, Throw, Feedback,
        Hover, Click, Back, Confirm, Join, Leave, Ready, Start, Tick, Step, Tumble,
        Charge, Bullseye, Miss, Wipe, Scrub, Splash, Alarm, Task, Royal, Chip, Rubble, Dose, Switch, Jam, Ripple,
        Bell, Rumble, Spray
    }

    // Music bypasses listener gain so existing map sources automatically belong to SFX.
    public sealed partial class GameAudio : MonoBehaviour
    {
        const string Folder = "Audio/Orchestra/";
        const float Range = 14;
        internal static GameAudio Current { get; private set; }
        internal const string MusicKey = "NatureCalls.Audio.Music", EffectsKey = "NatureCalls.Audio.Effects",
            MuteKey = "NatureCalls.Audio.Muted";
        internal float Music, Effects;
        internal bool Muted;
        internal string Track { get; private set; }
        readonly System.Random variation = new();
        readonly Dictionary<string, AudioClip> bank = new();
        readonly AudioSource[] voices = new AudioSource[10];
        readonly AudioSource[] players = new AudioSource[2];
        readonly float[] cooldown = new float[System.Enum.GetValues(typeof(Sound)).Length];
        readonly AudioClip[] cues = new AudioClip[System.Enum.GetValues(typeof(Sound)).Length];
        AudioSource sprint;
        int active;
        float listenerBefore, duckUntil, intensity, mix, nextRoyal;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Core.RuntimeMode.Dedicated && !Current)
                new GameObject("NatureCalls Orchestra").AddComponent<GameAudio>();
        }

        AudioSource Source(string label, bool music)
        {
            var node = new GameObject(label);
            node.transform.SetParent(transform, false);
            var source = node.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = source.ignoreListenerVolume = music;
            source.volume = 0;
            source.priority = music ? 16 : 100;
            source.dopplerLevel = 0;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2;
            source.maxDistance = Range;
            return source;
        }

        void Awake()
        {
            Current = this;
            DontDestroyOnLoad(gameObject);
            listenerBefore = AudioListener.volume;
            ReadSettings();
            AudioListener.volume = Muted ? 0 : Effects;
            foreach (var clip in Resources.LoadAll<AudioClip>(Folder.TrimEnd('/')))
                bank[clip.name] = clip;
            foreach (Sound sound in System.Enum.GetValues(typeof(Sound)))
                cues[(int)sound] = Get(sound.ToString());
            for (int i=0; i<voices.Length; i++) voices[i] = Source("Cue " + i, false);
            players[0] = Source("Music A", true);
            players[1] = Source("Music B", true);
            sprint = Source("Sprint", true);
            sprint.clip = Get("Sprint");
            SceneManager.activeSceneChanged += SceneChanged;
            SceneChanged(default, SceneManager.GetActiveScene());
            Player.BodyEvents.Splashed += Splash;
            Player.BodyEvents.Knocked += Knock;
        }

        AudioClip Get(string key)
        {
            if (bank.TryGetValue(key, out var clip)) return clip;
            Debug.LogError("Missing audio " + Folder + key);
            return null;
        }

        void OnDestroy()
        {
            if (Current != this) return;
            voice.Stop();
            Bind(null);
            SceneManager.activeSceneChanged -= SceneChanged;
            Player.BodyEvents.Splashed -= Splash;
            Player.BodyEvents.Knocked -= Knock;
            AudioListener.volume = listenerBefore;
            Current = null;
        }

        internal void ReadSettings()
        {
            Music = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, .65f));
            Effects = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, .8f));
            Muted = PlayerPrefs.GetInt(MuteKey) != 0;
            voice.Load();
        }

        internal void SaveSettings()
        {
            PlayerPrefs.SetFloat(MusicKey, Music);
            PlayerPrefs.SetFloat(EffectsKey, Effects);
            PlayerPrefs.SetInt(MuteKey, Muted ? 1 : 0);
            voice.Save();
            PlayerPrefs.Save();
        }

        // Match tracks share the tempo and length that the Sprint drums are synchronised to.
        static bool HasSprint(string track) => track is "Palace" or "Prison";

        internal void Change(string next)
        {
            if (next == Track) return;
            if (next == "Space")
            {
                foreach (var source in players) source.Stop();
                sprint.Stop();
                sprint.volume = 0;
            }
            Track = next;
            active ^= 1;
            var deck = players[active];
            deck.Stop();
            deck.volume = 0;
            intensity = 0;
            deck.clip = next == "Space" ? Resources.Load<AudioClip>("Audio/Space/Ambient/StationHum") : next == null ? null : Get(next);
            if (!deck.clip) return;
            double downbeat = AudioSettings.dspTime + .08;
            deck.PlayScheduled(downbeat);
            if (HasSprint(next) && sprint.clip)
            {
                sprint.Stop();
                sprint.volume = 0;
                sprint.PlayScheduled(downbeat);
            }
        }

        void Mix()
        {
            float dt = Mathf.Min(.1f,Time.unscaledDeltaTime);
            AudioListener.volume = Mathf.MoveTowards(AudioListener.volume, Muted ? 0 : Effects, dt*12);
            mix = Mathf.MoveTowards(mix, Muted ? 0 : Music, dt*10);
            float duck = Time.unscaledTime < duckUntil ? .09f : 1;
            for (int i=0; i<2; i++)
            {
                var deck = players[i];
                float target = i == active && Track != null ? .32f * mix * duck : 0;
                float rate = Muted || Music == 0 || duck < 1 ? 4 : .36f;
                deck.volume = Mathf.MoveTowards(deck.volume, target, dt*rate);
                if (i != active && deck.volume == 0 && deck.isPlaying) deck.Stop();
            }
            sprint.volume = Mathf.MoveTowards(sprint.volume, .24f * mix * duck * intensity, dt*(Muted ? 4 : .6f));
            if (sprint.volume == 0 && sprint.isPlaying && !HasSprint(Track))
                sprint.Stop();
        }

        // Important cues may use every voice and keep a fixed pitch.
        static bool Important(Sound sound) =>
            sound is Sound.Start or Sound.Tick or Sound.Miss or Sound.Bullseye or Sound.Alarm or Sound.Bell;

        static (float gap, float gain) Shape(Sound sound) => sound switch
        {
            Sound.Flush => (1.3f, .32f),
            Sound.Splash => (.35f, .32f),
            Sound.Hover => (.105f, .11f),
            Sound.Step => (.075f, .14f),
            Sound.Ripple => (.3f, .3f),
            Sound.Rubble => (.115f, .14f),
            Sound.Wipe or Sound.Scrub => (.115f, .19f),
            Sound.Alarm => (4, .49f),
            Sound.Bell => (2, .6f),
            Sound.Rumble => (.5f, .5f),
            Sound.Spray => (.2f, .3f),
            Sound.Tick => (.45f, .49f),
            Sound.Start or Sound.Miss or Sound.Bullseye => (.115f, .49f),
            _ => (.115f, .32f)
        };

        internal static void Play(Sound sound, Vector3? position = null, float pitch = 1)
        {
            if (Current) Current.Emit(sound, position, pitch);
        }

        internal bool Emit(Sound sound, Vector3? position = null, float pitch = 1)
        {
            int id = (int)sound;
            float now = Time.unscaledTime;
            if (Muted || Effects <= 0 || !cues[id] || now < cooldown[id]) return false;
            if (position.HasValue && local && (local.transform.position-position.Value).sqrMagnitude > Range*Range) return false;
            bool important = Important(sound);
            int limit = important ? voices.Length : voices.Length-2;
            AudioSource free = null;
            int same = 0;
            for (int i=0; i<limit; i++)
            {
                var voice = voices[i];
                if (!voice.isPlaying) free ??= voice;
                else if (voice.clip == cues[id]) same++;
            }
            if (!free || same >= 2) return false;
            var (gap, gain) = Shape(sound);
            cooldown[id] = now + gap;
            free.transform.position = position ?? Vector3.zero;
            free.spatialBlend = position.HasValue ? 1 : 0;
            free.clip = cues[id];
            free.pitch = pitch * (important ? 1 : .963f + (float)variation.NextDouble()*.074f);
            free.volume = gain;
            free.Play();
            if (sound == Sound.Miss) duckUntil = now+.54f;
            if (sound == Sound.Flush && now >= nextRoyal && variation.Next(24)==0)
            {
                nextRoyal = now + 90;
                Emit(Sound.Royal, position);
            }
            return true;
        }
    }
}
