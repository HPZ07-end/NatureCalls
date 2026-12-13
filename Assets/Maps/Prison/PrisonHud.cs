using UnityEngine.UI;
using NatureCalls.Core;
using NatureCalls.Map;
using NatureCalls.Network;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.UI
{
    public readonly struct PrisonModel
    {
        public readonly int Alert, Limit, Wall, WallGoal, Main, MainGoal, Stones, Capacity, Escaped, Players, Dirt, Dirty, Slot;
        public readonly float Remaining, Countdown, Bladder, Bowel, Composure;
        public readonly bool Calling, Spoon, Cart, Out;
        public readonly Escape Result;
        public PrisonModel(Prison map, Prison.Cell cell)
        {
            var s = map.State;
            var cfg = map.Config;
            var needs = cell.Player.GetComponent<PlayerNeeds>();
            Alert = s.Alert; Limit = cfg.Limit;
            Wall = cell.Wall.Progress.Hits; WallGoal = cfg.Wall;
            Main = map.Main.Progress.Hits; MainGoal = cfg.Main;
            Stones = cell.Pocket.Count; Capacity = cell.Body.Capacity;
            Escaped = map.Escaped; Players = map.Total;
            Dirt = s.Dirt; Dirty = cfg.Dirty;
            Slot = map.Slot(cell.Player)+1;
            Remaining = Mathf.Max(0,cfg.Duration-s.Elapsed);
            Calling = s.Calling;
            Countdown = s.Next + (Calling ? cfg.Grace : 0) - s.Elapsed;
            Bladder = needs.Bladder; Bowel = needs.Bowel; Composure = needs.Composure;
            Spoon = cell.Spoon; Cart = map.Driving(cell.Player); Out = cell.Escaped;
            Result = s.Result;
        }
    }

    public sealed class PrisonHud : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => Hud.Register<PrisonHud>("Prison HUD", r => r.Prison);
        public PrisonModel Model { get; private set; }
        bool ready;
        void Update()
        {
            var map = Prison.Current;
            if (!map || !Hud.World || !Hud.World.Camera) return;
            var cell = map.Find(Hud.World.Camera.Target);
            ready = cell != null;
            if (ready) Model = new PrisonModel(map,cell);
            if (ready) Render(Model);
            if (ready && map.Ended && UnityEngine.InputSystem.Keyboard.current?.enterKey.wasPressedThisFrame == true)
            {
                if (LobbyRoom.Current) LobbyRoom.Current.ReturnFromPrisonRpc();
                else Match.ReturnToDressingRoom();
            }
        }
        Text info, call, result;
        RectTransform bar;
        void Awake()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 80;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,720);
            RectTransform Rect(string label, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
            {
                var r = new GameObject(label,typeof(RectTransform)).GetComponent<RectTransform>();
                r.SetParent(parent,false);
                r.anchorMin = r.anchorMax = r.pivot = anchor;
                r.anchoredPosition = pos;
                r.sizeDelta = size;
                return r;
            }
            Text Panel(string title,Vector2 anchor,Vector2 offset,Vector2 size,int font)
            {
                var panel = Rect(title,transform,anchor,offset,size);
                panel.gameObject.AddComponent<Image>().color = new Color(.03f,.06f,.06f,.86f);
                var text = Rect("Text",panel,new Vector2(.5f,.5f),Vector2.zero,size-new Vector2(22,6)).gameObject.AddComponent<Text>();
                text.font = HandwritingFont.Shared;
                text.fontSize = font;
                text.alignment = TextAnchor.MiddleCenter;
                return text;
            }
            var top = new Vector2(0,1);
            info = Panel("Status",top,new Vector2(16,-16),new Vector2(378,148),17);
            call = Panel("Roll call",top,new Vector2(16,-174),new Vector2(378,40),19);
            result = Panel("Result",new Vector2(.5f,.5f),Vector2.zero,new Vector2(410,148),26);
            result.transform.parent.gameObject.SetActive(false);
            bar = Rect("Alert",transform,top,new Vector2(16,-164),new Vector2(378,6));
            bar.gameObject.AddComponent<Image>().color = new Color(1,.35f,.1f);
        }
        void Render(PrisonModel m)
        {
            info.text = $"警戒  {m.Alert}/{m.Limit}                剩余 {m.Remaining:0} 秒\n"+
                $"牢房 {m.Slot}-1    凿墙 {m.Wall}/{m.WallGoal}    主管 {m.Main}/{m.MainGoal}\n"+
                $"裤腿 {m.Stones}/{m.Capacity}    已逃出 {m.Escaped}/{m.Players}    拖把 {m.Dirt}/{m.Dirty}\n"+
                $"便意 {m.Bowel:0}     尿意 {m.Bladder:0}     镇定 {m.Composure:0}\n"+
                (m.Cart ? "推车中 · F 拖地 · E 倒水或放车" : m.Spoon ? "持勺 · E 海报 / 捡石 / 冲水 · 按住 F 凿或刷" : "面向床垫按 E 取勺 · 按住 F 刷洗");
            bar.localScale = new Vector3((float)m.Alert/m.Limit,1,1);
            call.color = m.Calling ? Color.yellow : Color.white;
            call.text = (m.Calling ? $"广播  回 {m.Slot} 号牢房黄线点名！" : "下次点名  ") + $"{m.Countdown:0} 秒";
            if (m.Result == Escape.Playing && !m.Out) return;
            result.transform.parent.gameObject.SetActive(true);
            var title = m.Result switch { Escape.Won => "全员逃出", Escape.Partial => "部分成功", Escape.Failed => "越狱失败", _ => "已逃出 · 等待队友" };
            result.text = $"{title}\n已逃出 {m.Escaped}/{m.Players}"+(m.Result == Escape.Playing ? "" : "\nEnter 返回准备房");
        }
    }
}
