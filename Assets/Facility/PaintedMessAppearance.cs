using System.Collections.Generic;
using NatureCalls.Core;
using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>Local surface treatment for messes in a painted room.</summary>
    public sealed class PaintedMessAppearance : MonoBehaviour
    {
        public Bounds[] Areas;
        public Material DryPigment, WetPigment, PuddlePigment;
        private static readonly List<PaintedMessAppearance> Rooms = new();

        private void OnEnable() => Rooms.Add(this);
        private void OnDisable() => Rooms.Remove(this);

        public static Material At(Vector3 point, MessKind kind)
        {
            foreach (var room in Rooms)
            {
                if (room == null || room.Areas == null) continue;
                var local = room.transform.InverseTransformPoint(point);
                foreach (var area in room.Areas)
                {
                    if (!area.Contains(local)) continue;
                    return kind switch
                    {
                        MessKind.Puddle => room.PuddlePigment,
                        MessKind.LooseStool or MessKind.Vomit or MessKind.Accident or MessKind.Backflow => room.WetPigment,
                        _ => room.DryPigment
                    };
                }
            }
            return null;
        }
    }
}
