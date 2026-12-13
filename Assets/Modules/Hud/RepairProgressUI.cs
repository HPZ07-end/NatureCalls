using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.UI
{
    public sealed class RepairProgressUI : MonoBehaviour
    {
        private RepairManager manager;
        private Playground world;
        private RepairPoint[] points;
        private void Start() { manager = GetComponent<RepairManager>(); world = FindFirstObjectByType<Playground>(); points=FindObjectsByType<RepairPoint>(FindObjectsSortMode.None); }
        private void OnGUI()
        {
            NatureCalls.UI.HandwritingFont.ApplyGui();
            var player = world != null && world.Camera != null ? world.Camera.Target : null;
            if (player == null) return;
            var movement = player.GetComponent<Movement>();
            var input = player.GetComponent<Input.PlayerInput>();
            ulong owner=movement.GetComponents<MonoBehaviour>().OfType<IClientOwner>().FirstOrDefault()?.ClientId ?? 0;
            var point = points.FirstOrDefault(p=>p!=null && p.State==RepairState.Repairing && p.Repairer==owner+1) ??
                (input != null && Map.MapRules.Current.Gait ? input.PalaceHandTarget(false) as RepairPoint ?? input.PalaceHandTarget(true) as RepairPoint :
                InteractionRegistry.Resolve(new InteractionContext(movement,owner,false,null), movement.ViewRay) as RepairPoint);
            if (point == null) return;
            var rect = new Rect(Screen.width/2-150, Screen.height*.65f,300,24);
            GUI.Box(rect, point.State == RepairState.Repairing ? $"{point.Config.ActionLabel}  {point.Progress:P0}" : point.Prompt(new InteractionContext(movement,0,false,null)));
            rect.y += 28;
            GUI.Box(rect, ""); rect.width *= point.Progress;
            var oldColor=GUI.color; GUI.color=new Color(.2f,.85f,.55f);
            GUI.DrawTexture(rect,Texture2D.whiteTexture); GUI.color=oldColor;
            rect.width = 300; rect.y += 28;
            GUI.Label(rect,$"已完成维修 {manager.CompletedRepairs}   剩余故障 {manager.FaultsRemaining}");
        }
    }
}
