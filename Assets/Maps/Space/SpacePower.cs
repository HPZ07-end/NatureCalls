using NatureCalls.Facility;
using NatureCalls.Network;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    internal enum SpaceDevice : byte { A, C, D, Oxygen, Purifier, None }

    internal sealed class SpacePower
    {
        internal const int Initial = 7;
        internal int Mask { get; private set; } = Initial;
        internal double ReadyAt { get; private set; }
        internal bool On(SpaceDevice device) => device < SpaceDevice.None && (Mask & (1 << (int)device)) != 0;
        internal float Filter(float weight) => On(SpaceDevice.Purifier) ? weight * .5f : weight;
        internal int Wait(double now) => Mathf.Max(0, Mathf.CeilToInt((float)(ReadyAt - now)));

        internal void Receive(int mask, double readyAt)
        {
            Mask = mask;
            ReadyAt = readyAt;
        }

        internal string Transfer(SpaceDevice from, SpaceDevice to, double now, int occupied, bool producing)
        {
            if (!On(from) || to >= SpaceDevice.None || On(to)) return "供电状态已变化，请重新选择";
            if (now < ReadyAt) return "配电冷却中";
            if ((occupied & (1 << (int)from)) != 0) return "胶囊有人，无法断电";
            if (from == SpaceDevice.Oxygen && producing) return "制氧中，请稍后再试";
            Mask ^= (1 << (int)from) | (1 << (int)to);
            ReadyAt = now + 15;
            return null;
        }

        internal static SpaceDevice Capsule(Transform part)
        {
            for (; part; part = part.parent)
            {
                if (part.name == "Toilet capsule A") return SpaceDevice.A;
                if (part.name == "Toilet capsule C") return SpaceDevice.C;
                if (part.name is "Toilet capsule D1" or "Toilet capsule D2") return SpaceDevice.D;
            }
            return SpaceDevice.None;
        }

        internal static bool Contains(MeshCollider shell, Vector3 point) =>
            shell && shell.gameObject.activeInHierarchy && shell.sharedMesh &&
            shell.sharedMesh.bounds.Contains(shell.transform.InverseTransformPoint(point));

        internal static int Occupied()
        {
            int mask = 0;
            foreach (var pilot in Object.FindObjectsByType<SpacePracticeNeeds>(FindObjectsSortMode.None))
            {
                var device = pilot.CapsuleDevice;
                if (device < SpaceDevice.Oxygen) mask |= 1 << (int)device;
            }
            return mask;
        }
    }

    internal sealed class SpacePowerSwitch : InteractableComponent
    {
        internal SpacePowerConsole Panel;
        internal SpaceDevice Device;
        public override Vector3 AimPoint => transform.position;
        public override float Distance => Panel.Distance;
        public override bool CanInteract(InteractionContext context) => Panel && Panel.IsOpenFor(context.Player)
            && Panel.CanInteract(context) && Panel.Opened;
        public override string Prompt(InteractionContext context) => Panel.Hint(Device);
        public override bool Perform(InteractionContext context) => CanInteract(context) && Panel.Select(context.Player, Device);
    }

    internal sealed class SpacePowerConsole : InteractableComponent
    {
        internal static SpacePowerConsole Current { get; private set; }
        internal static readonly string[] Names = { "A 舱厕所", "C 舱厕所", "D 舱厕所", "制氧机", "空气净化" };
        internal SpaceDevice Selected => selected;
        internal bool IsOpenFor(Movement player) => player && operatorPlayer == player;
        public override float Distance => 2.3f;
        public override Vector3 AimPoint => transform.position;
        public override bool CanInteract(InteractionContext context) => !context.Busy && InReach(context.Player) &&
            (!context.Online || Facilities.Current && Facilities.Current.HasSpacePower);
        private Transform lid;
        private GameObject interior;
        private TextMesh readout, instruction, savings;
        private readonly Renderer[] lamps = new Renderer[5];
        private readonly Renderer[] occupiedLights = new Renderer[3];
        private readonly Transform[] toggles = new Transform[5];
        private AudioSource latch;
        private AudioClip openSound, closeSound;
        private float opening;
        internal bool Opened => opening >= 1f;
        public override string Prompt(InteractionContext context) => operatorPlayer ? "E  合上配电箱" : "E  掀开配电箱";
        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context) || Grid == null || UI.Hud.SpaceEnded) return false;
            if (operatorPlayer) Close();
            else
            {
                operatorPlayer = context.Player;
                selected = SpaceDevice.None;
                if (latch && openSound) latch.PlayOneShot(openSound, .42f);
            }
            return true;
        }

        internal void Close()
        {
            selected = SpaceDevice.None;
            operatorPlayer = null;
            if (latch && closeSound) latch.PlayOneShot(closeSound, .38f);
        }

        private readonly Material[] finishes = new Material[8];
        private Transform fan;
        private SpacePracticeRound round;
        private Movement operatorPlayer;
        private SpaceDevice selected = SpaceDevice.None;
        private int selectedMask;
        private double Now => round ? SpacePracticeRound.Duration - round.Remaining :
            LobbyRoom.Current ? SpacePracticeRound.Duration - LobbyRoom.Current.RoundRemaining : 0;
        internal SpacePower Grid => round ? round.Power : Facilities.Current ? Facilities.Current.Power : null;
        internal int Cooldown => Grid?.Wait(Now) ?? 0;

        internal static void Install()
        {
            var node = new GameObject("B power console");
            node.transform.position = new Vector3(0, 1.64f, 2.44f);
            node.AddComponent<SpacePowerConsole>();
        }

        private void Awake()
        {
            Current = this;
            var hit = gameObject.AddComponent<BoxCollider>();
            hit.size = new Vector3(1.58f,.72f,.06f);
            hit.center = new Vector3(0,0,.045f);
            hit.isTrigger = true;
            if (Core.RuntimeMode.Dedicated) return;
            var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var glow = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            Color[] colors = { new(.065f,.105f,.13f), new(.28f,.35f,.38f), new(.65f,.7f,.68f),
                new(.12f,.95f,.73f), new(1,.51f,.09f), Color.white, new(.18f,1,.29f), new(1,.065f,.045f) };
            for (int i = 0; i < colors.Length; i++)
                finishes[i] = new Material(i < 3 ? lit : glow) { color = colors[i] };
            var hatches = GameObject.Find("Cabin entrances");
            if (hatches)
            {
                foreach (var renderer in hatches.GetComponentsInChildren<MeshRenderer>())
                {
                    var metal = System.Array.Find(renderer.sharedMaterials, m => m && m.name == "IndustrialHatchMetal");
                    if (!metal) continue;
                    for (int i = 0; i < 3; i++)
                    {
                        finishes[i].SetTexture("_BaseMap", metal.GetTexture("_BaseMap"));
                        finishes[i].SetFloat("_Metallic", .22f);
                        finishes[i].SetFloat("_Smoothness", .28f);
                        finishes[i].color = i == 2 ? metal.GetColor("_BaseColor") : colors[i] * 1.55f;
                    }
                    break;
                }
            }
            latch = gameObject.AddComponent<AudioSource>();
            latch.spatialBlend = 1;
            latch.playOnAwake = false;
            openSound = Resources.Load<AudioClip>("Audio/Space/Generated/LockerOpen");
            closeSound = Resources.Load<AudioClip>("Audio/Space/Generated/LockerClose");
            Block(transform, new Vector3(0,0,.12f), new Vector3(1.62f,.76f,.2f), 1);
            foreach (int side in new[] { -1, 1 })
            {
                Block(transform, new Vector3(side*.792f,0,-.071f), new Vector3(.036f,.75f,.184f),1);
                Block(transform, new Vector3(0,side*.36f,-.071f), new Vector3(1.56f,.035f,.184f),1);
            }
            Block(transform, new Vector3(0,0,.01f), new Vector3(1.54f,.68f,.03f), 0);
            lid = new GameObject("Hinged cover").transform;
            lid.SetParent(transform,false);
            lid.localPosition = new Vector3(0,.365f,-.19f);
            Block(lid,new Vector3(0,-.365f,0),new Vector3(1.6f,.73f,.048f),2);
            Block(lid,new Vector3(0,-.61f,-.07f),new Vector3(.42f,.045f,.045f),0);
            foreach (int side in new[] { -1, 1 })
            {
                foreach (int end in new[] { -1, 1 })
                {
                    var screw = Block(lid, new Vector3(side*.738f,-.365f+end*.305f,-.029f),
                        new Vector3(.036f,.036f,.013f),1);
                    screw.transform.localRotation = Quaternion.Euler(0,0,45);
                }
                Block(lid,new Vector3(side*.19f,-.61f,-.04f),new Vector3(.042f,.045f,.08f),1);
                Block(lid,new Vector3(side*.53f,0,0),new Vector3(.25f,.065f,.085f),0);
                for (int row=0;row<4;row++)
                    Block(lid,new Vector3(side*.59f,-.25f-row*.06f,-.027f),new Vector3(.18f,.019f,.012f),1);
            }
            interior = new GameObject("Circuit breakers");
            interior.transform.SetParent(transform,false);
            var face = interior.transform;
            readout = Text(face,"",0,.254f,-.022f,.05f);
            instruction = Text(face,"",0,-.196f,-.022f,.046f);
            savings = Text(face,"",0,-.278f,-.022f,.041f);
            for (int i=0;i<5;i++)
            {
                var key = new GameObject(Names[i]);
                key.transform.SetParent(face,false);
                key.transform.localPosition = new Vector3((i-2)*.294f,.024f,-.046f);
                var target = key.AddComponent<BoxCollider>();
                target.size = new Vector3(.283f,.35f,.089f);
                target.isTrigger = true;
                var breaker = key.AddComponent<SpacePowerSwitch>();
                breaker.Panel = this;
                breaker.Device = (SpaceDevice)i;
                Block(key.transform,Vector3.zero,new Vector3(.267f,.32f,.035f),1);
                Text(key.transform,Names[i],0,.116f,-.022f,.046f);
                var socket = new Vector3(0,-.012f,-.019f);
                // Recessed escutcheon, cross pin and a rounded insulated grip.
                Block(key.transform,socket,new Vector3(.155f,.167f,.009f),2);
                Block(key.transform,socket + Vector3.back*.006f,new Vector3(.135f,.148f,.009f),0);
                var pivot = socket + Vector3.back*.014f;
                Block(key.transform,pivot,new Vector3(.031f,.078f,.031f),2,PrimitiveType.Cylinder)
                    .transform.localRotation = Quaternion.Euler(0,0,90);
                var lever = new GameObject("Breaker lever").transform;
                lever.SetParent(key.transform,false);
                lever.localPosition = pivot;
                toggles[i] = lever;
                Block(lever,Vector3.back*.025f,new Vector3(.028f,.026f,.028f),2,PrimitiveType.Cylinder)
                    .transform.localRotation = Quaternion.Euler(90,0,0);
                Block(lever,Vector3.back*.053f,new Vector3(.044f,.061f,.044f),0,PrimitiveType.Capsule)
                    .transform.localRotation = Quaternion.Euler(0,0,90);
                Block(lever,Vector3.back*.074f,new Vector3(.065f,.007f,.004f),2);
                if (i < 3) occupiedLights[i] = Block(key.transform,new Vector3(.102f,-.012f,-.021f),
                    new Vector3(.029f,.029f,.015f),6,PrimitiveType.Sphere);
                Block(key.transform,new Vector3(0,-.124f,-.02f),new Vector3(.045f,.045f,.016f),0,PrimitiveType.Sphere);
                lamps[i] = Block(key.transform,new Vector3(0,-.124f,-.027f),new Vector3(.032f,.032f,.015f),3,PrimitiveType.Sphere);
            }
            interior.SetActive(false);
            // A dedicated recirculation grille, separate from the urine filter in D.
            var vent = new GameObject("Air purifier").transform;
            vent.SetParent(transform, false);
            vent.localPosition = new Vector3(1.14f,0,.09f);
            Block(vent, Vector3.zero, new Vector3(.54f,.61f,.2f), 0);
            fan = new GameObject("Impeller").transform;
            fan.SetParent(vent,false);
            fan.localPosition = new Vector3(0,0,-.115f);
            for (int i = 0; i < 3; i++)
                Block(fan, Vector3.zero, new Vector3(.41f,.05f,.02f), 2).transform.localRotation = Quaternion.Euler(0,0,60*i);
            for (int i = -3; i <= 3; i++)
                Block(vent, new Vector3(0,i*.073f,-.14f), new Vector3(.51f,.021f,.02f), 1);
        }

        private Renderer Block(Transform parent, Vector3 point, Vector3 size, int color, PrimitiveType shape = PrimitiveType.Cube)
        {
            var block = GameObject.CreatePrimitive(shape);
            block.GetComponent<Collider>().enabled = false;
            block.transform.SetParent(parent,false);
            block.transform.localPosition = point;
            block.transform.localScale = size;
            var renderer = block.GetComponent<Renderer>();
            renderer.sharedMaterial = finishes[color];
            return renderer;
        }

        private TextMesh Text(Transform parent, string value, float x, float y, float z, float size)
        {
            var label = new GameObject("Label").AddComponent<TextMesh>();
            label.transform.SetParent(parent,false);
            label.transform.localPosition = new Vector3(x,y,z);
            label.anchor = TextAnchor.MiddleCenter;
            label.font = UI.HandwritingFont.Shared;
            label.GetComponent<Renderer>().sharedMaterial = label.font.material;
            label.fontSize = 56;
            label.characterSize = size * 10 / 56;
            label.color = new Color(.88f,.96f,.94f);
            label.text = value;
            return label;
        }

        private sealed class CapsuleSignal
        {
            internal SpaceDevice Device;
            internal Light Wash;
            internal GameObject Free, Busy;
        }
        private readonly System.Collections.Generic.List<CapsuleSignal> signals = new();
        private float nextOccupancy;
        private int occupied;
        private void Start()
        {
            round = FindFirstObjectByType<SpacePracticeRound>();
            if (!lid) return;
            var capsules = GameObject.Find("Toilet capsules");
            if (!capsules) return;
            foreach (var door in capsules.GetComponentsInChildren<Door>())
            {
                var device = SpacePower.Capsule(door.transform);
                if (device == SpaceDevice.None || !door.Panel) continue;
                // Mount on the fixed shell, independent of the animated door leaf.
                var panel = door.Panel;
                var center = panel.transform.TransformPoint(panel.center);
                var anchor = new GameObject("Capsule signals").transform;
                anchor.SetPositionAndRotation(center, door.transform.rotation);
                anchor.SetParent(door.transform, true);
                var scale = panel.transform.lossyScale;
                float top = Mathf.Abs(panel.size.y * scale.y) * .5f;
                float z = -Mathf.Abs(panel.size.z * scale.z) * .5f - .042f;
                Transform Group(string title)
                {
                    var group = new GameObject(title).transform;
                    group.SetParent(anchor,false);
                    return group;
                }
                var free = Group("Vacant");
                var busy = Group("Occupied");
                var wash = Group("Capsule power light").gameObject.AddComponent<Light>();
                wash.type = LightType.Spot;
                wash.transform.localPosition = new Vector3(0, top * .82f, z - 1.12f);
                wash.transform.localRotation = Quaternion.Euler(32f, 0, 0);
                wash.range = 2.95f;
                wash.spotAngle = 95f;
                wash.innerSpotAngle = 45f;
                wash.shadows = LightShadows.None;
                wash.intensity = 0;
                var badge = new Vector3(0,top+.139f,z);
                Block(anchor,badge+Vector3.forward*.116f,new Vector3(.39f,.27f,.27f),0);
                badge.z -= .029f;
                for (int i=0;i<16;i++)
                {
                    var rotation = Quaternion.Euler(0,0,i*22.5f);
                    Block(free,badge+rotation*Vector3.up*.085f,new Vector3(.037f,.023f,.012f),6)
                        .transform.localRotation = rotation;
                }
                Block(busy,badge+Vector3.up*.064f,new Vector3(.065f,.065f,.012f),7);
                Block(busy,badge-Vector3.up*.013f,new Vector3(.145f,.054f,.012f),7);
                Block(busy,badge-Vector3.up*.064f,new Vector3(.082f,.067f,.012f),7);
                signals.Add(new CapsuleSignal { Device = device, Wash = wash,
                    Free = free.gameObject, Busy = busy.gameObject });
            }
            RefreshSignals();
        }

        private void RefreshSignals()
        {
            if (Time.unscaledTime >= nextOccupancy)
            {
                nextOccupancy = Time.unscaledTime + .15f;
                occupied = SpacePower.Occupied();
            }
            foreach (var signal in signals)
            {
                bool powered = Grid?.On(signal.Device) == true;
                bool busy = (occupied & (1 << (int)signal.Device)) != 0;
                var wash = signal.Wash;
                float fade = 1f - Mathf.Exp(-9f * Time.deltaTime);
                wash.color = Color.Lerp(wash.color, powered ? new Color(.33f,.93f,1f) : new Color(1f,.34f,.06f), fade);
                wash.intensity = Mathf.Lerp(wash.intensity, powered ? 6f : 2.8f, fade);
                signal.Free.SetActive(!busy);
                signal.Busy.SetActive(busy);
            }
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            foreach (var material in finishes) if (material) Destroy(material);
        }

        internal bool InReach(Movement player) => player &&
            player.TryGetComponent<SpacePracticeNeeds>(out var needs) && !needs.Incapacitated &&
            Vector3.Distance(player.ViewOrigin, AimPoint) <= Distance;

        internal string Hint(SpaceDevice device)
        {
            if (Cooldown > 0) return $"配电冷却  {Cooldown} 秒";
            if (selected == device) return "E  取消选择";
            if (Grid.On(device)) return $"E  选择{Names[(int)device]}";
            return selected == SpaceDevice.None ? "先选一台通电设备" : $"E  接通{Names[(int)device]}";
        }

        private void Update()
        {
            if (!lid) return;
            var grid = Grid;
            RefreshSignals();
            if (operatorPlayer && (!InReach(operatorPlayer) || UI.Hud.SpaceEnded || grid == null)) Close();
            opening = Mathf.MoveTowards(opening, operatorPlayer ? 1 : 0, Time.deltaTime / .42f);
            lid.localRotation = Quaternion.Euler(Mathf.SmoothStep(0,108,opening),0,0);
            bool revealing = !interior.activeSelf;
            interior.SetActive(opening > .55f && grid != null);
            if (grid == null) return;
            if (grid.On(SpaceDevice.Purifier)) fan.Rotate(0,0,270 * Time.deltaTime);
            if (!interior.activeSelf) return;
            if (selectedMask != grid.Mask) selected = SpaceDevice.None;
            for (int i=0;i<5;i++)
            {
                if (i < 3) occupiedLights[i].sharedMaterial = finishes[(occupied & (1 << i)) != 0 ? 7 : 6];
                bool on = grid.On((SpaceDevice)i);
                lamps[i].sharedMaterial = finishes[(SpaceDevice)i == selected ? 5 : on ? 3 : 4];
                var toggle = toggles[i];
                var target = Quaternion.Euler(on ? 43f : -43f, 0, 0);
                toggle.localRotation = revealing ? target : Quaternion.RotateTowards(toggle.localRotation, target, 540f * Time.deltaTime);
            }
            readout.text = Cooldown > 0 ? $"B  /  配电冷却   {Cooldown} s" : "B   /   电力分配      3 / 3";
            instruction.text = selected == SpaceDevice.None ? "绿灯通电   ·   橙灯断电   ·   E 选择" :
                $"转出 {Names[(int)selected]}   ·   选择橙灯设备";
            float raw = (round ? round.Pollution : Facilities.Current.PollutionWeight) * SpacePracticeRound.WasteAirPerSecond;
            savings.text = (grid.On(SpaceDevice.Purifier) ? "净化运行" : "净化预估") + $"   {raw:0.000} → {raw*.5f:0.000} / 秒";
        }

        internal bool Select(Movement player, SpaceDevice device)
        {
            var grid = Grid;
            if (!Opened || !IsOpenFor(player) || !InReach(player) || grid == null || device >= SpaceDevice.None || Cooldown > 0) return false;
            if (grid.On(device))
            {
                selectedMask = grid.Mask;
                selected = selected == device ? SpaceDevice.None : device;
                return true;
            }
            if (selected == SpaceDevice.None || selectedMask != grid.Mask) return false;
            var from = selected;
            selected = SpaceDevice.None;
            if (round)
            {
                var error = round.RoutePower(from, device);
                if (error != null) player.GetComponent<SpacePracticeNeeds>().Notify(error);
                return error == null;
            }
            if (!Facilities.Current || !Facilities.Current.HasSpacePower) return false;
            player.GetComponent<ItemSync>().RoutePowerRpc(from,device);
            return true;
        }
    }
}
