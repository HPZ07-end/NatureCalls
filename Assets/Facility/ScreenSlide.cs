using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class ScreenSlide : MonoBehaviour
    {
        [SerializeField] private Transform leftPanel, rightPanel;
        [SerializeField] private Vector3 leftClosed, rightClosed;
        [SerializeField] private float travel;
        [SerializeField] private bool initiallyOpen;
        [SerializeField, Min(.05f)] private float duration = .85f;

        private float openness;
        private float target;
        public bool IsMoving => !Mathf.Approximately(openness, target);

        public void Configure(Transform left, Transform right, float distance, bool open)
        {
            leftPanel = left;
            rightPanel = right;
            leftClosed = left.localPosition;
            rightClosed = right.localPosition;
            travel = distance;
            initiallyOpen = open;
            SetOpen(open, immediately: true);
        }

        private void Awake() => SetOpen(initiallyOpen, immediately: true);

        public void SetOpen(bool open, bool immediately = false)
        {
            target = open ? 1f : 0f;
            if (!immediately) return;
            openness = target;
            ApplyPose();
        }

        private void Update()
        {
            if (!IsMoving) return;
            openness = Mathf.MoveTowards(openness, target, Time.deltaTime / duration);
            ApplyPose();
        }

        private void ApplyPose()
        {
            float distance = Mathf.SmoothStep(0f, travel, openness);
            leftPanel.localPosition = leftClosed - Vector3.right * distance;
            rightPanel.localPosition = rightClosed + Vector3.right * distance;
        }
    }
}
