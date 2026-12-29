using System;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Network;
using NatureCalls.Player;
using NatureCalls.Tasks;
using UnityEngine;

namespace NatureCalls.Facility
{
    [Serializable]
    public sealed class PalaceItemSpec
    {
        public string model, label, room, extraRoom;
        public bool locked;
        public int charges;
        public float move, release, seconds, mass, size, x;
    }

    [Serializable]
    public sealed class PalaceItemConfig
    {
        public PalaceItemSpec[] items;
        public string[] rewards;
        public float minScale, maxScale, throwSpeed, lift;
        public int strokes;
        public float strokeInterval;
        /// <summary>Everything a Palace player does on foot, against the shared walking speed.</summary>
        public float walk = 1;
        public float impactSpeed, maxImpactSpeed, minStun, maxStun, grace;
        private static PalaceItemConfig current;
        public static PalaceItemConfig Current => current ??= JsonUtility.FromJson<PalaceItemConfig>(
            Resources.Load<TextAsset>("PalaceItems/Balance").text);
    }

    // One timed modifier per stat. Opposite doses cancel, repeat doses renew.
    public sealed class PalaceEffects
    {
        private float move, release, moveUntil, releaseUntil;
        public float Move(float now) => now < moveUntil ? 1 + move : 1;
        public float Release(float now) => now < releaseUntil ? 1 + release : 1;
        public void Apply(PalaceItemSpec spec, float now)
        {
            var config = PalaceItemConfig.Current;
            void Dose(float delta, ref float value, ref float until)
            {
                if (delta == 0) return;
                value = now < until && value * delta < 0 ? 0 :
                    Mathf.Clamp(1 + delta, config.minScale, config.maxScale) - 1;
                until = now + Mathf.Max(0, spec.seconds);
            }
            Dose(spec.move, ref move, ref moveUntil);
            Dose(spec.release, ref release, ref releaseUntil);
        }
    }

    public sealed class PalaceItem : Item
    {
        public PalaceItemSpec Spec { get; private set; }
        public bool Reward { get; private set; }
        internal override bool Harmless => Reward && !Handled;
        private const int Lock = 1, Unlock = 2;
        private int charges;
        internal int ChargeMask => charges;
        internal static bool IsScraper(Item item) => item is PalaceItem { charges: > 0 } prop && prop.Spec.model == "Scraper";
        /// <summary>The first reward: a mop whose every stroke takes the whole patch of floor around it.</summary>
        internal static bool IsWideMop(Item item) => item is PalaceItem { Stored: false } prop && prop.Spec.model == "WideMop";
        internal bool Counted => Spec.charges > 1;
        internal const float ScrapeRadius = 1, SprinkleRadius = 2, StampRadius = 2;
        private Turtle turtle;
        internal bool CanLock => Spec.model == "Key" && (charges & Lock) != 0;
        internal bool CanUnlock => Spec.model == "Key" && (charges & Unlock) != 0;
        public override int RemainingUses => Spec.model != "Key" ? charges : charges == (Lock | Unlock) ? 2 : charges == Unlock ? 1 : charges;
        internal void RestoreCharges(int value)
        {
            if (charges == value && PromptLabel != null) return;
            if (PromptLabel != null && value < charges && PickedUpBy) Flourish();
            charges = value;
            PromptLabel = Spec.label + (Spec.model switch
            {
                "Key" => value switch { 3 => " F锁/开", Lock => " F锁", Unlock => " F开", _ => "" },
                "Weight" => " 长按E投掷",
                "WideMop" => " F清理一大片",
                "Sprayer" => " F喷湿干粪便",
                "Turtle" => " F放下自动清理",
                "Stamp" => " F盖成别人的",
                "Scraper" => " F清理一处粪便",
                _ => " F服用"
            });
        }

