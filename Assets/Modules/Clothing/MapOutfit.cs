using UnityEngine;

namespace NatureCalls.Player
{
    // Each visual prefab owns the meshes bound to its original Generic skeleton.
    public sealed class MapOutfit : MonoBehaviour
    {
        public Mesh Daily, Palace, Prison, Space;
        public Material Paint, Fabric, Visor;

        internal void Dress(SkinnedMeshRenderer skin, bool flight, bool palace)
        {
            skin.sharedMesh = flight ? Space : palace ? Palace : Daily;
            skin.sharedMaterials = flight
                ? new[] { Paint, Fabric, Visor }
                : new[] { Paint, Fabric };
        }
    }
}
