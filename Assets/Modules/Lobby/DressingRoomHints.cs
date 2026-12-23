using UnityEngine;
using UnityEngine.UI;

namespace NatureCalls.UI
{
    // Legacy scene binding until DressingRoom is regenerated without the hint. HandBar owns this area.
    public sealed class DressingRoomHints : MonoBehaviour
    {
        public Text Label;

        private void Awake()
        {
            if (Label) Label.enabled = false;
        }
    }
}
