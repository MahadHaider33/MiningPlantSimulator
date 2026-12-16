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
        if (string.IsNullOrEmpty(equipmentName)) equipmentName = "Feeder";
        if (string.IsNullOrEmpty(equipmentDescription)) equipmentDescription = "Feeds raw rock into the Crusher.";
        if (string.IsNullOrEmpty(interlockRule)) interlockRule = "Requires Crusher running.";
        base.Awake();
    }

    public override void InitializeRunning()
    {
        CurrentFeedRateTph = nominalFeedRateTph;
        MotorAmps = nominalAmps;
        MotorTempC = nominalTempC;
        CurrentVibrationMmS = 1.6f;
        base.InitializeRunning();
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

        float targetAmps = State == EquipmentState.Running ? nominalAmps : 0f;
        MotorAmps = Mathf.MoveTowards(MotorAmps, targetAmps, dt * 25f);

        float targetTemp = State == EquipmentState.Running ? nominalTempC : 25f;
        MotorTempC = Mathf.MoveTowards(MotorTempC, targetTemp, dt * 1.5f);

        float targetVib = State switch
        {
            EquipmentState.Running  => Mathf.Lerp(0.4f, 1.6f, CurrentFeedRateTph / Mathf.Max(1f, nominalFeedRateTph)),
            EquipmentState.Starting => 0.9f,
            _                       => 0.0f
        };
        CurrentVibrationMmS = Mathf.MoveTowards(CurrentVibrationMmS, targetVib, dt * 3.0f);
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
            PrimaryLabel = "Feed Rate",
            PrimaryValue = $"{CurrentFeedRateTph:F0} t/h",
            SecondaryLabel = "Hopper",
            SecondaryValue = State == EquipmentState.Running ? "FEEDING" : "ISOLATED",
            MotorAmps = MotorAmps,
            MotorTempC = MotorTempC,
            VibrationMmS = CurrentVibrationMmS,
            FaultReason = FaultReason,
            ActiveFaultSummary = ActiveFaultSummary,
            IsFaultLatched = IsFaultLatched
        };
    }
}