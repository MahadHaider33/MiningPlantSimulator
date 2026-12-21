using System;
using UnityEngine;

public class CrusherNode : EquipmentNode
{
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

    public event Action<CrusherNode> OnChuteOverflow;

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
        HasOverflowed = false;
        ChuteLevelPct = baselineChutePct;
        MotorAmps = nominalAmps;
        MotorTempC = nominalTempC;
        VibrationMmS = 2.1f;
        base.InitializeRunning();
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

    protected override void UpdateSimulation(float dt)
    {
        bool feederFeeding = upstreamFeeder != null && upstreamFeeder.CurrentFeedRateTph > 1f;
        bool conveyorTaking = downstreamConveyor != null && downstreamConveyor.State == EquipmentState.Running;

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
