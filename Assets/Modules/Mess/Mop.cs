namespace NatureCalls.Facility
{
    public sealed class Mop : Item
    {
        public static bool IsMop(Item item) => item is Mop ||
            item is Tasks.PalaceTaskTool { ToolId: "mop", Installed: false, Stored: false };
    }
}
