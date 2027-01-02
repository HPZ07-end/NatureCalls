using NatureCalls.UI;
using NatureCalls.Network;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace NatureCalls.Audio
{
    [DefaultExecutionOrder(-30)] // Route F4 before PlayerInput and EventSystem read this frame.
    public sealed partial class GameAudio
    {
        LobbyView view;
        Button hover;
        bool panel;
        internal static bool PanelOpen => Current && Current.panel;
        EventSystem navigation;

        void SetPanel(bool open)
        {
            panel = open;
            var system = open ? EventSystem.current : null;
            if (navigation == system) return;
            if (navigation) navigation.sendNavigationEvents = true;
            navigation = null;
            if (system && system.sendNavigationEvents)
            {
                navigation = system;
                system.sendNavigationEvents = false;
            }
        }

        void OnDisable() => SetPanel(false);

        int row;
        GUIStyle label;
        internal readonly VoiceChat voice = new();
        readonly ulong[] peers = new ulong[3];
        int rows = 5;

        void UpdateVoice()
        {
            voice.Tick(Muted);
            var room = LobbyRoom.Current;
            rows = 5;
            if (room && room.IsSpawned && room.IsClient)
                foreach (var member in room.Members)
                    if (member.ClientId != room.LocalClientId && rows < 8) peers[rows++ - 5] = member.ClientId;
            row = Mathf.Min(row, rows - 1);
        }

        void OnApplicationFocus(bool focused) { if (!focused) voice.Silence(); }
        void OnApplicationPause(bool paused) => voice.Pause(paused);

        void Buttons()
        {
            var system = EventSystem.current;
            if (!system || system.currentInputModule is not InputSystemUIInputModule module) return;
            var pointer = Pointer.current;
            var hit = pointer == null ? null : module.GetLastRaycastResult(pointer.deviceId).gameObject;
            var button = hit ? hit.GetComponentInParent<Button>() : null;
            if (button && !button.IsInteractable()) button = null;
            if (hover != button)
            {
                hover = button;
                if (hover) Play(Sound.Hover);
            }
            if (hover && pointer.press.wasPressedThisFrame) Wire(hover);
            if (system.currentSelectedGameObject && system.currentSelectedGameObject.TryGetComponent<Button>(out var selected))
                Wire(selected);
        }

        internal void Wire(Button button)
        {
            if (button.TryGetComponent<ButtonSound>(out _)) return;
            var cue = Sound.Click;
            if (view)
            {
                if (button == view.MapBack || button == view.LeaveButton || button == view.CloseButton ||
                    button == view.OutfitCancel) cue = Sound.Back;
                else if (button == view.OutfitConfirm || button == view.PrimaryButton || button == view.StartButton ||
                    button == view.JoinButton || button == view.CreateButton || button == view.OfflineButton)
                    cue = Sound.Confirm;
            }
            button.gameObject.AddComponent<ButtonSound>().Connect(button, cue);
        }

        // Never take the cursor or stop a network round. Works while the mouse is locked.
        void Update()
        {
            if (Hud.ControlsOpen || Archive.TutorialJourney.Playing) { SetPanel(false); return; }
            var keys = Keyboard.current;
            if (keys == null) { SetPanel(false); return; }
            bool toggle = keys.f4Key.wasPressedThisFrame;
            SetPanel(toggle ? !panel : panel);
            if (toggle) Play(panel ? Sound.Click : Sound.Back);
            if (!panel) return;
            if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) row = (row+rows-1)%rows;
            if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) row = (row+1)%rows;
            int direction = (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame ? 1 : 0) -
                (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame ? 1 : 0);
            if (direction == 0) return;
            if (row == 0) Music = Mathf.Clamp01(Music + direction*.05f);
            else if (row == 1) Effects = Mathf.Clamp01(Effects + direction*.05f);
            else if (row == 2) Muted = !Muted;
            else if (row == 3) voice.Volume = Mathf.Clamp01(voice.Volume + direction*.05f);
            else if (row == 4) voice.Mode = (VoiceMode)(((int)voice.Mode + direction + 3) % 3);
            else voice.Toggle(peers[row-5]);
            SaveSettings();
            Play(Sound.Click);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || (!panel && !dressing && !voice.Visible) || Hud.ControlsOpen) return;
            var theme = HudTheme.Current;
            var matrix = GUI.matrix;
            float scale = Mathf.Clamp(Mathf.Min(Screen.width/1280f, Screen.height/720f), .5f, 2);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            label ??= new GUIStyle(GUI.skin.label) { font = HandwritingFont.Shared, fontSize = 18,
                alignment = TextAnchor.MiddleCenter };
            voice.Draw(scale, label, theme);
            if (!panel && !dressing) { GUI.matrix = matrix; return; }
            float x = Screen.width/scale - (panel ? 336 : 132);
            if (panel) theme.Frame(new Rect(x,18,316,90+40*rows));
            else theme.Box(new Rect(x,18,112,36));
            label.normal.textColor = theme.Paper;
            GUI.Label(new Rect(x,18,panel ? 316 : 112,36), panel ? "乐池调音    ·    F4 收起" : "F4  声音",label);
            if (panel)
            {
                for (int i=0; i<rows; i++)
                {
                    float y = 60+i*40;
                    label.normal.textColor = row == i ? theme.Accent : theme.Paper;
                    string name = i switch { 0=>"配乐", 1=>"音效", 2=>"全局静音", 3=>"语音", 4=>"麦克风",
                        _=>voice.PeerLabel(peers[i-5]) };
                    GUI.Label(new Rect(x+8,y,90,32), name, label);
                    float value = i==0 ? Music : i==1 ? Effects : voice.Volume;
                    if (i<2 || i==3)
                        for (int k=0; k<20; k++)
                            GUI.DrawTexture(new Rect(x+104+k*7,y+8,5,16),Texture2D.whiteTexture,
                                ScaleMode.StretchToFill,true,0,k<Mathf.RoundToInt(value*20) ? label.normal.textColor :
                                Color.Lerp(theme.Ink,theme.Paper,.2f),0,2);
                    string setting = i switch { 2=>Muted ? "开" : "关", 4=>voice.ModeLabel,
                        >=5=>voice.IsMuted(peers[i-5]) ? "已静音" : "接收", _=>Mathf.RoundToInt(value*100)+"%" };
                    GUI.Label(new Rect(x+(i>=4 ? 128 : 248),y,i>=4 ? 180 : 60,32), setting,label);
                }
                label.normal.textColor = theme.Paper;
                GUI.Label(new Rect(x,60+40*rows,316,32),"上下或 W/S 选项 · 左右或 A/D 调整",label);
            }
            GUI.matrix = matrix;
        }
    }

    sealed class ButtonSound : MonoBehaviour
    {
        Sound cue;
        internal void Connect(Button button, Sound sound)
        {
            cue = sound;
            button.onClick.AddListener(Click);
        }
        // Lettering on the toilet water is pressed through the water, so it splashes instead of chiming.
        // The ripple of the same click may already have played; its cooldown keeps the two as one.
        void Click()
        {
            var lettering = GetComponentInChildren<UnderwaterText>(true);
            GameAudio.Play(lettering && lettering.enabled ? Sound.Ripple : cue);
        }
    }
}
