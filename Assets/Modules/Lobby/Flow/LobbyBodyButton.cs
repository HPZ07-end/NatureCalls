using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Network;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    public sealed class LobbyBodyButton : InteractableComponent
    {
        private LobbyMirrorStation station;
        private PlayerBodyType body;
        private string caption;
        private TextMesh label;

        internal static void Create(LobbyMirrorStation mirror, int row, PlayerBodyType body, string caption)
        {
            var button = GameObject.CreatePrimitive(PrimitiveType.Cube);
            button.name = "Body " + body;
            button.transform.SetParent(mirror.transform, false);
            button.transform.localPosition = new Vector3(-.91f, 1.82f - row * .32f, .105f);
            button.transform.localScale = new Vector3(.36f, .25f, .09f);
            button.GetComponent<BoxCollider>().isTrigger = true;
            button.GetComponent<Renderer>().sharedMaterial = mirror.Frame.sharedMaterial;
            var instance = button.AddComponent<LobbyBodyButton>();
            instance.station = mirror;
            instance.body = body;
            instance.caption = caption;
            var text = Instantiate(mirror.Label, mirror.transform);
            text.transform.localPosition = button.transform.localPosition + Vector3.forward * .06f;
            text.characterSize = .039f;
            text.text = caption;
            instance.label = text;
        }

        private bool Editable => LobbyLocal.Offline is { } flow
            ? station.Slot == 0 && flow.Phase == LobbyFlowPhase.Meeting && !flow.Find(0).MeetingReady
            : LobbyLocal.HasMember && LobbyLocal.Member.Slot == station.Slot &&
              LobbyLocal.Room.Phase.Value == LobbyPhase.Meeting && !LobbyLocal.Member.MeetingReady;

        public override float Distance => station.InteractionDistance;
        public override bool CanInteract(InteractionContext context) => station != null && context.Player != null &&
            Vector3.Distance(context.Player.ViewOrigin, transform.position) <= Distance;

        public override string Prompt(InteractionContext context) =>
            Editable ? $"E 选择体型 · {caption}" : "在自己的镜前取消准备后可选择体型";

        public override bool Perform(InteractionContext context)
        {
            if (!Editable) return false;
            LocalProfile.SetAppearance(body, LocalProfile.OutfitIndex);
            if (LobbyLocal.Offline is { } flow)
            {
                var appearance = context.Player.GetComponent<PlayerAppearance>();
                appearance.SetBodyType(body);
                appearance.ApplyIdentityColor(LobbyPalette.ColorOf(flow.Find(0).Color));
            }
            else LobbyLocal.Room.SetAppearance(body, LocalProfile.OutfitIndex);
            return true;
        }

        private void LateUpdate()
        {
            bool selected = LobbyLocal.Offline != null && station.Slot == 0 && LocalProfile.BodyType == body;
            if (LobbyLocal.Room != null)
                foreach (var member in LobbyLocal.Room.Members)
                    if (member.Slot == station.Slot) selected = member.BodyType == body;
            label.color = selected ? new Color(1f, .73f, .24f) : Color.white;
        }
    }
}
