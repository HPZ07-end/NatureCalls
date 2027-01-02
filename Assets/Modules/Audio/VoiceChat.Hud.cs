using System.Collections.Generic;
using NatureCalls.Network;
using NatureCalls.Player;
using NatureCalls.UI;
using UnityEngine;

namespace NatureCalls.Audio
{
    internal enum VoiceMode { PushToTalk, Open, Off }

    internal sealed partial class VoiceChat
    {
        const string VolumeKey = "NatureCalls.Audio.VoiceVolume";
        const string ModeKey = "NatureCalls.Audio.VoiceMode";
        internal float Volume = 1;
        internal VoiceMode Mode;
        internal string ModeLabel => Mode switch { VoiceMode.PushToTalk => "按住 T", VoiceMode.Open => "自由麦", _ => "关闭" };
        readonly HashSet<ulong> muted = new();
        // Keep only level samples for the five visible bars, never microphone audio.
        internal struct SpeechMeter
        {
            float level, one, two, three, four, sampleTime;
            public void Update(float energy, float delta)
            {
                float target = Mathf.Sqrt(Mathf.Clamp01(energy));
                float response = target > level ? 28 : 10;
                level = Mathf.Lerp(level, target, 1 - Mathf.Exp(-response * delta));
                sampleTime += delta;
                if (sampleTime < .07f) return;
                sampleTime %= .07f;
                four = three;
                three = two;
                two = one;
                one = level;
            }

            public float Bar(int index) => index switch
            {
                0 => four, 1 => three, 2 => two, 3 => one, _ => level
            };
        }
        Dictionary<ulong, SpeechMeter> speaking = new(3);
        Dictionary<ulong, SpeechMeter> previousLevels = new(3);
        internal bool Visible => room && (transmitting || speaking.Count > 0 || notice != null);
        internal void Load()
        {
            Volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1));
            Mode = (VoiceMode)Mathf.Clamp(PlayerPrefs.GetInt(ModeKey), 0, 2);
        }

        internal void Save()
        {
            PlayerPrefs.SetFloat(VolumeKey, Volume);
            PlayerPrefs.SetInt(ModeKey, (int)Mode);
        }

        internal string PeerLabel(ulong id) => room && room.TryGetMember(id, out var member)
            ? $"玩家 {member.Slot + 1}" : "队友";
        internal bool IsMuted(ulong id) => muted.Contains(id);
        internal void Toggle(ulong id) { if (!muted.Remove(id)) muted.Add(id); }

        internal void Draw(float scale, GUIStyle label, HudTheme theme)
        {
            if (!Visible) return;
            if (transmitting || notice != null)
            {
                float x = Screen.width / scale * .5f;
                string text = notice ?? (Mode == VoiceMode.Open ? "自由麦" : "通话中");
                float width = notice != null ? 290 : 114;
                var rect = new Rect(x-width/2, 12, width, 34);
                theme.Box(rect);
                label.normal.textColor = theme.Paper;
                if (notice == null)
                {
                    float left = rect.x + 22;
                    void Stroke(float dx, float dy, float w, float h, float r) =>
                        GUI.DrawTexture(new Rect(left+dx,rect.y+dy,w,h), Texture2D.whiteTexture,
                            ScaleMode.StretchToFill,true,0,theme.Accent,0,r);
                    Stroke(-4,6,8,13,4);
                    Stroke(-7,14,2,7,1);
                    Stroke(5,14,2,7,1);
                    Stroke(-6,20,12,2,1);
                    Stroke(-1,22,2,5,1);
                    Stroke(-5,26,10,2,1);
                    rect.x += 12;
                }
                GUI.Label(rect, text, label);
            }
            var camera = Hud.World && Hud.World.Camera ? Hud.World.Camera.Output : UnityEngine.Camera.main;
            if (!camera || speaking.Count == 0 || !room.IsSpawned) return;
            foreach (var pair in speaking)
            {
                var actor = Actor(pair.Key);
                if (!actor) continue;
                var point = camera.WorldToScreenPoint(actor.ViewOrigin + Vector3.up * .42f);
                if (point.z <= 0) continue;
                float x = point.x / scale, y = (Screen.height-point.y)/scale;
                theme.Box(new Rect(x-20,y-13,40,26));
                for (int i = -2; i <= 2; i++)
                {
                    float h = 4 + 14 * pair.Value.Bar(i + 2);
                    GUI.DrawTexture(new Rect(x+5*i-1.5f,y-h/2,3,h),Texture2D.whiteTexture,
                        ScaleMode.StretchToFill,true,0,theme.Accent,0,1);
                }
            }
        }
    }
}
