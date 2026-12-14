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

    // Prison owns the top of the screen and the result card; the shared VersusHud keeps the gut, bladder,
    // composure gauges and edge signals bottom-left. Layout follows VersusHud's 1920x1080 reference.
    public sealed class PrisonHud : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => Hud.Register<PrisonHud>("Prison HUD", r => r.Prison);
        public PrisonModel Model { get; private set; }

        static readonly Color Ink = new(.04f,.07f,.065f,.88f);
        static readonly Color Paper = new(.95f,.96f,.90f);
        static readonly Color Jumpsuit = new(.93f,.47f,.16f);
        static readonly Color Calm = new(.42f,.70f,.45f);
        static readonly Color Warn = new(.95f,.72f,.20f);
        static readonly Color Danger = new(.88f,.16f,.12f);
        static readonly Color Hazard = new(.98f,.82f,.12f);
        static readonly Color Empty = new(1,1,1,.14f);
        static readonly Color Stone = new(.66f,.62f,.55f);
        static readonly Color Sludge = new(.42f,.33f,.16f);

        Font font;
        Image alertBack, alertFill, bannerBack, cardBack;
        RectTransform alertFillRect, wallRect, mainRect;
        Text alertLabel, callLabel, bannerLabel, clockLabel, escapedLabel, badgeLabel, wallLabel, mainLabel, pocketLabel, mopLabel, hintLabel, cardTitle, cardBody;
        readonly Image[] pocketPips = new Image[5];
        readonly Image[] mopPips = new Image[8];
        GameObject banner, mopRow, card;
        float shownAlert;

        void Update()
        {
            var map = Prison.Current;
            if (!map || !Hud.World || !Hud.World.Camera) return;
            var cell = map.Find(Hud.World.Camera.Target);
            if (cell == null) return;
            Model = new PrisonModel(map,cell);
            Render(Model);
            if (map.Ended && UnityEngine.InputSystem.Keyboard.current?.enterKey.wasPressedThisFrame == true)
            {
                if (LobbyRoom.Current) LobbyRoom.Current.ReturnFromPrisonRpc();
                else Match.ReturnToDressingRoom();
            }
        }

        // ---------- building ----------

        RectTransform Rect(string label, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var r = new GameObject(label,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent,false);
            r.anchorMin = r.anchorMax = anchor; r.pivot = pivot;
            r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }
        Image Fill(RectTransform r, Color c)
        {
            var image = r.gameObject.AddComponent<Image>();
            image.color = c; image.raycastTarget = false;
            return image;
        }
        Text Label(RectTransform r, int size, Color c, TextAnchor anchor, FontStyle style = FontStyle.Bold)
        {
            var t = r.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.color = c; t.alignment = anchor; t.fontStyle = style; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var o = r.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0,0,0,.75f); o.effectDistance = new Vector2(2,-2);
            return t;
        }
        // A left-anchored bar whose fill is scaled on x, so no sprite is needed.
        Image Bar(RectTransform parent, Vector2 pos, Vector2 size, Color fill, out RectTransform fillRect)
        {
            var back = Rect("Track",parent,new Vector2(0,1),new Vector2(0,1),pos,size);
            Fill(back,Empty);
            fillRect = Rect("Fill",back,new Vector2(0,.5f),new Vector2(0,.5f),Vector2.zero,size);
            fillRect.localScale = new Vector3(0,1,1);
            return Fill(fillRect,fill);
        }
        void Pips(RectTransform parent, Image[] pips, Vector2 pos, float size, float gap)
        {
            for (var i = 0; i < pips.Length; i++)
                pips[i] = Fill(Rect("Pip "+i,parent,new Vector2(0,1),new Vector2(0,1),pos+new Vector2(i*(size+gap),0),new Vector2(size,size)),Empty);
        }

        void Awake()
        {
            font = HandwritingFont.Shared;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 80;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080);
            scaler.matchWidthOrHeight = .5f;
            var root = (RectTransform)transform;
            var top = new Vector2(.5f,1);

            // Alert: the team's shared fate, top centre where VersusHud puts tidiness.
            var alert = Rect("Alert",root,top,top,new Vector2(0,-22),new Vector2(660,50));
            alertBack = Fill(alert,Ink);
            var inner = Rect("Inner",alert,new Vector2(0,.5f),new Vector2(0,.5f),new Vector2(6,0),new Vector2(648,38));
            Fill(inner,Empty);
            alertFillRect = Rect("Fill",inner,new Vector2(0,.5f),new Vector2(0,.5f),Vector2.zero,new Vector2(648,38));
            alertFill = Fill(alertFillRect,Calm);
            alertFillRect.localScale = new Vector3(0,1,1);
            alertLabel = Label(Rect("Label",alert,new Vector2(.5f,.5f),new Vector2(.5f,.5f),Vector2.zero,new Vector2(640,40)),26,Paper,TextAnchor.MiddleCenter);
            callLabel = Label(Rect("Next roll call",root,top,top,new Vector2(0,-78),new Vector2(660,34)),24,Paper,TextAnchor.MiddleCenter,FontStyle.Normal);

            // Roll call banner: hazard yellow, impossible to miss mid-poop.
            var b = Rect("Roll call",root,top,top,new Vector2(0,-122),new Vector2(980,96));
            bannerBack = Fill(b,Hazard);
            bannerLabel = Label(Rect("Text",b,new Vector2(.5f,.5f),new Vector2(.5f,.5f),Vector2.zero,new Vector2(960,90)),46,new Color(.08f,.07f,.05f),TextAnchor.MiddleCenter);
            bannerLabel.GetComponent<Outline>().effectColor = new Color(1,1,1,.25f);
            banner = b.gameObject;
            banner.SetActive(false);

            // Clock and prisoner badge, top right.
            var right = new Vector2(1,1);
            clockLabel = Label(Rect("Clock",root,right,right,new Vector2(-28,-14),new Vector2(260,60)),48,Paper,TextAnchor.MiddleRight);
            escapedLabel = Label(Rect("Escaped",root,right,right,new Vector2(-28,-74),new Vector2(260,30)),24,Paper,TextAnchor.MiddleRight,FontStyle.Normal);
            var badge = Rect("Badge",root,right,right,new Vector2(-28,-112),new Vector2(170,46));
            Fill(badge,Jumpsuit);
            badgeLabel = Label(Rect("Text",badge,new Vector2(.5f,.5f),new Vector2(.5f,.5f),Vector2.zero,new Vector2(170,46)),26,new Color(.1f,.06f,.03f),TextAnchor.MiddleCenter);
            badgeLabel.GetComponent<Outline>().effectColor = new Color(1,1,1,.2f);

            // Escape progress, bottom right.
            var corner = new Vector2(1,0);
            var panel = Rect("Escape",root,corner,corner,new Vector2(-24,24),new Vector2(400,238));
            Fill(panel,Ink);
            Label(Rect("Title",panel,new Vector2(0,1),new Vector2(0,1),new Vector2(18,-10),new Vector2(360,30)),22,Jumpsuit,TextAnchor.MiddleLeft).text = "越狱进度";
            wallLabel = Label(Rect("Wall",panel,new Vector2(0,1),new Vector2(0,1),new Vector2(18,-46),new Vector2(364,28)),22,Paper,TextAnchor.MiddleLeft,FontStyle.Normal);
            Bar(panel,new Vector2(18,-76),new Vector2(364,12),Stone,out wallRect);
            mainLabel = Label(Rect("Main",panel,new Vector2(0,1),new Vector2(0,1),new Vector2(18,-96),new Vector2(364,28)),22,Paper,TextAnchor.MiddleLeft,FontStyle.Normal);
            Bar(panel,new Vector2(18,-126),new Vector2(364,12),Sludge,out mainRect);
            pocketLabel = Label(Rect("Pocket",panel,new Vector2(0,1),new Vector2(0,1),new Vector2(18,-148),new Vector2(120,30)),22,Paper,TextAnchor.MiddleLeft,FontStyle.Normal);
            Pips(panel,pocketPips,new Vector2(140,-152),22,8);
            var mop = Rect("Mop",panel,new Vector2(0,1),new Vector2(0,1),new Vector2(0,-190),new Vector2(400,40));
            mopLabel = Label(Rect("Label",mop,new Vector2(0,1),new Vector2(0,1),new Vector2(18,0),new Vector2(120,30)),22,Paper,TextAnchor.MiddleLeft,FontStyle.Normal);
            Pips(mop,mopPips,new Vector2(140,-4),22,6);
            mopRow = mop.gameObject;

            // Context controls, bottom centre.
            var hint = Rect("Hint",root,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(0,26),new Vector2(760,44));
            Fill(hint,new Color(0,0,0,.55f));
            hintLabel = Label(Rect("Text",hint,new Vector2(.5f,.5f),new Vector2(.5f,.5f),Vector2.zero,new Vector2(740,40)),22,Paper,TextAnchor.MiddleCenter,FontStyle.Normal);

            // Result card.
            var c = Rect("Result",root,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(0,40),new Vector2(860,380));
            cardBack = Fill(c,Ink);
            cardTitle = Label(Rect("Title",c,new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(0,-30),new Vector2(820,100)),76,Paper,TextAnchor.MiddleCenter);
            cardBody = Label(Rect("Body",c,new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(0,-150),new Vector2(780,200)),32,Paper,TextAnchor.UpperCenter,FontStyle.Normal);
            card = c.gameObject;
            card.SetActive(false);
        }

        // ---------- rendering ----------

        static string Clock(float seconds)
        {
            var s = Mathf.Max(0,Mathf.CeilToInt(seconds));
            return $"{s/60}:{s%60:00}";
        }

        void Render(PrisonModel m)
        {
            var t = Time.unscaledTime;
            var a = Mathf.Clamp01((float)m.Alert/Mathf.Max(1,m.Limit));
            shownAlert = Mathf.MoveTowards(shownAlert,a,Time.unscaledDeltaTime*.8f);
            alertFillRect.localScale = new Vector3(shownAlert,1,1);
            alertFill.color = a < .5f ? Color.Lerp(Calm,Warn,a*2) : Color.Lerp(Warn,Danger,(a-.5f)*2);
            var throb = a >= .7f ? .5f+.5f*Mathf.Sin(t*(a >= .9f ? 12 : 6)) : 0;
            alertBack.color = Color.Lerp(Ink,new Color(.6f,.06f,.04f,.92f),throb);
            alertLabel.text = a >= 1 ? "全面封锁" : $"警戒  {m.Alert} / {m.Limit}";

            var soon = !m.Calling && m.Countdown <= 10;
            callLabel.text = m.Out ? "" : m.Calling ? "" : $"下次点名  {Clock(m.Countdown)}";
            callLabel.color = soon ? Color.Lerp(Paper,Hazard,.5f+.5f*Mathf.Sin(t*8)) : Paper;
            banner.SetActive(m.Calling && !m.Out && m.Result == Escape.Playing);
            if (banner.activeSelf)
            {
                var flash = .5f+.5f*Mathf.Sin(t*10);
                bannerBack.color = Color.Lerp(Hazard,new Color(1,.55f,.08f),flash);
                bannerLabel.text = $"点名！回 {m.Slot} 号牢房黄线   {Mathf.Max(0,Mathf.CeilToInt(m.Countdown))}";
                var pulse = 1+.03f*flash;
                banner.transform.localScale = new Vector3(pulse,pulse,1);
            }

            clockLabel.text = Clock(m.Remaining);
            clockLabel.color = m.Remaining <= 60 ? Color.Lerp(Paper,Danger,.5f+.5f*Mathf.Sin(t*6)) : Paper;
            escapedLabel.text = $"已逃出  {m.Escaped} / {m.Players}";
            badgeLabel.text = $"囚号 {m.Slot}-1";

            wallLabel.text = m.Wall >= m.WallGoal ? "牢房墙  已打通" : $"牢房墙  {m.Wall} / {m.WallGoal}";
            wallRect.localScale = new Vector3(Mathf.Clamp01((float)m.Wall/Mathf.Max(1,m.WallGoal)),1,1);
            mainLabel.text = m.Main >= m.MainGoal ? "排污主管  已砸开" : $"排污主管  {m.Main} / {m.MainGoal}";
            mainRect.localScale = new Vector3(Mathf.Clamp01((float)m.Main/Mathf.Max(1,m.MainGoal)),1,1);
            pocketLabel.text = "裤腿";
            var full = m.Stones >= m.Capacity;
            for (var i = 0; i < pocketPips.Length; i++)
            {
                pocketPips[i].gameObject.SetActive(i < m.Capacity);
                pocketPips[i].color = i < m.Stones ? (full ? Color.Lerp(Stone,Warn,.5f+.5f*Mathf.Sin(t*6)) : Stone) : Empty;
            }
            mopRow.SetActive(m.Cart);
            mopLabel.text = m.Dirt >= m.Dirty ? "脏水满！" : "拖把水";
            for (var i = 0; i < mopPips.Length; i++)
            {
                mopPips[i].gameObject.SetActive(i < m.Dirty);
                mopPips[i].color = i < m.Dirt ? Color.Lerp(new Color(.55f,.6f,.5f),Sludge,(float)i/Mathf.Max(1,m.Dirty-1)) : Empty;
            }

            hintLabel.text = m.Cart ? "推车中   F 拖地   E 倒水 / 放下拖把车"
                : m.Spoon ? "持勺   E 海报 · 捡碎石 · 冲水   按住 F 凿墙 / 刷洗"
                : "面向床垫按 E 取勺   按住 F 用牙刷刷洗";
            hintLabel.transform.parent.gameObject.SetActive(!m.Out && m.Result == Escape.Playing);

            card.SetActive(m.Out || m.Result != Escape.Playing);
            if (!card.activeSelf) return;
            var (title, color) = m.Result switch
            {
                Escape.Won => ("全员越狱", new Color(.45f,.85f,.5f)),
                Escape.Partial => ("部分越狱", Warn),
                Escape.Failed => (a >= 1 ? "全面封锁" : "越狱失败", Danger),
                _ => ("你爬出来了", Jumpsuit),
            };
            cardTitle.text = title;
            cardTitle.color = color;
            cardBack.color = Color.Lerp(Ink,color*.35f,.35f);
            cardBody.text = $"已逃出 {m.Escaped} / {m.Players}    警戒 {m.Alert}\n" +
                (m.Result == Escape.Playing ? "在出口等队友……别让他们在点名时缺席太多次" : "Enter 返回准备房");
        }
    }
}
