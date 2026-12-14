using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class PropClassification : MonoBehaviour
    {
        public string Label;
        public bool Interactive;
        public bool Damageable;
        public bool Decorative => !Interactive && !Damageable;
    }
}
