using UnityEngine;

/// <summary>
/// Vibrates ONLY the Crusher's visual chassis mesh (cover-window) proportionally to
/// CrusherNode load and vibration telemetry without moving colliders or status beacons.
/// </summary>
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
    private bool hasCapturedBasePose;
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

        if (!hasCapturedBasePose)
            CaptureBasePose();

        float dt = Time.deltaTime;
        bool active = crusherNode.State == EquipmentState.Running || crusherNode.State == EquipmentState.Starting;

        float targetBlend = 0f;
        float overload01 = 0f;

        if (active)
        {
            overload01 = Mathf.InverseLerp(2.1f, 9.5f, crusherNode.VibrationMmS);
            targetBlend = crusherNode.State == EquipmentState.Starting ? 0.45f : 1.0f;
        }

        currentBlend = Mathf.MoveTowards(currentBlend, targetBlend, dt * blendSpeed);

        if (currentBlend <= 0.0005f)
        {
            RestoreBasePose();
            return;
        }

        float freq = Mathf.Lerp(nominalFrequencyHz, overloadFrequencyHz, overload01);
        float amp = Mathf.Lerp(nominalAmplitude, overloadAmplitude, overload01) * currentBlend;

        phase += dt * freq * Mathf.PI * 2f;
        if (phase > 10000f) phase -= 10000f;

        // Multi-harmonic mechanical oscillation (frame-rate independent)
        float ox = (Mathf.Sin(phase) + 0.45f * Mathf.Sin(phase * 1.73f)) * amp;
        float oy = (Mathf.Cos(phase * 1.31f) + 0.35f * Mathf.Sin(phase * 2.11f)) * (amp * 0.65f);
        float oz = (Mathf.Sin(phase * 0.87f + 1.2f) + 0.40f * Mathf.Cos(phase * 1.91f)) * amp;

        float tilt = Mathf.Lerp(0.18f, maxTiltDegrees, overload01) * currentBlend;
        float rx = Mathf.Sin(phase * 0.93f) * tilt;
        float rz = Mathf.Cos(phase * 1.17f) * tilt;

        visualMeshTarget.localPosition = baseLocalPosition + new Vector3(ox, oy, oz);
        visualMeshTarget.localRotation = baseLocalRotation * Quaternion.Euler(rx, 0f, rz);
    }

    public void SetVisualMeshTarget(Transform target)
    {
        RestoreBasePose();
        visualMeshTarget = target;
        hasCapturedBasePose = false;
        CaptureBasePose();
    }

    private void CaptureBasePose()
    {
        if (visualMeshTarget == null || visualMeshTarget == transform || hasCapturedBasePose)
            return;

        baseLocalPosition = visualMeshTarget.localPosition;
        baseLocalRotation = visualMeshTarget.localRotation;
        hasCapturedBasePose = true;
    }

    private void RestoreBasePose()
    {
        if (!hasCapturedBasePose || visualMeshTarget == null || visualMeshTarget == transform)
            return;

        visualMeshTarget.localPosition = baseLocalPosition;
        visualMeshTarget.localRotation = baseLocalRotation;
    }
}
