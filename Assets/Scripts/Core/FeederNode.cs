using UnityEngine;

public class FeederNode : EquipmentNode
{
    [Header("Process Connection")]
    [SerializeField] private CrusherNode downstreamCrusher;

    [Header("Operating Specs")]
    [SerializeField] private float nominalFeedRateTph = 120f;
    [SerializeField] private float nominalAmps = 18f;
    [SerializeField] private float nominalTempC = 45f;

    public float CurrentFeedRateTph { get; private set; }

    public void Connect(CrusherNode crusher)
    {
        downstreamCrusher = crusher;
    }

    protected override void Awake()
    {
        equipmentType = EquipmentType.Feeder;
        if (string.IsNullOrEmpty(equipmentName)) equipmentName = "Feeder";
        base.Awake();
    }

    public override void InitializeRunning()
    {
        CurrentFeedRateTph = nominalFeedRateTph;
        MotorAmps = nominalAmps;
        MotorTempC = nominalTempC;
        base.InitializeRunning();
    }

    public override void ResetToStopped()
    {
        CurrentFeedRateTph = 0f;
        base.ResetToStopped();
    }

    protected override bool CanStart(out string reason)
    {
        if (downstreamCrusher == null || downstreamCrusher.State != EquipmentState.Running)
        {
            reason = "Crusher must be running first.";
            return false;
        }
        return base.CanStart(out reason);
    }

    protected override void UpdateSimulation(float dt)
    {
        float targetRate = State switch
        {
            EquipmentState.Running  => nominalFeedRateTph,
            EquipmentState.Starting => nominalFeedRateTph * (startupTimer / Mathf.Max(0.1f, startupDuration)),
            _                       => 0f
        };
        CurrentFeedRateTph = Mathf.MoveTowards(CurrentFeedRateTph, targetRate, dt * 80f);
        MotorAmps = Mathf.MoveTowards(MotorAmps, State == EquipmentState.Running ? nominalAmps : 0f, dt * 25f);
        MotorTempC = Mathf.MoveTowards(MotorTempC, State == EquipmentState.Running ? nominalTempC : 25f, dt * 1.5f);
    }

    public override EquipmentTelemetry GetTelemetry()
    {
        return new EquipmentTelemetry
        {
            EquipmentName = equipmentName,
            Type = equipmentType,
            State = State,
            PrimaryLabel = "Feed Rate",
            PrimaryValue = $"{CurrentFeedRateTph:F0} t/h",
            SecondaryValue = State == EquipmentState.Running ? "FEEDING" : "ISOLATED",
            MotorAmps = MotorAmps,
            MotorTempC = MotorTempC,
            FaultReason = FaultReason
        };
    }
}
