using NatureCalls.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace NatureCalls.Audio
{
    public sealed partial class GameAudio
    {
        LobbyView view;
        Button hover;
        bool panel;
        int row;
        GUIStyle label;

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
            if (Hud.ControlsOpen) { panel = false; return; }
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.f4Key.wasPressedThisFrame)
            {
                panel = !panel;
                Play(panel ? Sound.Click : Sound.Back);
            }
            if (!panel) return;
            if (keys.upArrowKey.wasPressedThisFrame) row = (row+2)%3;
            if (keys.downArrowKey.wasPressedThisFrame) row = (row+1)%3;
            int direction = (keys.rightArrowKey.wasPressedThisFrame ? 1 : 0) -
                (keys.leftArrowKey.wasPressedThisFrame ? 1 : 0);
            if (direction == 0) return;
            if (row == 0) Music = Mathf.Clamp01(Music + direction*.05f);
            else if (row == 1) Effects = Mathf.Clamp01(Effects + direction*.05f);
            else Muted = !Muted;
            SaveSettings();
            Play(Sound.Click);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || (!panel && !dressing) || Hud.ControlsOpen) return;
            var theme = HudTheme.Current;
            var matrix = GUI.matrix;
            float scale = Mathf.Clamp(Mathf.Min(Screen.width/1280f, Screen.height/720f), .5f, 2);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            label ??= new GUIStyle(GUI.skin.label) { font = HandwritingFont.Shared, fontSize = 18,
                alignment = TextAnchor.MiddleCenter };
            float x = Screen.width/scale - (panel ? 336 : 132);
            if (panel) theme.Frame(new Rect(x,18,316,210));
            else theme.Box(new Rect(x,18,112,36));
            label.normal.textColor = theme.Paper;
            GUI.Label(new Rect(x,18,panel ? 316 : 112,36), panel ? "乐池调音    ·    F4 收起" : "F4  声音",label);
            if (panel)
            {
                for (int i=0; i<3; i++)
                {
                    float y = 60+i*40;
                    label.normal.textColor = row == i ? theme.Accent : theme.Paper;
                    GUI.Label(new Rect(x+8,y,90,32), i==0 ? "配乐" : i==1 ? "音效" : "全局静音", label);
                    float value = i==0 ? Music : Effects;
                    if (i<2)
                        for (int k=0; k<20; k++)
                            GUI.DrawTexture(new Rect(x+104+k*7,y+8,5,16),Texture2D.whiteTexture,
                                ScaleMode.StretchToFill,true,0,k<Mathf.RoundToInt(value*20) ? label.normal.textColor :
                                Color.Lerp(theme.Ink,theme.Paper,.2f),0,2);
                    GUI.Label(new Rect(x+248,y,60,32), i==2 ? (Muted ? "开" : "关") :
                        Mathf.RoundToInt(value*100)+"%",label);
                }
                label.normal.textColor = theme.Paper;
                GUI.Label(new Rect(x,182,316,32),"上下键选择    ·    左右键调整",label);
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
