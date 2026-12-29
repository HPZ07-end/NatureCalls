using NatureCalls.Facility;
using NatureCalls.Network;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>Control for the space-map urine filtration station.</summary>
    public sealed class SpaceOxygenStation : InteractableComponent
    {
        public Collider Button;
        public Transform Indicator;
        private SpacePracticeRound round;
        private float confirmUntil;
        internal bool Powered => SpacePowerConsole.Current && SpacePowerConsole.Current.Grid?.On(SpaceDevice.Oxygen) == true;
        public bool Confirming => Powered && Time.unscaledTime < confirmUntil;
        public override Vector3 AimPoint => Button != null ? Button.bounds.center : transform.position;
        public override float Distance => 2f;
        private bool Processing => MapRules.Current.Space ? Facilities.Current && Facilities.Current.SpaceProcessing > 0 :
            round != null && round.OxygenProcessing;
        private Material graphite, enamel, status;
        private void Start()
        {
            if (!MapRules.Current.Space) round = FindFirstObjectByType<SpacePracticeRound>();
            if (Core.RuntimeMode.Dedicated) return;
            var tank = transform.Find("Urine storage tank");
            if (!tank || !tank.TryGetComponent<Renderer>(out var shell)) return;
            BuildHardware(shell.sharedMaterial);
        }

        private void BuildHardware(Material steel)
        {
            var frame = new GameObject("Filter assembly").transform;
            frame.SetParent(transform, false);
            graphite = new Material(steel) { color = new Color(.21f,.3f,.33f) };
            enamel = new Material(steel) { color = new Color(.86f,.68f,.35f) };
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            status = unlit ? new Material(unlit) : new Material(graphite);

            // Only the original housing and button participate in collision and interaction.
            void Part(string label, PrimitiveType shape, Vector3 pos, Vector3 scale, Material finish, float tilt = 0)
            {
                var part = GameObject.CreatePrimitive(shape);
                var collider = part.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                part.name = label;
                part.transform.SetParent(frame,false);
                part.transform.localPosition = pos;
                part.transform.localScale = scale;
                part.transform.localRotation = Quaternion.Euler(0,0,tilt);
                part.GetComponent<Renderer>().sharedMaterial = finish;
            }

            foreach (float sign in new[]{-1f,1f})
            {
                Part("Pressure band",PrimitiveType.Cylinder,new(-.5f,sign*.764f,0),new(.796f,.045f,.796f),graphite);
                Part("Safety stripe",PrimitiveType.Cylinder,new(-.5f,sign*.696f,0),new(.766f,.012f,.766f),enamel);
                Part("End cap",PrimitiveType.Sphere,new(-.5f,sign*.837f,0),new(.735f,.14f,.735f),steel);
                float x = .35f + sign*.327f;
                Part("Rail",PrimitiveType.Cube,new(x,-.1f,0),new(.056f,1.33f,.583f),graphite);
                foreach (float y in new[]{.49f,-.69f})
                    Part("Fastener",PrimitiveType.Sphere,new(x,y,.291f),new(.034f,.034f,.019f),steel);
                Part("Switch guard",PrimitiveType.Cube,new(.35f+sign*.197f,.15f,.306f),new(.035f,.31f,.075f),enamel);
            }
            Part("Feed riser",PrimitiveType.Cylinder,new(.14f,.67f,0),new(.078f,.15f,.078f),graphite);
            Part("Feed line",PrimitiveType.Cylinder,new(-.105f,.81f,0),new(.077f,.247f,.077f),graphite,90);
            Part("Elbow",PrimitiveType.Sphere,new(.14f,.81f,0),Vector3.one*.085f,graphite);
            Part("Coupling",PrimitiveType.Cylinder,new(.14f,.583f,0),new(.122f,.035f,.122f),enamel);
            Part("Intake",PrimitiveType.Cube,new(.35f,.368f,.28f),new(.53f,.098f,.016f),graphite);
            for (int i=0;i<11;i++)
                Part("Fin",PrimitiveType.Cube,new(.11f+i*.048f,.368f,.294f),new(.016f,.087f,.024f),steel);
            Part("Flow track",PrimitiveType.Cube,new(.35f,-.59f,.276f),new(.56f,.093f,.005f),graphite);
            Part("Power lamp",PrimitiveType.Sphere,new(.58f,.49f,.28f),new(.06f,.06f,.028f),status);
        }

        private void OnDestroy()
        {
            if (graphite) Destroy(graphite);
            if (enamel) Destroy(enamel);
            if (status) Destroy(status);
        }

        private void Update()
        {
            if (status)
                status.color = !Powered ? new Color(.25f,.13f,.07f) : Processing ?
                    Color.Lerp(Color.cyan,Color.white,.5f+.5f*Mathf.Sin(Time.time*7)) : new Color(.28f,.96f,.66f);
            if (Indicator != null && Processing)
                Indicator.localRotation = Quaternion.Euler(0, 0, Time.time * 180f);
        }
        public override bool CanInteract(InteractionContext context) => (!context.Online || MapRules.Current.Space) && !context.Busy && context.Player != null &&
            context.Player.GetComponent<SpacePracticeNeeds>() is SpacePracticeNeeds needs && !needs.Incapacitated &&
            Button != null && Vector3.Distance(context.Player.ViewOrigin, Button.ClosestPoint(context.Player.ViewOrigin)) <= Distance;
        public override string Prompt(InteractionContext context)
        {
            if (!Powered) return "制氧机断电 · 前往 B 舱配电";
            return Processing ? "制氧中…" : Confirming ? "E  确认制氧" : "E  查看制氧";
        }
        public override bool Perform(InteractionContext context)
        {
            if (!context.Online && round == null) round = FindFirstObjectByType<SpacePracticeRound>();
            if (!CanInteract(context) || Processing || (context.Online ? !Facilities.Current : !round)) return false;
            if (!Powered)
            {
                context.Player.GetComponent<SpacePracticeNeeds>().Notify("制氧机断电 · 请在 B 舱驾驶台供电");
                return false;
            }
            if (!Confirming) { confirmUntil = Time.unscaledTime + 8f; return true; }
            confirmUntil = 0f;
            if (context.Online)
            {
                var host = Facilities.Current;
                if (host.SpaceUrine <= 0 || host.SpaceAir >= SpacePracticeRound.MaximumAir)
                {
                    context.Player.GetComponent<SpacePracticeNeeds>().Notify(host.SpaceUrine <= 0 ? "没有可用的尿液" : "空气已满");
                    return false;
                }
                context.Player.GetComponent<ItemSync>().RequestSpaceOxygen();
                return true;
            }
            if (round.StartOxygenProduction()) return true;
            context.Player.GetComponent<SpacePracticeNeeds>()?.Notify(round.CollectedUrine <= 0f ? "没有可用的尿液" : "空气已满或本局已结束");
            return false;
        }
    }
}
