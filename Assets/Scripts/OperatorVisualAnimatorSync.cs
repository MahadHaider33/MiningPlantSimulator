using UnityEngine;

public class OperatorVisualAnimatorSync : MonoBehaviour
{
    [Header("Animator References")]
    [SerializeField] private Animator sourceAnimator;
    [SerializeField] private Animator targetAnimator;
    [SerializeField] private Vector3 lockedLocalPosition = Vector3.zero;

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int GroundedId = Animator.StringToHash("Grounded");
    private static readonly int JumpId = Animator.StringToHash("Jump");
    private static readonly int FreeFallId = Animator.StringToHash("FreeFall");
    private static readonly int MotionSpeedId = Animator.StringToHash("MotionSpeed");

    private void Awake()
    {
        if (targetAnimator == null)
            targetAnimator = GetComponent<Animator>();

        if (sourceAnimator == null && transform.parent != null)
            sourceAnimator = transform.parent.GetComponent<Animator>();

        if (targetAnimator != null)
            targetAnimator.applyRootMotion = false;
    }

    private void OnEnable()
    {
        if (targetAnimator != null)
            targetAnimator.applyRootMotion = false;

        transform.localPosition = lockedLocalPosition;
        transform.localRotation = Quaternion.identity;
    }

    private void LateUpdate()
    {
        if (targetAnimator != null && targetAnimator.applyRootMotion)
            targetAnimator.applyRootMotion = false;

        transform.localPosition = lockedLocalPosition;
        transform.localRotation = Quaternion.identity;

        if (sourceAnimator == null || targetAnimator == null) return;
        if (!sourceAnimator.isActiveAndEnabled || !targetAnimator.isActiveAndEnabled) return;

        targetAnimator.SetFloat(SpeedId, sourceAnimator.GetFloat(SpeedId));
        targetAnimator.SetBool(GroundedId, sourceAnimator.GetBool(GroundedId));
        targetAnimator.SetBool(JumpId, sourceAnimator.GetBool(JumpId));
        targetAnimator.SetBool(FreeFallId, sourceAnimator.GetBool(FreeFallId));
        targetAnimator.SetFloat(MotionSpeedId, sourceAnimator.GetFloat(MotionSpeedId));
    }

    private void OnFootstep(AnimationEvent animationEvent) { }
    private void OnLand(AnimationEvent animationEvent) { }
}
