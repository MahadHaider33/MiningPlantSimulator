using System;
using UnityEngine;

public enum EquipmentState { Stopped, Starting, Running, Faulted }
public enum EquipmentType { Feeder, Crusher, Conveyor }

public struct EquipmentTelemetry
{
    public string EquipmentName;
    public string EquipmentDescription;
    public string InterlockRule;
    public EquipmentType Type;
    public EquipmentState State;
    public string PrimaryLabel;
    public string PrimaryValue;
    public string SecondaryLabel;
    public string SecondaryValue;
    public float MotorAmps;
    public float MotorTempC;
    public float VibrationMmS;
    public string FaultReason;
    public string ActiveFaultSummary;
    public bool IsFaultLatched;
}

public abstract class EquipmentNode : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] protected string equipmentName = "Machine";
    [SerializeField] protected EquipmentType equipmentType;
    [SerializeField] protected string equipmentDescription = string.Empty;
    [SerializeField] protected string interlockRule = string.Empty;

    [Header("Deterministic Timings")]
    [SerializeField] protected float startupDuration = 2.0f;

    [Header("Status Beacon (Optional)")]
    [SerializeField] private Renderer statusBeaconRenderer;
    [SerializeField] private Light statusBeaconLight;
    [SerializeField] private Color stoppedColor = new Color(0.35f, 0.35f, 0.35f);
    [SerializeField] private Color startingColor = new Color(1.0f, 0.72f, 0.1f);
    [SerializeField] private Color runningColor = new Color(0.15f, 0.85f, 0.3f);
    [SerializeField] private Color faultedColor = new Color(0.95f, 0.15f, 0.15f);

    [Header("3D Spatial Audio (Optional)")]
    [SerializeField] protected AudioSource machineAudio;
    [SerializeField] protected float basePitch = 0.85f;
    [SerializeField] protected float maxPitch = 1.25f;
    [SerializeField] protected float runningVolume = 0.75f;

    public string EquipmentName => equipmentName;
    public string EquipmentDescription => equipmentDescription;
    public string InterlockRule => interlockRule;
    public EquipmentType Type => equipmentType;
    public EquipmentState State { get; private set; } = EquipmentState.Stopped;
    public bool IsFaultLatched { get; protected set; }
    public string FaultReason { get; protected set; } = string.Empty;
    public string ActiveFaultSummary => string.IsNullOrEmpty(FaultReason) ? "None" : FaultReason;
    public float MotorAmps { get; protected set; }
    public float MotorTempC { get; protected set; } = 24f;
    public float CurrentVibrationMmS { get; protected set; }
    public bool IsActive => State == EquipmentState.Running || State == EquipmentState.Starting;

    public event Action<EquipmentNode, EquipmentState, EquipmentState> OnStateChanged;
    public event Action<EquipmentNode, string> OnInterlockBlocked;
    public event Action<EquipmentNode> OnFaultReset;

    protected float startupTimer;
    private Material beaconMatInstance;
    private float baseBeaconLightIntensity = 2f;
    private float beaconPulseTimer;

    private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");

    protected virtual void Awake()
    {
        if (statusBeaconRenderer != null)
        {
            beaconMatInstance = statusBeaconRenderer.material;
            beaconMatInstance.EnableKeyword("_EMISSION");
            beaconMatInstance.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
        }

        if (statusBeaconLight != null)
            baseBeaconLightIntensity = statusBeaconLight.intensity;

        if (machineAudio != null)
        {
            machineAudio.spatialBlend = 1.0f; // Full 3D spatial audio
            machineAudio.loop = true;
            machineAudio.playOnAwake = false;
        }

        ApplyBeaconVisuals();
    }

    protected virtual void Update()
    {
        float dt = Time.deltaTime;

        if (State == EquipmentState.Starting)
        {
            startupTimer += dt;
            if (startupTimer >= startupDuration)
            {
                startupTimer = startupDuration;
                SetState(EquipmentState.Running);
            }
        }

        UpdateSimulation(dt);
        UpdateAudio(dt);
        UpdateBeaconStrobe(dt);
    }

    public virtual void InitializeRunning()
    {
        IsFaultLatched = false;
        FaultReason = string.Empty;
        startupTimer = startupDuration;
        SetState(EquipmentState.Running);
    }

    public virtual bool RequestStart(out string feedback)
    {
        if (State == EquipmentState.Running || State == EquipmentState.Starting)
        {
            feedback = $"{equipmentName} is already running.";
            return false;
        }

        if (State == EquipmentState.Faulted || IsFaultLatched)
        {
            feedback = $"INTERLOCK: Clear fault and reset {equipmentName} before starting.";
            OnInterlockBlocked?.Invoke(this, feedback);
            return false;
        }

        if (!CanStart(out string blockReason))
        {
            feedback = $"INTERLOCK: {blockReason}";
            OnInterlockBlocked?.Invoke(this, feedback);
            return false;
        }

        startupTimer = 0f;
        SetState(EquipmentState.Starting);
        feedback = $"{equipmentName} starting...";
        return true;
    }

    public virtual bool RequestStop(out string feedback)
    {
        if (State == EquipmentState.Stopped)
        {
            feedback = $"{equipmentName} is already stopped.";
            return false;
        }

        if (State == EquipmentState.Faulted)
        {
            feedback = $"{equipmentName} is faulted (motor de-energized).";
            return false;
        }

        startupTimer = 0f;
        SetState(EquipmentState.Stopped);
        feedback = $"{equipmentName} stopped.";
        return true;
    }

    public virtual void EmergencyStop()
    {
        startupTimer = 0f;
        if (State != EquipmentState.Faulted)
            SetState(EquipmentState.Stopped);
    }

    public virtual bool RequestFaultReset(out string feedback)
    {
        if (State != EquipmentState.Faulted && !IsFaultLatched)
        {
            feedback = $"{equipmentName} has no active fault.";
            return false;
        }

        if (!CanResetFault(out string blockReason))
        {
            feedback = $"RESET BLOCKED: {blockReason}";
            OnInterlockBlocked?.Invoke(this, feedback);
            return false;
        }

        IsFaultLatched = false;
        FaultReason = string.Empty;
        SetState(EquipmentState.Stopped);
        OnFaultReset?.Invoke(this);
        feedback = $"{equipmentName} fault reset. Ready to start.";
        return true;
    }

    protected virtual bool CanStart(out string reason)
    {
        reason = string.Empty;
        return true;
    }

    protected virtual bool CanResetFault(out string reason)
    {
        reason = string.Empty;
        return true;
    }

    protected void TripFault(string reason, bool latch = true)
    {
        FaultReason = reason;
        IsFaultLatched = latch;
        startupTimer = 0f;
        SetState(EquipmentState.Faulted);
    }

    protected void SetState(EquipmentState newState)
    {
        if (State == newState) return;
        EquipmentState previous = State;
        State = newState;
        ApplyBeaconVisuals();
        OnStateChanged?.Invoke(this, previous, newState);
    }

    private void ApplyBeaconVisuals()
    {
        beaconPulseTimer = 0f;
        Color c = GetStateBeaconColor();
        float emissionMultiplier = State switch
        {
            EquipmentState.Starting => 2.1f,
            EquipmentState.Running  => 2.4f,
            EquipmentState.Faulted  => 5.2f,
            _                       => 0.25f
        };

        ApplyBeaconColorAndEmission(c, emissionMultiplier, State == EquipmentState.Stopped ? 0.35f : 1.0f);
    }

    private void UpdateBeaconStrobe(float dt)
    {
        if (beaconMatInstance == null && statusBeaconLight == null) return;

        if (State == EquipmentState.Faulted)
        {
            beaconPulseTimer = (beaconPulseTimer + dt) % 1.0f;
            // Industrial double-flash strobe: two crisp high-HDR peaks at 5.2x
            bool isPeak = (beaconPulseTimer >= 0.00f && beaconPulseTimer <= 0.14f) ||
                          (beaconPulseTimer >= 0.24f && beaconPulseTimer <= 0.38f);
            float emissionMultiplier = isPeak ? 5.2f : 0.45f;
            float lightScale = isPeak ? 2.1f : 0.3f;
            ApplyBeaconColorAndEmission(faultedColor, emissionMultiplier, lightScale);
        }
        else if (State == EquipmentState.Starting)
        {
            beaconPulseTimer += dt;
            float pulse01 = 0.5f + 0.5f * Mathf.Sin(beaconPulseTimer * 6.5f);
            float emissionMultiplier = Mathf.Lerp(1.5f, 2.7f, pulse01);
            float lightScale = Mathf.Lerp(0.75f, 1.35f, pulse01);
            ApplyBeaconColorAndEmission(startingColor, emissionMultiplier, lightScale);
        }
    }

    private Color GetStateBeaconColor()
    {
        return State switch
        {
            EquipmentState.Starting => startingColor,
            EquipmentState.Running  => runningColor,
            EquipmentState.Faulted  => faultedColor,
            _                       => stoppedColor
        };
    }

    private void ApplyBeaconColorAndEmission(Color baseColor, float emissionMultiplier, float lightIntensityScale)
    {
        if (beaconMatInstance != null)
        {
            beaconMatInstance.EnableKeyword("_EMISSION");
            if (beaconMatInstance.HasProperty(BaseColorPropId))
                beaconMatInstance.SetColor(BaseColorPropId, baseColor);
            else
                beaconMatInstance.color = baseColor;

            if (beaconMatInstance.HasProperty(EmissionColorPropId))
                beaconMatInstance.SetColor(EmissionColorPropId, baseColor * emissionMultiplier);
        }

        if (statusBeaconLight != null)
        {
            statusBeaconLight.color = baseColor;
            statusBeaconLight.intensity = baseBeaconLightIntensity * lightIntensityScale;
        }
    }

    private void UpdateAudio(float dt)
    {
        if (machineAudio == null || machineAudio.clip == null) return;

        float load = Mathf.Clamp01(GetNormalizedAudioLoad());
        bool shouldPlay = State == EquipmentState.Running || State == EquipmentState.Starting;

        if (shouldPlay && !machineAudio.isPlaying)
            machineAudio.Play();

        float targetVol = shouldPlay ? runningVolume : 0f;
        float targetPitch = Mathf.Lerp(basePitch, maxPitch, load);

        machineAudio.volume = Mathf.MoveTowards(machineAudio.volume, targetVol, dt * 1.5f);
        machineAudio.pitch = Mathf.MoveTowards(machineAudio.pitch, targetPitch, dt * 1.0f);

        if (!shouldPlay && machineAudio.volume <= 0.01f && machineAudio.isPlaying)
            machineAudio.Stop();
    }

    protected virtual float GetNormalizedAudioLoad()
    {
        if (State == EquipmentState.Starting) return startupTimer / Mathf.Max(0.1f, startupDuration);
        return State == EquipmentState.Running ? 0.5f : 0f;
    }

    protected abstract void UpdateSimulation(float dt);
    public abstract EquipmentTelemetry GetTelemetry();
}