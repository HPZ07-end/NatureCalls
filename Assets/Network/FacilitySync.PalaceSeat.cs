using System;
using NatureCalls.Facility;
using Unity.Netcode;
namespace NatureCalls.Network
{
    public sealed partial class FacilitySync
    {
        public bool RequestPalaceSeat(Toilet target,bool stand)
        {
            if(!IsSpawned || !IsOwner || toilets==null)return false;
            int index=Array.IndexOf(toilets,target);if(index<0)return false;
            PalaceSeatRpc(index,stand);return true;
        }
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]
        private void PalaceSeatRpc(int index,bool stand)
        {
            var host=ServerFacilities();
            if(host==null || Map.PalaceRound.Current==null || activeMode!=0 || index<0 || index>=host.toilets.Length)return;
            var target=host.toilets[index];
            bool changed=stand?target.Stand(movement):target.Sit(movement);
            if(changed)host.PublishShared();
        }
    }
}
