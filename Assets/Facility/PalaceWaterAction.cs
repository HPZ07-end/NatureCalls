using NatureCalls.Player;
using UnityEngine;
namespace NatureCalls.Facility
{
    public static class PalaceWaterAction
    {
        public static bool CanHold(IInteractable target, InteractionContext context) => Map.MapRules.Current.Network && Map.PalaceRound.Current?.Ended != true &&
            context.Player != null && !context.Busy && context.Player.GetComponent<PlayerNeeds>()?.Vomiting != true && target != null && target.CanInteract(context) &&
            (target is ToiletFlushButton || Item.FindCarriedBy(context.Player) is Bucket && (target is Sink || target is Toilet { LidOpen: true }));
        public static void Advance(IInteractable target, InteractionContext context, float seconds)
        {
            if (!CanHold(target, context)) return;
            if (Item.FindCarriedBy(context.Player) is not Bucket bucket) return;
            if (target is Sink sink) {if(sink.Plumbing!=null)sink.Plumbing.FillBucket(bucket,Mathf.Min(.05f, seconds));else bucket.AddWater(Mathf.Min(.05f, seconds));}
            else if (target is Toilet toilet) toilet.FillFrom(bucket, Mathf.Min(.05f, seconds));
        }
    }
}
