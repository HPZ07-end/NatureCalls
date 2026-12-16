using NatureCalls.Core;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class PalaceShelf : MonoBehaviour
    {
        public enum Kind { Tall, Swift, Stool, Crouch }
        public Kind Bay;
        public Vector3 Home;
        public Transform Pull;
        private PlaceableItem cup;
        private Vector3 rest;
        private float travel;
        public bool OnShelf => (transform.position - Home).sqrMagnitude <= .01f;

        private void Start()
        {
            cup = GetComponent<PlaceableItem>();
            rest = Pull.localPosition;
        }

        private void LateUpdate()
        {
            if (Pull == null) return;
            travel = Mathf.MoveTowards(travel, cup.IsPickedUp || !OnShelf ? 1 : 0, Time.deltaTime * 3);
            Pull.localPosition = rest + Vector3.down * (.09f * Mathf.Sin(Mathf.PI * travel));
        }

        public bool Allows(Movement player)
        {
            // Once taken out of the recess the cup is an ordinary shared item.
            if (!OnShelf) return true;
            var appearance = player.GetComponent<PlayerAppearance>();
            if (appearance == null) return false;
            return Bay switch
            {
                Kind.Tall => appearance.BodyType == PlayerBodyType.Tall,
                Kind.Swift => appearance.BodyType == PlayerBodyType.Swift && player.IsCrouching,
                Kind.Crouch => player.IsCrouching,
                _ => true // Item.CanReachHeight checks standing height and stool support.
            };
        }
    }
}
