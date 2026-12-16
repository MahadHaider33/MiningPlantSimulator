using System;
using UnityEngine;

public class ConveyorNode : EquipmentNode
{
    [Header("Upstream Safety References")]
    [SerializeField] private FeederNode upstreamFeeder;
    [SerializeField] private CrusherNode upstreamCrusher;

    [Header("Operating Specs")]
    [SerializeField] private float nominalSpeedMs = 2.4f;
    [SerializeField] private float nominalThroughputTph = 130f;
    [SerializeField] private float nominalAmps = 32f;
    [SerializeField] private float nominalTempC = 52f;

    [Header("Visuals & Alarm (Optional)")]
    [SerializeField] private Renderer beltRenderer;
    [SerializeField] private float uvScrollMultiplier = 0.45f;
    [SerializeField] private Transform beltStart;
    [SerializeField] private Transform beltEnd;
    [SerializeField] private Transform[] oreChunks;
    [SerializeField] private GameObject jamVisual;
    [SerializeField] private AudioSource alarmAudio;

    public float BeltSpeedMs { get; private set; }
    public float ThroughputTph => State == EquipmentState.Running ? nominalThroughputTph : 0f;
    public bool IsJammed { get; private set; }
    public bool AreUpstreamMachinesStopped =>
        (upstreamFeeder == null || !upstreamFeeder.IsActive) &&
        (upstreamCrusher == null || !upstreamCrusher.IsActive);

    public event Action<ConveyorNode, string> OnUnsafeClearAttempt;
    public event Action<ConveyorNode> OnJamCleared;

    private float uvOffset;
    private float[] oreProgress;
    private Material beltMat;

    protected override void Awake()
    {
        equipmentType = EquipmentType.Conveyor;
        if (string.IsNullOrEmpty(equipmentName)) equipmentName = "Conveyor";
        if (string.IsNullOrEmpty(equipmentDescription)) equipmentDescription = "Moves crushed ore to the discharge bin.";
        if (string.IsNullOrEmpty(interlockRule)) interlockRule = "Stop Feeder & Crusher before clearing a jam.";
        base.Awake();

        if (beltRenderer != null)
            beltMat = beltRenderer.material;

        if (oreChunks != null && oreChunks.Length > 0)
        {
            oreProgress = new float[oreChunks.Length];
            for (int i = 0; i < oreChunks.Length; i++)
                oreProgress[i] = (float)i / oreChunks.Length;
        }

        if (jamVisual != null) jamVisual.SetActive(false);
        if (alarmAudio != null)
        {
            alarmAudio.spatialBlend = 1.0f;
            alarmAudio.loop = true;
            alarmAudio.Stop();
        }
    }

    public override void InitializeRunning()
    {
        IsJammed = false;
        if (jamVisual != null) jamVisual.SetActive(false);
        if (alarmAudio != null) alarmAudio.Stop();
        BeltSpeedMs = nominalSpeedMs;
        MotorAmps = nominalAmps;
        MotorTempC = nominalTempC;
        CurrentVibrationMmS = 1.8f;
        base.InitializeRunning();
    }

    public void TriggerJam(string reason = "Discharge Chute Blockage")
    {
        if (IsJammed) return;
        IsJammed = true;
        BeltSpeedMs = 0f;
        MotorAmps = 95f; // Brief deterministic spike visible before decay
        TripFault(reason, latch: true);

        if (jamVisual != null) jamVisual.SetActive(true);
        if (alarmAudio != null && !alarmAudio.isPlaying) alarmAudio.Play();
    }

    public bool TryClearJam(out string feedback)
    {
        if (!IsJammed)
        {
            feedback = "No physical blockage detected on conveyor.";
            return false;
        }

        // Safety interlock: refuse clearance while upstream equipment is active
        bool feederActive = upstreamFeeder != null && upstreamFeeder.IsActive;
        bool crusherActive = upstreamCrusher != null && upstreamCrusher.IsActive;

        if (feederActive || crusherActive)
        {
            feedback = "UNSAFE ACTION: Stop Feeder and Crusher before clearing the jam.";
            OnUnsafeClearAttempt?.Invoke(this, feedback);
            return false;
        }

        IsJammed = false;
        if (jamVisual != null) jamVisual.SetActive(false);
        if (alarmAudio != null) alarmAudio.Stop();

        OnJamCleared?.Invoke(this);
        feedback = "Jam cleared safely. Press [E] at Conveyor to reset fault and restart.";
        return true;
    }