        public static void Install(PalaceTaskManager manager)
        {
            var config = PalaceItemConfig.Current;
            var models = Resources.Load<GameObject>("PalaceItems/PalaceItems").GetComponentsInChildren<MeshFilter>(true);
            var cabinets = manager.GetComponentsInChildren<HingedContainer>(true);
            foreach (var spec in config.items)
            {
                var source = models.First(m => m.name == spec.model);
                PalaceItem Create(Transform parent, string suffix)
                {
                    var obj = new GameObject("Palace " + spec.model + suffix);
                    obj.transform.SetParent(parent, false);
                    var mesh = source.sharedMesh;
                    obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                    obj.AddComponent<MeshRenderer>().sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
                    var shape = obj.AddComponent<BoxCollider>();
                    shape.center = mesh.bounds.center;
                    shape.size = Vector3.Max(mesh.bounds.size, Vector3.one * mesh.bounds.size.magnitude * .12f);
                    obj.transform.localScale = Vector3.one * (spec.size / Mathf.Max(shape.size.x, shape.size.y, shape.size.z));
                    var body = obj.AddComponent<Rigidbody>();
                    body.mass = spec.mass;
                    body.isKinematic = true;
                    body.useGravity = false;
                    var item = obj.AddComponent<PalaceItem>();
                    item.Spec = spec;
                    item.ThrowSpeed = config.throwSpeed;
                    item.ThrowUpwardSpeed = config.lift;
                    if (spec.model == "Turtle") item.turtle = obj.AddComponent<Turtle>();
                    item.RestoreCharges(spec.model == "Key" ? Lock | Unlock : spec.model is "Weight" or "WideMop" ? -1 : Mathf.Max(1, spec.charges));
                    return item;
                }

                foreach (var cabinet in cabinets.Where(c => c.name == "Cabinet" && (c.transform.parent.name == spec.room || c.transform.parent.name == spec.extraRoom)))
                {
                    cabinet.Locked = spec.locked;
                    var item = Create(cabinet.transform, "");
                    item.PickupContainer = cabinet;
                    var bounds = item.GetComponent<Renderer>().bounds;
                    item.transform.position += cabinet.transform.TransformPoint(new Vector3(spec.x, .18f + bounds.extents.y, .02f)) - bounds.center;
                }
                // Reserve stable network indices before Facilities scans the scene.
                int count = config.rewards.Count(model => model == spec.model) * 4;
                if (spec.model == Consolation && config.rewards.Contains("Stamp")) count++;
                for (int i = 0; i < count; i++)
                {
                    var item = Create(manager.transform, " reward " + i);
                    item.Reward = true;
                    item.gameObject.AddComponent<RewardBeam>();
                    item.Store(manager.transform.position);
                }
            }
        }

        public override void ApplySharedThrow(Vector3 position, Quaternion rotation, Vector3 velocity, bool simulate)
        {
            if (turtle && charges == 0 && !simulate && !Stored && !IsPickedUp && !turtle.Running && turtle.Follow(position, rotation)) return;
            // A shelf body can retain its old physics pose until the next fixed step.
            // Teleport before enabling dynamics, including pickup and release in one frame.
            var body = GetComponent<Rigidbody>();
            body.position = position;
            body.rotation = rotation;
            base.ApplySharedThrow(position, rotation, velocity, simulate);
        }

        /// <summary>Any copy of the nth reward, to draw its picture from.</summary>
        internal static PalaceItem Sample(int index)
        {
            var model = RewardModel(index);
            return model == null ? null : FindObjectsByType<PalaceItem>(FindObjectsSortMode.None)
                .FirstOrDefault(i => i.Reward && i.Spec.model == model);
        }

        // The seal needs somebody else to pass a deposit on to. Alone, the last task pays another turtle.
        private const string Consolation = "Turtle";
        internal static string RewardModel(int index)
        {
            var rewards = PalaceItemConfig.Current.rewards;
            if (index < 0 || index >= rewards.Length) return null;
            return rewards[index] == "Stamp" && FindObjectsByType<Network.Avatar>(FindObjectsSortMode.None).Length < 2 ? Consolation : rewards[index];
        }

        /// <summary>Authority only: one spot has been scraped clean.</summary>
        internal void Wear(Movement player)
        {
            RestoreCharges(charges - 1);
            if (charges == 0) Store(transform.position);
            player.GetComponent<ItemSync>()?.PublishUse(this);
        }

        public static PalaceItem Grant(Movement player, int index)
        {
            var model = RewardModel(index);
            if (!player || model == null) return null;
            var item = FindObjectsByType<PalaceItem>(FindObjectsSortMode.None).FirstOrDefault(i =>
                i.Reward && i.Stored && i.charges != 0 && i.Spec.model == model);
            if (item == null) return null;
            // Clear of the floor and of the player's own body, whatever its size: the mop is a metre tall.
            var half = item.GetComponent<BoxCollider>().size * .5f;
            half.Scale(item.transform.lossyScale);
            item.ReleaseAt(player.transform.position + Vector3.up * Mathf.Max(.4f, Mathf.Abs(half.y) + .1f) +
                player.transform.forward * Mathf.Max(.45f, Mathf.Abs(half.x) + .4f), player.transform.rotation);
            return item;
        }

        public static bool IsLocked(IInteractable target) => target switch
        {
            Door door => door.Locked,
            HingedContainer cabinet => cabinet.Locked,
            StallDoor stall => stall.State == StallDoorState.Locked,
            _ => false
        };

