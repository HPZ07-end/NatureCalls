using System.Collections.Generic;
using NatureCalls.Core;
using NatureCalls.Map;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>
    /// The wound-up silver turtle: the authority crawls it from one of its owner's deposits to the next, fresh or dry.
    /// Other peers only ease towards the positions they receive.
    /// </summary>
    [RequireComponent(typeof(PalaceItem))]
    internal sealed class Turtle : MonoBehaviour
    {
        internal const float RunSeconds = 20, Speed = 1.6f, Reach = .3f;
        private const float RestSeconds = 1.5f, Sight = 9, TurnRate = 300;
        private static readonly RaycastHit[] hits = new RaycastHit[24];

        private PalaceItem item;
        private Movement owner;
        private Mess target;
        private readonly HashSet<Mess> unreachable = new();
        private float left, heading, nextLook, nextReport, stuckSince;
        private Vector3 goal;
        private Quaternion goalTurn;
        private bool following;

        internal bool Running => left > 0;

        private void Awake() => item = GetComponent<PalaceItem>();

        internal void Wind(Movement player)
        {
            owner = player;
            left = RunSeconds + RestSeconds;
            heading = player.transform.eulerAngles.y;
            unreachable.Clear();
            target = null;
            nextLook = 0;
            var at = MessLook.FloorBelow(player.transform.position + player.transform.forward * .55f);
            if (Blocked(player.transform.position + Vector3.up * .14f, at + Vector3.up * .14f)) at = MessLook.FloorBelow(player.transform.position);
            item.ApplySharedRest(at + Vector3.up * Height, Quaternion.Euler(0, heading, 0));
            GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.None;
        }

        private float Height => GetComponent<BoxCollider>().size.y * .5f * transform.lossyScale.y;

        /// <summary>A received position while it runs elsewhere. False when it is too far to have been crawled.</summary>
        internal bool Follow(Vector3 position, Quaternion rotation)
        {
            if ((position - transform.position).sqrMagnitude > 1) return false;
            GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.None;
            goal = position;
            goalTurn = rotation;
            return following = true;
        }

        private void Update()
        {
            if (following && !Running)
            {
                if (item.Stored || item.IsPickedUp) { following = false; return; }
                float blend = 1 - Mathf.Exp(-12 * Time.deltaTime);
                transform.SetPositionAndRotation(Vector3.Lerp(transform.position, goal, blend), Quaternion.Slerp(transform.rotation, goalTurn, blend));
                return;
            }
            if (!Running || Match.Frozen) return;
            left -= Time.deltaTime;
            if (left <= 0 || !owner)
            {
                left = 0;
                item.Store(transform.position);
                Report();
                return;
            }
            if (left > RestSeconds) Crawl(Time.deltaTime);
            if (Time.time < nextReport) return;
            nextReport = Time.time + .1f;
            Report();
        }

        private void Report()
        {
            if (Network.Facilities.Current is { IsServer: true } host) host.PublishItem(item);
        }

        private void Crawl(float seconds)
        {
            if (MessSinkRegistry.Current is not Playground world) return;
            var at = transform.position - Vector3.up * Height;
            if (target && (!target.gameObject.activeSelf || !target.Portion.Present || !Mine(target))) target = null;
            if (!target && Time.time >= nextLook)
            {
                nextLook = Time.time + .2f;
                target = Nearest(world, at);
                stuckSince = Time.time;
            }
            var way = target ? Vector3.ProjectOnPlane(target.transform.position - at, Vector3.up) : Quaternion.Euler(0, heading, 0) * Vector3.forward;
            if (target && way.magnitude <= Reach)
            {
                if (!world.FinishCleaning(target, owner, true)) unreachable.Add(target);
                else { Archive.ArchiveTracker.Report(owner, "turtleClean"); MessFx.Sparkle(at + Vector3.up * .1f); }
                target = null;
                nextLook = 0;
                return;
            }
            float wanted = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            heading = Mathf.MoveTowardsAngle(heading, wanted, TurnRate * seconds);
            var ahead = Quaternion.Euler(0, heading, 0) * Vector3.forward;
            // Turn on the spot first, so that it never circles a deposit.
            float step = Mathf.Abs(Mathf.DeltaAngle(heading, wanted)) > 50 ? 0 : Speed * seconds;
            var from = at + Vector3.up * .14f;
            if (Blocked(from, from + ahead * (step + .16f)))
            {
                step = 0;
                if (!target) heading += 130;
            }
            if (target && Time.time - stuckSince > 1 + Sight / Speed) { unreachable.Add(target); target = null; }
            var next = MessLook.FloorBelow(at + ahead * step);
            if (Mathf.Abs(next.y - at.y) > .3f) next = at;
            transform.SetPositionAndRotation(next + Vector3.up * Height, Quaternion.Euler(0, heading, Mathf.Sin(Time.time * 14) * 5));
        }

        private bool Mine(Mess mess) => mess.Portion.Author.Equals(StoolOutput.AuthorOf(owner));

        private Mess Nearest(Playground world, Vector3 at)
        {
            Mess best = null;
            float nearest = Sight;
            foreach (var mess in world.Messes)
            {
                if (!mess || !mess.Portion.Present || !Mine(mess) || unreachable.Contains(mess)) continue;
                var way = mess.transform.position - at;
                if (Mathf.Abs(way.y) > .6f || way.magnitude >= nearest) continue;
                if (Blocked(at + Vector3.up * .14f, mess.transform.position + Vector3.up * .05f)) continue;
                nearest = way.magnitude;
                best = mess;
            }
            return best;
        }

        // People and loose things do not stop it, only walls and furniture.
        private bool Blocked(Vector3 from, Vector3 to)
        {
            var way = to - from;
            int count = Physics.RaycastNonAlloc(from, way.normalized, hits, way.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!hits[i].collider.GetComponentInParent<Movement>() && !hits[i].collider.GetComponentInParent<Item>() && hits[i].normal.y < .7f) return true;
            return false;
        }
    }
}
