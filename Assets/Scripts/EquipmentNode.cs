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
    public string SecondaryLabel;
    public string SecondaryValue;
    public float MotorAmps;
    public float MotorTempC;
    public string FaultReason;
    public bool IsFaultLatched;
}

public abstract class EquipmentNode : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] protected string equipmentName = "Machine";
    [SerializeField] protected EquipmentType equipmentType;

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
    private Material beaconMatInstance;

    protected virtual void Awake()
    {
        if (statusBeaconRenderer != null)
            beaconMatInstance = statusBeaconRenderer.material;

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
        Color c = State switch
        {
            EquipmentState.Starting => startingColor,
            EquipmentState.Running  => runningColor,
            EquipmentState.Faulted  => faultedColor,
            _                       => stoppedColor
        };

        if (beaconMatInstance != null)
        {
            beaconMatInstance.color = c;
            if (beaconMatInstance.HasProperty("_EmissionColor"))
                beaconMatInstance.SetColor("_EmissionColor", c * 1.5f);
        }

        if (statusBeaconLight != null)
            statusBeaconLight.color = c;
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