        public bool Use(Movement player, IInteractable target, bool unlock)
        {
            if (!player || PickedUpBy != player || Stored || charges <= 0 || IsScraper(this) || Map.Match.Frozen ||
                player.Stunned || player.GaitFalling || player.IsTraversing || player.Seat != null ||
                player.GetComponent<PlayerNeeds>() is { Vomiting: true } or { Toileting: true }) return false;
            if (Spec.model == "Key")
            {
                int cost = unlock ? Unlock : Lock;
                if ((charges & cost) == 0 || target == null || IsLocked(target) != unlock ||
                    !target.CanInteract(new InteractionContext(player, 0, false, null))) return false;
                switch (target)
                {
                    case Door door when !door.IsOpen:
                        door.Locked = !unlock;
                        if (unlock) door.SetOpen(true);
                        break;
                    case HingedContainer cabinet when !cabinet.IsOpen:
                        cabinet.Locked = !unlock;
                        if (unlock) cabinet.SetOpen(true);
                        break;
                    case StallDoor stall when stall.State != StallDoorState.Open:
                        stall.ApplySharedState(unlock ? StallDoorState.Open : StallDoorState.Locked);
                        break;
                    default: return false;
                }
                RestoreCharges(charges & ~cost);
            }
            else if (Spec.model == "Sprayer")
            {
                if (!Change(DryAhead(player), mess => mess.Portion, _ => Mess.Now)) return false;
                RestoreCharges(charges - 1);
            }
            else if (Spec.model == "Stamp")
            {
                var other = NearestOther(player);
                if (!other) return false;
                if (!PassOn(player, StoolOutput.AuthorOf(other))) return false;
                RestoreCharges(0);
            }
            else if (Spec.model == "Turtle")
            {
                RestoreCharges(0);
                turtle.Wind(player);
                Archive.ArchiveTracker.Report(player, Spec.model);
                return true;
            }
            else
            {
                player.PalaceEffects.Apply(Spec, Time.time);
                RestoreCharges(0);
            }
            if (charges == 0) Store(transform.position);
            Archive.ArchiveTracker.Report(player, Spec.model);
            return true;
        }

        /// <summary>F would do something here, for the hand bar.</summary>
        internal bool Works(Movement player) => Spec.model switch
        {
            "Sprayer" => DryAhead(player).Count > 0,
            "Stamp" => NearestOther(player) && OwnAhead(player).Count > 0,
            _ => true
        };

        private static List<Mess> Around(Vector3 centre, float radius, System.Func<Mess, bool> wanted)
        {
            var found = new List<Mess>();
            if (MessSinkRegistry.Current is not Map.Playground world) return found;
            foreach (var mess in world.Messes)
            {
                if (!mess || !mess.Portion.Present) continue;
                var way = mess.transform.position - centre;
                if (Mathf.Abs(way.y) < 1 && way.x * way.x + way.z * way.z <= radius * radius && wanted(mess)) found.Add(mess);
            }
            return found;
        }

        internal static List<Mess> DryAhead(Movement player) =>
            Around(player.transform.position + player.transform.forward * 1.2f, SprinkleRadius, mess => mess.Dry);

        // The seal comes down on the nearest own patch in reach and takes the spill it belongs to with it.
        internal static List<Mess> OwnAhead(Movement player)
        {
            var author = StoolOutput.AuthorOf(player);
            var feet = player.transform.position;
            bool Mine(Mess mess) => mess.Portion.Author.Equals(author);
            var first = Around(feet + player.transform.forward * .7f, 1.1f, Mine)
                .OrderBy(mess => (mess.transform.position - feet).sqrMagnitude).FirstOrDefault();
            return first ? Around(first.transform.position, StampRadius, Mine) : new List<Mess>();
        }

        internal static bool PassOn(Movement player, Author author) => Change(OwnAhead(player),
            mess => new Portion(author, mess.Portion.Kind, mess.Portion.Amount), mess => mess.DroppedAt);

        private static Movement NearestOther(Movement player) => FindObjectsByType<Network.Avatar>(FindObjectsSortMode.None)
            .Where(avatar => avatar.gameObject != player.gameObject)
            .OrderBy(avatar => (avatar.transform.position - player.transform.position).sqrMagnitude)
            .FirstOrDefault()?.GetComponent<Movement>();

        private static bool Change(List<Mess> messes, System.Func<Mess, Portion> portion, System.Func<Mess, double> droppedAt)
        {
            if (messes.Count == 0 || MessSinkRegistry.Current is not Map.Playground world) return false;
            foreach (var mess in messes) world.ChangeMess(mess.Index, portion(mess), droppedAt(mess));
            return true;
        }

        // Every peer sees the charge go, so every peer sees the mist or the stamp land.
        private void Flourish()
        {
            var at = PickedUpBy.transform.position + PickedUpBy.transform.forward + Vector3.up * .25f;
            if (Spec.model == "Sprayer") MessFx.Splash(at, new Color(1, .62f, .74f), 28);
            else if (Spec.model == "Stamp") MessFx.Sparkle(at);
        }
    }
}
