using UnityEngine;
using NatureCalls.Core;

namespace NatureCalls.Facility
{
    public sealed class ProgressPoint : MonoBehaviour
    {
        public readonly Progress Progress = new();
        public int Limit;
        public bool Open => Progress.Hits >= Limit;
        public void Refresh()
        {
            transform.Find("Intact").gameObject.SetActive(!Open);
            transform.Find("Broken").gameObject.SetActive(Open);
        }
    }
}
