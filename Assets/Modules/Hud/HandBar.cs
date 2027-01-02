using System.Collections.Generic;
using NatureCalls.Facility;
using NatureCalls.Input;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace NatureCalls.UI
{
    /// <summary>
    /// Two hands at the bottom centre. Each shows what it holds, and the keys that work right now sit beside the active
    /// one as a key cap plus a pictogram. An aimed-at item appears faintly in the hand that would take it.
    /// </summary>
    public sealed class HandBar : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => Hud.Register<HandBar>("Hand bar", rules => true);

        /// <summary>Top edge in the 1280 x 720 layout. Other bottom-centre prompts stay above it.</summary>
        internal const float Top = 122;
        // LobbyCanvas and MatchHud use the same width/height match at 1920 x 1080.
        internal const float Top1080 = Top * 1.5f;
        internal static float ScreenScale => Mathf.Sqrt(Screen.width / 1280f * Screen.height / 720f);
        private const float SlotSize = 80, SlotX = 63, SlotY = 50, RowHeight = 30;

        private sealed class Slot
        {
            internal RectTransform Root;
            internal Image Plate, Ring, Hand;
            internal RawImage Picture;
            internal Text Caption;
            internal Image Lock, Unlock, Wanted;
        }

        private sealed class KeyRow
        {
            internal RectTransform Root;
            internal CanvasGroup Group;
            internal Text Label;
            internal Image Glyph, Track, Fill;
        }

        private Canvas canvas;
        private Slot left, right;
        private KeyRow tap, hold, use, cancel;
        private CanvasGroup swap;
        private RectTransform keys, gift;
        private Image rays;
        private RawImage giftPicture;
        private CanvasGroup giftGroup;
        internal bool GiftShown => gift.gameObject.activeSelf;
        private HudTheme theme;

        internal bool Visible => canvas != null && canvas.enabled;
        /// <summary>Pictograms on show, in key order (for tests), such as "E grab" or "F sweep".</summary>
        internal IEnumerable<string> Actions
        {
            get
            {
                foreach (var row in new[] { tap, hold, use, cancel })
                    if (row.Root.gameObject.activeSelf) yield return row.Label.text + " " + row.Glyph.sprite.texture.name;
            }
        }
        /// <summary>The empty hand that the aimed-at step asks for and its action (for tests), such as "left grab".</summary>
        internal string WantedHand => left.Wanted.enabled ? "left " + left.Wanted.sprite.texture.name :
            right.Wanted.enabled ? "right " + right.Wanted.sprite.texture.name : "";
        internal Texture Picture(bool leftHand)
        {
            var picture = (leftHand ? left : right).Picture;
            return picture.enabled ? picture.texture : null;
        }

        private void Awake()
        {
            theme = HudTheme.Current;
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            left = BuildSlot("Left hand", -SlotX);
            right = BuildSlot("Right hand", SlotX);
            left.Hand.rectTransform.localScale = new Vector3(-1, 1, 1);

            var tab = Box("Swap hands", transform, new Vector2(0, SlotY), new Vector2(44, 60));
            swap = tab.gameObject.AddComponent<CanvasGroup>();
            Glyph(tab, "swap", new Vector2(0, 14), 26);
            Cap(tab, "Tab", new Vector2(0, -14), new Vector2(38, 24), 14);

            keys = Box("Keys", transform, Vector2.zero, new Vector2(70, 90));
            tap = BuildRow("E");
            hold = BuildRow("E");
            use = BuildRow("F");
            cancel = BuildRow("Esc");
            BuildGift();
            canvas.enabled = false;
        }

        // A finished task pays out: the prize shows large with gold rays, then flies to where it lies.
        private void BuildGift()
        {
            gift = Box("Reward", transform, Vector2.zero, Vector2.one * 150);
            giftGroup = gift.gameObject.AddComponent<CanvasGroup>();
            rays = Picture(gift, "rays", Vector2.zero, 230);
            rays.color = new Color(1, .8f, .3f, .9f);
            Picture(gift, "disc", Vector2.zero, 128).color = new Color(theme.Ink.r, theme.Ink.g, theme.Ink.b, .92f);
            Picture(gift, "ring", Vector2.zero, 140).color = new Color(1, .8f, .3f);
            giftPicture = Box("Item", gift, Vector2.zero, Vector2.one * 104).gameObject.AddComponent<RawImage>();
            giftPicture.raycastTarget = false;
            gift.gameObject.SetActive(false);
        }

        private void ShowGift(PlayerInput input)
        {
            const float hold = 1.3f, fly = .55f;
            float age = Time.unscaledTime - input.RewardedAt;
            var item = input.LastReward;
            bool show = item != null && age < hold + fly && item.PickedUpBy == null;
            gift.gameObject.SetActive(show);
            if (!show) return;
            var picture = ItemIcons.For(item);
            giftPicture.enabled = picture != null;
            giftPicture.texture = picture;
            rays.rectTransform.localRotation = Quaternion.Euler(0, 0, age * 40);
            var size = ((RectTransform)transform).rect.size;
            var from = new Vector2(0, size.y * .68f);
            var seen = Hud.World.Camera.Output.WorldToViewportPoint(item.transform.position);
            var to = seen.z > 0 ? new Vector2((Mathf.Clamp01(seen.x) - .5f) * size.x, Mathf.Clamp01(seen.y) * size.y) : Vector2.zero;
            float t = Mathf.Clamp01((age - hold) / fly);
            t *= t;
            gift.anchoredPosition = Vector2.Lerp(from, to, t);
            float pop = age < .3f ? Mathf.Lerp(.2f, 1.15f, age / .3f) : Mathf.Lerp(1.15f, 1, (age - .3f) / .15f);
            gift.localScale = Vector3.one * (pop * Mathf.Lerp(1, .25f, t));
            giftGroup.alpha = Mathf.Clamp01((1 - t) * 4);
        }

        private Slot BuildSlot(string name, float x)
        {
            var slot = new Slot { Root = Box(name, transform, new Vector2(x, SlotY), Vector2.one * SlotSize) };
            slot.Plate = Picture(slot.Root, "disc", Vector2.zero, SlotSize);
            slot.Ring = Picture(slot.Root, "ring", Vector2.zero, SlotSize + 8);
            slot.Ring.color = theme.Accent;
            slot.Hand = Picture(slot.Root, "hand", new Vector2(0, -1), 58);
            slot.Picture = Box("Item", slot.Root, Vector2.zero, Vector2.one * 66).gameObject.AddComponent<RawImage>();
            slot.Picture.raycastTarget = false;
            // Keep the caption independent of the inactive hand's shrink animation.
            slot.Caption = Words(transform, "", new Vector2(x, Top - 13), new Vector2(116, 22), 16, theme.Paper);
            slot.Caption.name = name + " caption";
            slot.Caption.horizontalOverflow = HorizontalWrapMode.Wrap;
            slot.Caption.verticalOverflow = VerticalWrapMode.Truncate;
            slot.Caption.resizeTextForBestFit = true;
            slot.Caption.resizeTextMinSize = 9;
            slot.Caption.resizeTextMaxSize = 16;
            slot.Caption.gameObject.AddComponent<Outline>().effectColor = theme.Ink;
            slot.Lock = Picture(slot.Root, "lock", new Vector2(18, -30), 22);
            slot.Unlock = Picture(slot.Root, "unlock", new Vector2(36, -20), 22);
            slot.Wanted = Picture(slot.Root, "use", new Vector2(24, -26), 30);
            slot.Wanted.enabled = false;
            return slot;
        }

        private KeyRow BuildRow(string key)
        {
            var row = new KeyRow { Root = Box(key, keys, Vector2.zero, new Vector2(66, RowHeight)) };
            row.Group = row.Root.gameObject.AddComponent<CanvasGroup>();
            // A ring around the cap means "keep it pressed", and it fills while the key is down.
            row.Track = Picture(row.Root, "ring", new Vector2(-18, 0), 34);
            row.Track.color = new Color(theme.Paper.r, theme.Paper.g, theme.Paper.b, .45f);
            row.Fill = Picture(row.Root, "ring", new Vector2(-18, 0), 34);
            row.Fill.color = theme.Accent;
            row.Fill.type = Image.Type.Filled;
            row.Fill.fillMethod = Image.FillMethod.Radial360;
            row.Fill.fillOrigin = (int)Image.Origin360.Top;
            row.Label = Cap(row.Root, key, new Vector2(-18, 0), new Vector2(key.Length > 1 ? 36 : 26, 26), key.Length > 1 ? 13 : 17);
            row.Glyph = Glyph(row.Root, "grab", new Vector2(18, 0), 28);
            row.Root.gameObject.SetActive(false);
            return row;
        }

        private static RectTransform Box(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            bool top = parent.GetComponent<Canvas>() != null;
            rect.anchorMin = rect.anchorMax = top ? new Vector2(.5f, 0) : Vector2.one * .5f;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image Picture(Transform parent, string glyph, Vector2 position, float size) => Glyph(parent, glyph, position, size);

        private static Image Glyph(Transform parent, string glyph, Vector2 position, float size)
        {
            var image = Box(glyph, parent, position, Vector2.one * size).gameObject.AddComponent<Image>();
            image.sprite = ItemIcons.Glyph(glyph);
            image.raycastTarget = false;
            return image;
        }

        private static Text Words(Transform parent, string value, Vector2 position, Vector2 size, int fontSize, Color color)
        {
            var text = Box("Text", parent, position, size).gameObject.AddComponent<Text>();
            text.font = HandwritingFont.Shared;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = color;
            text.text = value;
            text.raycastTarget = false;
            return text;
        }

        private static Text Cap(Transform parent, string key, Vector2 position, Vector2 size, int fontSize)
        {
            var cap = Glyph(parent, "key", position, size.y);
            cap.rectTransform.sizeDelta = size;
            cap.type = Image.Type.Sliced;
            cap.pixelsPerUnitMultiplier = 256f / size.y;
            return Words(cap.transform, key, new Vector2(0, size.y * .06f), size, fontSize, new Color(.16f, .09f, .15f));
        }

        internal static bool ShowsActions(Movement player, PlayerInput input) =>
            !Match.Frozen && input != null && input.isActiveAndEnabled && player.Controlled &&
            !input.ShowingControls && input.MapChooser == null && input.Rescue == null && !Hud.SpaceEnded &&
            (!input.CaptureMouse || input.Captured);

        internal static IInteractable ActionTarget(PlayerInput input, out bool seated)
        {
            seated = false;
            if (input.AimingThrow || input.SpaceThrowCharging || input.IsToileting) return null;
            // E while seated is handled before the ordinary aim ray in PlayerInput.
            if (input.TryGetComponent<FurniturePose>(out var pose) && pose.Active)
            {
                seated = true;
                if (!pose.Settled) return null;
                if (pose.Seat) return pose.Seat;
                if (input.Unwiped && input.HeldItem is not PaperRoll &&
                    input.WipePaper(pose.Toilet) is { IsPickedUp: false } roll) return roll;
                return pose.Toilet;
            }
            return input.AimTarget;
        }

        internal static bool CanRescue(PlayerInput input) =>
            input.RescueTarget && input.HeldItem is SpaceAED && !input.AimingThrow && !input.SpaceThrowCharging;

        private void LateUpdate()
        {
            var world = Hud.World;
            var player = world != null && world.Camera != null ? world.Camera.Target : null;
            var input = player != null ? player.GetComponent<PlayerInput>() : null;
            bool show = ShowsActions(player, input);
            canvas.enabled = show;
            if (show) { Refresh(input); ShowGift(input); }
        }

        internal void Refresh(PlayerInput input)
        {
            bool leftActive = input.ActiveHand == HandSide.Left;
            var active = input.ItemInHand(leftActive);
            var other = input.ItemInHand(!leftActive);
            var target = ActionTarget(input, out bool seated);
            var pick = input.AimUsable ? target as Item : null;
            // Not wiped yet: F takes this roll and wipes, with one ring for the whole job.
            var paper = input.Unwiped && !input.IsToileting ? input.WipePaper() : null;
            if (paper != null && active != paper && other != paper && (active == null || other == null)) pick = paper;
            // The free hand takes it, and E switches to that hand by itself.
            bool pickLeft = active == null ? leftActive : !leftActive;
            Show(left, input.ItemInHand(true), pick != null && pickLeft ? pick : null, leftActive, input);
            Show(right, input.ItemInHand(false), pick != null && !pickLeft ? pick : null, !leftActive, input);
            swap.alpha = active != null || other != null ? 1 : .35f;

            bool aiming = input.AimingThrow || input.SpaceThrowCharging;
            keys.anchoredPosition = new Vector2((leftActive ? -1 : 1) * (SlotX + SlotSize * .5f + 44), SlotY);
            int row = 0;
            var fixture = target as PalaceTaskObject;
            // The next step here is done with bare hands: point to the free hand, or to putting something down.
            bool wantsEmpty = active != null && fixture != null && fixture == input.EmptyHandTarget;
            float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 6);
            string gesture = fixture != null ? PalaceTaskHint.Gesture(fixture.ReadyRule(wantsEmpty ? null : active)) ?? "use" : "use";
            Want(leftActive ? right : left, wantsEmpty && other == null ? gesture : null, pulse);
            Want(leftActive ? left : right, null, 0);
            swap.transform.localScale = Vector3.one * (wantsEmpty && other == null ? 1 + .18f * pulse : 1);
            // Task fixtures and other long-press targets need E kept down. A tap does nothing there.
            bool longPress = !aiming && active == null && pick == null && target is IHoldInteractable && input.AimUsable;
            string press = aiming || longPress ? null : pick != null && pick != paper ? "grab" :
                fixture != null ? active != null ? "drop" : null :
                target != null && target is not Item ? "use" : active != null ? "drop" : null;
            bool throws = active != null && active is not SpaceAED;
            if (seated || input.IsToileting)
            {
                press = target == null ? null : target is PaperRoll ? "grab" : "use";
                throws = longPress = false;
            }
            if (CanRescue(input)) press = "use";
            var useTarget = aiming ? null : input.ToolTarget(active) ?? target;
            string work = aiming ? null : UseGlyph(active, useTarget, input);
            if (target is SpaceWallRepair)
            {
                press = null;
                longPress = throws = false;
                work = input.AimUsable ? "use" : null;
            }
            bool taskTool = work != null && fixture != null && fixture.ReadyFor(active);
            if (taskTool) work = gesture;
            bool wiping = input.Unwiped && !input.IsToileting && !aiming && !taskTool && (paper != null || active == null);
            if (wiping) work = "wipe";
            float held = input.HoldCompleted ? 0 : input.HoldProgress;
            string keep = longPress ? gesture : throws ? "throw" : null;
            // Held items have no pickable world mesh. E acts on the active slot instead.
            (leftActive ? left : right).Ring.color = press == "drop" || press == null && keep == "throw"
                ? Color.white : theme.Accent;
            int count = (press != null ? 1 : 0) + (keep != null ? 1 : 0) + (work != null ? 1 : 0) + (aiming ? 1 : 0);
            Row(tap, press, 1, -1, ref row, count);
            tap.Root.localScale = Vector3.one * (wantsEmpty && other != null ? 1 + .18f * pulse : 1);
            Row(hold, keep, 1, longPress ? held : aiming ? 1 : input.ThrowHold, ref row, count);
            Row(use, work, wiping || UseReady(active, useTarget, input) ? 1 : .4f,
                wiping && paper != null ? input.WipeTotal : taskTool ? held : input.HoldsCleaner ? input.CleaningProgress : -1, ref row, count);
            Row(cancel, aiming ? "cancel" : null, 1, -1, ref row, count);
        }

        private static void Want(Slot slot, string gesture, float pulse)
        {
            slot.Wanted.enabled = gesture != null;
            if (gesture == null) return;
            slot.Wanted.sprite = ItemIcons.Glyph(gesture);
            slot.Hand.color = new Color(1, 1, 1, .6f + .4f * pulse);
        }

        // Progress below zero means a tap. Otherwise the key has to stay down and the ring shows how far it is.
        private static void Row(KeyRow row, string glyph, float alpha, float progress, ref int index, int count)
        {
            if (row.Root.gameObject.activeSelf != (glyph != null)) row.Root.gameObject.SetActive(glyph != null);
            if (glyph == null) return;
            row.Glyph.sprite = ItemIcons.Glyph(glyph);
            row.Group.alpha = alpha;
            row.Track.enabled = row.Fill.enabled = progress >= 0;
            row.Fill.fillAmount = progress;
            row.Label.transform.parent.localScale = Vector3.one * (progress >= 0 ? .8f : 1);
            row.Root.anchoredPosition = new Vector2(0, ((count - 1) * .5f - index++) * RowHeight);
        }

        private void Show(Slot slot, Item item, Item incoming, bool active, PlayerInput input)
        {
            float refused = Mathf.Clamp01(1 - (Time.unscaledTime - input.RejectedAt) / .4f);
            float x = slot == left ? -SlotX : SlotX;
            slot.Root.anchoredPosition = new Vector2(x + Mathf.Sin(Time.unscaledTime * 55) * 5 * refused, SlotY);
            slot.Root.localScale = Vector3.one * Mathf.Lerp(slot.Root.localScale.x, active ? 1 : .8f, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 18));
            var plate = Color.Lerp(theme.Ink, new Color(.72f, .16f, .14f), refused);
            plate.a = active ? .88f : .6f;
            slot.Plate.color = plate;
            slot.Ring.enabled = active;
            var shown = item != null ? item : incoming;
            var picture = ItemIcons.For(shown);
            slot.Picture.enabled = picture != null;
            slot.Picture.texture = picture;
            slot.Picture.color = new Color(1, 1, 1, item != null ? active ? 1 : .8f : .5f + .15f * Mathf.Sin(Time.unscaledTime * 5));
            slot.Hand.color = new Color(1, 1, 1, shown != null ? .22f : active ? 1 : .6f);

            string name = picture == null && shown != null ? PlayerInput.PalaceItemName(shown) : ItemIcons.NameIfShared(shown);
            var key = item as PalaceItem;
            bool isKey = key != null && key.Spec.model == "Key";
            slot.Lock.enabled = isKey && key.CanLock;
            slot.Unlock.enabled = isKey && key.CanUnlock;
            string count = item is PaperRoll paper ? paper.RemainingUses.ToString() :
                item is PalaceItem { Counted: true } ? item.RemainingUses.ToString() : "";
            slot.Caption.text = string.IsNullOrEmpty(name) ? count : count.Length == 0 ? name : name + " ×" + count;
        }

        private static string UseGlyph(Item item, IInteractable target, PlayerInput input)
        {
            // The labor duty is done with an empty hand.
            if (item == null) return input.HoldsCleaner ? "scrape" : null;
            if (Mop.IsMop(item)) return target is PalaceTaskObject cleaned && cleaned.ReadyFor(item) ? "use" : "sweep";
            if (PalaceItem.IsScraper(item)) return "scrape";
            if (target is PalaceTaskObject fixture && fixture.ReadyFor(item)) return "use";
            return item switch
            {
                ChamberPot pot => pot.Count > 0 ? "pour" : null,
                PalaceItem prop => prop.Spec.model switch { "Weight" => null, "Sprayer" => "pour", "Turtle" => "turn", "Stamp" => "stamp", _ => "use" },
                PaperRoll or Bucket or Wrench or Screwdriver or Plunger or IPlaceableItem or PalaceTaskTool or SpaceVacuum or SpaceBrush => "use",
                SpaceRepairItem => target is SpaceWallRepair ? "use" : null,
                _ => null
            };
        }

        // Dim means the tool has a use, but not on what the crosshair is pointing at.
        private static bool UseReady(Item item, IInteractable target, PlayerInput input) => item switch
        {
            null => input.HoldsCleaner,
            _ when Mop.IsMop(item) => true,
            _ when PalaceItem.IsScraper(item) => input.Phase == PlayerInput.Stage.Cleaning || input.CanCleanHere,
            _ when target is PalaceTaskObject fixture => fixture.ReadyFor(item),
            PalaceItem { Spec: { model: "Sprayer" or "Stamp" } } prop => prop.Works(input.GetComponent<Movement>()),
            PalaceItem { CanLock: true } or PalaceItem { CanUnlock: true } => target is Door or HingedContainer or StallDoor,
            PaperRoll => input.Unwiped,
            Wrench or Plunger or Screwdriver when target is RepairPoint point => point.Config && point.Config.Accepts(item),
            Wrench => target is Breakable || target is PipeControl port &&
                port.Action is not (PipeAction.Valve or PipeAction.Inspect) && port.CanWork(input.GetComponent<Movement>()),
            Plunger => target is Toilet { Blocked: true },
            Screwdriver => false,
            PalaceTaskTool => false,
            _ => true
        };

        private void OnDestroy() => ItemIcons.Clear();
    }
}
