using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls
{
    internal static class GameplayLog
    {
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        internal static void Move(Movement player, Vector2 direction, Vector3 startPosition, ref bool loggedFirstMove)
        {
            if (!loggedFirstMove && direction.sqrMagnitude > .01f && (player.transform.position - startPosition).sqrMagnitude > .000001f)
            {
                loggedFirstMove = true;
                Debug.Log($"PLAYER_MOVE_OK|input=({direction.x:F2},{direction.y:F2})|from=({startPosition.x:F3},{startPosition.y:F3},{startPosition.z:F3})|to=({player.transform.position.x:F3},{player.transform.position.y:F3},{player.transform.position.z:F3})");
            }
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        internal static void Jump(Movement player, float speed)
        {
            Debug.Log($"PLAYER_JUMP_OK|player={player.name}|speed={speed:F2}|position=({player.transform.position.x:F3},{player.transform.position.y:F3},{player.transform.position.z:F3})");
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        internal static void Sit(Movement player, Transform anchor, Vector3 returnPosition)
        {
            Debug.Log($"TOILET_SEATED|player={player.name}|seat=({anchor.position.x:F2},{anchor.position.z:F2})|from=({returnPosition.x:F2},{returnPosition.z:F2})");
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        internal static void Stand(Movement player, Vector3 returnPosition)
        {
            Debug.Log($"TOILET_STOOD_UP|player={player.name}|at=({returnPosition.x:F2},{returnPosition.z:F2})");
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        internal static void Ready(Movement player)
        {
            var listeners = Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Debug.Log($"OFFLINE_PLAYER_READY|position=({player.transform.position.x:F3},{player.transform.position.y:F3},{player.transform.position.z:F3})|" +
                $"controlled={player.Controlled}|inputEnabled={player.GetComponent<Input.PlayerInput>().enabled}|bodyRenderers={player.Body.GetComponentsInChildren<Renderer>().Length}|" +
                $"listeners={string.Join(",", listeners.Select(listener => listener.gameObject.name + ":" + listener.enabled + ":" + listener.gameObject.scene.name))}");
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        internal static void Pickup(Item item, Movement player)
        {
            Debug.Log($"ITEM_PICKUP_OK|roll={item.name}|player={player.name}");
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        internal static void Throw(Item item, Movement player, Vector3 velocity)
        {
            Debug.Log($"ITEM_THROW_OK|roll={item.name}|player={player.name}|speed={velocity.magnitude:F2}");
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        internal static void Locked(StallDoor door, Movement player)
        {
            Debug.Log($"STALL_DOOR_LOCK_BLOCKED|stall={door.name}|player={player.name}|inside=False");
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        internal static void Interact(StallDoor door, Movement player, bool inside)
        {
            Debug.Log($"STALL_DOOR_INTERACT_OK|stall={door.name}|player={player.name}|inside={inside}|state={door.State}");
        }
    }
}
