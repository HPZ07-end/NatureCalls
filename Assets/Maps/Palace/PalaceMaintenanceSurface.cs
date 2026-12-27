using UnityEngine;

namespace NatureCalls.Map
{
    // Authoring backup: rebuilds always cut the original surface, never a previous cut.
    public sealed class PalaceMaintenanceSurface : MonoBehaviour
    {
        public Mesh OriginalMesh;
        public bool OriginalBoxEnabled;
    }
}
