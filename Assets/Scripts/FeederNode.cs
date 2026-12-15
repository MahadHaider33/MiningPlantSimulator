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

    protected override void Awake()
    {
        equipmentType = EquipmentType.Feeder;
        if (string.IsNullOrEmpty(equipmentName)) equipmentName = "Apron Feeder FD-01";
        base.Awake();
    }

    public override void InitializeRunning()
    {
        CurrentFeedRateTph = nominalFeedRateTph;
        MotorAmps = nominalAmps;
        MotorTempC = nominalTempC;
        base.InitializeRunning();
    }

    protected override bool CanStart(out string reason)
    {
        if (downstreamCrusher == null || downstreamCrusher.State != EquipmentState.Running)
        {
            reason = "Downstream Primary Crusher CR-01 must be RUNNING first.";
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

        float targetAmps = State == EquipmentState.Running ? nominalAmps : 0f;
        MotorAmps = Mathf.MoveTowards(MotorAmps, targetAmps, dt * 25f);

        float targetTemp = State == EquipmentState.Running ? nominalTempC : 25f;
        MotorTempC = Mathf.MoveTowards(MotorTempC, targetTemp, dt * 1.5f);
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
            SecondaryLabel = "Hopper Status",
            SecondaryValue = State == EquipmentState.Running ? "FEEDING" : "ISOLATED",
            MotorAmps = MotorAmps,
            MotorTempC = MotorTempC,
            FaultReason = FaultReason,
            IsFaultLatched = IsFaultLatched
        };
    }
}