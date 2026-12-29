using System.Collections.Generic;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Network;
using NatureCalls.Player;
using NatureCalls.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace NatureCalls.UI
{
    /// <summary>
    /// Built from the same pieces and at the same places as the Palace: clock, journal, live map and result card.
    /// The journal holds the timetable instead of tasks.
    /// </summary>
    public sealed class PrisonHud : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => Hud.Register<PrisonHud>("Prison HUD", r => r.Prison);

        const float Width = 316, RowHeight = 27, FirstRow = 58;
        static readonly Color Line = new(.19f, .12f, .07f), Red = new(.52f, .16f, .09f), Faded = new(.40f, .26f, .13f, .9f);

        sealed class Row { internal RectTransform Root; internal Text Name, Time; internal Image Strike; }

        Prison map;
        HudTheme theme;
        RoundDial dial;
        ResultCard result;
        HudPin pin;
        RectTransform journal, plan, tunnel, news;
        Sprite paper, dot;
        Text header, privilege, practice, say, segment, notice, controls, roster;
        Row[] rows;
        readonly Image[] people = new Image[PrisonDay.Places];
        readonly List<Image> deposits = new();
        readonly Queue<string> waiting = new();
        float noticeUntil, nextPlan;
        bool folded, pointing = true;
        Rank? shown;

        /// <summary>What the journal tells the local player to do now (for tests).</summary>
        internal string Said => say ? say.text : "";
        internal string News => notice ? notice.text : "";
        internal string Title => header ? header.text : "";
        internal bool ResultVisible => result != null && result.Root.activeSelf;

        internal static string RankName(Rank rank) => rank switch
        {
            Rank.Detained => "拘役", Rank.Lifer => "终身监禁", _ => "死刑犯"
        };
        static string Privilege(Rank rank) => rank switch
        {
            Rank.Detained => "随时进厕所 · 能夺拖把 · 走廊你负责",
            Rank.Lifer => "憋得比坑上的人满，就能把他挤下去",
            _ => "便桶 · 拉绳 · 地道 · 踩什么都不怕"
        };
        string SegmentName(int i) => map.Day.Timetable[i].Kind switch
        {
            Segment.RollCall => "起床点名",
            Segment.Labor => "劳务",
            _ => i == map.Day.Timetable.Length - 1 ? "最后放茅" : "放茅"
        };

        void Start()
        {
            map = Prison.Current;
            theme = HudTheme.For("Prison");
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 80;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            gameObject.AddComponent<GraphicRaycaster>();
            var root = transform;
            float whole = map.Config.Duration;
            dial = new RoundDial(root, theme, map.Day.Timetable.Where(p => p.Checked).Select(p => p.Check / whole).ToArray());
            var top = new Vector2(.5f, 1);
            segment = HudKit.Label(root, "Segment", top, top, new Vector2(0, -112), new Vector2(300, 26), 17, theme.Paper);
            segment.alignment = TextAnchor.MiddleCenter;
            segment.gameObject.AddComponent<Outline>().effectColor = theme.Ink;
            news = HudKit.Rect(root, "Loudspeaker", top, top, new Vector2(0, -142), new Vector2(520, 42));
            theme.Frame(HudKit.Image(news, Color.white));
            notice = HudKit.Label(news, "Text", Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(500, 36), 20, theme.Paper);
            notice.alignment = TextAnchor.MiddleCenter;
            news.gameObject.SetActive(false);
            var bottom = new Vector2(.5f, 0);
            controls = HudKit.Label(root, "Controls", bottom, bottom, new Vector2(0, HandBar.Top + 2), new Vector2(680, 26), 16, theme.Paper);
            controls.alignment = TextAnchor.MiddleCenter;
            controls.gameObject.AddComponent<Outline>().effectColor = theme.Ink;
            BuildPlan(root);
            pin = new HudPin(root);
            BuildJournal(root);
            result = new ResultCard(root, theme, () =>
            {
                if (LobbyRoom.Current) LobbyRoom.Current.ReturnFromPrisonRpc();
                else Match.ReturnToDressingRoom();
            });
            map.Announced += Hear;
        }

        void OnDestroy()
        {
            if (map) map.Announced -= Hear;
            HudKit.Release(paper);
            HudKit.Release(dot);
            pin?.Release();
        }

        // ---------- journal ----------

        void BuildJournal(Transform root)
        {
            var corner = Vector2.up;
            journal = HudKit.Rect(root, "Journal", corner, corner, new Vector2(12, -66), new Vector2(Width, 240));
            var background = HudKit.Image(journal, Color.white);
            background.sprite = paper = HudKit.Paper();
            background.type = Image.Type.Sliced;
            journal.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2, -3);
            Text Words(Transform parent, string name, float x, float y, float width, float height, int size, Color color)
            {
                var text = HudKit.Label(parent, name, corner, corner, new Vector2(x, y), new Vector2(width, height), size, color);
                text.verticalOverflow = VerticalWrapMode.Overflow;
                return text;
            }
            header = Words(journal, "Header", 16, -8, Width - 32, 24, 18, Red);
            header.alignment = TextAnchor.MiddleLeft;
            PalaceTaskView.Click(header, () => folded = !folded);
            privilege = Words(journal, "Privilege", 16, -33, Width - 32, 18, 13, Faded);
            practice = Words(journal, "Practice", 16, 0, Width - 32, 18, 13, Red);
            practice.text = "单人练习换身份：1 拘役  2 终身监禁  3 死刑犯";
            say = Words(journal, "Step", 44, 0, Width - 60, 22, 16, Red);
            rows = new Row[map.Day.Timetable.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i] = new Row { Root = HudKit.Rect(journal, "Segment " + (i + 1), corner, corner, Vector2.zero, new Vector2(Width, RowHeight)) };
                row.Name = Words(row.Root, "Name", 20, -2, 180, 22, 18, Line);
                row.Name.text = $"{i + 1}  {SegmentName(i)}";
                row.Time = Words(row.Root, "Time", 208, -4, 92, 20, 14, Faded);
                row.Time.alignment = TextAnchor.UpperRight;
                row.Time.text = Clock(map.Day.Timetable[i].Start) + " – " + Clock(map.Day.Timetable[i].End);
                row.Strike = HudKit.Image(HudKit.Rect(row.Root, "Strikethrough", corner, new Vector2(0, .5f), new Vector2(44, -13), new Vector2(row.Name.preferredWidth - 22, 2)), Line);
            }
        }

        static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

        // ---------- plan ----------

        const float West = -2.5f, East = 16.3f, South = -4.4f, Scale = 260 / (East - West);
        /// <summary>The block is a long strip, so its length lies across the panel.</summary>
        static Vector2 PlanPosition(Vector3 at) => new((at.z - West) * Scale, (at.x - South) * Scale);

        void BuildPlan(Transform root)
        {
            float height = (5.3f - South) * Scale;
            var panel = HudKit.Rect(root, "Live map", Vector2.one, Vector2.one, new Vector2(-18, -18), new Vector2(280, height + 78));
            theme.Frame(HudKit.Image(panel, Color.white));
            HudKit.Label(panel, "Map legend", Vector2.up, Vector2.up, new Vector2(14, -8), new Vector2(252, 24), 15, theme.Paper).text = "PRISON   ○ 犯人   ● 屎";
            plan = HudKit.Rect(panel, "Map", Vector2.up, Vector2.up, new Vector2(10, -36), new Vector2(260, height));
            var floor = new Color(.55f, .61f, .58f);
            RectTransform Area(string name, Bounds b, Color color)
            {
                var min = PlanPosition(b.min);
                var area = HudKit.Rect(plan, name, Vector2.zero, Vector2.zero, min + Vector2.one * .5f, PlanPosition(b.max) - min - Vector2.one);
                HudKit.Image(area, color);
                return area;
            }
            tunnel = HudKit.Rect(plan, "Tunnel", Vector2.zero, Vector2.zero, Vector2.zero, plan.sizeDelta);
            foreach (var go in map.gameObject.scene.GetRootGameObjects())
            {
                var bounds = go.transform.Find("Bounds");
                if (!bounds) continue;
                foreach (var box in bounds.GetComponents<BoxCollider>())
                {
                    var area = Area(go.name, box.bounds, go.name switch
                    {
                        "Latrine" => new Color(.45f, .72f, .72f), "Cell_4" => new Color(.72f, .42f, .33f), "Chase" => new Color(.36f, .27f, .18f),
                        "Corridor" or "Laundry" => new Color(.68f, .66f, .56f), _ => floor
                    });
                    if (go.name == "Chase") { area.SetParent(tunnel, false); continue; }
                    string label = go.name switch { "Latrine" => "厕所", "Laundry" => "拖把", "Cell_4" => "死囚", _ when go.name.StartsWith("Cell_") => go.name[5..], _ => null };
                    if (label == null) continue;
                    var text = HudKit.Label(area, "Label", Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(60, 18), 12, theme.Ink);
                    text.alignment = TextAnchor.MiddleCenter;
                    text.text = label;
                }
            }
            dot = HudKit.Dot();
            roster = HudKit.Label(panel, "Roster", Vector2.zero, Vector2.zero, new Vector2(12, 9), new Vector2(258, 26), 13, theme.Paper);
            roster.alignment = TextAnchor.MiddleCenter;
        }

        void ShowPlan()
        {
            tunnel.gameObject.SetActive(map.Day.TunnelOpen);
            var who = "";
            for (int i = 0; i < people.Length; i++)
            {
                var p = map.At(i);
                if (!people[i])
                {
                    people[i] = HudKit.Image(HudKit.Rect(plan, "Inmate " + (i + 1), Vector2.zero, Vector2.one * .5f, Vector2.zero, Vector2.one * 11), Color.white);
                    people[i].sprite = dot;
                    people[i].gameObject.AddComponent<Outline>().effectColor = Color.black;
                }
                people[i].enabled = p.Player;
                if (!p.Player) continue;
                var tint = LobbyPalette.ForAuthor(StoolOutput.AuthorOf(p.Player));
                people[i].color = p.Player.Controlled ? Color.cyan : Color.Lerp(tint, Color.white, .35f);
                people[i].rectTransform.anchoredPosition = PlanPosition(p.Player.transform.position);
                people[i].transform.SetAsLastSibling();
                people[i].rectTransform.sizeDelta = Vector2.one * (p.Player.Controlled ? 14 : 11);
                who += $"<color=#{ColorUtility.ToHtmlStringRGB(people[i].color)}>●</color>{(p.Player.Controlled ? "你·" : "")}{RankName(p.Rank)[..2]}  ";
            }
            roster.text = who.TrimEnd();
            if (Time.unscaledTime < nextPlan) return;
            nextPlan = Time.unscaledTime + .25f;
            int count = 0;
            foreach (var mess in Hud.World.Messes)
            {
                if (!mess || !mess.Portion.Present) continue;
                if (count == deposits.Count)
                {
                    deposits.Add(HudKit.Image(HudKit.Rect(plan, "Deposit", Vector2.zero, Vector2.one * .5f, Vector2.zero, Vector2.zero), Color.white));
                    deposits[count].sprite = dot;
                }
                var mark = deposits[count++];
                mark.enabled = true;
                var color = LobbyPalette.ForAuthor(mess.Portion.Author);
                mark.color = new Color(color.r, color.g, color.b, mess.Dry ? .55f : 1);
                mark.rectTransform.anchoredPosition = PlanPosition(mess.transform.position);
                mark.rectTransform.sizeDelta = Vector2.one * Mathf.Clamp(4 + 11 * Mathf.Sqrt(mess.Portion.Area), 5, 24);
            }
            for (; count < deposits.Count; count++) deposits[count].enabled = false;
        }

        // ---------- loudspeaker ----------

        string Who(int slot)
        {
            if (slot < 0) return "";
            var p = map.At(slot);
            string name = p.Player && p.Player == Hud.World.Camera.Target ? "你" : $"玩家 {slot + 1}";
            if (!p.Player) return name;
            var tint = Color.Lerp(LobbyPalette.ForAuthor(StoolOutput.AuthorOf(p.Player)), Color.white, .35f);
            return $"<color=#{ColorUtility.ToHtmlStringRGB(tint)}>{name}</color>";
        }

        void Hear(Prison.Announcement a)
        {
            string first = Who(a.First), second = Who(a.Second);
            string text = a.Kind switch
            {
                Notice.Segment => map.Day.Now.Kind switch
                {
                    Segment.RollCall => "起床！各回黄线，准备点名",
                    Segment.Labor => "劳务！厕所关门，每人刮一滩",
                    _ => map.Day.Last ? "最后一次放茅，熄灯前解决干净" : "放茅！两个坑，先到先得"
                },
                Notice.Check => map.Day.Now.Kind == Segment.Labor ? "验收！" : "点名！",
                Notice.Absent => $"{first}不在位，押回牢房",
                Notice.Caught => $"{first}在探照灯下拉屎，押回牢房",
                Notice.Served => $"{first}交差了",
                Notice.SwapDirt => $"{second}拉得满地都是，罚去顶替{first}当拘役",
                Notice.SwapMerit => $"{first}没干活，换{second}当拘役",
                Notice.SwapRope => $"绳子一拉！{first}和{second}换了牢房",
                Notice.SwapNamed => $"{first}供出{second}，换他进死囚室",
                Notice.TunnelOpen => "死囚室通到厕所了",
                Notice.TunnelFound => a.First < 0 ? "地道被发现，填上了" : $"地道被发现！{first}正在供人",
                Notice.Rope => "二号坑堵了",
                Notice.Whistle => $"{first}占坑太久，被哨子赶了下来",
                Notice.Squeeze => $"{first}把{second}挤下了坑",
                Notice.Seize => $"{first}夺下了{second}的拖把",
                Notice.BucketBurst => "便桶炸了",
                Notice.ToiletBurst => $"{(a.First == 0 ? "一" : "二")}号坑炸了",
                Notice.LightsOut => "熄灯",
                _ => ""
            };
            if (text.Length == 0) return;
            // A new segment makes whatever is still queued old news.
            if (a.Kind == Notice.Segment) { waiting.Clear(); noticeUntil = 0; }
            waiting.Enqueue(text);
        }

        void ShowNews()
        {
            if (Time.unscaledTime >= noticeUntil && waiting.Count > 0)
            {
                notice.text = waiting.Dequeue();
                news.sizeDelta = new Vector2(Mathf.Clamp(notice.preferredWidth + 56, 200, 640), 42);
                noticeUntil = Time.unscaledTime + (waiting.Count > 0 ? 1.8f : 3.5f);
            }
            news.gameObject.SetActive(Time.unscaledTime < noticeUntil);
        }

        // ---------- what to do now ----------

        (string text, Vector3? at) Advice(Prison.Prisoner me)
        {
            var day = map.Day;
            int slot = me.Slot;
            var inmate = me.Inmate;
            string In(float seconds) => $"{Mathf.CeilToInt(seconds)} 秒";
            if (day.Informer == slot)
            {
                var names = Lifers().Select((other, i) => $"{i + 1} {Who(other)}");
                return ($"地道被发现，{In(day.NameBy - day.Elapsed)}内供出一个人：\n按 " + string.Join("   ", names), null);
            }
            Vector3 Pit()
            {
                var from = me.Player.transform.position;
                return map.Pits.OrderBy(p => p.IsOccupied || p.Clogged).ThenBy(p => (p.transform.position - from).sqrMagnitude).First().transform.position + Vector3.up * .3f;
            }
            if (inmate.LockedUntil > day.Elapsed) return ($"关禁闭，还有 {In(inmate.LockedUntil - day.Elapsed)}", null);
            if (day.Locked(slot)) return ("门锁着。挖地道、拉绳，或者用便桶", map.TunnelMouth.transform.position + Vector3.up * .7f);
            if (day.Wanted(slot) && (day.Now.Kind == Segment.RollCall || day.CheckIn < 20))
                return ((map.OnPost(slot) ? "站着别动，" : inmate.Rank == Rank.Detained ? "去岗亭前站好，" : "站到自家黄线上，") + $"{In(day.CheckIn)}后点名",
                    inmate.Rank == Rank.Detained ? map.Post.position : map.Line(inmate.Cell).position);
            switch (day.Now.Kind)
            {
                case Segment.RollCall:
                    return ($"点完了，{In(day.Left)}后放茅", null);
                case Segment.Relief:
                    if (!day.LatrineOpen(slot)) return ($"排队，{In(inmate.GateAt - day.Elapsed)}后放你进厕所", Pit());
                    return (day.Last ? $"{In(day.Left)}后熄灯，憋着的会拉在床上" : "厕所开着，两个坑先到先得", Pit());
                default:
                    if (inmate.Rank == Rank.Detained)
                        return inmate.Mopped ? ("活干过了，厕所还是只有你能进", Pit())
                            : ($"厕所只有你能进。{(day.CheckIn < 0 ? "" : $"{In(day.CheckIn)}后验收，")}别忘了拖地", map.Mop.PickedUpBy ? null : map.Mop.transform.position);
                    if (inmate.Served > 0) return ($"第 {inmate.Served} 个交差，自由了", null);
                    if (!day.MayScrape(slot)) return ($"验收完了，{In(day.Left)}后放茅", null);
                    var dirt = Hud.World.Messes.Where(m => m && m.Portion.Present && m.Dry && !map.InLatrine(m.transform.position))
                        .OrderBy(m => (m.transform.position - me.Player.transform.position).sqrMagnitude).FirstOrDefault();
                    if (!dirt) return ("地上没有干屎，这次免工", null);
                    return (inmate.Rank == Rank.Condemned ? "可以挖洞、拉绳，也可以刮一滩" : $"空手按住 F 刮一滩干屎，{In(day.CheckIn)}后验收", dirt.transform.position);
            }
        }

        int[] Lifers() => Enumerable.Range(0, PrisonDay.Places).Where(i => map.Day.MayName(map.Day.Informer, i)).ToArray();

        void LateUpdate()
        {
            var world = Hud.World;
            if (!map || !world || !world.Camera || journal == null) return;
            result.Show(map.Ended && !Archive.TutorialJourney.Playing);
            pin.Hide();
            var player = world.Camera.Target;
            var me = map.Find(player);
            bool playing = me != null && !map.Ended;
            journal.gameObject.SetActive(playing);
            controls.enabled = playing;
            segment.enabled = playing;
            ShowNews();
            if (map.Ended)
            {
                news.gameObject.SetActive(false);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }
            var day = map.Day;
            dial.Show(Mathf.Max(0, map.Config.Duration - day.Elapsed), day.Elapsed / map.Config.Duration);
            int bell = 0;
            bool found = false;
            foreach (var period in day.Timetable)
            {
                if (!period.Checked) continue;
                bool rung = day.Elapsed >= period.Check, next = !rung && !found;
                found |= next;
                bool mine = playing && next && day.Now.Check == period.Check && (day.Wanted(me.Slot) || day.Owes(me.Slot));
                dial.ShowBell(bell++, rung, next, mine, mine ? Mathf.InverseLerp(12, 2, day.CheckIn) : 0);
            }
            if (!playing) return;
            ShowPlan();
            segment.text = $"{SegmentName(day.Index)}   {Clock(Mathf.Ceil(day.Left))}";
            segment.color = day.Left < 10 ? Color.Lerp(theme.Paper, theme.Accent, .5f + .5f * Mathf.Sin(Time.unscaledTime * 8)) : theme.Paper;
            if (shown != me.Rank)
            {
                shown = me.Rank;
                waiting.Enqueue($"你是<color=#{ColorUtility.ToHtmlStringRGB(theme.Accent)}>{RankName(me.Rank)}</color>：{Privilege(me.Rank)}");
            }
            ShowJournal(me, player);
            var input = player.GetComponent<Input.PlayerInput>();
            var gait = player.GetComponent<Gait>();
            controls.text = gait && gait.Prompt.Length > 0 ? gait.Prompt : input.ToiletPrompt.Length > 0 ? input.ToiletPrompt :
                input.HeldItem is ChamberPot pot ? pot.Count > 0 ? $"桶里有 {pot.Count} 份，只有你知道" : "桶是空的" :
                input.Focus is PrisonFixture ? input.FocusPrompt : input.HoldingBowel ? "正在憋便" : "";
        }

        void ShowJournal(Prison.Prisoner me, Movement player)
        {
            var day = map.Day;
            if (player.Controlled)
            {
                var lifers = day.Informer == me.Slot ? Lifers() : System.Array.Empty<int>();
                ObjectiveHud.ReadKeys((map.Practising && !Archive.TutorialJourney.Playing) ? 3 : lifers.Length, () => folded = !folded, i =>
                {
                    if (i < 0) pointing = !pointing;
                    else if ((map.Practising && !Archive.TutorialJourney.Playing)) map.Practise((Rank)i);
                    else PrisonSync.Name(map, me, lifers[i]);
                });
            }
            header.text = $"你是{RankName(me.Rank)} · {(me.Rank == Rank.Condemned ? "死囚室" : $"{me.Inmate.Cell + 1} 号牢房")}    J {(folded ? "展开" : "收起")}";
            privilege.text = Privilege(me.Rank);
            var (text, at) = Advice(me);
            say.text = text;
            privilege.enabled = !folded;
            float sayHeight = Mathf.Max(22, Mathf.Ceil(say.preferredHeight) + 4);
            float y = FirstRow;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                bool now = i == day.Index;
                row.Root.gameObject.SetActive(!folded);
                row.Root.anchoredPosition = new Vector2(0, -y);
                row.Name.color = now ? Red : i < day.Index ? Faded : Line;
                row.Name.fontStyle = now ? FontStyle.Bold : FontStyle.Normal;
                row.Strike.enabled = i < day.Index;
                y += RowHeight;
                if (!now || folded) continue;
                say.rectTransform.anchoredPosition = new Vector2(44, -y);
                y += sayHeight;
            }
            practice.enabled = (map.Practising && !Archive.TutorialJourney.Playing) && !folded;
            if (practice.enabled)
            {
                practice.rectTransform.anchoredPosition = new Vector2(16, -y - 2);
                y += 22;
            }
            if (folded) say.rectTransform.anchoredPosition = new Vector2(16, -34);
            say.rectTransform.sizeDelta = new Vector2(Width - 60, sayHeight);
            journal.sizeDelta = new Vector2(Width, folded ? 40 + sayHeight : y + 12);
            if (at.HasValue && pointing) pin.Show(Hud.World.Camera.Output, at.Value, player.transform.position);
        }
    }
}
