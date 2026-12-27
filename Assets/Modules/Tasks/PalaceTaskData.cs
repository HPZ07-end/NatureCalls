using System;
using UnityEngine;

namespace NatureCalls.Tasks
{
    public enum TaskCompare
    {
        GreaterOrEqual,
        LessOrEqual,
        Equal,
        Greater,
        Less,
        NotEqual
    }

    public enum TaskStepKind
    {
        Action,
        Move,
        Wait
    }

    [Serializable]
    public sealed class TaskField
    {
        public string Name;
        public float Initial;
        public float Min = -999999f;
        public float Max = 999999f;
    }

    [Serializable]
    public sealed class TaskRuleChange
    {
        public string Field;
        public bool Set;
        public float Value;
    }

    [Serializable]
    public sealed class TaskRequirement
    {
        public string ObjectId;
        public string Field;
        public TaskCompare Compare;
        public float Value;
    }

    [Serializable]
    public sealed class TaskRule
    {
        public string RuleId;
        public string Prompt;
        public string RequiredToolId = "hand";
        public bool ConsumeTool;
        public bool ReleaseHeld;
        public TaskRequirement[] Requirements = Array.Empty<TaskRequirement>();
        public TaskRuleChange[] Changes = Array.Empty<TaskRuleChange>();
    }

    [Serializable]
    public sealed class TaskAutoChange
    {
        public string Field;
        public TaskRequirement[] While = Array.Empty<TaskRequirement>();
        public float RatePerSecond;
        public float Min;
        public float Max = 100f;
    }

    [Serializable]
    public sealed class TaskCondition
    {
        public string Label;
        public string ObjectId;
        public string Field;
        public TaskCompare Compare;
        public float Value;
    }

    [Serializable]
    public sealed class TaskStep
    {
        public TaskStepKind Kind;
        public string ObjectId;
        public string RuleId;
        public string ToolId;
        public float WaitSeconds;
    }

    [Serializable]
    public sealed class TaskDefinitionData
    {
        public string TaskId;
        public string TaskName;
        public string Area;
        public string Description;
        public string TaskType;
        public string[] TargetObjectIds = Array.Empty<string>();
        public TaskCondition[] Conditions = Array.Empty<TaskCondition>();
        public TaskStep[] Steps = Array.Empty<TaskStep>();
    }

    public interface IPalaceTaskObject
    {
        string ObjectId { get; }
        bool TryReadTaskField(string field, out float value);
        void ResetTaskState();
        bool OwnedBy(string taskId);
    }

    public static class TaskCompareOps
    {
        public static bool Test(float actual, TaskCompare compare, float expected)
        {
            switch (compare)
            {
                case TaskCompare.GreaterOrEqual: return actual >= expected - .0001f;
                case TaskCompare.LessOrEqual: return actual <= expected + .0001f;
                case TaskCompare.Equal: return Mathf.Abs(actual - expected) <= .0001f;
                case TaskCompare.Greater: return actual > expected + .0001f;
                case TaskCompare.Less: return actual < expected - .0001f;
                case TaskCompare.NotEqual: return Mathf.Abs(actual - expected) > .0001f;
                default: return false;
            }
        }

        public static string Symbol(TaskCompare compare)
        {
            switch (compare)
            {
                case TaskCompare.GreaterOrEqual: return ">=";
                case TaskCompare.LessOrEqual: return "<=";
                case TaskCompare.Equal: return "==";
                case TaskCompare.Greater: return ">";
                case TaskCompare.Less: return "<";
                case TaskCompare.NotEqual: return "!=";
                default: return "?";
            }
        }
    }
}
