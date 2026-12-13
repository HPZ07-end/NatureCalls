using System;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using Unity.Netcode;
using UnityEngine;
namespace NatureCalls.Network
{
    public sealed partial class ToiletingSync
    {
        private bool autoWiping;
        private float wipeBegan, wipeHeartbeat;
        public void RequestAutoWipe(bool held){if(IsSpawned && IsOwner)AutoWipeRpc(held);}
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]
        private void AutoWipeRpc(bool held)
        {
            if(ServerFacilities()==null || !held || !Input.PlayerInput.CanAutoWipe(movement)){autoWiping=false;return;}
            if(!autoWiping){autoWiping=true;wipeBegan=Time.time;}
            wipeHeartbeat=Time.time;
        }
        private void TickWipe()
        {
            if(!IsServer || !autoWiping)return;
            var host=ServerFacilities();
            if(host==null || Time.time-wipeHeartbeat>.35f || !Input.PlayerInput.CanAutoWipe(movement)){autoWiping=false;return;}
            if(Time.time-wipeBegan+.0001f<ToiletRules.WipeSeconds)return;
            var paper=Item.FindCarriedBy(movement) as PaperRoll;
            if(paper==null || !paper.Use(1)){autoWiping=false;return;}
            GetComponent<PlayerNeeds>().ConsumePaper();
            wipeBegan+=ToiletRules.WipeSeconds;
            int index=Array.IndexOf(host.items,paper);
            if(index>=0)host.SharedItems[index]=Facilities.Snapshot(paper,ItemSnapshot.Carried,OwnerClientId);
            host.PublishShared();
            if(!GetComponent<PlayerNeeds>().Unwiped)autoWiping=false;
        }
    }
}
