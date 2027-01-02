#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NatureCalls.Audio;
using NatureCalls.Map;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NatureCalls.Tests
{
    public sealed class GameAudioTests
    {
        [Test]
        public void OriginalBankHasRealSamplesAndWholeBars()
        {
            var bank = Resources.LoadAll<AudioClip>("Audio/Orchestra").ToDictionary(c => c.name);
            foreach (var sound in System.Enum.GetNames(typeof(Sound))) Assert.That(bank.ContainsKey(sound), sound);
            foreach (var clip in bank.Values)
            {
                Assert.AreEqual(AudioDataLoadState.Loaded, clip.loadState, clip.name);
                var samples = new float[clip.samples*clip.channels];
                Assert.IsTrue(clip.GetData(samples,0),clip.name);
                double energy = 0;
                float peak = 0;
                foreach (float value in samples)
                {
                    peak = Mathf.Max(peak,Mathf.Abs(value));
                    energy += value*value;
                }
                Assert.That(energy/samples.Length,Is.InRange(.0004,.03),clip.name);
                Assert.Less(peak,.9f,clip.name);
            }
            foreach (var name in new[]{"Menu","Room","Palace","Prison","Space","Sprint","Gold","Silver"})
            {
                var clip = bank[name];
                var data = new float[clip.samples];
                clip.GetData(data,0);
                Assert.Less(Mathf.Abs(data[0]-data[^1]),.04f,name);
                if (name is "Palace" or "Space" or "Prison")
                    Assert.AreEqual(bank["Sprint"].samples*6,clip.samples);
            }
            Assert.AreEqual("Gold",GameAudio.Medal(12,12));
            Assert.AreEqual("Silver",GameAudio.Medal(13,12));
        }

        static IEnumerator Load(string name)
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/"+name+".unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        static (Vector3 a, Vector3 b) Across(BoxCollider panel)
        {
            var size = Vector3.Scale(panel.size, panel.transform.lossyScale);
            Vector3 normal = Mathf.Abs(size.x) < Mathf.Abs(size.z) ? panel.transform.right : panel.transform.forward;
            Vector3 offset = normal * (Mathf.Min(Mathf.Abs(size.x), Mathf.Abs(size.z)) * .5f + .3f);
            return (panel.bounds.center - offset, panel.bounds.center + offset);
        }

        [UnityTest]
        public IEnumerator VoiceFiltersReduceBassAndTrebleOnTheAudioThread()
        {
            yield return Load("DressingRoom");
            var ear = Object.FindFirstObjectByType<AudioListener>().transform;
            var audio = GameAudio.Current;
            bool wasMuted = audio.Muted;
            var output = new GameObject("Voice filter measurement");
            int rate = AudioSettings.outputSampleRate;
            var clip = AudioClip.Create("Three test frequencies", rate, 1, rate, false);
            var samples = new float[rate];
            for (int i=0; i<rate; ++i)
            {
                float phase = 2 * Mathf.PI * i / rate;
                samples[i] = .008f * (Mathf.Sin(80*phase) + Mathf.Sin(1000*phase) + Mathf.Sin(7500*phase));
            }
            clip.SetData(samples, 0);
            var wall = new GameObject("Wall");
            try
            {
                // Isolate this source from the music and SFX in the scene.
                audio.Muted = true;
                var source = output.AddComponent<AudioSource>();
                source.priority = 1;
                var stream = new VoiceAcoustics(source);
                var from = Vector3.up * 600;
                void Apply(bool helmet, float time) =>
                    stream.Apply(from, from + Vector3.forward * 1.5f, ear.position + ear.forward * 1.5f - Vector3.forward * 1.5f, helmet, 1, time, .3f);
                Apply(false, 0);
                source.loop = true;
                source.clip = clip;
                source.Play();
                var block = new float[4096];
                float Level(int frequency)
                {
                    double a = 0, b = 0;
                    for (int i = 0; i < block.Length; ++i)
                    {
                        double phase = 2 * System.Math.PI * i * frequency / rate;
                        a += block[i] * System.Math.Sin(phase);
                        b += block[i] * System.Math.Cos(phase);
                    }
                    return (float)System.Math.Sqrt(a*a + b*b) / block.Length;
                }
                // Read the listener after the filters. Source data is pre-filter.
                AudioListener.GetOutputData(block, 0);
                yield return new WaitForSecondsRealtime(.45f);
                if (source.timeSamples == 0) Assert.Ignore("No active audio device for the DSP measurement.");
                AudioListener.GetOutputData(block, 0);
                float bass = Level(80), mid = Level(1000), high = Level(7500);
                Debug.Log($"VOICE_REFERENCE|bass={bass}|mid={mid}|high={high}|virtual={source.isVirtual}|cursor={source.timeSamples}");
                Assert.Greater(Mathf.Min(bass, mid, high), .0001f);
                Apply(true, 1);
                yield return new WaitForSecondsRealtime(.45f);
                AudioListener.GetOutputData(block, 0);
                float helmetBass = Level(80)/bass, helmetMid = Level(1000)/mid, helmetHigh = Level(7500)/high;
                wall.transform.position = from + Vector3.forward * .75f;
                wall.AddComponent<BoxCollider>().size = new Vector3(3,3,.1f);
                Physics.SyncTransforms();
                Apply(false, 2);
                yield return new WaitForSecondsRealtime(.45f);
                AudioListener.GetOutputData(block, 0);
                float wallHigh = Level(7500)/high;
                Debug.Log($"VOICE_FILTERS|80Hz={helmetBass:F3}|1000Hz={helmetMid:F3}|7500Hz={helmetHigh:F3}|wall7500Hz={wallHigh:F3}");
                Assert.Less(helmetBass, .55f);
                Assert.Greater(helmetMid, .65f);
                Assert.Less(helmetHigh, .65f);
                Assert.Less(wallHigh, .2f);
            }
            finally
            {
                audio.Muted = wasMuted;
                Object.Destroy(output);
                Object.Destroy(clip);
                Object.Destroy(wall);
            }
        }

        [UnityTest]
        public IEnumerator VoiceObstructionUsesMapWallsDoorsAndHatches()
        {
            foreach (string scene in new[]{"Palace", "Prison", "SpaceMapV2Prototype", "DressingRoom"})
            {
                yield return Load(scene);
                var output = new GameObject("Voice path test");
                var stream = new VoiceAcoustics(output.AddComponent<AudioSource>());
                Physics.SyncTransforms();
                if (scene == "Palace" || scene == "Prison")
                {
                    var walls = Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None)
                        .Where(c => c.enabled && !c.isTrigger && c.name == "Wall" && c.bounds.size.y > 1.5f).ToArray();
                    Assert.IsNotEmpty(walls, scene);
                    foreach (var wall in walls)
                    {
                        var path = Across(wall);
                        Assert.Greater(stream.Obstruction(path.a, path.b), .5f, scene + " wall " + wall.bounds);
                    }
                }
                if (scene == "Palace")
                {
                    var door = Object.FindObjectsByType<Facility.Door>(FindObjectsSortMode.None)
                        .First(d => d.Panel && !d.IsOpen);
                    door.Locked = false;
                    var path = Across(door.Panel);
                    Assert.Greater(stream.Obstruction(path.a, path.b), .4f);
                    door.SetOpen(true);
                    yield return new WaitForSeconds(.6f);
                    Assert.Zero(stream.Obstruction(path.a, path.b));
                }
                if (scene == "DressingRoom")
                {
                    var stall = Object.FindFirstObjectByType<Facility.StallDoor>();
                    Assert.IsTrue(stall);
                    stall.ApplySharedState(Facility.StallDoorState.Closed);
                    var path = Across(stall.DoorColliderPivot.GetComponent<BoxCollider>());
                    Assert.Greater(stream.Obstruction(path.a, path.b), .4f);
                    stall.ApplySharedState(Facility.StallDoorState.Open);
                    Assert.Zero(stream.Obstruction(path.a, path.b));
                }
                if (scene == "SpaceMapV2Prototype")
                {
                    var hatches = Object.FindObjectsByType<CabinDoorTransit>(FindObjectsSortMode.None);
                    Assert.IsNotEmpty(hatches);
                    foreach (var hatch in hatches)
                    {
                        var path = Across(hatch.Panel);
                        Assert.Greater(stream.Obstruction(path.a, path.b), .5f, hatch.name);
                    }
                }
                Object.Destroy(output);
            }
        }

        static IEnumerator AdjustPanel(GameAudio audio)
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var old = InputSystem.settings.updateMode;
            var focus = InputSystem.settings.backgroundBehavior;
            var editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
                InputSystem.settings.editorInputBehaviorInPlayMode =
                    InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                using var reader = new NatureCalls.Input.InputReader();
                reader.Enable();
                var system = UnityEngine.EventSystems.EventSystem.current;
                bool navigation = system.sendNavigationEvents;
                foreach (var key in new[]{Key.F4,Key.A,Key.D,Key.S,Key.W,Key.LeftArrow,Key.DownArrow,Key.RightArrow,Key.DownArrow,Key.RightArrow,
                    Key.DownArrow,Key.LeftArrow,Key.DownArrow,Key.RightArrow,Key.F4,Key.W})
                {
                    InputSystem.Update();
                    InputState.Change(keyboard,new KeyboardState(key));
                    keyboard.MakeCurrent();
                    yield return null;
                    Assert.AreEqual(GameAudio.PanelOpen ? false : navigation, system.sendNavigationEvents);
                    var move = reader.Read().Move;
                    if (GameAudio.PanelOpen)
                    {
                        Assert.AreEqual(Vector2.zero, move, key.ToString());
                        if (key == Key.A) Assert.AreEqual(.45f, audio.Music, .001f);
                        if (key == Key.D) Assert.AreEqual(.5f, audio.Music, .001f);
                    }
                    else if (key == Key.W) Assert.AreEqual(Vector2.up, move);
                    InputSystem.Update();
                    InputState.Change(keyboard,new KeyboardState());
                    yield return null;
                }
                audio.ReadSettings();
                Assert.AreEqual(.45f,audio.Music,.001f);
                Assert.AreEqual(.35f,audio.Effects,.001f);
                Assert.IsTrue(audio.Muted);
                Assert.AreEqual(.95f, audio.voice.Volume, .001f);
                Assert.AreEqual(VoiceMode.Open, audio.voice.Mode);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.updateMode = old;
                InputSystem.settings.backgroundBehavior = focus;
                InputSystem.settings.editorInputBehaviorInPlayMode = editor;
            }
        }

        [UnityTest]
        public IEnumerator AudioFollowsScenesClockAndSettings()
        {
            yield return Load("DressingRoom");
            var audio = GameAudio.Current;
            Assert.IsTrue(audio);
            bool music = PlayerPrefs.HasKey(GameAudio.MusicKey), effects = PlayerPrefs.HasKey(GameAudio.EffectsKey),
                mute = PlayerPrefs.HasKey(GameAudio.MuteKey);
            float bgm = audio.Music, sfx = audio.Effects;
            bool muted = audio.Muted;
            const string volumeKey = "NatureCalls.Audio.VoiceVolume", modeKey = "NatureCalls.Audio.VoiceMode";
            bool hadVolume = PlayerPrefs.HasKey(volumeKey), hadMode = PlayerPrefs.HasKey(modeKey);
            float voiceVolume = audio.voice.Volume;
            var voiceMode = audio.voice.Mode;
            try
            {
                Assert.AreEqual("Menu",audio.Track);
                audio.Music = .5f;
                audio.Effects = .3f;
                audio.Muted = false;
                audio.voice.Volume = 1;
                audio.voice.Mode = VoiceMode.PushToTalk;
                audio.SaveSettings();
                audio.Music = audio.Effects = 0;
                audio.Muted = true;
                audio.ReadSettings();
                Assert.IsFalse(audio.Muted);
                Assert.AreEqual(.5f,audio.Music);
                Assert.AreEqual(.3f,audio.Effects);
                yield return new WaitForSecondsRealtime(.8f);
                var sources = audio.GetComponentsInChildren<AudioSource>();
                Assert.AreEqual(13,sources.Length);
                var menu = sources.Single(s=>s.clip && s.clip.name=="Menu");
                Assert.IsTrue(menu.loop && menu.ignoreListenerVolume);
                Assert.Greater(menu.volume,0);
                Assert.AreEqual(.3f,AudioListener.volume,.001f);
                var samples = new float[2048];
                float peak = 0;
                audio.Effects = 0;
                yield return new WaitForSecondsRealtime(.2f);
                // The listener starts collecting on first request. Batch frame rate can
                // exceed the audio callback rate, so sample across an actual second.
                for (int block=0; block<20; block++)
                {
                    AudioListener.GetOutputData(samples,0);
                    foreach (float value in samples) peak = Mathf.Max(peak,Mathf.Abs(value));
                    yield return new WaitForSecondsRealtime(.05f);
                }
                Debug.Log($"ORCHESTRA_OUTPUT|peak={peak}|cursor={menu.timeSamples}|playing={menu.isPlaying}");
                Assert.Less(peak,1);
                if (menu.timeSamples > 0) Assert.Greater(peak,.0001f,"BGM must survive zero SFX gain");
                audio.Effects = .3f;
                yield return new WaitForSecondsRealtime(.15f);
                Assert.IsTrue(audio.Emit(Sound.Hover));
                Assert.IsFalse(audio.Emit(Sound.Hover));
                yield return AdjustPanel(audio);
                yield return new WaitForSecondsRealtime(.4f);
                Assert.IsFalse(audio.Emit(Sound.Click));
                Assert.Zero(AudioListener.volume);
                Assert.Zero(menu.volume);
                audio.Muted = false;
                var lobby = Object.FindFirstObjectByType<UI.ToiletLobby>();
                lobby.FocusCompartment();
                yield return null;
                yield return null;
                Assert.AreEqual("Room",audio.Track);
                yield return new WaitForSecondsRealtime(.6f);
                Assert.Zero(menu.volume);
                Assert.Greater(sources.Single(s=>s.clip && s.clip.name=="Room").volume,0);
                yield return Load("Palace");
                Assert.AreSame(audio,GameAudio.Current);
                Assert.AreEqual(.95f, audio.voice.Volume, .001f);
                Assert.AreEqual(VoiceMode.Open, audio.voice.Mode);
                Assert.AreEqual("Palace",audio.Track);
                yield return new WaitForSecondsRealtime(.9f);
                Assert.IsFalse(sources.Any(s=>s.volume>0 && s.clip && s.clip.name is "Menu" or "Room"));
                Assert.Greater(sources.Single(s=>s.clip && s.clip.name=="Palace").volume,0);
                var sprint = sources.Single(s=>s.name=="Sprint");
                Assert.Zero(sprint.volume);
                PalaceRound.Current.Advance(PalaceRound.Current.Remaining-8);
                yield return new WaitForSecondsRealtime(.5f);
                Assert.Greater(sprint.volume,0);
                Assert.IsTrue(sources.Any(s=>s.clip && s.clip.name=="Tick"));
                PalaceRound.Current.Advance(10);
                yield return null;
                yield return null;
                Assert.AreEqual("Gold",audio.Track);
                yield return Load("Prison");
                Assert.AreEqual("Prison",audio.Track);
                yield return Load("SpaceMapV2Prototype");
                Assert.AreEqual("Space",audio.Track);
                Assert.IsTrue(sources.Any(s => s.clip && s.clip.name == "StationHum"));
                Assert.IsFalse(sources.Any(s => s.isPlaying && s.clip && s.clip.name is "Menu" or "Room" or "Sprint"));
                Assert.AreEqual(1,Object.FindObjectsByType<GameAudio>(FindObjectsSortMode.None).Length);
            }
            finally
            {
                audio.Music = bgm;
                audio.Effects = sfx;
                audio.Muted = muted;
                audio.voice.Volume = voiceVolume;
                audio.voice.Mode = voiceMode;
                audio.SaveSettings();
                if (!hadVolume) PlayerPrefs.DeleteKey(volumeKey);
                if (!hadMode) PlayerPrefs.DeleteKey(modeKey);
                if (!music) PlayerPrefs.DeleteKey(GameAudio.MusicKey);
                if (!effects) PlayerPrefs.DeleteKey(GameAudio.EffectsKey);
                if (!mute) PlayerPrefs.DeleteKey(GameAudio.MuteKey);
                PlayerPrefs.Save();
                Match.End();
            }
        }
    }
}
#endif
