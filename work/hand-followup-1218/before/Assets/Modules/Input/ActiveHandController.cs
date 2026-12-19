using System.Collections.Generic;
using NatureCalls.Facility;
using NatureCalls.Network;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Input
{
    public sealed partial class PlayerInput
    {
        /// <summary>
        /// One shared E state machine for both hands. The hands are only slots; all item actions act on the
        /// active slot. Existing mouse-hand facility controls stay untouched and take E priority when their
        /// crosshair facility is in front.
        /// </summary>
        private sealed class ActiveHandController
        {
            private readonly PlayerInput owner;
            private bool eHeld;
            private float ePressedAt;
            private Item aimItem;
            private float aimPitch, aimYaw;
            private string feedback = "";
            private float feedbackUntil;
            private Item pickable;
            private RaycastHit? surfaceHit;
            private bool previewValid;
            private string placementReason = "";
            private PlacementPreview preview;
            private LineRenderer trajectory;
            private GameObject trajectoryRoot;
            private Material trajectoryMaterial;
            private Vector3 throwVelocity;

            internal bool AimingThrow { get; private set; }
            internal HandSide ThrowHand { get; private set; } = HandSide.Right;
            internal CrosshairTargetType TargetType { get; private set; }
            internal bool Highlight { get; private set; }
            internal string Hint { get; private set; } = "";
            internal bool OwnsInteract { get; private set; }
            internal bool OwnsThrow { get; private set; }
            internal bool GestureHeld => eHeld || AimingThrow;
            internal Vector3 ThrowLandingPoint { get; private set; }
            internal Vector3 ThrowVelocity => throwVelocity;

            internal ActiveHandController(PlayerInput owner) => this.owner = owner;

            internal int HeldItemId(Item item)
            {
                if (item == null) return 0;
                var host = Network.Facilities.Current;
                if (host != null && host.items != null)
                {
                    int index = System.Array.IndexOf(host.items, item);
                    if (index >= 0) return index + 1;
                }
                return item.GetInstanceID();
            }

            internal void Tick(Intent intent, Vector2 delta)
            {
                OwnsInteract = false;
                OwnsThrow = false;
                if (!AimingThrow && owner.movement.Controlled && !owner.movement.IsTraversing && !owner.IsToileting)
                {
                    // The wheel already selects multi-action facilities on a hand; leave that binding alone.
                    bool choosing = Map.MapRules.Current.InteractionChoices &&
                        (owner.controls.Left.Target is PipeControl || owner.controls.Right.Target is PipeControl);
                    if (intent.SwitchHand || (Mathf.Abs(intent.Scroll) > .01f && !choosing)) owner.ToggleActiveHand();
                }
                UpdateTarget();
                if (AimingThrow)
                {
                    if (!CanUseHands()) { EndAim(); return; }
                    AimTick(intent, delta);
                    return;
                }
                if (!CanUseHands()) { eHeld = false; return; }
                if (!eHeld && intent.Interact)
                {
                    bool hasTarget = TargetType != CrosshairTargetType.None;
                    bool held = ActiveItem != null;
                    if (CanUseHands() && !FacilityPriority() && (hasTarget || held))
                    {
                        eHeld = true;
                        ePressedAt = Time.unscaledTime;
                        feedback = "";
                        feedbackUntil = 0;
                    }
                }
                if (!eHeld) return;
                OwnsInteract = true;
                float heldFor = Time.unscaledTime - ePressedAt;
                var activeItem = ActiveItem;
                if (activeItem != null && heldFor >= owner.ThrowAimHoldSeconds)
                {
                    BeginThrowAim(activeItem);
                    AimTick(intent, delta);
                    return;
                }
                if (intent.InteractionReleased || !intent.HoldInteraction)
                {
                    if (heldFor < owner.ThrowAimHoldSeconds) ShortInteract();
                    eHeld = false;
                }
            }

            private Item ActiveItem => owner.ItemInHand(owner.ActiveHand == HandSide.Left);

            private bool CanUseHands()
            {
                var movement = owner.movement;
                if (movement == null || !movement.Controlled || movement.IsTraversing || movement.Seat != null || movement.GaitFalling) return false;
                if (owner.IsToileting || owner.posture.State != PostureState.Standing) return false;
                if (owner.SpacePractice != null || Map.MapRules.Current.Space) return false;
                return true;
            }

            /// <summary>Old E facilities (doors, buttons, holds) keep priority when the crosshair is on one.</summary>
            private bool FacilityPriority()
            {
                if (Map.MapRules.Current.Gait && !Map.MapRules.Current.Prison && !Map.MapRules.Current.Versus) return false;
                owner.RefreshFocus();
                return owner.Focus != null && owner.Focus is not Item;
            }

            private void UpdateTarget()
            {
                TargetType = CrosshairTargetType.None;
                Highlight = false;
                pickable = null;
                surfaceHit = null;
                previewValid = false;
                placementReason = "";
                if (!CanUseHands())
                {
                    preview?.Hide();
                    Hint = "";
                    return;
                }
                var ray = owner.movement.ViewRay;
                var rayHits = Physics.RaycastAll(ray, owner.HandReach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
                System.Array.Sort(rayHits, (a, b) => a.distance.CompareTo(b.distance));
                float pickableDistance = 0;
                foreach (var hit in rayHits)
                {
                    if (hit.collider == null || hit.transform.IsChildOf(owner.transform)) continue;
                    var item = hit.collider.GetComponentInParent<Item>();
                    if (item != null)
                    {
                        if (item.PickedUpBy != null) continue;
                        if (pickable == null)
                        {
                            if (!item.CanPickupForHand(owner.movement)) break;
                            pickable = item;
                            pickableDistance = hit.distance;
                            continue;
                        }
                        if (item != pickable) continue;
                        continue;
                    }
                    if (hit.collider.isTrigger) continue;
                    if (hit.collider.GetComponentInParent<InteractableComponent>() != null) break;
                    if (pickable == null) surfaceHit = hit;
                    else if (hit.distance - pickableDistance <= .06f) surfaceHit = hit;
                    break;
                }
                bool both = pickable != null && surfaceHit.HasValue;
                TargetType = both ? CrosshairTargetType.Both :
                    pickable != null ? CrosshairTargetType.Pickable :
                    surfaceHit.HasValue ? CrosshairTargetType.PlaceableSurface : CrosshairTargetType.None;
                Highlight = TargetType != CrosshairTargetType.None;
                BuildHint(ray);
                if (Time.unscaledTime < feedbackUntil && !string.IsNullOrEmpty(feedback) && !AimingThrow) Hint = feedback;
            }

            private void BuildHint(Ray ray)
            {
                bool left = owner.ActiveHand == HandSide.Left;
                var active = ActiveItem;
                if (AimingThrow)
                {
                    preview?.Hide();
                    Hint = "投掷瞄准 · 松开 E 投出 · Esc 取消 · 鼠标调整落点";
                    return;
                }
                bool places = TargetType is CrosshairTargetType.PlaceableSurface or CrosshairTargetType.Both or CrosshairTargetType.None;
                if (active != null && places)
                {
                    previewValid = HandPlacement.TryCompute(active, owner.movement, ray, surfaceHit,
                        out var previewPosition, out var previewRotation, out placementReason);
                    if (previewValid)
                    {
                        preview ??= new PlacementPreview(owner);
                        preview.Show(active, previewPosition, previewRotation);
                    }
                    else preview?.Hide();
                }
                else preview?.Hide();

                if (TargetType == CrosshairTargetType.Both)
                {
                    Hint = active != null ? (previewValid ? $"E 放置 → {HandName(left)}" : placementReason)
                        : "准星同时命中物品和表面，请调整准星";
                }
                else if (TargetType == CrosshairTargetType.Pickable)
                {
                    if (active == null) Hint = $"E 拾取 → {HandName(left)}";
                    else if (owner.ItemInHand(!left) == null) Hint = $"E 拾取 → {HandName(!left)}（自动切换）";
                    else Hint = "双手已满，请先放置或投掷";
                }
                else if (TargetType == CrosshairTargetType.PlaceableSurface)
                {
                    Hint = active != null ? (previewValid ? $"E 放置 → {HandName(left)}" : placementReason) : "空手无法放置";
                }
                else if (active != null)
                {
                    Hint = previewValid ? "E 放置在准星前方" : placementReason;
                }
                else Hint = "";
            }

            private void ShortInteract()
            {
                bool left = owner.ActiveHand == HandSide.Left;
                var active = ActiveItem;
                if (TargetType == CrosshairTargetType.Both)
                {
                    if (active != null) PlaceActive(active);
                    else Feedback("准星同时命中物品和表面，请调整准星");
                    return;
                }
                if (TargetType == CrosshairTargetType.Pickable)
                {
                    if (active == null) PickupInto(left);
                    else if (owner.ItemInHand(!left) == null)
                    {
                        var other = !left;
                        owner.SetActiveHand(other ? HandSide.Left : HandSide.Right);
                        if (!PickupInto(other))
                        {
                            owner.SetActiveHand(left ? HandSide.Left : HandSide.Right);
                            Feedback("无法拾取该物品");
                        }
                    }
                    else Feedback("双手已满，请先放置或投掷");
                    return;
                }
                if (TargetType == CrosshairTargetType.PlaceableSurface)
                {
                    if (active != null) PlaceActive(active);
                    else Feedback("空手无法放置");
                    return;
                }
                if (active != null) PlaceActive(active);
            }

            private bool PickupInto(bool left)
            {
                if (pickable == null || pickable.PickedUpBy != null) return false;
                var hand = left ? HandSide.Left : HandSide.Right;
                if (Item.FindInSlot(owner.movement, hand) != null) return false;
                bool ok = owner.Online
                    ? owner.facilities.GetComponent<ItemSync>().RequestPickupToSlot(pickable, hand)
                    : pickable.PickupForSlot(owner.movement, hand);
                if (ok) { feedback = ""; feedbackUntil = 0; owner.PlayFacilityReach(); }
                return ok;
            }

            private void PlaceActive(Item item)
            {
                var ray = owner.movement.ViewRay;
                if (!HandPlacement.TryCompute(item, owner.movement, ray, surfaceHit, out var position, out var rotation, out var reason))
                {
                    Feedback(reason);
                    return;
                }
                bool ok;
                if (owner.Online)
                    ok = owner.facilities.GetComponent<ItemSync>().RequestPlaceItemAt(item, position, rotation);
                else
                {
                    item.ApplySharedRest(position, rotation);
                    Physics.SyncTransforms();
                    ok = true;
                }
                preview?.Hide();
                if (!ok) { Feedback("服务器拒绝了这次放置，请重试"); return; }
                feedback = "";
                feedbackUntil = 0;
                owner.PlayFacilityReach();
            }

            private void BeginThrowAim(Item item)
            {
                AimingThrow = true;
                ThrowHand = owner.ActiveHand;
                aimItem = item;
                aimPitch = aimYaw = 0f;
                eHeld = true;
                preview?.Hide();
                PublishThrowAim(true, ThrowHand);
            }

            private void AimTick(Intent intent, Vector2 delta)
            {
                OwnsInteract = true;
                if (aimItem == null || aimItem.PickedUpBy != owner.movement || aimItem.HeldSide != ThrowHand)
                {
                    EndAim();
                    return;
                }
                aimPitch = Mathf.Clamp(aimPitch + delta.y * owner.movement.Sensitivity * 1.2f, -35f, 35f);
                aimYaw = Mathf.Clamp(aimYaw + delta.x * owner.movement.Sensitivity * 1.2f, -35f, 35f);
                UpdateTrajectory(aimItem);
                Hint = "投掷瞄准 · 松开 E 投出 · Esc 取消 · 鼠标调整落点";
                bool confirm = intent.Throw;
                if (confirm) OwnsThrow = true;
                if (intent.InteractionReleased || !intent.HoldInteraction || confirm) ThrowAimed();
            }

            private void UpdateTrajectory(Item item)
            {
                EnsureTrajectory();
                if (trajectory == null) return;
                ComputeThrow(item, out var origin, out var velocity);
                throwVelocity = velocity;
                var points = new List<Vector3>(64);
                var position = origin;
                var step = velocity * .03f;
                points.Add(position);
                ThrowLandingPoint = position;
                for (int i = 0; i < 64; i++)
                {
                    var next = position + step;
                    step += Physics.gravity * .03f;
                    if (Physics.Linecast(position, next, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                        !hit.transform.IsChildOf(owner.transform))
                    {
                        points.Add(hit.point);
                        ThrowLandingPoint = hit.point;
                        break;
                    }
                    points.Add(next);
                    position = next;
                    ThrowLandingPoint = next;
                }
                trajectory.positionCount = points.Count;
                for (int i = 0; i < points.Count; i++) trajectory.SetPosition(i, points[i]);
                trajectory.enabled = true;
            }

            private void ComputeThrow(Item item, out Vector3 origin, out Vector3 velocity)
            {
                origin = owner.movement.ViewOrigin + owner.movement.ViewRotation * new Vector3(ThrowHand == HandSide.Left ? -.25f : .25f, -.16f, .55f);
                if (owner.TryGetActiveHandPoint(out var handPoint)) origin = handPoint;
                var direction = Quaternion.Euler(-aimPitch, aimYaw, 0f) * owner.movement.ViewRotation * Vector3.forward;
                velocity = direction * Mathf.Max(.1f, item.ThrowSpeed) + Vector3.up * item.ThrowUpwardSpeed;
            }

            private void ThrowAimed()
            {
                var item = aimItem;
                if (item == null || item.PickedUpBy != owner.movement || item.HeldSide != ThrowHand)
                {
                    EndAim();
                    return;
                }
                ComputeThrow(item, out var origin, out var velocity);
                bool ok = owner.Online
                    ? owner.facilities.GetComponent<ItemSync>().RequestThrowWithVelocity(item, origin, velocity)
                    : item.ThrowWithVelocity(owner.movement, origin, velocity);
                EndAim();
                if (ok) { feedback = ""; feedbackUntil = 0; owner.PlayFacilityReach(); }
                else Feedback("无法投出该物品");
            }

            private void EndAim()
            {
                var hand = ThrowHand;
                AimingThrow = false;
                if (owner.movement != null) ThrowHand = owner.ActiveHand;
                aimItem = null;
                eHeld = false;
                if (trajectory != null) trajectory.enabled = false;
                PublishThrowAim(false, hand);
            }

            private void PublishThrowAim(bool aiming, HandSide hand)
            {
                var avatar = owner.GetComponent<Network.Avatar>();
                if (avatar != null && avatar.IsSpawned && avatar.IsOwner) avatar.PublishThrowAim(aiming, hand);
            }

            internal void CancelThrowAim() => EndAim();

            internal void Cancel()
            {
                EndAim();
                eHeld = false;
                preview?.Hide();
                if (trajectory != null) trajectory.enabled = false;
                Hint = "";
                TargetType = CrosshairTargetType.None;
                Highlight = false;
                feedback = "";
                feedbackUntil = 0;
                OwnsInteract = false;
                OwnsThrow = false;
            }

            private void EnsureTrajectory()
            {
                if (trajectory != null) return;
                trajectoryRoot = new GameObject("Throw trajectory");
                trajectoryRoot.transform.SetParent(owner.transform, false);
                trajectory = trajectoryRoot.AddComponent<LineRenderer>();
                trajectory.useWorldSpace = true;
                trajectory.positionCount = 0;
                trajectory.widthMultiplier = .02f;
                trajectory.alignment = LineAlignment.View;
                trajectory.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trajectory.receiveShadows = false;
                trajectory.startColor = trajectory.endColor = new Color(1f, .86f, .42f, .85f);
                var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                if (shader != null)
                {
                    trajectoryMaterial = new Material(shader);
                    trajectoryMaterial.color = new Color(1f, .86f, .42f, .85f);
                    trajectory.sharedMaterial = trajectoryMaterial;
                }
                trajectory.enabled = false;
            }

            internal void Dispose()
            {
                Cancel();
                preview?.Dispose();
                preview = null;
                if (trajectoryRoot != null) UnityEngine.Object.Destroy(trajectoryRoot);
                if (trajectoryMaterial != null) UnityEngine.Object.Destroy(trajectoryMaterial);
                trajectory = null;
                trajectoryRoot = null;
                trajectoryMaterial = null;
            }

            private void Feedback(string value)
            {
                feedback = value ?? "";
                feedbackUntil = Time.unscaledTime + 1.5f;
            }

            private static string HandName(bool left) => left ? "左手" : "右手";

            /// <summary>A copy of the held item's meshes, not the item itself, so the real held visual stays in hand.</summary>
            private sealed class PlacementPreview
            {
                private readonly PlayerInput owner;
                private GameObject root;
                private Item source;

                internal PlacementPreview(PlayerInput owner) => this.owner = owner;

                internal void Show(Item item, Vector3 position, Quaternion rotation)
                {
                    if (root == null)
                    {
                        root = new GameObject("Hand placement preview");
                        root.transform.SetParent(owner.transform, false);
                    }
                    if (source != item)
                    {
                        for (int i = root.transform.childCount - 1; i >= 0; i--)
                            UnityEngine.Object.Destroy(root.transform.GetChild(i).gameObject);
                        source = item;
                        Build(item);
                    }
                    root.SetActive(true);
                    root.transform.SetPositionAndRotation(position, rotation);
                    root.transform.localScale = item.transform.lossyScale;
                }

                internal void Hide()
                {
                    if (root != null) root.SetActive(false);
                }

                internal void Dispose()
                {
                    if (root != null) UnityEngine.Object.Destroy(root);
                    root = null;
                    source = null;
                }

                private void Build(Item item)
                {
                    if (item == null) return;
                    var sourceTransform = item.transform;
                    var inverse = Quaternion.Inverse(sourceTransform.rotation);
                    var sourceScale = sourceTransform.lossyScale;
                    foreach (var filter in item.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var mesh = filter.sharedMesh;
                        var renderer = filter.GetComponent<MeshRenderer>();
                        if (mesh == null || renderer == null) continue;
                        var part = new GameObject("Preview " + filter.name);
                        part.transform.SetParent(root.transform, false);
                        part.transform.localPosition = sourceTransform.InverseTransformPoint(filter.transform.position);
                        part.transform.localRotation = inverse * filter.transform.rotation;
                        var scale = filter.transform.lossyScale;
                        part.transform.localScale = new Vector3(scale.x / Mathf.Max(.0001f, sourceScale.x),
                            scale.y / Mathf.Max(.0001f, sourceScale.y), scale.z / Mathf.Max(.0001f, sourceScale.z));
                        part.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var meshRenderer = part.AddComponent<MeshRenderer>();
                        meshRenderer.sharedMaterials = renderer.sharedMaterials;
                        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        meshRenderer.receiveShadows = false;
                        var block = new MaterialPropertyBlock();
                        block.SetColor("_BaseColor", new Color(.72f, 1f, .78f, 1f));
                        block.SetColor("_Color", new Color(.72f, 1f, .78f, 1f));
                        meshRenderer.SetPropertyBlock(block);
                    }
                }
            }
        }
    }
}
