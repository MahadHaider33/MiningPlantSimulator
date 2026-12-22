using System;
using UnityEngine;

public enum EquipmentState { Stopped, Starting, Running, Faulted }
public enum EquipmentType { Feeder, Crusher, Conveyor }

public struct EquipmentTelemetry
{
    public string EquipmentName;
    public EquipmentType Type;
    public EquipmentState State;
    public string PrimaryLabel;
    public string PrimaryValue;
    public string SecondaryValue;
    public float MotorAmps;
    public float MotorTempC;
    public string FaultReason;
}

public abstract class EquipmentNode : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] protected string equipmentName = "Machine";
    [SerializeField] protected EquipmentType equipmentType;

    [Header("Timings")]
    [SerializeField] protected float startupDuration = 2.0f;

    [Header("Status Beacon")]
    [SerializeField] private Renderer statusBeaconRenderer;
    [SerializeField] private Light statusBeaconLight;
    [SerializeField] private Color stoppedColor = new Color(0.35f, 0.35f, 0.35f);
    [SerializeField] private Color startingColor = new Color(1.0f, 0.72f, 0.1f);
    [SerializeField] private Color runningColor = new Color(0.15f, 0.85f, 0.3f);
    [SerializeField] private Color faultedColor = new Color(0.95f, 0.15f, 0.15f);

    [Header("Audio")]
    [SerializeField] protected AudioSource machineAudio;
    [SerializeField] protected float basePitch = 0.85f;
    [SerializeField] protected float maxPitch = 1.25f;
    [SerializeField] protected float runningVolume = 0.75f;

    public string EquipmentName => equipmentName;
    public EquipmentType Type => equipmentType;
    public EquipmentState State { get; private set; } = EquipmentState.Stopped;
    public bool IsFaultLatched { get; protected set; }
    public string FaultReason { get; protected set; } = string.Empty;
    public float MotorAmps { get; protected set; }
    public float MotorTempC { get; protected set; } = 24f;
    public bool IsActive => State == EquipmentState.Running || State == EquipmentState.Starting;

    public event Action<EquipmentNode, EquipmentState, EquipmentState> OnStateChanged;
    public event Action<EquipmentNode, string> OnInterlockBlocked;
    public event Action<EquipmentNode> OnFaultReset;

    protected float startupTimer;
    private Material beaconMat;
    private float baseBeaconLightIntensity = 2f;
    private float beaconPulseTimer;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    protected virtual void Awake()
    {
        if (statusBeaconRenderer != null)
        {
            beaconMat = statusBeaconRenderer.material;
            beaconMat.EnableKeyword("_EMISSION");
            beaconMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
        }

        if (statusBeaconLight != null)
            baseBeaconLightIntensity = statusBeaconLight.intensity;

        if (machineAudio != null)
        {
            machineAudio.spatialBlend = 1.0f;
            machineAudio.loop = true;
            machineAudio.playOnAwake = false;
        }

        ApplyBeaconVisuals();
    }

    protected virtual void OnDestroy()
    {
        if (beaconMat != null)
        {
            if (Application.isPlaying)
                Destroy(beaconMat);
            else
                DestroyImmediate(beaconMat);
            beaconMat = null;
        }
    }

    protected virtual void Update()
    {
        Tick(Time.deltaTime);
    }

    public void Tick(float dt)
    {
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

    public virtual void ResetToStopped()
    {
        IsFaultLatched = false;
        FaultReason = string.Empty;
        startupTimer = 0f;
        MotorAmps = 0f;
        MotorTempC = 24f;
        if (machineAudio != null)
        {
            machineAudio.volume = 0f;
            machineAudio.Stop();
        }
        SetState(EquipmentState.Stopped);
        ApplyBeaconVisuals();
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

        if (!CanStart(out string reason))
        {
            feedback = $"INTERLOCK: {reason}";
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

    public virtual bool RequestFaultReset(out string feedback)
    {
        if (State != EquipmentState.Faulted && !IsFaultLatched)
        {
            feedback = $"{equipmentName} has no active fault.";
            return false;
        }

        if (!CanResetFault(out string reason))
        {
            feedback = $"RESET BLOCKED: {reason}";
            OnInterlockBlocked?.Invoke(this, feedback);
            return false;
        }

        IsFaultLatched = false;
        FaultReason = string.Empty;
        OnFaultCleared();
        SetState(EquipmentState.Stopped);
        OnFaultReset?.Invoke(this);
        feedback = $"{equipmentName} fault reset. Ready to start.";
        return true;
    }

    protected virtual void OnFaultCleared() { }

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

    protected void TripFault(string reason)
    {
        FaultReason = reason;
        IsFaultLatched = true;
        startupTimer = 0f;
        SetState(EquipmentState.Faulted);
    }

    protected void SetState(EquipmentState next)
    {
        if (State == next) return;
        EquipmentState previous = State;
        State = next;
        ApplyBeaconVisuals();
        OnStateChanged?.Invoke(this, previous, next);
    }

    private void ApplyBeaconVisuals()
    {
        beaconPulseTimer = 0f;
        Color color = State switch
        {
            EquipmentState.Starting => startingColor,
            EquipmentState.Running  => runningColor,
            EquipmentState.Faulted  => faultedColor,
            _                       => stoppedColor
        };

        float emission = State switch
        {
            EquipmentState.Starting => 2.1f,
            EquipmentState.Running  => 2.4f,
            EquipmentState.Faulted  => 5.2f,
            _                       => 0.25f
        };

        SetBeaconOutput(color, emission, State == EquipmentState.Stopped ? 0.35f : 1.0f);
    }

    private void UpdateBeaconStrobe(float dt)
    {
        if (beaconMat == null && statusBeaconLight == null) return;

        if (State == EquipmentState.Faulted)
        {
            beaconPulseTimer = (beaconPulseTimer + dt) % 1.0f;
            bool peak = (beaconPulseTimer <= 0.14f) || (beaconPulseTimer >= 0.24f && beaconPulseTimer <= 0.38f);
            SetBeaconOutput(faultedColor, peak ? 5.2f : 0.45f, peak ? 2.1f : 0.3f);
        }
        else if (State == EquipmentState.Starting)
        {
            beaconPulseTimer += dt;
            float wave = 0.5f + 0.5f * Mathf.Sin(beaconPulseTimer * 6.5f);
            SetBeaconOutput(startingColor, Mathf.Lerp(1.5f, 2.7f, wave), Mathf.Lerp(0.75f, 1.35f, wave));
        }
    }

    private void SetBeaconOutput(Color color, float emissionMultiplier, float lightScale)
    {
        if (beaconMat != null)
        {
            beaconMat.EnableKeyword("_EMISSION");
            if (beaconMat.HasProperty(BaseColorId))
                beaconMat.SetColor(BaseColorId, color);
            else
                beaconMat.color = color;

            if (beaconMat.HasProperty(EmissionColorId))
                beaconMat.SetColor(EmissionColorId, color * emissionMultiplier);
        }

        if (statusBeaconLight != null)
        {
            statusBeaconLight.color = color;
            statusBeaconLight.intensity = baseBeaconLightIntensity * lightScale;
        }
    }

    private void UpdateAudio(float dt)
    {
        if (machineAudio == null || machineAudio.clip == null) return;

        bool active = IsActive;
        if (active && !machineAudio.isPlaying)
            machineAudio.Play();

        float targetVol = active ? runningVolume : 0f;
        float targetPitch = Mathf.Lerp(basePitch, maxPitch, Mathf.Clamp01(GetNormalizedAudioLoad()));

        machineAudio.volume = Mathf.MoveTowards(machineAudio.volume, targetVol, dt * 1.5f);
        machineAudio.pitch = Mathf.MoveTowards(machineAudio.pitch, targetPitch, dt * 1.0f);

        if (!active && machineAudio.volume <= 0.01f && machineAudio.isPlaying)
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
