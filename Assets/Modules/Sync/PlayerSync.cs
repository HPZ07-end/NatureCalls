using System;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Core;
using NatureCalls.Player;
using Unity.Netcode;
using UnityEngine;

namespace NatureCalls.Network
{
    // Common owner context only. Each module owns its RPCs and transient state.
    public abstract class PlayerSync : NetworkBehaviour
    {
        protected Movement movement;
        protected Posture posture;
        public override void OnNetworkSpawn()
        {
            movement = GetComponent<Movement>();
            posture = GetComponent<Posture>();
        }
        protected Facilities ServerFacilities() => IsServer && Map.PalaceRound.Current?.Ended!=true && GetComponent<Gait>()?.Falling != true ? Facilities.Current : null;
    }
}
