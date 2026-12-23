using System;
using System.Linq;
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
        private const int Lock = 1, Unlock = 2;
        private int charges;
        internal int ChargeMask => charges;
        internal static bool IsScraper(Item item) => item is PalaceItem { charges: > 0 } prop && prop.Spec.model == "Scraper";
        internal bool CanLock => Spec.model == "Key" && (charges & Lock) != 0;
        internal bool CanUnlock => Spec.model == "Key" && (charges & Unlock) != 0;
        public override int RemainingUses => Spec.model != "Key" ? charges : charges == (Lock | Unlock) ? 2 : charges == Unlock ? 1 : charges;
        internal void RestoreCharges(int value)
        {
            if (charges == value && PromptLabel != null) return;
            charges = value;
            PromptLabel = Spec.label + (Spec.model switch
            {
                "Key" => value switch { 3 => " F锁/开", Lock => " F锁", Unlock => " F开", _ => "" },
                "Weight" => " 长按E投掷",
                "Scraper" => " F清理干粪便",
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
                    item.RestoreCharges(spec.model == "Key" ? Lock | Unlock : spec.model == "Weight" ? -1 : Mathf.Max(1, spec.charges));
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
            var rewards = PalaceItemConfig.Current.rewards;
            return index < 0 || index >= rewards.Length ? null : FindObjectsByType<PalaceItem>(FindObjectsSortMode.None)
                .FirstOrDefault(i => i.Reward && i.Spec.model == rewards[index]);
        }

        /// <summary>Authority only: one dried deposit has been scraped off.</summary>
        internal void Wear(Movement player)
        {
            RestoreCharges(charges - 1);
            if (charges == 0) Store(transform.position);
            player.GetComponent<ItemSync>()?.PublishUse(this);
        }

        public static PalaceItem Grant(Movement player, int index)
        {
            var rewards = PalaceItemConfig.Current.rewards;
            if (!player || index < 0 || index >= rewards.Length) return null;
            var item = FindObjectsByType<PalaceItem>(FindObjectsSortMode.None).FirstOrDefault(i =>
                i.Reward && i.Stored && i.charges != 0 && i.Spec.model == rewards[index]);
            if (item != null)
                item.ReleaseAt(player.transform.position + Vector3.up * .4f + player.transform.forward * .45f, Quaternion.identity);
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
            else
            {
                player.PalaceEffects.Apply(Spec, Time.time);
                RestoreCharges(0);
            }
            if (charges == 0) Store(transform.position);
            return true;
        }
    }
}
