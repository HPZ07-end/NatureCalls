using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Audio
{
    // One mono participant stream. Only Unity spatializes this stream.
    internal sealed class VoiceAcoustics
    {
        readonly AudioSource source;
        readonly AudioLowPassFilter low;
        readonly AudioHighPassFilter high;
        readonly RaycastHit[] hits = new RaycastHit[32];
        float nextScan, obstruction, target, gain;
        bool initialized;

        internal VoiceAcoustics(AudioSource audio)
        {
            source = audio;
            source.volume = 0;
            source.ignoreListenerVolume = true; // F4 voice and master mute are applied explicitly.
            source.spatialBlend = 1;
            source.dopplerLevel = 0;
            source.reverbZoneMix = 0;
            source.minDistance = VoiceChat.Near;
            source.maxDistance = VoiceChat.Far;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            low = source.gameObject.AddComponent<AudioLowPassFilter>();
            high = source.gameObject.AddComponent<AudioHighPassFilter>();
            low.lowpassResonanceQ = high.highpassResonanceQ = .8f;
        }

        internal bool Owns(AudioSource audio) => source && source == audio;
        internal void Silence()
        {
            initialized = false;
            gain = 0;
            if (source) source.volume = 0;
        }

        // Trigger volumes are interaction targets. The solid panel moves or is disabled when opened.
        static float Barrier(Collider shape)
        {
            if (shape is CharacterController || shape.GetComponentInParent<Movement>() ||
                shape.GetComponentInParent<Item>()) return 0;
            if (shape.GetComponentInParent<CabinDoorTransit>()) return 1;
            var compartment = shape.GetComponentInParent<LobbyCompartmentDoor>();
            if (compartment) return compartment.IsOpen ? 0 : .85f;
            var stall = shape.GetComponentInParent<StallDoor>();
            if (stall && stall.DoorColliderPivot && shape.transform.IsChildOf(stall.DoorColliderPivot))
                return stall.State == StallDoorState.Open ? 0 : .88f;
            var door = shape.GetComponentInParent<Door>();
            if (door && door.Panel == shape) return door.IsOpen ? 0 : .75f;

            // The map builders use default-layer colliders for architecture and props alike.
            string name = shape.name;
            if (name.Contains("Partition") || name.Contains("Divider") || name.Contains("Stall Front") ||
                name.Contains("Capsule door") || name.Contains("HollowShell")) return .88f;
            if (name.Contains("Wall") || name.Contains("wall") || name.Contains("侧墙") ||
                name.Contains("Floor") || name.Contains("Ceiling") || name.Contains("地板") ||
                name.Contains("顶板") || name.Contains("_Rectangular_") || name == "Solid patch" ||
                name == "C_Repair_Intact" || name == "Gate" || name == "Door" ||
                name == "Shelter door hinge") return 1;
            return 0;
        }

        float Trace(Vector3 from, Vector3 direction, float distance)
        {
            int count = Physics.RaycastNonAlloc(from, direction, hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float result = 0;
            for (int i = 0; i < count && result < 1; ++i)
                result = Mathf.Max(result, Barrier(hits[i].collider));
            return result;
        }

        internal float Obstruction(Vector3 listener, Vector3 speaker)
        {
            var delta = speaker - listener;
            float distance = delta.magnitude;
            if (distance < .001f || distance >= VoiceChat.Far) return 0;
            var direction = delta / distance;
            var across = Vector3.Cross(direction, Vector3.up);
            var offset = (across.sqrMagnitude < .001f ? Vector3.right : across.normalized) * .13f;
            // Side paths soften a doorway edge. Adjacent wall panels never multiply their losses.
            return .6f * Trace(listener, direction, distance) +
                   .2f * Trace(listener + offset, direction, distance) +
                   .2f * Trace(listener - offset, direction, distance);
        }

        internal void Apply(Vector3 listener, Vector3 speaker, Vector3 camera, bool space,
            float level, float now, float deltaTime)
        {
            Vector3 offset = speaker - listener;
            // The AudioListener follows the camera, but range and cover follow the character.
            source.transform.position = camera + offset;
            if (level <= 0 || offset.sqrMagnitude >= VoiceChat.Far * VoiceChat.Far)
            {
                Silence();
                return;
            }
            if (!initialized || now >= nextScan)
            {
                target = Obstruction(listener, speaker);
                nextScan = now + .1f;
                if (!initialized) obstruction = target;
                initialized = true;
            }
            obstruction = Mathf.MoveTowards(obstruction, target, deltaTime / .18f);
            high.enabled = space;
            if (space) high.cutoffFrequency = 260;
            low.enabled = space || obstruction > .001f;
            if (low.enabled)
            {
                float clear = space ? 3900 : 18000;
                low.cutoffFrequency = clear * Mathf.Pow(950f / clear, obstruction);
            }
            // Logarithmic rolloff handles inverse distance. Fade its residual during the final metre.
            gain = Mathf.Min(level, VoiceChat.NextLevel(gain, level, false, deltaTime));
            source.volume = gain * Mathf.Lerp(1, .32f, obstruction) * Mathf.Clamp01(VoiceChat.Far - offset.magnitude);
        }
    }
}
