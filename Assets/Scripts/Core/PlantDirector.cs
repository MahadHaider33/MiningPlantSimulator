using System;
using UnityEngine;

public enum TrainingModule { ConveyorJam, CrusherOverheat }
public enum ScenarioPhase { PreShift, RunningNormal, FaultActive, Completed, FailedOverflow }

public struct ScenarioScorecard
{
    public TrainingModule Module;
    public bool Passed;
    public string Headline;
    public float DetectionSeconds;
    public bool IsolatedUpstreamInTime;
    public bool SafeClearance;
    public bool KeptConveyorRunning;
    public bool ProperRestartSequence;
    public int InterlockViolations;
    public int UnsafeAttempts;
}

public class PlantDirector : MonoBehaviour
{
    [Header("Plant Equipment")]
    [SerializeField] private FeederNode feeder;
    [SerializeField] private CrusherNode crusher;
    [SerializeField] private ConveyorNode conveyor;

    [Header("Scenario Timing")]
    [SerializeField] private float faultTriggerDelaySeconds = 15f;

    public FeederNode Feeder => feeder;
    public CrusherNode Crusher => crusher;
    public ConveyorNode Conveyor => conveyor;
    public TrainingModule ActiveModule { get; private set; } = TrainingModule.ConveyorJam;
    public ScenarioPhase Phase { get; private set; } = ScenarioPhase.PreShift;
    public float ShiftElapsedSeconds { get; private set; }

    public event Action<ScenarioScorecard> OnScenarioEnded;

    private float faultStartTime = -1f;
    private float firstInspectAfterFaultTime = -1f;
    private bool faultResolved;
    private bool keptConveyorRunning;
    private int interlockViolations;
    private int unsafeAttempts;

    private void OnEnable()
    {
        if (feeder != null) feeder.OnInterlockBlocked += HandleInterlockBlocked;
        if (crusher != null)
        {
            crusher.OnInterlockBlocked += HandleInterlockBlocked;
            crusher.OnChuteOverflow += HandleChuteOverflow;
            crusher.OnPrematureResetAttempt += HandlePrematureResetAttempt;
            crusher.OnFaultReset += HandleCrusherFaultReset;
        }
        if (conveyor != null)
        {
            conveyor.OnInterlockBlocked += HandleInterlockBlocked;
            conveyor.OnUnsafeClearAttempt += HandleUnsafeClearAttempt;
            conveyor.OnJamCleared += HandleJamCleared;
        }
    }

    private void OnDisable()
    {
        if (feeder != null) feeder.OnInterlockBlocked -= HandleInterlockBlocked;
        if (crusher != null)
        {
            crusher.OnInterlockBlocked -= HandleInterlockBlocked;
            crusher.OnChuteOverflow -= HandleChuteOverflow;
            crusher.OnPrematureResetAttempt -= HandlePrematureResetAttempt;
            crusher.OnFaultReset -= HandleCrusherFaultReset;
        }
        if (conveyor != null)
        {
            conveyor.OnInterlockBlocked -= HandleInterlockBlocked;
            conveyor.OnUnsafeClearAttempt -= HandleUnsafeClearAttempt;
            conveyor.OnJamCleared -= HandleJamCleared;
        }
    }

    private void Update()
    {
        if (Phase != ScenarioPhase.RunningNormal && Phase != ScenarioPhase.FaultActive)
            return;

        ShiftElapsedSeconds += Time.deltaTime;

        if (Phase == ScenarioPhase.RunningNormal && ShiftElapsedSeconds >= faultTriggerDelaySeconds)
            TriggerActiveFault();

        if (Phase == ScenarioPhase.FaultActive && ActiveModule == TrainingModule.CrusherOverheat &&
            crusher != null && crusher.IsOverheated &&
            conveyor != null && conveyor.State != EquipmentState.Running)
        {
            keptConveyorRunning = false;
        }

        if (Phase == ScenarioPhase.FaultActive && faultResolved &&
            conveyor != null && conveyor.State == EquipmentState.Running &&
            crusher != null && crusher.State == EquipmentState.Running &&
            feeder != null && feeder.State == EquipmentState.Running)
        {
            CompleteScenario(true, "Session Complete: Plant Restored");
        }
    }

