using NatureCalls.Archive;
using NatureCalls.Audio;
using NatureCalls.Network;
using NUnit.Framework;
using UnityEngine;

namespace NatureCalls.Tests
{
    public sealed class VoiceChatTests
    {
        [Test]
        public void WallSoftensVoiceAndOpeningRestoresItWithoutAJump()
        {
            var output = new GameObject("Voice test");
            var wall = new GameObject("Wall");
            try
            {
                var source = output.AddComponent<AudioSource>();
                var stream = new VoiceAcoustics(source);
                var low = output.GetComponent<AudioLowPassFilter>();
                var high = output.GetComponent<AudioHighPassFilter>();
                var ear = Vector3.up * 600;
                var speaker = ear + Vector3.forward * 4;
                var camera = ear + Vector3.left * 3;
                var shape = wall.AddComponent<BoxCollider>();
                shape.size = new Vector3(4, 3, .2f);
                wall.transform.position = (ear + speaker) / 2;
                Physics.SyncTransforms();
                stream.Apply(ear, speaker, camera, false, 1, 0, .2f);
                Assert.AreEqual(camera + Vector3.forward * 4, output.transform.position);
                Assert.AreEqual(1, source.spatialBlend);
                Assert.Zero(source.dopplerLevel);
                Assert.AreEqual(AudioRolloffMode.Logarithmic, source.rolloffMode);
                Assert.AreEqual(VoiceChat.Near, source.minDistance);
                Assert.AreEqual(VoiceChat.Far, source.maxDistance);
                Assert.IsTrue(source.ignoreListenerVolume);
                Assert.That(source.volume, Is.EqualTo(.32f).Within(.01f));
                Assert.That(low.cutoffFrequency, Is.EqualTo(950).Within(2));
                Assert.IsFalse(high.enabled);
                shape.isTrigger = true;
                stream.Apply(ear, speaker, camera, false, 1, .12f, .05f);
                Assert.That(source.volume, Is.InRange(.33f,.99f));
                stream.Apply(ear, speaker, camera, false, 1, .33f, .2f);
                Assert.AreEqual(1, source.volume);
                Assert.IsFalse(low.enabled);
                stream.Apply(ear, speaker, camera, true, .5f, .5f, .1f);
                Assert.IsTrue(high.enabled && low.enabled);
                Assert.AreEqual(260, high.cutoffFrequency, 1);
                Assert.AreEqual(3900, low.cutoffFrequency, 1);
                Assert.AreEqual(.5f, source.volume, .001f);
                stream.Apply(ear, ear + Vector3.up * 12, camera, true, 1, .6f, .1f);
                Assert.Zero(source.volume);
                stream.Apply(ear, speaker, camera, false, 1, .7f, .1f);
                Assert.IsFalse(high.enabled);
                stream.Silence();
                Assert.Zero(source.volume);
            }
            finally
            {
                Object.DestroyImmediate(wall);
                Object.DestroyImmediate(output);
            }
        }

        [Test]
        public void MeterTracksSpeechWithSeparateHistoryForEachSpeaker()
        {
            var loud = new VoiceChat.SpeechMeter();
            var soft = new VoiceChat.SpeechMeter();
            loud.Update(1, .08f);
            soft.Update(.04f, .08f);
            Assert.Greater(loud.Bar(4), soft.Bar(4));
            Assert.AreEqual(0, loud.Bar(0));
            float peak = loud.Bar(4);
            for (int i = 0; i < 3; i++) loud.Update(0, .08f);
            Assert.AreEqual(peak, loud.Bar(0));
            Assert.Less(loud.Bar(4), .1f);
            Assert.AreEqual(0, soft.Bar(0));
        }

        [Test]
        public void OutputFadesInButMuteIsImmediate()
        {
            float level = VoiceChat.NextLevel(0, 1, false, .075f);
            Assert.AreEqual(.5f, level, .001f);
            Assert.AreEqual(.7f, VoiceChat.NextLevel(level, .7f, false, .1f));
            Assert.AreEqual(0, VoiceChat.NextLevel(level, 1, true, 0));
            Assert.AreEqual(0, VoiceChat.NextLevel(level, 0, true, .001f));
        }

        [Test]
        public void VersionAloneDoesNotConfigureVoice()
        {
            const string keys = "\"com.unity.services.vivox.server\",\"com.unity.services.vivox.domain\"";
            Assert.IsFalse(VoiceChat.HasSettings("\"com.unity.services.vivox.version\""));
            Assert.IsFalse(VoiceChat.HasSettings(keys));
            const string prefix = "{\"Keys\":[" + keys + ",\"com.unity.services.vivox.issuer\"],\"Values\":[";
            const string values = "{\"m_Value\":\"s\"},{\"m_Value\":\"d\"}";
            Assert.IsFalse(VoiceChat.HasSettings(prefix + values + "]}"));
            Assert.IsFalse(VoiceChat.HasSettings(prefix + values + ",{\"m_Value\":\"  \"}]}"));
            Assert.IsTrue(VoiceChat.HasSettings(prefix + values + ",{\"m_Value\":\"i\"}]}"));
        }

