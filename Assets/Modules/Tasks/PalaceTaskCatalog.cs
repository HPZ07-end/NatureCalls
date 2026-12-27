using UnityEngine;

namespace NatureCalls.Tasks
{
    public sealed class PalaceTaskCatalog : ScriptableObject
    {
        public TaskDefinitionData[] Definitions = System.Array.Empty<TaskDefinitionData>();
    }
}
