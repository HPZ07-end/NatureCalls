using System.Linq;
using NatureCalls.Map;
using UnityEngine;

namespace NatureCalls.Facility
{
    // An authored network takes precedence. Standard fixtures can also be wired without scene edits.
    internal static class FixtureSetup
    {
        internal static void Install(Playground world)
        {
            var scene = world.gameObject.scene;
            T[] Components<T>() where T : Component => scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
            var rules = MapRules.Current;
            if (!Core.RuntimeMode.Dedicated)
            {
                var basins = new System.Collections.Generic.Dictionary<Vector3, Transform>();
                foreach (var sink in Components<Sink>())
                {
                    if (sink.name != "Handwashing sink" || sink.GetComponentInChildren<Renderer>(true)) continue;
                    basins.TryGetValue(sink.transform.position, out var existing);
                    sink.ShowBasin(existing);
                    basins[sink.transform.position] = sink.Basin;
                }
            }
            if (rules.InteractionAudio && Components<Audio.InteractionAudio>().Length == 0)
                world.gameObject.AddComponent<Audio.InteractionAudio>();
            if (!rules.Network || Components<PlumbingSystem>().Length != 0) return;

            var root = new GameObject("Plumbing");
            root.transform.SetParent(world.transform, false);
            PipeNode Node(Transform target, PipeNode parent, float capacity)
            {
                var go = new GameObject(target.name);
                go.transform.SetParent(parent ? parent.transform : root.transform, false);
                go.transform.position = target.position;
                var node = go.AddComponent<PipeNode>();
                node.Parent = parent;
                node.Level = parent ? parent.Level + 1 : 0;
                node.Water.Capacity = node.Capacity = capacity;
                node.SpillPoint = target;
                node.InteractionSurface = target;
                return node;
            }
            var main = Node(world.transform, null, 8);
            var branch = Node(world.transform, main, 8);
            foreach (var toilet in Components<Toilet>())
            {
                var node = Node(toilet.transform, branch, 10);
                node.Toilet = toilet;
                toilet.Plumbing = node;
                if (!rules.InteractionChoices) continue;
                var shape = node.gameObject.AddComponent<SphereCollider>();
                shape.isTrigger = true;
                shape.radius = .08f;
                shape.center = node.transform.InverseTransformPoint(toilet.AimPoint);
                var inspect = node.gameObject.AddComponent<PipeControl>();
                inspect.Shape = shape;
                inspect.Pipe = node;
                inspect.Action = PipeAction.Inspect;
            }
            foreach (var sink in Components<Sink>())
            {
                var node = Node(sink.transform, branch, 2);
                node.Sink = sink;
                node.Tap = sink.SupplySwitch;
                node.ContinuousSupply = node.Tap == null;
                sink.Plumbing = node;
            }
            root.AddComponent<PlumbingSystem>();
        }
    }
}