        [Test]
        public void UnmuteBehindWallRescansImmediatelyAndFadesIndependently()
        {
            var output = new GameObject("Voice test");
            var wall = new GameObject("Wall");
            try
            {
                var source = output.AddComponent<AudioSource>();
                var stream = new VoiceAcoustics(source);
                var ear = Vector3.up * 650;
                var speaker = ear + Vector3.forward * 3;
                stream.Apply(ear, speaker, ear, false, 1, 0, .2f);
                Assert.AreEqual(1, source.volume);
                stream.Silence();
                Assert.Zero(source.volume);
                wall.transform.position = (ear + speaker) / 2;
                wall.AddComponent<BoxCollider>();
                Physics.SyncTransforms();
                stream.Apply(ear, speaker, ear, false, 1, .05f, .03f);
                Assert.IsTrue(output.GetComponent<AudioLowPassFilter>().enabled);
                Assert.AreEqual(.064f, source.volume, .002f);
                stream.Apply(ear, speaker, ear, false, 1, .2f, .15f);
                Assert.AreEqual(.32f, source.volume, .002f);
            }
            finally
            {
                Object.DestroyImmediate(wall);
                Object.DestroyImmediate(output);
            }
        }

        [Test]
        public void PushToTalkRequiresFocusAndADevice()
        {
            var mode = new VoiceChat().Mode;
            Assert.AreEqual(VoiceMode.PushToTalk, mode);
            Assert.IsTrue(VoiceChat.ShouldTalk(mode, true, true, false, true));
            Assert.IsFalse(VoiceChat.ShouldTalk(mode, false, true, false, true));
            Assert.IsTrue(VoiceChat.ShouldTalk(VoiceMode.Open, false, true, false, true));
            Assert.IsFalse(VoiceChat.ShouldTalk(VoiceMode.Off, true, true, false, true));
            foreach (var enabled in new[] { mode, VoiceMode.Open })
            {
                Assert.IsFalse(VoiceChat.ShouldTalk(enabled, true, false, false, true));
                Assert.IsFalse(VoiceChat.ShouldTalk(enabled, true, true, true, true));
                Assert.IsFalse(VoiceChat.ShouldTalk(enabled, true, true, false, false));
            }
        }

        [Test]
        public void OnlyWaitingAndSettlementUseGroupAudio()
        {
            Assert.IsFalse(VoiceChat.Spatial(LobbyPhase.Waiting, false));
            Assert.IsFalse(VoiceChat.Spatial(LobbyPhase.InGame, true));
            Assert.IsTrue(VoiceChat.Spatial(LobbyPhase.InGame, false));
            foreach (var phase in new[] { LobbyPhase.Meeting, LobbyPhase.MapDoorUnlocked,
                LobbyPhase.MapSelected, LobbyPhase.Departing })
                Assert.IsTrue(VoiceChat.Spatial(phase, true), phase.ToString());
        }

        [Test]
        public void IndicatorsRespectVerticalDistanceAndTheExactCutoff()
        {
            Assert.AreEqual(2, VoiceChat.Near);
            Assert.AreEqual(12, VoiceChat.Far);
            Assert.AreEqual(.25f, VoiceChat.PositionInterval);
            Assert.IsTrue(VoiceChat.InRange(true, Vector3.zero, Vector3.up * 11.99f));
            Assert.IsFalse(VoiceChat.InRange(true, Vector3.zero, Vector3.up * 12));
            Assert.IsFalse(VoiceChat.InRange(true, Vector3.zero, new Vector3(8,8,8)));
            Assert.IsTrue(VoiceChat.InRange(false, Vector3.zero, Vector3.forward * 100));
        }

        [Test]
        public void MuteAppliesOnlyToSelectedPeer()
        {
            var voice = new VoiceChat();
            voice.Toggle(8);
            Assert.IsTrue(voice.IsMuted(8));
            Assert.IsFalse(voice.IsMuted(9));
            voice.Toggle(8);
            Assert.IsFalse(voice.IsMuted(8));
        }

        [Test]
        public void AnnalsDescribeTheActualControls()
        {
            var entry = ArchiveCatalog.Find("voice");
            Assert.AreEqual("操作指南", entry.Section);
            Assert.IsFalse(entry.collectible);
            foreach (var term in new[] { "按住 T", "F4", "两米", "十二米", "自由麦", "静音", "离线", "转动视角", "声波", "隔墙", "隔间", "舱门", "头盔" })
                StringAssert.Contains(term, entry.body);
        }
    }
}
