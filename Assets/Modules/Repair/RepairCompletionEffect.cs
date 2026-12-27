using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class RepairCompletionEffect : MonoBehaviour
    {
        private float age;
        private void OnEnable() => age=0;
        private void Update()
        {
            age+=Time.deltaTime;
            transform.localScale=Vector3.one*(.08f+age*.12f);
            if(age>.8f)gameObject.SetActive(false);
        }
    }
}
