using System.Linq;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>The searchlight. Its place follows from the clock, so nothing about it is sent.</summary>
    public sealed class PrisonView : MonoBehaviour
    {
        Transform lamp, pool;

        void Start()
        {
            lamp = gameObject.scene.GetRootGameObjects().First(g => g.name == "GuardBooth").transform.Find("Searchlight");
            lamp.GetComponentInChildren<Light>().enabled = false;
            pool = new GameObject("Searchlight pool").transform;
            pool.SetParent(transform, false);
            pool.rotation = Quaternion.Euler(90, 0, 0);
            var light = pool.gameObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = new Color(1, .9f, .62f);
            light.intensity = 26;
            light.range = 4;
            light.spotAngle = 2 * Mathf.Atan(Prison.Current.Config.BeamRadius / 2.25f) * Mathf.Rad2Deg;
            light.innerSpotAngle = light.spotAngle * .85f;
        }

        void Update()
        {
            var at = new Vector3(0, 0, Prison.Current.BeamZ);
            pool.position = at + Vector3.up * 2.28f;
            lamp.rotation = Quaternion.LookRotation(at - lamp.position);
        }
    }
}