    public void StartShift()
    {
        BeginSession(ActiveModule);
    }

    public void BeginSession(TrainingModule module)
    {
        ActiveModule = module;
        ResetSessionCounters();
        ResetAllMachines();

        conveyor?.InitializeRunning();
        crusher?.InitializeRunning();
        feeder?.InitializeRunning();

        Phase = ScenarioPhase.RunningNormal;
    }

    public void ReturnToSetup()
    {
        ResetSessionCounters();
        ResetAllMachines();
        Phase = ScenarioPhase.PreShift;
    }

    public void TriggerFaultNow()
    {
        TriggerActiveFault();
    }

    public void TriggerActiveFault()
    {
        if (Phase != ScenarioPhase.RunningNormal) return;

        faultStartTime = ShiftElapsedSeconds;
        if (ActiveModule == TrainingModule.ConveyorJam)
            conveyor?.TriggerJam("Ore Chute Blockage");
        else
            crusher?.TriggerOverheat();

        Phase = ScenarioPhase.FaultActive;
    }

    public void NotifyEquipmentInspected(EquipmentNode node)
    {
        if (Phase == ScenarioPhase.FaultActive && firstInspectAfterFaultTime < 0f)
            firstInspectAfterFaultTime = ShiftElapsedSeconds;
    }

    private void ResetSessionCounters()
    {
        ShiftElapsedSeconds = 0f;
        faultStartTime = -1f;
        firstInspectAfterFaultTime = -1f;
        faultResolved = false;
        keptConveyorRunning = true;
        interlockViolations = 0;
        unsafeAttempts = 0;
    }

    private void ResetAllMachines()
    {
        feeder?.ResetToStopped();
        crusher?.ResetToStopped();
        conveyor?.ResetToStopped();
    }

    private void HandleInterlockBlocked(EquipmentNode node, string reason)
    {
        if (ActiveModule == TrainingModule.CrusherOverheat &&
            node == crusher && crusher != null && crusher.IsOverheated &&
            reason.StartsWith("RESET BLOCKED:"))
        {
            return;
        }

        interlockViolations++;
    }

    private void HandleUnsafeClearAttempt(ConveyorNode node, string reason)
    {
        unsafeAttempts++;
    }

    private void HandlePrematureResetAttempt(CrusherNode node, string reason)
    {
        unsafeAttempts++;
    }

    private void HandleJamCleared(ConveyorNode node)
    {
        if (ActiveModule == TrainingModule.ConveyorJam)
            faultResolved = true;
    }

    private void HandleCrusherFaultReset(EquipmentNode node)
    {
        if (ActiveModule == TrainingModule.CrusherOverheat && Phase == ScenarioPhase.FaultActive)
            faultResolved = true;
    }

    private void HandleChuteOverflow(CrusherNode node)
    {
        if (Phase != ScenarioPhase.FaultActive) return;
        CompleteScenario(false, "Session Failed: Crusher Overflow");
    }

    private void CompleteScenario(bool passed, string headline)
    {
        Phase = passed ? ScenarioPhase.Completed : ScenarioPhase.FailedOverflow;

        float detection = (faultStartTime >= 0f && firstInspectAfterFaultTime >= 0f)
            ? firstInspectAfterFaultTime - faultStartTime
            : -1f;

        ScenarioScorecard card = new ScenarioScorecard
        {
            Module = ActiveModule,
            Passed = passed,
            Headline = headline,
            DetectionSeconds = detection,
            IsolatedUpstreamInTime = crusher == null || !crusher.HasOverflowed,
            SafeClearance = unsafeAttempts == 0 && faultResolved,
            KeptConveyorRunning = keptConveyorRunning,
            ProperRestartSequence = passed && interlockViolations == 0,
            InterlockViolations = interlockViolations,
            UnsafeAttempts = unsafeAttempts
        };

        OnScenarioEnded?.Invoke(card);
    }
}
