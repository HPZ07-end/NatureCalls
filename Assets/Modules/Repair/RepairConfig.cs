using UnityEngine;

namespace NatureCalls.Facility
{
    public enum RepairState { Normal, Broken, Repairing }
    public enum RepairToolKind { None, Wrench, Plunger, Screwdriver }
    public enum RepairMethod { Install, Clear, Replace }

    [CreateAssetMenu(menuName = "NatureCalls/Repair Config")]
    public sealed class RepairConfig : ScriptableObject
    {
        public string ActionLabel = "修复";
        public RepairToolKind RequiredTool = RepairToolKind.Wrench;
        [Min(.1f)] public float Duration = 5;
        public RepairMethod Method;
        [Min(.1f)] public float Reach = 1.5f;
        public bool Accepts(Item item) => RequiredTool == RepairToolKind.None ||
            RequiredTool == RepairToolKind.Wrench && item is Wrench ||
            RequiredTool == RepairToolKind.Plunger && item is Plunger ||
            RequiredTool == RepairToolKind.Screwdriver && item is Screwdriver;
    }
}
