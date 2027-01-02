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
            Assert.IsTrue(VoiceChat.HasSettings(keys + ",\"com.unity.services.vivox.issuer\""));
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
            foreach (var term in new[] { "按住 T", "F4", "两米", "十二米", "自由麦", "静音", "离线", "转动视角", "声波" })
                StringAssert.Contains(term, entry.body);
        }
    }
}
