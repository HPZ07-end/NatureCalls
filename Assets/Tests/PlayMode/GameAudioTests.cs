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
                foreach (var key in new[]{Key.F4,Key.LeftArrow,Key.DownArrow,Key.RightArrow,Key.DownArrow,Key.RightArrow,
                    Key.DownArrow,Key.LeftArrow,Key.DownArrow,Key.RightArrow,Key.F4})
                {
                    InputSystem.Update();
                    InputState.Change(keyboard,new KeyboardState(key));
                    keyboard.MakeCurrent();
                    yield return null;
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