    protected override bool CanStart(out string reason)
    {
        if (IsJammed)
        {
            reason = "Conveyor is physically jammed. Clear blockage first.";
            return false;
        }
        return base.CanStart(out reason);
    }

    protected override bool CanResetFault(out string reason)
    {
        if (IsJammed)
        {
            reason = "Cannot reset fault while conveyor blockage is still present.";
            return false;
        }
        return base.CanResetFault(out reason);
    }

    protected override void UpdateSimulation(float dt)
    {
        float targetSpeed = State switch
        {
            EquipmentState.Running  => nominalSpeedMs,
            EquipmentState.Starting => nominalSpeedMs * (startupTimer / Mathf.Max(0.1f, startupDuration)),
            _                       => 0f
        };

        BeltSpeedMs = Mathf.MoveTowards(BeltSpeedMs, targetSpeed, dt * 3.0f);

        float targetAmps = State switch
        {
            EquipmentState.Running  => nominalAmps,
            EquipmentState.Starting => nominalAmps * 1.25f, // Deterministic inrush
            _                       => 0f
        };
        MotorAmps = Mathf.MoveTowards(MotorAmps, targetAmps, dt * 40f);

        float targetTemp = State == EquipmentState.Running ? nominalTempC : 26f;
        MotorTempC = Mathf.MoveTowards(MotorTempC, targetTemp, dt * 1.5f);

        float targetVib = State switch
        {
            EquipmentState.Running  => Mathf.Lerp(0.4f, 1.8f, BeltSpeedMs / Mathf.Max(0.1f, nominalSpeedMs)),
            EquipmentState.Starting => 1.1f,
            EquipmentState.Faulted  => IsJammed ? 0.3f : 0.0f,
            _                       => 0.0f
        };
        CurrentVibrationMmS = Mathf.MoveTowards(CurrentVibrationMmS, targetVib, dt * 3.0f);

        UpdateBeltVisuals(dt);
    }

    private void UpdateBeltVisuals(float dt)
    {
        if (BeltSpeedMs <= 0.01f) return;

        if (beltMat != null)
        {
            uvOffset = (uvOffset + BeltSpeedMs * uvScrollMultiplier * dt) % 1f;
            Vector2 offset = new Vector2(0f, uvOffset);
            if (beltMat.HasProperty("_BaseMap")) beltMat.SetTextureOffset("_BaseMap", offset);
            else beltMat.mainTextureOffset = offset;
        }

        if (beltStart != null && beltEnd != null && oreChunks != null)
        {
            float length = Mathf.Max(0.5f, Vector3.Distance(beltStart.position, beltEnd.position));
            float deltaProgress = (BeltSpeedMs / length) * dt;

            for (int i = 0; i < oreChunks.Length; i++)
            {
                if (oreChunks[i] == null) continue;
                oreProgress[i] = (oreProgress[i] + deltaProgress) % 1f;
                oreChunks[i].position = Vector3.Lerp(beltStart.position, beltEnd.position, oreProgress[i]);
            }
        }
    }

    public override EquipmentTelemetry GetTelemetry()
    {
        return new EquipmentTelemetry
        {
            EquipmentName = equipmentName,
            EquipmentDescription = equipmentDescription,
            InterlockRule = interlockRule,
            Type = equipmentType,
            State = State,
            PrimaryLabel = "Belt Speed",
            PrimaryValue = $"{BeltSpeedMs:F1} m/s",
            SecondaryLabel = "Belt Sensor",
            SecondaryValue = IsJammed ? "JAMMED" : "CLEAR",
            MotorAmps = MotorAmps,
            MotorTempC = MotorTempC,
            VibrationMmS = CurrentVibrationMmS,
            FaultReason = FaultReason,
            ActiveFaultSummary = ActiveFaultSummary,
            IsFaultLatched = IsFaultLatched
        };
    }
}