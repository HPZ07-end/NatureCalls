using NatureCalls.Map;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.UI
{
    /// <summary>
    /// Minecraft-style crosshair: a small white plus at the screen centre, shown only in standing first person while
    /// the mouse is captured. It turns the player’s color when the view ray finds something E can use within reach
    /// (<see cref="PlayerInput.Focus"/>). Hidden while squatting, aiming, toileting, traversing or in menus — the
    /// toileting aim is done by feel. The target itself gets a white outline and a long press fills a ring here. Builds itself on every scene with a <see cref="Playground"/>.
    /// </summary>
    public sealed class Crosshair : MonoBehaviour
    {
        public static readonly Color Idle = new(1f, 1f, 1f, .9f);
        public static Color Ready => HudTheme.Current.Accent;
        public static readonly Color Pickable = new(1f, .86f, .2f, .95f);
        private Playground world;
        private Canvas canvas;
        private RectTransform plus;
        private Image[] bars;
        private Image progress, track, tick;
        /// <summary>The faint empty ring that marks a target to hold on (for tests).</summary>
        internal bool AsksToHold => canvas.enabled && track.enabled;
        internal Image Tick => tick;
        private TargetOutline outline;
        private PipeControl[] ports;
        private Image pipeCue, pipeGlyph;
        internal PipeControl PipeTarget { get; private set; }
        internal TargetOutline Outline => outline;

        /// <summary>Whether the crosshair is drawn this frame (for tests).</summary>
        public bool Visible => canvas != null && canvas.enabled;
        /// <summary>Whether the crosshair is highlighting a usable target (for tests).</summary>
        public bool OnTarget { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => Hud.Register<Crosshair>("Crosshair", rules => true);

        private void Awake()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 45;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
            plus = new GameObject("Plus", typeof(RectTransform)).GetComponent<RectTransform>();
            plus.SetParent(transform, false);
            plus.anchorMin = plus.anchorMax = plus.pivot = new Vector2(.5f, .5f);
            plus.sizeDelta = new Vector2(30, 30);
            bars = new[] { Bar("Horizontal", new Vector2(30, 4)), Bar("Vertical", new Vector2(4, 30)) };
            var idle = new GameObject("Hold track", typeof(RectTransform)).GetComponent<RectTransform>();
            idle.SetParent(transform, false);
            idle.anchorMin = idle.anchorMax = idle.pivot = new Vector2(.5f, .5f);
            idle.sizeDelta = new Vector2(66, 66);
            track = idle.gameObject.AddComponent<Image>();
            track.sprite = ItemIcons.Glyph("ring");
            track.color = new Color(1, 1, 1, .28f);
            track.raycastTarget = false;
            track.enabled = false;
            var ring = new GameObject("Hold progress", typeof(RectTransform)).GetComponent<RectTransform>();
            ring.SetParent(transform, false);
            ring.anchorMin = ring.anchorMax = ring.pivot = new Vector2(.5f, .5f);
            ring.sizeDelta = new Vector2(66, 66);
            progress = ring.gameObject.AddComponent<Image>();
            progress.sprite = ItemIcons.Glyph("ring");
            progress.type = Image.Type.Filled;
            progress.fillMethod = Image.FillMethod.Radial360;
            progress.fillOrigin = (int)Image.Origin360.Top;
            progress.raycastTarget = false;
            var mark = new GameObject("Step done", typeof(RectTransform)).GetComponent<RectTransform>();
            mark.SetParent(transform, false);
            mark.anchorMin = mark.anchorMax = mark.pivot = new Vector2(.5f, .5f);
            mark.sizeDelta = new Vector2(64, 64);
            tick = mark.gameObject.AddComponent<Image>();
            tick.sprite = ItemIcons.Glyph("check");
            tick.raycastTarget = false;
            tick.enabled = false;
            outline = new TargetOutline();
            canvas.enabled = false;
        }

        private void OnDestroy() => outline?.Dispose();

        private void Start()
        {
            if (MapRules.Current.Palace)
                ports = FindObjectsByType<PipeControl>(FindObjectsSortMode.None);
        }

        // Bare service triggers have no model. Show one pictogram at the reachable
        // control closest to the sightline. The tutorial supplies its own gold cue.
        private void ShowPipe(Movement player, PlayerInput input, UnityEngine.Camera view)
        {
            PipeTarget = null;
            if (ports == null) return;
            var screen = Vector3.zero;
            float best = float.PositiveInfinity;
            if (view && !Archive.TutorialDirector.Active && !input.AimingThrow)
            {
                var context = input.AimContext;
                var work = input.ToolTarget(input.HeldItem) as PipeControl;
                foreach (var port in ports)
                {
                    if (!port || !port.isActiveAndEnabled || port.Action == PipeAction.Inspect ||
                        (port.transform.position-player.ViewOrigin).sqrMagnitude > 4f) continue;
                    var point = view.WorldToViewportPoint(port.AimPoint);
                    if (point.z <= 0 || point.x <= 0 || point.x >= 1 || point.y <= 0 || point.y >= 1) continue;
                    float distance = new Vector2((point.x-.5f)*view.aspect,point.y-.5f).sqrMagnitude;
                    if (port == work) distance = -2;
                    else if (ReferenceEquals(port, input.Focus)) distance = -1;
                    if (distance >= best || !port.CanInteract(context) || !port.CanWork(player)) continue;
                    PipeTarget = port;
                    screen = view.ViewportToScreenPoint(point);
                    best = distance;
                }
            }
            if (!PipeTarget)
            {
                if (pipeCue) pipeCue.enabled = pipeGlyph.enabled = false;
                return;
            }
            if (!pipeCue)
            {
                pipeCue = new GameObject("Pipe control",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                pipeCue.transform.SetParent(transform,false);
                pipeCue.rectTransform.sizeDelta = new Vector2(46,46);
                pipeCue.sprite = ItemIcons.Glyph("disc");
                pipeCue.color = new Color(.06f,.09f,.12f,.78f);
                pipeGlyph = new GameObject("Action",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                pipeGlyph.transform.SetParent(pipeCue.transform,false);
                pipeGlyph.rectTransform.sizeDelta = new Vector2(34,34);
                pipeCue.raycastTarget = pipeGlyph.raycastTarget = false;
                plus.SetAsLastSibling();
            }
            pipeCue.enabled = pipeGlyph.enabled = true;
            pipeCue.rectTransform.position = screen;
            pipeGlyph.sprite = ItemIcons.Glyph(PipeTarget.Action == PipeAction.Valve ? "turn" : "fit");
        }

        private Image Bar(string name, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(plus, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = size;
            var image = rect.gameObject.AddComponent<Image>();
            image.color = Idle; image.raycastTarget = false;
            var outline = rect.gameObject.AddComponent<Outline>(); // keeps the plus readable on white tiles
            outline.effectColor = new Color(0, 0, 0, .55f); outline.effectDistance = new Vector2(1.5f, -1.5f);
            return image;
        }



        private void LateUpdate()
        {
            if (world == null) world = Hud.World;
            var player = world != null && world.Camera != null ? world.Camera.Target : null;
            var input = player != null ? player.GetComponent<PlayerInput>() : null;
            var posture = player != null ? player.GetComponent<Posture>() : null;
            bool show = input != null && !input.ShowingControls && input.MapChooser == null && !Match.Frozen && player.Controlled && !player.IsTraversing && (input.Captured || !input.CaptureMouse) &&
                        (!player.Aiming && player.Seat == null && !input.IsToileting &&
                                      (posture == null || posture.State == PostureState.Standing));
            canvas.enabled = show;
            // The plus can be hidden while E is still available (e.g. seated or crawling).
            bool aims = HandBar.ShowsActions(player, input);
            bool seated = false;
            var target = aims ? HandBar.ActionTarget(input, out seated) : null;
            if (aims && HandBar.CanRescue(input))
                outline.Show(null, TargetOutline.Usable, world.Camera.Output, input.RescueTarget.transform);
            else if (target != null)
            {
                Transform part = null;
                if (target is Tasks.PalaceTaskObject fixture && fixture.DrawerFace &&
                    fixture.ReadyRule(input.HeldItem)?.RuleId is "open_drawer" or "close_drawer" or "fold_clothes")
                    part = fixture.DrawerFace.transform;
                outline.Show(target, seated || input.AimUsable ? TargetOutline.Usable : TargetOutline.Unavailable, world.Camera.Output, part);
            }
            else if (aims && Archive.TutorialDirector.Active && Archive.TutorialDirector.Active.Highlight is { } goal)
                outline.Show(goal, TargetOutline.Usable, world.Camera.Output);
            else outline.Hide();
            if (ports != null) ShowPipe(player, input, show ? world.Camera.Output : null);
            if (!show) { OnTarget = false; return; }
            OnTarget = input.CrosshairHighlight || input.Focus != null &&
                !(NatureCalls.Map.MapRules.Current.Palace && input.Focus is NatureCalls.Facility.Item);
            var color = OnTarget ? player.GetComponent<PlayerAppearance>().OutfitColor : Idle;
            foreach (var bar in bars) bar.color = color;
            progress.fillAmount = Mathf.Max(input.HoldCompleted ? 0 : input.HoldProgress, input.CleaningProgress);
            if (input.Focus is SpaceWallRepair) progress.fillAmount = input.SpaceRepairProgress;
            else if (input.HeldItem is SpaceBrush brush) progress.fillAmount = brush.CleaningAmount(player);
            // An empty ring says "hold" without words, and fills while the key is down.
            track.enabled = progress.fillAmount > 0 || (input.AimTarget ?? input.Focus) switch
            {
                NatureCalls.Tasks.PalaceTaskObject => input.AimUsable,
                PrisonDig => input.AimUsable,
                LobbyMapDoor door => !door.Selecting,
                LobbyMirrorStation => true,
                SpaceWallRepair repair => repair.PlateAligned && input.AimUsable,
                _ => false
            };
            progress.color = color;
            // Looking, testing and tightening leave little to see, so every finished step also answers here.
            float since = Time.unscaledTime - NatureCalls.Tasks.PalaceTaskObject.StepDoneAt;
            tick.enabled = since is >= 0 and < 1.1f;
            if (tick.enabled)
            {
                tick.rectTransform.anchoredPosition = new Vector2(0, 62 + since * 14);
                tick.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.7f, 1, Mathf.Clamp01(since * 7));
                tick.color = new Color(1, 1, 1, Mathf.Clamp01((1.1f - since) * 3));
            }
            plus.localScale = Vector3.one * Mathf.Lerp(plus.localScale.x, OnTarget ? 1.15f : 1f, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 18));
        }
    }
}
