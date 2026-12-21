using System;
using UnityEngine;

public enum ScenarioPhase { PreShift, RunningNormal, FaultActive, Completed, FailedOverflow }

public struct ScenarioScorecard
{
    public bool Passed;
    public string Headline;
    public float DetectionSeconds;
    public bool IsolatedUpstreamInTime;
    public bool SafeClearance;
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
    public ScenarioPhase Phase { get; private set; } = ScenarioPhase.PreShift;
    public float ShiftElapsedSeconds { get; private set; }

    public event Action<ScenarioScorecard> OnScenarioEnded;

    private float faultStartTime = -1f;
    private float firstInspectAfterFaultTime = -1f;
    private bool jamWasCleared;
    private int interlockViolations;
    private int unsafeAttempts;

    private void OnEnable()
    {
        if (feeder != null) feeder.OnInterlockBlocked += HandleInterlockBlocked;
        if (crusher != null)
        {
            crusher.OnInterlockBlocked += HandleInterlockBlocked;
            crusher.OnChuteOverflow += HandleChuteOverflow;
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
            TriggerFaultNow();

        if (Phase == ScenarioPhase.FaultActive && jamWasCleared &&
            conveyor != null && conveyor.State == EquipmentState.Running &&
            crusher != null && crusher.State == EquipmentState.Running &&
            feeder != null && feeder.State == EquipmentState.Running)
        {
            CompleteScenario(true, "Shift Complete: Plant Restored");
        }
    }

    public void StartShift()
    {
        ShiftElapsedSeconds = 0f;
        faultStartTime = -1f;
        firstInspectAfterFaultTime = -1f;
        jamWasCleared = false;
        interlockViolations = 0;
        unsafeAttempts = 0;

        conveyor?.InitializeRunning();
        crusher?.InitializeRunning();
        feeder?.InitializeRunning();

        Phase = ScenarioPhase.RunningNormal;
    }

    public void TriggerFaultNow()
    {
        if (Phase != ScenarioPhase.RunningNormal || conveyor == null) return;

        faultStartTime = ShiftElapsedSeconds;
        conveyor.TriggerJam("Ore Chute Blockage");
        Phase = ScenarioPhase.FaultActive;
    }

    public void NotifyEquipmentInspected(EquipmentNode node)
    {
        if (Phase == ScenarioPhase.FaultActive && firstInspectAfterFaultTime < 0f)
            firstInspectAfterFaultTime = ShiftElapsedSeconds;
    }

    private void HandleInterlockBlocked(EquipmentNode node, string reason)
    {
        interlockViolations++;
    }

    private void HandleUnsafeClearAttempt(ConveyorNode node, string reason)
    {
        unsafeAttempts++;
    }

    private void HandleJamCleared(ConveyorNode node)
    {
        jamWasCleared = true;
    }

    private void HandleChuteOverflow(CrusherNode node)
    {
        if (Phase != ScenarioPhase.FaultActive) return;
        CompleteScenario(false, "Shift Failed: Crusher Overflow");
    }

    private void CompleteScenario(bool passed, string headline)
    {
        Phase = passed ? ScenarioPhase.Completed : ScenarioPhase.FailedOverflow;

        float detection = (faultStartTime >= 0f && firstInspectAfterFaultTime >= 0f)
            ? firstInspectAfterFaultTime - faultStartTime
            : -1f;

        ScenarioScorecard card = new ScenarioScorecard
        {
            Passed = passed,
            Headline = headline,
            DetectionSeconds = detection,
            IsolatedUpstreamInTime = crusher == null || !crusher.HasOverflowed,
            SafeClearance = unsafeAttempts == 0 && jamWasCleared,
            ProperRestartSequence = passed && interlockViolations == 0,
            InterlockViolations = interlockViolations,
            UnsafeAttempts = unsafeAttempts
        };

        OnScenarioEnded?.Invoke(card);
    }
}
