using System;
using NatureCalls.Facility;
using Unity.Netcode;
namespace NatureCalls.Network
{
    public sealed partial class ToiletingSync
    {
        public bool RequestSit(Toilet target,bool stand)
        {
            if(!IsSpawned || !IsOwner || toilets==null)return false;
            int index=Array.IndexOf(toilets,target);if(index<0)return false;
            SitRpc(index,stand);return true;
        }
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]
        private void SitRpc(int index,bool stand)
        {
            var host=ServerFacilities();
            if(host==null || !Map.MapRules.Current.Full || activeMode!=0 || index<0 || index>=host.toilets.Length)return;
            var target=host.toilets[index];
            bool changed=stand?target.Stand(movement):target.Sit(movement);
            if(changed)host.PublishShared();
        }
    }
}
