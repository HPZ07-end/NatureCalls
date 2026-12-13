using System;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using Unity.Netcode;
using UnityEngine;
namespace NatureCalls.Network
{
    public sealed partial class FacilitySync
    {
        private bool palaceWiping;
        private float wipeBegan, wipeHeartbeat;
        public void RequestPalaceWipe(bool held){if(IsSpawned && IsOwner)PalaceWipeRpc(held);}
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]
        private void PalaceWipeRpc(bool held)
        {
            if(ServerFacilities()==null || !held || !Input.PlayerInput.CanAutoWipe(movement)){palaceWiping=false;return;}
            if(!palaceWiping){palaceWiping=true;wipeBegan=Time.time;}
            wipeHeartbeat=Time.time;
        }
        private void TickPalaceWipe()
        {
            if(!IsServer || !palaceWiping)return;
            var host=ServerFacilities();
            if(host==null || Time.time-wipeHeartbeat>.35f || !Input.PlayerInput.CanAutoWipe(movement)){palaceWiping=false;return;}
            if(Time.time-wipeBegan+.0001f<PalaceToiletRules.WipeSeconds)return;
            var paper=Item.FindCarriedBy(movement) as PaperRoll;
            if(paper==null || !paper.Use(1)){palaceWiping=false;return;}
            GetComponent<PlayerNeeds>().ConsumePalacePaper();
            wipeBegan+=PalaceToiletRules.WipeSeconds;
            int index=Array.IndexOf(host.items,paper);
            if(index>=0)host.SharedItems[index]=Facilities.Snapshot(paper,ItemSnapshot.Carried,OwnerClientId);
            host.PublishShared();
            if(!GetComponent<PlayerNeeds>().Unwiped)palaceWiping=false;
        }
    }
}
