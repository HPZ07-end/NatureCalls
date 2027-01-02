using System.Linq;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>Switches between intact and damaged hull geometry.</summary>
    public sealed class SpaceWallDamagePreview : MonoBehaviour
    {
        public GameObject Intact;
        public GameObject Broken;
        public static bool TryTriggerRandom(out string cabin)
        {
            cabin = null;
            var repairs = FindObjectsByType<SpaceWallRepair>(FindObjectsSortMode.None);
            if (!CanTriggerRandom()) return false;
            var selected = repairs[Random.Range(0, repairs.Length)];
            selected.Preview.SetBroken(true);
            cabin = selected.gameObject.name.Substring(0, 1);
            return true;
        }
        public static bool CanTriggerRandom()
        {
            var repairs = FindObjectsByType<SpaceWallRepair>(FindObjectsSortMode.None);
            return repairs.Length == 3 && !repairs.Any(item => item.Preview == null || item.Preview.Broken.activeInHierarchy || item.Plate == null || item.Plate.Stored);
        }
        public void SetBroken(bool value)
        {
            if (value) GetComponent<SpaceWallRepair>()?.ResetPatch();
            Intact.SetActive(!value);
            Broken.SetActive(value);
            Physics.SyncTransforms();
        }
    }
}
