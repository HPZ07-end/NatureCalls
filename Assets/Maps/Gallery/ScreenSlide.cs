using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class ScreenSlide : MonoBehaviour
    {
        [SerializeField] private Transform leftPanel, rightPanel;
        [SerializeField] private Vector3 leftClosed, rightClosed;
        [SerializeField] private float travel;
        [SerializeField] private bool initiallyOpen;
        [SerializeField, Range(0,1)] private float gathering;
        [SerializeField, Min(.05f)] private float duration = .85f;

        private float openness;
        private Curtain curtain;
        private PalaceSpring leftFold,rightFold;
        private float target;
        public bool IsMoving => !Mathf.Approximately(openness, target);

        public void Configure(Transform left, Transform right, float distance, bool open, float fold=0)
        {
            leftPanel = left;
            rightPanel = right;
            leftClosed = left.localPosition;
            rightClosed = right.localPosition;
            travel = distance;
            gathering = fold;
            initiallyOpen = open;
            SetOpen(open, immediately: true);
        }

        private void Awake()
        {
            if(gathering>0) curtain=GetComponent<Curtain>();
            SetOpen(initiallyOpen, immediately: true);
        }

        public void SetOpen(bool open, bool immediately = false)
        {
            target = open ? 1f : 0f;
            if (!immediately) return;
            leftFold.Reset(target);
            rightFold.Reset(target);
            openness = target;
            ApplyPose();
        }

        private void Update()
        {
            if(curtain!=null)
            {
                if(leftFold.Position==target && rightFold.Position==target &&
                    leftFold.Velocity==0 && rightFold.Velocity==0)return;
                var touch=curtain.LastTouch;
                float speed=(4+touch.Force*2.3f)*.85f/duration;
                float l=leftFold.Advance(target,Time.deltaTime,8,speed-touch.Side*1.3f);
                float r=rightFold.Advance(target,Time.deltaTime,8,speed+touch.Side*1.3f);
                openness=(l+r)*.5f;
                Gather(l,r);
                return;
            }
            if (!IsMoving) return;
            openness = Mathf.MoveTowards(openness, target, Time.deltaTime / duration);
            ApplyPose();
        }

        private void Gather(float left,float right)
        {
            // Gather toward the jambs instead of pushing a rigid panel across the adjacent pilaster.
            leftPanel.localPosition=leftClosed-Vector3.right*(travel*Mathf.Max(-.016f,left));
            rightPanel.localPosition=rightClosed+Vector3.right*(travel*Mathf.Max(-.016f,right));
            leftPanel.localScale=new Vector3(1-gathering*Mathf.Clamp01(left),1,1);
            rightPanel.localScale=new Vector3(1-gathering*Mathf.Clamp01(right),1,1);
        }

        private void ApplyPose()
        {
            if(gathering>0) { Gather(openness,openness); return; }
            float distance = Mathf.SmoothStep(0f, travel, openness);
            leftPanel.localPosition = leftClosed - Vector3.right * distance;
            rightPanel.localPosition = rightClosed + Vector3.right * distance;
        }
    }
}
