using UnityEngine;

/// <summary>
/// Mirrors Starter Assets' ThirdPersonController Animator parameters from PlayerArmature
/// onto a Humanoid child operator visual (e.g. worker_Male_constructor_B) while explicitly
/// disabling root motion and locking local pose so the visual mesh never drifts from the
/// CharacterController capsule.
/// </summary>
public class OperatorVisualAnimatorSync : MonoBehaviour
{
    [Header("Animator References")]
    [SerializeField] private Animator sourceAnimator;
    [SerializeField] private Animator targetAnimator;
    [SerializeField] private Vector3 lockedLocalPosition = Vector3.zero;

    private int animIdSpeed;
    private int animIdGrounded;
    private int animIdJump;
    private int animIdFreeFall;
    private int animIdMotionSpeed;

    private void Awake()
    {
        if (targetAnimator == null)
            targetAnimator = GetComponent<Animator>();

        if (sourceAnimator == null && transform.parent != null)
            sourceAnimator = transform.parent.GetComponent<Animator>();

        animIdSpeed = Animator.StringToHash("Speed");
        animIdGrounded = Animator.StringToHash("Grounded");
        animIdJump = Animator.StringToHash("Jump");
        animIdFreeFall = Animator.StringToHash("FreeFall");
        animIdMotionSpeed = Animator.StringToHash("MotionSpeed");

        EnforceNoRootMotion();
    }

    private void OnEnable()
    {
        EnforceNoRootMotion();
        LockLocalPose();
    }

    private void LateUpdate()
    {
        EnforceNoRootMotion();
        LockLocalPose();

        if (sourceAnimator == null || targetAnimator == null) return;
        if (!sourceAnimator.isActiveAndEnabled || !targetAnimator.isActiveAndEnabled) return;

        targetAnimator.SetFloat(animIdSpeed, sourceAnimator.GetFloat(animIdSpeed));
        targetAnimator.SetBool(animIdGrounded, sourceAnimator.GetBool(animIdGrounded));
        targetAnimator.SetBool(animIdJump, sourceAnimator.GetBool(animIdJump));
        targetAnimator.SetBool(animIdFreeFall, sourceAnimator.GetBool(animIdFreeFall));
        targetAnimator.SetFloat(animIdMotionSpeed, sourceAnimator.GetFloat(animIdMotionSpeed));
    }

    private void EnforceNoRootMotion()
    {
        if (targetAnimator != null && targetAnimator.applyRootMotion)
            targetAnimator.applyRootMotion = false;
    }

    private void LockLocalPose()
    {
        transform.localPosition = lockedLocalPosition;
        transform.localRotation = Quaternion.identity;
    }

    // Silent receivers for Starter Assets clip AnimationEvents so Unity logs zero warnings
    // (actual footstep audio continues firing cleanly from PlayerArmature's ThirdPersonController)
    private void OnFootstep(AnimationEvent animationEvent) { }
    private void OnLand(AnimationEvent animationEvent) { }
}
