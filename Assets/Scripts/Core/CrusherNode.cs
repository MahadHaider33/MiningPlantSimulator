using System;
using UnityEngine;

public class CrusherNode : EquipmentNode
{
    public const float SafeResetTempC = 65f;

    [Header("Process Connections")]
    [SerializeField] private FeederNode upstreamFeeder;
    [SerializeField] private ConveyorNode downstreamConveyor;

    [Header("Operating Specs")]
    [SerializeField] private float baselineChutePct = 25f;
    [SerializeField] private float fillRatePctPerSec = 3.5f;
    [SerializeField] private float drainRatePctPerSec = 6.0f;
    [SerializeField] private float nominalAmps = 65f;
    [SerializeField] private float maxOverloadAmps = 115f;
    [SerializeField] private float nominalTempC = 58f;

    public float ChuteLevelPct { get; private set; } = 25f;
    public float VibrationMmS { get; private set; } = 2.1f;
    public bool HasOverflowed { get; private set; }
    public bool IsOverheated { get; private set; }

    public event Action<CrusherNode> OnChuteOverflow;
    public event Action<CrusherNode, string> OnPrematureResetAttempt;

    public void Connect(FeederNode feeder, ConveyorNode conveyor)
    {
        upstreamFeeder = feeder;
        downstreamConveyor = conveyor;
    }

    protected override void Awake()
    {
        equipmentType = EquipmentType.Crusher;
        if (string.IsNullOrEmpty(equipmentName)) equipmentName = "Crusher";
        base.Awake();
    }

    public override void InitializeRunning()
    {
        IsOverheated = false;
        HasOverflowed = false;
        ChuteLevelPct = baselineChutePct;
        MotorAmps = nominalAmps;
        MotorTempC = nominalTempC;
        VibrationMmS = 2.1f;
        base.InitializeRunning();
    }

    public override void ResetToStopped()
    {
        IsOverheated = false;
        HasOverflowed = false;
        ChuteLevelPct = baselineChutePct;
        VibrationMmS = 0.1f;
        base.ResetToStopped();
        MotorTempC = 28f;
    }

    public void TriggerOverheat()
    {
        if (IsOverheated) return;
        IsOverheated = true;
        MotorTempC = 98f;
        MotorAmps = 0f;
        TripFault("Motor Overheat");
    }

    protected override bool CanStart(out string reason)
    {
        if (downstreamConveyor == null || downstreamConveyor.State != EquipmentState.Running)
        {
            reason = "Conveyor must be running first.";
            return false;
        }
        return base.CanStart(out reason);
    }

    protected override bool CanResetFault(out string reason)
    {
        if (IsOverheated)
        {
            if (upstreamFeeder != null && upstreamFeeder.IsActive)
            {
                reason = "Stop Feeder before resetting Crusher.";
                OnPrematureResetAttempt?.Invoke(this, reason);
                return false;
            }

            if (MotorTempC > SafeResetTempC)
            {
                reason = "Crusher still too hot (wait until below 65 C).";
                OnPrematureResetAttempt?.Invoke(this, reason);
                return false;
            }
        }

        return base.CanResetFault(out reason);
    }

    protected override void OnFaultCleared()
    {
        IsOverheated = false;
    }

    protected override void UpdateSimulation(float dt)
    {
        bool feederActive = upstreamFeeder != null && upstreamFeeder.IsActive;
        bool feederFeeding = upstreamFeeder != null && upstreamFeeder.CurrentFeedRateTph > 1f;
        bool conveyorTaking = downstreamConveyor != null && downstreamConveyor.State == EquipmentState.Running;

        if (IsOverheated)
        {
            if (conveyorTaking && !feederActive)
                ChuteLevelPct = Mathf.Max(0f, ChuteLevelPct - drainRatePctPerSec * dt);

            if (feederActive)
                MotorTempC = Mathf.Max(95f, Mathf.MoveTowards(MotorTempC, 98f, dt * 2f));
            else if (conveyorTaking)
                MotorTempC = Mathf.MoveTowards(MotorTempC, 28f, dt * 7.5f);
            else
                MotorTempC = Mathf.MoveTowards(MotorTempC, 28f, dt * 1.2f);

            MotorAmps = Mathf.MoveTowards(MotorAmps, 0f, dt * 35f);
            VibrationMmS = Mathf.MoveTowards(VibrationMmS, 0.1f, dt * 4f);
            return;
        }

        if (feederFeeding && !conveyorTaking)
            ChuteLevelPct = Mathf.Min(100f, ChuteLevelPct + fillRatePctPerSec * dt);
        else if (conveyorTaking && !feederFeeding)
            ChuteLevelPct = Mathf.Max(0f, ChuteLevelPct - drainRatePctPerSec * dt);
        else if (conveyorTaking && feederFeeding)
            ChuteLevelPct = Mathf.MoveTowards(ChuteLevelPct, baselineChutePct, drainRatePctPerSec * dt);

        if (ChuteLevelPct >= 100f && !HasOverflowed)
        {
            HasOverflowed = true;
            TripFault("Chute Overflow / High-Amps Trip");
            OnChuteOverflow?.Invoke(this);
        }

        float overload = Mathf.InverseLerp(baselineChutePct, 100f, ChuteLevelPct);
        float targetAmps = State switch
        {
            EquipmentState.Running  => Mathf.Lerp(nominalAmps, maxOverloadAmps, overload),
            EquipmentState.Starting => nominalAmps * 1.15f,
            _                       => 0f
        };

        MotorAmps = Mathf.MoveTowards(MotorAmps, targetAmps, dt * 35f);
        VibrationMmS = Mathf.MoveTowards(VibrationMmS, State == EquipmentState.Running ? Mathf.Lerp(2.1f, 9.5f, overload) : 0.1f, dt * 4f);
        MotorTempC = Mathf.MoveTowards(MotorTempC, State == EquipmentState.Running ? Mathf.Lerp(nominalTempC, 92f, overload) : 28f, dt * 2f);
    }

    protected override float GetNormalizedAudioLoad()
    {
        if (State != EquipmentState.Running) return base.GetNormalizedAudioLoad();
        return Mathf.Lerp(0.35f, 1.0f, Mathf.InverseLerp(baselineChutePct, 100f, ChuteLevelPct));
    }

    public override EquipmentTelemetry GetTelemetry()
    {
        return new EquipmentTelemetry
        {
            EquipmentName = equipmentName,
            Type = equipmentType,
            State = State,
            PrimaryLabel = "Chute Level",
            PrimaryValue = $"{ChuteLevelPct:F0} %",
            SecondaryValue = ChuteLevelPct >= 85f ? "CRITICAL" : (ChuteLevelPct >= 60f ? "ELEVATED" : "NORMAL"),
            MotorAmps = MotorAmps,
            MotorTempC = MotorTempC,
            FaultReason = FaultReason
        };
    }
}
