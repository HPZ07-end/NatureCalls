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
        readonly HashSet<ulong> speaking = new();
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
            foreach (var id in speaking)
            {
                var actor = Actor(id);
                if (!actor) continue;
                var point = camera.WorldToScreenPoint(actor.ViewOrigin + Vector3.up * .42f);
                if (point.z <= 0) continue;
                float x = point.x / scale, y = (Screen.height-point.y)/scale;
                theme.Box(new Rect(x-20,y-13,40,26));
                for (int i = -2; i <= 2; i++)
                {
                    float h = 9 + 5 * Mathf.Sin(Time.unscaledTime * 15 + i * 2);
                    GUI.DrawTexture(new Rect(x+5*i-1.5f,y-h/2,3,h),Texture2D.whiteTexture,
                        ScaleMode.StretchToFill,true,0,theme.Accent,0,1);
                }
            }
        }
    }
}
