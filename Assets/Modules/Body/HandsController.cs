using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using NatureCalls.Core;
using NatureCalls.Player;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Network;

namespace NatureCalls.Input
{
    public sealed partial class PlayerInput
    {
        private sealed class HandsController
        {
            private readonly PlayerInput owner;
            internal HandsController(PlayerInput owner) => this.owner = owner;

            internal void Tick(Intent intent, Vector2 delta)
            {
                if (!Map.MapRules.Current.UsesClothing ||
                    !owner.controls.PantsGesture(intent.Left.Held, intent.Right.Held, delta, out int direction) ||
                    direction == 0 || owner.IsToileting) return;
                bool lowered = direction > 0;
                if (!lowered && owner.GetComponent<FurniturePose>()?.Toilet != null) return;
                owner.GetComponent<PlayerAppearance>()?.SetPants(lowered);
                owner.GetComponent<AvatarAppearance>()?.PublishPants(lowered);
            }
        }
    }
}
