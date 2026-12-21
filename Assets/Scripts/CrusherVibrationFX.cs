using UnityEngine;

public class CrusherVibrationFX : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CrusherNode crusherNode;
    [SerializeField] private Transform visualMeshTarget;

    [Header("Vibration Tuning")]
    [SerializeField] private float nominalAmplitude = 0.008f;
    [SerializeField] private float overloadAmplitude = 0.042f;
    [SerializeField] private float nominalFrequencyHz = 18f;
    [SerializeField] private float overloadFrequencyHz = 38f;
    [SerializeField] private float maxTiltDegrees = 1.15f;
    [SerializeField] private float blendSpeed = 6f;

    private Vector3 baseLocalPosition;
    private Quaternion baseLocalRotation;
    private bool capturedPose;
    private float currentBlend;
    private float phase;

    private void Awake()
    {
        if (crusherNode == null)
            crusherNode = GetComponent<CrusherNode>();

        if (visualMeshTarget == null)
            visualMeshTarget = transform.Find("cover-window");

        CaptureBasePose();
    }

    private void OnEnable()
    {
        CaptureBasePose();
    }

    private void OnDisable()
    {
        RestoreBasePose();
        currentBlend = 0f;
    }

    private void Update()
    {
        if (crusherNode == null || visualMeshTarget == null || visualMeshTarget == transform)
            return;

        if (!capturedPose)
            CaptureBasePose();

        float dt = Time.deltaTime;
        float targetBlend = 0f;
        float overload = 0f;

        if (crusherNode.IsActive)
        {
            overload = Mathf.InverseLerp(2.1f, 9.5f, crusherNode.VibrationMmS);
            targetBlend = crusherNode.State == EquipmentState.Starting ? 0.45f : 1.0f;
        }

        currentBlend = Mathf.MoveTowards(currentBlend, targetBlend, dt * blendSpeed);
        if (currentBlend <= 0.0005f)
        {
            RestoreBasePose();
            return;
        }

        float freq = Mathf.Lerp(nominalFrequencyHz, overloadFrequencyHz, overload);
        float amp = Mathf.Lerp(nominalAmplitude, overloadAmplitude, overload) * currentBlend;

        phase = (phase + dt * freq * Mathf.PI * 2f) % 10000f;

        float ox = (Mathf.Sin(phase) + 0.45f * Mathf.Sin(phase * 1.73f)) * amp;
        float oy = (Mathf.Cos(phase * 1.31f) + 0.35f * Mathf.Sin(phase * 2.11f)) * (amp * 0.65f);
        float oz = (Mathf.Sin(phase * 0.87f + 1.2f) + 0.40f * Mathf.Cos(phase * 1.91f)) * amp;

        float tilt = Mathf.Lerp(0.18f, maxTiltDegrees, overload) * currentBlend;
        visualMeshTarget.localPosition = baseLocalPosition + new Vector3(ox, oy, oz);
        visualMeshTarget.localRotation = baseLocalRotation * Quaternion.Euler(Mathf.Sin(phase * 0.93f) * tilt, 0f, Mathf.Cos(phase * 1.17f) * tilt);
    }

    private void CaptureBasePose()
    {
        if (visualMeshTarget == null || visualMeshTarget == transform || capturedPose)
            return;

        baseLocalPosition = visualMeshTarget.localPosition;
        baseLocalRotation = visualMeshTarget.localRotation;
        capturedPose = true;
    }

    private void RestoreBasePose()
    {
        if (!capturedPose || visualMeshTarget == null || visualMeshTarget == transform)
            return;

        visualMeshTarget.localPosition = baseLocalPosition;
        visualMeshTarget.localRotation = baseLocalRotation;
    }
}
