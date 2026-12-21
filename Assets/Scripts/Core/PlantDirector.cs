using System;
using System.Collections.Generic;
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
    public List<string> ActionLog;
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
    public bool JamWasCleared => jamWasCleared;
    public ScenarioPhase Phase { get; private set; } = ScenarioPhase.PreShift;
    public float ShiftElapsedSeconds { get; private set; }

    public event Action<ScenarioPhase> OnPhaseChanged;
    public event Action<string> OnAlertChanged;
    public event Action<ScenarioScorecard> OnScenarioEnded;

    private float faultStartTime = -1f;
    private float firstInspectAfterFaultTime = -1f;
    private bool jamWasCleared;
    private int interlockViolations;
    private int unsafeAttempts;
    private readonly List<string> actionLog = new List<string>();

    private void OnEnable()
    {
        SubscribeEquipment(feeder);
        SubscribeEquipment(crusher);
        SubscribeEquipment(conveyor);

        if (conveyor != null)
        {
            conveyor.OnUnsafeClearAttempt += HandleUnsafeClearAttempt;
            conveyor.OnJamCleared += HandleJamCleared;
        }
        if (crusher != null)
        {
            crusher.OnChuteOverflow += HandleChuteOverflow;
        }
    }

    private void OnDisable()
    {
        UnsubscribeEquipment(feeder);
        UnsubscribeEquipment(crusher);
        UnsubscribeEquipment(conveyor);

        if (conveyor != null)
        {
            conveyor.OnUnsafeClearAttempt -= HandleUnsafeClearAttempt;
            conveyor.OnJamCleared -= HandleJamCleared;
        }
        if (crusher != null)
        {
            crusher.OnChuteOverflow -= HandleChuteOverflow;
        }
    }

    private void Update()
    {
        if (Phase != ScenarioPhase.RunningNormal && Phase != ScenarioPhase.FaultActive)
            return;

        ShiftElapsedSeconds += Time.deltaTime;

        if (Phase == ScenarioPhase.RunningNormal && ShiftElapsedSeconds >= faultTriggerDelaySeconds)
            TriggerFaultNow();

        // Check recovery completion
        if (Phase == ScenarioPhase.FaultActive && jamWasCleared &&
            conveyor.State == EquipmentState.Running &&
            crusher.State == EquipmentState.Running &&
            feeder.State == EquipmentState.Running)
        {
            CompleteScenario(passed: true, headline: "PLANT RESTORED SAFELY");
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
        actionLog.Clear();

        // Initialize plant in steady running state (downstream -> upstream)
        conveyor?.InitializeRunning();
        crusher?.InitializeRunning();
        feeder?.InitializeRunning();

        Log("Shift started. All equipment operating normally.");
        SetPhase(ScenarioPhase.RunningNormal);
        OnAlertChanged?.Invoke("PLANT RUNNING");
    }

    public void TriggerFaultNow()
    {
        if (Phase != ScenarioPhase.RunningNormal) return;

        faultStartTime = ShiftElapsedSeconds;
        conveyor.TriggerJam("Ore Chute Blockage");
        SetPhase(ScenarioPhase.FaultActive);
        Log("FAULT: Conveyor jammed (Ore Chute Blockage).");
        OnAlertChanged?.Invoke("ALERT: CONVEYOR JAMMED");
    }

    public void NotifyEquipmentInspected(EquipmentNode node)
    {
        if (Phase == ScenarioPhase.FaultActive && firstInspectAfterFaultTime < 0f)
        {
            firstInspectAfterFaultTime = ShiftElapsedSeconds;
            Log($"Inspected {node.EquipmentName} ({firstInspectAfterFaultTime - faultStartTime:F1}s after alarm).");
        }
    }

    private void HandleStateChanged(EquipmentNode node, EquipmentState prev, EquipmentState next)
    {
        if (Phase == ScenarioPhase.PreShift) return;
        Log($"{node.EquipmentName}: {prev} -> {next}");
    }

    private void HandleInterlockBlocked(EquipmentNode node, string reason)
    {
        interlockViolations++;
        Log($"INTERLOCK BLOCKED on {node.EquipmentName}: {reason}");
    }

    private void HandleFaultReset(EquipmentNode node)
    {
        Log($"{node.EquipmentName} latched fault reset.");
    }

    private void HandleUnsafeClearAttempt(ConveyorNode node, string reason)
    {
        unsafeAttempts++;
        Log($"SAFETY WARNING: {reason}");
    }

    private void HandleJamCleared(ConveyorNode node)
    {
        jamWasCleared = true;
        Log("Conveyor jam cleared safely with Feeder and Crusher stopped.");
        OnAlertChanged?.Invoke("JAM CLEARED — RESET & RESTART");
    }

    private void HandleChuteOverflow(CrusherNode node)
    {
        if (Phase != ScenarioPhase.FaultActive) return;
        Log("CRITICAL: Crusher chute reached 100% overflow!");
        CompleteScenario(passed: false, headline: "SCENARIO FAILED — CRUSHER CHUTE OVERFLOW");
    }

    private void CompleteScenario(bool passed, string headline)
    {
        SetPhase(passed ? ScenarioPhase.Completed : ScenarioPhase.FailedOverflow);
        OnAlertChanged?.Invoke(headline);

        float detection = (faultStartTime >= 0f && firstInspectAfterFaultTime >= 0f)
            ? firstInspectAfterFaultTime - faultStartTime
            : -1f;

        ScenarioScorecard card = new ScenarioScorecard
        {
            Passed = passed,
            Headline = headline,
            DetectionSeconds = detection,
            IsolatedUpstreamInTime = !crusher.HasOverflowed,
            SafeClearance = unsafeAttempts == 0 && jamWasCleared,
            ProperRestartSequence = passed && interlockViolations == 0,
            InterlockViolations = interlockViolations,
            UnsafeAttempts = unsafeAttempts,
            ActionLog = new List<string>(actionLog)
        };

        OnScenarioEnded?.Invoke(card);
    }

    private void SubscribeEquipment(EquipmentNode node)
    {
        if (node == null) return;
        node.OnStateChanged += HandleStateChanged;
        node.OnInterlockBlocked += HandleInterlockBlocked;
        node.OnFaultReset += HandleFaultReset;
    }

    private void UnsubscribeEquipment(EquipmentNode node)
    {
        if (node == null) return;
        node.OnStateChanged -= HandleStateChanged;
        node.OnInterlockBlocked -= HandleInterlockBlocked;
        node.OnFaultReset -= HandleFaultReset;
    }

    private void SetPhase(ScenarioPhase next)
    {
        Phase = next;
        OnPhaseChanged?.Invoke(Phase);
    }

    private void Log(string entry)
    {
        actionLog.Add($"[{ShiftElapsedSeconds:000.0}s] {entry}");
    }
}