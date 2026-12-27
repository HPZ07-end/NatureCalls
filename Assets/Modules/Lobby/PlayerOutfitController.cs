using NatureCalls.Core;
using UnityEngine;

namespace NatureCalls.Player
{
    /// <summary>
    /// DressingRoom outfit flow: preview, confirm or cancel. Confirmed outfits are saved to <see cref="LocalProfile"/>.
    /// </summary>
    [DefaultExecutionOrder(280)]
    public sealed class PlayerOutfitController : MonoBehaviour
    {
        [SerializeField] private PlayerAppearance appearance;

        private OutfitSelection selection;
        private Input.PlayerInput input;
        private Movement movement;
        private UI.LobbyController lobby;
        private Map.DressingMirror station;
        private bool left;
        private float lift, blend;
        private bool wasDown, finishing;

        public OutfitCatalog Catalog => appearance.Catalog;
        public int PreviewIndex => selection.PreviewIndex;
        public int ConfirmedIndex => selection.ConfirmedIndex;
        public PlayerBodyType PreviewBodyType => selection.PreviewBodyType;
        public string PreviewName => Catalog[selection.PreviewIndex].Name;
        public bool IsSelecting => selection.IsSelecting;

        private void Awake()
        {
            if (appearance == null)
                appearance = GetComponent<PlayerAppearance>();
            input = GetComponent<Input.PlayerInput>();
            movement = GetComponent<Movement>();
            selection = new OutfitSelection(Catalog.Count, Catalog.Clamp(LocalProfile.OutfitIndex), LocalProfile.BodyType);
            Apply(selection.ConfirmedIndex);
        }

        // This component belongs to DressingRoomPlayer only. Plain PlanarMirrors never enter this flow.
        private void LateUpdate()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null || !input || !input.enabled || !appearance.HasRiggedBody)
            {
                EndTouch();
                return;
            }
            bool down = mouse.leftButton.isPressed || mouse.rightButton.isPressed;
            bool pressed = down && !wasDown;
            wasDown = down;
            var button = left ? mouse.leftButton : mouse.rightButton;
            if (!station)
            {
                if (!pressed) return;
                input.RefreshFocus();
                if (input.Focus is not Map.DressingMirror mirror || !mirror.CanInteract(movement) ||
                    Map.DressingRoomStool.CarriedBy(movement) != null || input.HeldItem != null) return;
                if (!lobby) lobby = FindFirstObjectByType<UI.LobbyController>();
                if (!lobby || lobby.IsLobbyOpen || (!movement.Controlled && !lobby.IsOutfitPanelOpen)) return;
                if (IsSelecting)
                {
                    var glass = mirror.GetComponent<Facility.PlanarMirror>();
                    if (!glass || !glass.ViewerCamera || !glass.Surface ||
                        !glass.Surface.bounds.IntersectRay(glass.ViewerCamera.ScreenPointToRay(mouse.position.ReadValue()))) return;
                }
                left = mouse.leftButton.isPressed;
                station = mirror;
                return;
            }
            if (!IsSelecting) input.RefreshFocus();
            if (!lobby || lobby.IsLobbyOpen || !station.CanInteract(movement) ||
                (!IsSelecting && (!movement.Controlled || input.Focus != station)))
            {
                EndTouch();
                return;
            }
            if (!finishing && button.isPressed)
                lift = Mathf.Clamp01(lift + mouse.delta.ReadValue().y / Mathf.Max(80,Screen.height*.19f));
            else if (down || lift < .38f)
            {
                EndTouch();
                return;
            }
            else finishing = true;

            // Finish a short flick over the same pose interval as a slow drag.
            blend = Mathf.MoveTowards(blend,lift>=.38f ? 1 : 0,Time.unscaledDeltaTime*8);
            bool contact = appearance.TouchForOutfit(left,lift>=.82f,blend);
            if (!finishing || blend<1) return;
            EndTouch();
            if (!contact) return;
            if (!IsSelecting) lobby.OpenOutfitPanel();
            if (IsSelecting) lobby.PreviewOutfit((PreviewIndex+1)%Catalog.Count);
        }

        private void EndTouch()
        {
            station=null;
            finishing=false;
            blend=lift=0;
        }

        private void OnDisable() { EndTouch(); wasDown=false; }
        private void OnApplicationFocus(bool focused) { if(!focused) EndTouch(); }

        public void BeginSelection()
        {
            selection.Begin();
            Apply(selection.PreviewIndex);
        }

        public void PreviewNext(int direction)
        {
            Apply(selection.Move(direction));
        }

        public void Preview(int index)
        {
            Apply(selection.Move(index - selection.PreviewIndex));
        }

        public void PreviewByBodyType(PlayerBodyType bodyType)
        {
            selection.ChooseBodyType(bodyType);
            Apply(selection.PreviewIndex);
        }

        public void ConfirmSelection()
        {
            EndTouch();
            selection.Confirm();
            LocalProfile.SetAppearance(selection.ConfirmedBodyType, selection.ConfirmedIndex);
            Apply(selection.ConfirmedIndex);
        }

        public void CancelSelection()
        {
            EndTouch();
            selection.Cancel();
            Apply(selection.ConfirmedIndex);
        }

        private void Apply(int index)
        {
            appearance.SetBodyType(selection.PreviewBodyType);
            appearance.ApplyOutfit(index);
            if (selection.IsSelecting) appearance.PlayReach();
        }
    }
}
