using TMPro;
using UnityEngine;

/// <summary>
/// Drives the glowing status screen on a physical waist-high local HMI pedestal.
/// Reflects the linked EquipmentNode's live state using URP HDR emission:
/// Cyan (Stopped/Standby), Amber (Starting), Green (Running), Red strobe (Faulted).
/// </summary>
public class LocalHmiScreenFX : MonoBehaviour
{
    [Header("Equipment & Screen Targets")]
    [SerializeField] private EquipmentNode targetEquipment;
    [SerializeField] private Renderer screenRenderer;
    [SerializeField] private TMP_Text statusReadoutText;

    [Header("State Screen Colors")]
    [SerializeField] private Color stoppedCyanColor = new Color(0.10f, 0.72f, 0.88f);
    [SerializeField] private Color startingAmberColor = new Color(1.00f, 0.70f, 0.10f);
    [SerializeField] private Color runningGreenColor = new Color(0.14f, 0.88f, 0.36f);
    [SerializeField] private Color faultedRedColor = new Color(0.98f, 0.14f, 0.14f);

    [Header("URP HDR Emission Intensities")]
    [SerializeField] private float stoppedEmission = 0.95f;
    [SerializeField] private float startingEmission = 1.45f;
    [SerializeField] private float runningEmission = 1.45f;
    [SerializeField] private float faultPeakEmission = 2.05f;
    [SerializeField] private float faultLowEmission = 0.65f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private Material screenMatInstance;
    private EquipmentState lastAppliedState = (EquipmentState)(-1);
    private float pulseTimer;

    private void Awake()
    {
        if (screenRenderer == null)
            screenRenderer = GetComponent<Renderer>();

        if (screenRenderer != null)
        {
            screenMatInstance = screenRenderer.material;
            screenMatInstance.EnableKeyword("_EMISSION");
            screenMatInstance.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
        }
    }

    private void OnEnable()
    {
        if (targetEquipment != null)
            targetEquipment.OnStateChanged += HandleEquipmentStateChanged;

        RefreshVisuals(forceImmediate: true);
    }

    private void OnDisable()
    {
        if (targetEquipment != null)
            targetEquipment.OnStateChanged -= HandleEquipmentStateChanged;
    }

    private void OnDestroy()
    {
        if (screenMatInstance != null)
        {
            Destroy(screenMatInstance);
            screenMatInstance = null;
        }
    }

    private void Update()
    {
        if (targetEquipment == null) return;

        EquipmentState state = targetEquipment.State;
        if (state != lastAppliedState)
        {
            RefreshVisuals(forceImmediate: true);
            return;
        }

        if (state == EquipmentState.Faulted)
        {
            pulseTimer = (pulseTimer + Time.deltaTime) % 1.0f;
            bool isFlash = (pulseTimer >= 0.00f && pulseTimer <= 0.16f) ||
                           (pulseTimer >= 0.26f && pulseTimer <= 0.42f);
            float intensity = isFlash ? faultPeakEmission : faultLowEmission;
            ApplyScreenColor(faultedRedColor, intensity);
            if (statusReadoutText != null)
                statusReadoutText.color = isFlash ? new Color(0.06f, 0.06f, 0.08f, 1f) : Color.white;
        }
        else if (state == EquipmentState.Starting)
        {
            pulseTimer += Time.deltaTime;
            float wave = 0.5f + 0.5f * Mathf.Sin(pulseTimer * 6.0f);
            float intensity = Mathf.Lerp(startingEmission * 0.7f, startingEmission * 1.25f, wave);
            ApplyScreenColor(startingAmberColor, intensity);
        }
    }

    public void Configure(EquipmentNode equipment, Renderer targetRenderer, TMP_Text readoutText = null)
    {
        if (targetEquipment != null && isActiveAndEnabled)
            targetEquipment.OnStateChanged -= HandleEquipmentStateChanged;

        targetEquipment = equipment;
        if (targetRenderer != null)
            screenRenderer = targetRenderer;
        if (readoutText != null)
            statusReadoutText = readoutText;

        if (targetEquipment != null && isActiveAndEnabled)
            targetEquipment.OnStateChanged += HandleEquipmentStateChanged;

        RefreshVisuals(forceImmediate: true);
    }

    private void HandleEquipmentStateChanged(EquipmentNode node, EquipmentState previous, EquipmentState next)
    {
        RefreshVisuals(forceImmediate: true);
    }

    private void RefreshVisuals(bool forceImmediate)
    {
        EquipmentState state = targetEquipment != null ? targetEquipment.State : EquipmentState.Stopped;
        if (!forceImmediate && state == lastAppliedState) return;

        lastAppliedState = state;
        pulseTimer = 0f;

        Color color;
        float emission;
        string statusLabel;

        switch (state)
        {
            case EquipmentState.Running:
                color = runningGreenColor;
                emission = runningEmission;
                statusLabel = "ONLINE // RUN";
                break;
            case EquipmentState.Starting:
                color = startingAmberColor;
                emission = startingEmission;
                statusLabel = "STARTING...";
                break;
            case EquipmentState.Faulted:
                color = faultedRedColor;
                emission = faultPeakEmission;
                statusLabel = "FAULT // TRIP";
                break;
            default:
                color = stoppedCyanColor;
                emission = stoppedEmission;
                statusLabel = "STANDBY // IDLE";
                break;
        }

        ApplyScreenColor(color, emission);

        if (statusReadoutText != null)
        {
            statusReadoutText.text = statusLabel;
            statusReadoutText.color = state == EquipmentState.Stopped
                ? Color.white
                : new Color(0.06f, 0.08f, 0.10f, 1f);
        }
    }

    private void ApplyScreenColor(Color color, float emissionMultiplier)
    {
        if (screenMatInstance == null) return;

        screenMatInstance.EnableKeyword("_EMISSION");
        Color darkenedAlbedo = color * 0.35f;
        darkenedAlbedo.a = 1f;

        if (screenMatInstance.HasProperty(BaseColorId))
            screenMatInstance.SetColor(BaseColorId, darkenedAlbedo);
        else
            screenMatInstance.color = darkenedAlbedo;

        if (screenMatInstance.HasProperty(EmissionColorId))
            screenMatInstance.SetColor(EmissionColorId, color * emissionMultiplier);
    }
}
