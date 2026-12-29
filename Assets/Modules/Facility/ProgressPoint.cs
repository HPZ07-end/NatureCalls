using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>A wall that is either whole or broken through.</summary>
    public sealed class ProgressPoint : MonoBehaviour
    {
        public void Refresh(bool open)
        {
            var intact = transform.Find("Intact").gameObject;
            if (intact.activeSelf != open) return;
            intact.SetActive(!open);
            transform.Find("Broken").gameObject.SetActive(open);
        }
    }
}
