using TMPro;
using UnityEngine;

public class LocalHmiScreenFX : MonoBehaviour
{
    [Header("Targets")]
    [SerializeField] private EquipmentNode targetEquipment;
    [SerializeField] private Renderer screenRenderer;
    [SerializeField] private TMP_Text statusReadoutText;

    [Header("Colors")]
    [SerializeField] private Color stoppedCyanColor = new Color(0.10f, 0.72f, 0.88f);
    [SerializeField] private Color startingAmberColor = new Color(1.00f, 0.70f, 0.10f);
    [SerializeField] private Color runningGreenColor = new Color(0.14f, 0.88f, 0.36f);
    [SerializeField] private Color faultedRedColor = new Color(0.98f, 0.14f, 0.14f);

    [Header("Emission")]
    [SerializeField] private float stoppedEmission = 0.95f;
    [SerializeField] private float startingEmission = 1.45f;
    [SerializeField] private float runningEmission = 1.45f;
    [SerializeField] private float faultPeakEmission = 2.05f;
    [SerializeField] private float faultLowEmission = 0.65f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private Material screenMat;
    private EquipmentState lastState = (EquipmentState)(-1);
    private float pulseTimer;

    private void Awake()
    {
        if (screenRenderer == null)
            screenRenderer = GetComponent<Renderer>();

        if (screenRenderer != null)
        {
            screenMat = screenRenderer.material;
            screenMat.EnableKeyword("_EMISSION");
            screenMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
        }
    }

    private void OnEnable()
    {
        if (targetEquipment != null)
            targetEquipment.OnStateChanged += OnEquipmentStateChanged;

        RefreshVisuals();
    }

    private void OnDisable()
    {
        if (targetEquipment != null)
            targetEquipment.OnStateChanged -= OnEquipmentStateChanged;
    }

    private void OnDestroy()
    {
        if (screenMat != null)
        {
            Destroy(screenMat);
            screenMat = null;
        }
    }

    private void Update()
    {
        if (targetEquipment == null) return;

        EquipmentState state = targetEquipment.State;
        if (state != lastState)
        {
            RefreshVisuals();
            return;
        }

        if (state == EquipmentState.Faulted)
        {
            pulseTimer = (pulseTimer + Time.deltaTime) % 1.0f;
            bool flash = (pulseTimer <= 0.16f) || (pulseTimer >= 0.26f && pulseTimer <= 0.42f);
            SetScreenColor(faultedRedColor, flash ? faultPeakEmission : faultLowEmission);
            if (statusReadoutText != null)
                statusReadoutText.color = flash ? new Color(0.06f, 0.06f, 0.08f, 1f) : Color.white;
        }
        else if (state == EquipmentState.Starting)
        {
            pulseTimer += Time.deltaTime;
            float wave = 0.5f + 0.5f * Mathf.Sin(pulseTimer * 6.0f);
            SetScreenColor(startingAmberColor, Mathf.Lerp(startingEmission * 0.7f, startingEmission * 1.25f, wave));
        }
    }

    private void OnEquipmentStateChanged(EquipmentNode node, EquipmentState prev, EquipmentState next)
    {
        RefreshVisuals();
    }

    private void RefreshVisuals()
    {
        EquipmentState state = targetEquipment != null ? targetEquipment.State : EquipmentState.Stopped;
        lastState = state;
        pulseTimer = 0f;

        Color color;
        float emission;
        string label;

        switch (state)
        {
            case EquipmentState.Running:
                color = runningGreenColor;
                emission = runningEmission;
                label = "RUNNING";
                break;
            case EquipmentState.Starting:
                color = startingAmberColor;
                emission = startingEmission;
                label = "STARTING";
                break;
            case EquipmentState.Faulted:
                color = faultedRedColor;
                emission = faultPeakEmission;
                label = "FAULT";
                break;
            default:
                color = stoppedCyanColor;
                emission = stoppedEmission;
                label = "STOPPED";
                break;
        }

        SetScreenColor(color, emission);

        if (statusReadoutText != null)
        {
            statusReadoutText.text = label;
            statusReadoutText.color = state == EquipmentState.Stopped ? Color.white : new Color(0.06f, 0.08f, 0.10f, 1f);
        }
    }

    private void SetScreenColor(Color color, float emissionMultiplier)
    {
        if (screenMat == null) return;

        screenMat.EnableKeyword("_EMISSION");
        Color albedo = color * 0.35f;
        albedo.a = 1f;

        if (screenMat.HasProperty(BaseColorId))
            screenMat.SetColor(BaseColorId, albedo);
        else
            screenMat.color = albedo;

        if (screenMat.HasProperty(EmissionColorId))
            screenMat.SetColor(EmissionColorId, color * emissionMultiplier);
    }
}
