using System.Collections.Generic;
using System.Linq;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>Inputs available to a facility action. The registry owns selection; facilities own meaning.</summary>
    public readonly struct InteractionContext
    {
        public readonly Movement Player;
        public readonly ulong ClientId;
        public readonly bool Online;
        /// <summary>Hand slot that requested an item action; legacy callers default to the right hand.</summary>
        public readonly HandSide Hand;
        /// <summary>Online: the local player's request channel to the server (implemented by Network/DoorSync).</summary>
        public readonly IFacilityRequests Requests;
        /// <summary>The player is mid-toileting or cleaning. Doors, pickups and the toolbox still work; traversal and busy-gated stations do not.</summary>
        public readonly bool Busy;
        public InteractionContext(Movement player, ulong clientId, bool online, IFacilityRequests requests, bool busy = false, HandSide hand = HandSide.Right)
        { Player = player; ClientId = clientId; Online = online; Requests = requests; Busy = busy; Hand = hand; }
    }

    /// <summary>
    /// Requests a facility sends to the server when online. Declared here so Facility and Map never reference Network;
    /// Network/DoorSync implements it and the server re-validates every request.
    /// </summary>
    public interface IFacilityRequests
    {
        bool RequestPickup(Item item);
        bool RequestPickup(Item item, HandSide hand);
        bool RequestDoor(StallDoor door);
        bool RequestToolbox(Toolbox toolbox, HandSide hand);
        bool RequestTraversal(ITraversalFacility access);
        bool RequestInteract(IInteractable interactable);
    }

    public interface IInteractable
    {
        int Priority { get; }
        Transform Target { get; }
        Vector3 AimPoint { get; }
        float Distance { get; }
        bool CanInteract(InteractionContext context);
        string Prompt(InteractionContext context);
        bool Perform(InteractionContext context);
    }

    public interface ITraversalFacility
    {
        bool CanTraverse(Movement player);
        /// <summary>Owner side, after the server granted the traversal: move the player.</summary>
        bool TraverseGranted(Movement player);
        /// <summary>Opens or closes the passage (a cover). Shared through ISharedState when the facility implements it.</summary>
        void SetOpen(bool value);
    }
    /// <summary>One shared value of a facility: a small state code and an owner (0 = nobody; the meaning is the facility's own).</summary>
    public readonly struct SharedFacilityValue
    {
        public readonly ushort State;
        public readonly ulong Owner;
        public SharedFacilityValue(ushort state, ulong owner = 0) { State = state; Owner = owner; }
    }

    /// <summary>
    /// A facility whose state is shared online. It declares a fixed number of entries; Network/Facilities gives them
    /// stable ids (map hierarchy order), seeds them on the server, publishes what the server changes and applies them on
    /// every peer, including late joiners. The facility never talks to the network itself.
    /// </summary>
    public interface ISharedState
    {
        int SharedEntryCount { get; }
        SharedFacilityValue ReadShared(int index);
        void ApplyShared(int index, SharedFacilityValue value);
        /// <summary>Server: drop whatever a disconnected client held. The change is published afterwards.</summary>
        void ReleaseOwner(ulong clientId);
    }
    public interface ISharedStateAuthority { void SetAuthority(bool value); }

    /// <summary>Network adapters expose an owner id without making Facility depend on Network.</summary>
    public interface IClientOwner { ulong ClientId { get; } }

    public interface IInteractableProvider
    {
        IEnumerable<IInteractable> Interactables { get; }
    }

    /// <summary>Input-side long press contract. The action is still validated by Perform on the authority.</summary>
    public interface IHoldInteractable
    {
        float HoldSeconds { get; }
        /// <summary>Keeps going for as long as the key stays down.</summary>
        bool Repeats => false;
    }

    /// <summary>Scene-local registry. Components register themselves and disappear with their scene.</summary>
    public static class InteractionRegistry
    {
        private static readonly List<IInteractable> entries = new();
        public static void Register(IInteractable value) { if (value != null && !entries.Contains(value)) entries.Add(value); }
        public static void Unregister(IInteractable value) => entries.Remove(value);
        public static IEnumerable<IInteractable> All => entries.Where(value => value != null && (!(value is UnityEngine.Object unity) || unity != null));
        public static IInteractable Resolve(InteractionContext context, Ray? view, System.Func<IInteractable, bool> except = null)
        {
            // Keep the front item in the ray ordering even if the active slot is occupied.
            // ActiveHandController chooses the free hand or reports full hands.
            bool palaceHands = view.HasValue && Map.MapRules.Current.Palace;
            var candidates = All.Where(value => palaceHands && value is Item item
                ? item.CanPickupForHand(context.Player) : value.CanInteract(context)).Where(value => except == null || !except(value)).ToList();
            if (candidates.Count == 0) return null;
            if (view.HasValue)
            {
                var ray = view.Value;
                // Like a block-game crosshair: the first usable target along the ray wins. Reach is limited by each
                // target's own distance check (CanInteract) and the ray length.
                var self = context.Player != null ? context.Player.transform : null;
                var hits = Physics.RaycastAll(ray, Mathf.Max(1f, candidates.Max(item => item.Distance)),
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
                System.Array.Sort(hits, (a,b) => a.distance.CompareTo(b.distance));
                if (palaceHands)
                {
                    // Small supplies often share a tabletop with a much larger decorative prop.
                    // Only favour a direct trigger hit within the same setting, never through a wall.
                    float limit = float.PositiveInfinity;
                    foreach (var hit in hits)
                    {
                        if (self != null && hit.transform.IsChildOf(self)) continue;
                        if (hit.distance > limit) break;
                        var item = hit.collider.GetComponentInParent<Item>();
                        if (item is Tasks.PalaceTaskMovable movable && movable.SeatAt(ray) is FurnitureSeat seat &&
                            candidates.Contains(seat)) return TaskBehind(hits, candidates, self) ?? seat;
                        if (item is Tasks.IPalaceTaskObject && candidates.Contains(item)) return item;
                        if (hit.collider.isTrigger || item && item.IsPickedUp) continue;
                        if (item is not PlaceableItem) break;
                        limit = Mathf.Min(limit, hit.distance + .35f);
                    }
                }
                foreach (var value in hits)
                {
                    if (self != null && value.transform.IsChildOf(self)) continue;
                    var target = candidates.Where(item => item is InteractableComponent component
                        ? component.Owns(value.collider.transform) : value.transform == item.Target || value.transform.IsChildOf(item.Target))
                        .OrderByDescending(item => { int depth=0; for(var node=item.Target;node!=null;node=node.parent)depth++; return depth; })
                        .ThenBy(item=>item.Priority)
                        // Two tasks can share one table or fireplace. The nearer mark wins.
                        .ThenBy(item=>item is Tasks.PalaceTaskObject ? (item.AimPoint-value.point).sqrMagnitude : 0).FirstOrDefault();
                    // A service riser has one visible control. Keep E on its valve even
                    // when the overlapping regulator trigger is reported first. F resolves the repair.
                    if (palaceHands && target is PipeControl { Action: PipeAction.Regulator } regulator && regulator.ContactSurface)
                        target = candidates.OfType<PipeControl>().FirstOrDefault(p => p.Action == PipeAction.Valve &&
                            p.Pipe == regulator.Pipe && p.ContactSurface == regulator.ContactSurface) ?? regulator;
                    // Looking down at the valve can first hit the inlet box above it.
                    // Only disambiguate controls on this fixture, never bypass another object.
                    if (target is PipeControl port && palaceHands && port.Action is PipeAction.Valve or PipeAction.Inlet)
                    {
                        var best = port;
                        float error = Vector3.Angle(ray.direction, port.AimPoint - ray.origin);
                        foreach (var candidate in candidates)
                        {
                            if (candidate is not PipeControl other || other.Pipe != port.Pipe || other == port ||
                                other.Action is not (PipeAction.Valve or PipeAction.Inlet)) continue;
                            float angle = Vector3.Angle(ray.direction, other.AimPoint - ray.origin);
                            if (angle >= error || angle > 6f || !other.Shape.bounds.IntersectRay(ray)) continue;
                            best = other;
                            error = angle;
                        }
                        target = best;
                    }
                    if (target is FurnitureSeat or PipeControl && palaceHands) return TaskBehind(hits, candidates, self) ?? target;
                    if (target != null) return target;
                    // Even when the drawer has no available action or a tap skips hold tasks,
                    // its visible front must not fall through to the open cabinet's door.
                    if (palaceHands && value.collider.isTrigger &&
                        value.collider.GetComponentInParent<Tasks.PalaceTaskObject>()?.DrawerFace == value.collider)
                        return null;
                }
                // Open cabinet panels rotate away from the closed body box. Intersect their real renderer bounds
                // as a fallback only after physical targets, so opened doors stay closeable without blocking contents.
                IInteractable door = null;
                float nearestDoor = float.MaxValue;
                foreach (var value in candidates.OfType<HingedContainer>())
                    if (value.OpenDoorIntersects(ray, out var hit) && hit < nearestDoor)
                    {
                        nearestDoor = hit;
                        door = value;
                    }
                if (door != null) return door;
                // Crosshair tolerance: about 6 degrees around the view ray, and only for targets already in reach
                // (candidates passed CanInteract). Nothing off to the side or behind the player is picked any more.
                const float cone = .9945f;
                var near = candidates.Where(value => Vector3.Dot(ray.direction, (value.AimPoint - ray.origin).normalized) >= cone)
                    .OrderBy(value => Vector3.Cross(ray.direction, value.AimPoint - ray.origin).sqrMagnitude)
                    .ThenBy(value => value.Priority).FirstOrDefault();
                // Nothing inside an open cupboard was meant, so the cupboard itself answers and can be closed.
                return near ?? (palaceHands ? hits.Select(hit => candidates.OfType<HingedContainer>()
                    .FirstOrDefault(value => value.IsOpen && value.Shape == hit.collider)).FirstOrDefault(value => value != null) : null);
            }
            return candidates.OrderBy(value => Vector3.Distance(context.Player.transform.position, value.AimPoint))
                .ThenBy(value => value.Priority).FirstOrDefault();
        }

        /// <summary>
        /// A chair stands in front of every place setting, and pipes in front of a valve. When the next step of a task lies
        /// right behind them it wins; a short press still reaches the chair. Never looks through a wall or another object.
        /// </summary>
        private static IInteractable TaskBehind(RaycastHit[] hits, List<IInteractable> candidates, Transform self)
        {
            foreach (var hit in hits)
            {
                if (self != null && hit.transform.IsChildOf(self)) continue;
                var task = candidates.OfType<Tasks.PalaceTaskObject>().Where(value => value.Owns(hit.collider.transform))
                    .OrderBy(value => (value.AimPoint - hit.point).sqrMagnitude).FirstOrDefault();
                if (task != null) return task;
                if (hit.collider.isTrigger || candidates.Any(value => value is FurnitureSeat or PipeControl && ((InteractableComponent)value).Owns(hit.collider.transform))) continue;
                return null;
            }
            return null;
        }
    }

    /// <summary>Shared reach contract for map stations and generic facility providers.</summary>
    public static class Interaction
    {
        public const float Reach = 1.15f;
        public const float ReachHeightBand = .95f;
        public const float ReachDistance = Reach + .55f;
        public static Vector3 ReachCenter(Movement player) => player.transform.position + Vector3.up * .55f;
        public static bool InReach(Movement player, Transform target)
        {
            if (player == null || target == null) return false;
            var center = ReachCenter(player);
            return Mathf.Abs(target.position.y - center.y) <= ReachHeightBand &&
                (target.position - center).sqrMagnitude < Reach * Reach;
        }
        public static bool InReach(InteractionContext context, Transform target) =>
            !context.Busy && InReach(context.Player, target);
    }

    public abstract class InteractableComponent : MonoBehaviour, IInteractable
    {
        internal PalaceTouch LastTouch { get; set; }
        public virtual int Priority => 0;
        public virtual Transform Target => transform;
        public virtual Vector3 AimPoint
        {
            get
            {
                var bounds = new Bounds(transform.position, Vector3.zero); var found = false;
                foreach (var collider in GetComponentsInChildren<Collider>(true)) { if (!found) { bounds = collider.bounds; found = true; } else bounds.Encapsulate(collider.bounds); }
                if (!found) foreach (var renderer in GetComponentsInChildren<Renderer>(true)) { if (!found) { bounds = renderer.bounds; found = true; } else bounds.Encapsulate(renderer.bounds); }
                return bounds.center;
            }
        }
        public virtual float Distance => 1.5f;
        /// <summary>Whether a crosshair hit on <paramref name="hit"/> means this object (its target, or extra colliders it owns).</summary>
        public virtual bool Owns(Transform hit) => hit == Target || hit.IsChildOf(Target);
        public abstract bool CanInteract(InteractionContext context);
        public abstract string Prompt(InteractionContext context);
        public abstract bool Perform(InteractionContext context);
        protected virtual void OnEnable() => InteractionRegistry.Register(this);
        protected virtual void OnDisable() => InteractionRegistry.Unregister(this);
    }
}
