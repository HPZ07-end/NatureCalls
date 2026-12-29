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
        private void Start() { manager = GetComponent<RepairManager>(); world = Hud.World; points=FindObjectsByType<RepairPoint>(FindObjectsSortMode.None); }
        private void OnGUI()
        {
            if (Hud.ControlsOpen) return;
            NatureCalls.UI.HandwritingFont.ApplyGui();
            var player = world != null && world.Camera != null ? world.Camera.Target : null;
            if (player == null) return;
            var movement = player.GetComponent<Movement>();
            var input = player.GetComponent<Input.PlayerInput>();
            ulong owner=movement.GetComponents<MonoBehaviour>().OfType<IClientOwner>().FirstOrDefault()?.ClientId ?? 0;
            var point = points.FirstOrDefault(p=>p!=null && p.State==RepairState.Repairing && p.Repairer==owner+1) ??
                (input != null && Map.MapRules.Current.Gait ? input.HandTarget(false) as RepairPoint ?? input.HandTarget(true) as RepairPoint :
                InteractionRegistry.Resolve(new InteractionContext(movement,owner,false,null), movement.ViewRay) as RepairPoint);
            if (point == null) return;
            float bottom = Screen.height - HandBar.Top * HandBar.ScreenScale;
            var rect = new Rect(Screen.width/2-150, Mathf.Min(Screen.height*.65f, bottom - 100),300,24);
            var theme=HudTheme.Current;
            theme.Box(new Rect(rect.x-14,rect.y-10,328,100));
            GUI.Label(rect, point.State == RepairState.Repairing ? $"{point.Config.ActionLabel}  {point.Progress:P0}" : point.Prompt(new InteractionContext(movement,0,false,null)));
            rect.y += 28;
            rect.height=10; rect.width *= point.Progress;
            var oldColor=GUI.color; GUI.color=theme.Accent;
            GUI.DrawTexture(rect,Texture2D.whiteTexture); GUI.color=oldColor;
            rect.width = 300; rect.height=24; rect.y += 20;
            GUI.Label(rect,$"已完成维修 {manager.CompletedRepairs}   剩余故障 {manager.FaultsRemaining}");
        }
    }
}
