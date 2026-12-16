using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlantHUD : MonoBehaviour
{
    [Header("Core References")]
    [SerializeField] private PlantDirector director;
    [SerializeField] private PlayerInteractor interactor;

    [Header("Start Overlay")]
    [SerializeField] private GameObject startOverlayPanel;
    [SerializeField] private Button startShiftButton;

    [Header("HUD Bar & Prompts")]
    [SerializeField] private GameObject hudRoot;
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private TextMeshProUGUI alertBannerText;
    [SerializeField] private Image statusPillBackground;
    [SerializeField] private GameObject objectivePanel;
    [SerializeField] private TextMeshProUGUI objectiveHeaderText;
    [SerializeField] private TextMeshProUGUI objectiveBodyText;
    [SerializeField] private GameObject guideHiddenBadge;
    [SerializeField] private TextMeshProUGUI processFlowText;
    [SerializeField] private GameObject interactionPromptContainer;
    [SerializeField] private TextMeshProUGUI interactionPromptText;
    [SerializeField] private GameObject toastFeedbackContainer;
    [SerializeField] private Image toastBackgroundImage;
    [SerializeField] private TextMeshProUGUI toastFeedbackText;

    [Header("Local HMI Panel")]
    [SerializeField] private GameObject hmiPanel;
    [SerializeField] private TextMeshProUGUI hmiTitleText;
    [SerializeField] private TextMeshProUGUI hmiStateText;
    [SerializeField] private TextMeshProUGUI hmiTelemetryText;
    [SerializeField] private TextMeshProUGUI hmiFeedbackText;
    [SerializeField] private Button hmiStartButton;
    [SerializeField] private Button hmiStopButton;
    [SerializeField] private Button hmiResetFaultButton;
    [SerializeField] private Button hmiCloseButton;

    [Header("Debrief Scorecard Panel")]
    [SerializeField] private GameObject debriefPanel;
    [SerializeField] private TextMeshProUGUI debriefHeadlineText;
    [SerializeField] private TextMeshProUGUI debriefBodyText;
    [SerializeField] private Button restartShiftButton;

    private static readonly Color ColorHudDark = new Color(0f, 0f, 0f, 0.65f);
    private static readonly Color ColorAlarmDark = new Color(0.45f, 0.08f, 0.08f, 0.80f);
    private static readonly Color ColorAlarmPulse = new Color(0.68f, 0.12f, 0.12f, 0.86f);
    private static readonly Color ColorToastWarn = new Color(0.42f, 0.10f, 0.10f, 0.80f);

    private const string HexWhite = "#F0F0F0";
    private const string HexLabel = "#B5B5B5";
    private const string HexMuted = "#9A9A9A";
    private const string HexGreen = "#78D88F";
    private const string HexAmber = "#F2C14E";
    private const string HexRed = "#F06464";

    private EquipmentNode currentHMINode;
    private float toastTimer;
    private bool isGuideVisible = true;
    private readonly StringBuilder sb = new StringBuilder(512);

    private void Start()
    {
        startShiftButton?.onClick.AddListener(OnStartShiftClicked);
        restartShiftButton?.onClick.AddListener(OnStartShiftClicked);

        hmiStartButton?.onClick.AddListener(OnHMIStart);
        hmiStopButton?.onClick.AddListener(OnHMIStop);
        hmiResetFaultButton?.onClick.AddListener(OnHMIResetFault);
        hmiCloseButton?.onClick.AddListener(() => interactor?.CloseInspection());

        if (director != null)
        {
            director.OnAlertChanged += msg => { if (alertBannerText != null && statusPillBackground == null) alertBannerText.text = msg; };
            director.OnScenarioEnded += ShowDebrief;
        }

        hmiPanel?.SetActive(false);
        debriefPanel?.SetActive(false);
        hudRoot?.SetActive(false);
        interactionPromptContainer?.SetActive(false);
        toastFeedbackContainer?.SetActive(false);
        startOverlayPanel?.SetActive(true);
        interactor?.SetGameplayInputEnabled(false);
        ApplyGuideVisibility();
    }

    private void Update()
    {
        if (director != null && (director.Phase == ScenarioPhase.RunningNormal || director.Phase == ScenarioPhase.FaultActive))
        {
            if (Input.GetKeyDown(KeyCode.H))
            {
                isGuideVisible = !isGuideVisible;
                ApplyGuideVisibility();
            }
        }

        if (director != null && timerText != null)
            timerText.text = $"Time: {director.ShiftElapsedSeconds:000.0}s";

        if (toastTimer > 0f)
        {
            toastTimer -= Time.deltaTime;
            if (toastTimer <= 0f)
            {
                if (toastFeedbackText != null) toastFeedbackText.text = string.Empty;
                toastFeedbackContainer?.SetActive(false);
            }
        }

        UpdateStatusPill();
        UpdateProcessFlowStrip();
        UpdateObjectiveCard();
        UpdateInteractionPrompt();
        if (currentHMINode != null) RefreshHMITelemetry();
    }

    private void OnStartShiftClicked()
    {
        startOverlayPanel?.SetActive(false);
        debriefPanel?.SetActive(false);
        hmiPanel?.SetActive(false);
        toastTimer = 0f;
        if (toastFeedbackText != null) toastFeedbackText.text = string.Empty;
        toastFeedbackContainer?.SetActive(false);
        hudRoot?.SetActive(true);
        ApplyGuideVisibility();

        director?.StartShift();
        interactor?.SetGameplayInputEnabled(true);
    }

    public void ShowHMIPanel(EquipmentNode node)
    {
        currentHMINode = node;
        if (hmiFeedbackText != null) hmiFeedbackText.text = string.Empty;
        hmiPanel?.SetActive(true);
        RefreshHMITelemetry();
    }

    public void HideHMIPanel()
    {
        currentHMINode = null;
        hmiPanel?.SetActive(false);
    }

    public void ShowToast(string message, float duration = 4f, bool isWarning = false)
    {
        if (toastFeedbackText == null) return;
        toastFeedbackText.text = message;
        toastFeedbackText.color = isWarning ? new Color(1f, 0.88f, 0.88f, 1f) : new Color(0.94f, 0.94f, 0.94f, 1f);
        if (toastBackgroundImage != null)
            toastBackgroundImage.color = isWarning ? ColorToastWarn : ColorHudDark;

        toastTimer = duration;
        toastFeedbackContainer?.SetActive(!string.IsNullOrEmpty(message));
    }

    private void ApplyGuideVisibility()
    {
        if (objectivePanel != null) objectivePanel.SetActive(isGuideVisible);
        if (guideHiddenBadge != null) guideHiddenBadge.SetActive(!isGuideVisible);
    }

    private void UpdateStatusPill()
    {
        if (director == null || alertBannerText == null) return;

        ConveyorNode conv = director.Conveyor;
        bool jammed = conv != null && conv.IsJammed;

        if (director.Phase == ScenarioPhase.FaultActive && jammed)
        {
            alertBannerText.text = "ALARM: Conveyor Jammed";
            alertBannerText.color = Color.white;
            if (statusPillBackground != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5.5f);
                statusPillBackground.color = Color.Lerp(ColorAlarmDark, ColorAlarmPulse, pulse);
            }
        }
        else if (director.Phase == ScenarioPhase.FaultActive)
        {
            alertBannerText.text = "Status: Recovering";
            alertBannerText.color = new Color32(242, 193, 78, 255);
            if (statusPillBackground != null) statusPillBackground.color = ColorHudDark;
        }
        else if (director.Phase == ScenarioPhase.RunningNormal)
        {
            alertBannerText.text = "Status: Running";
            alertBannerText.color = new Color32(240, 240, 240, 255);
            if (statusPillBackground != null) statusPillBackground.color = ColorHudDark;
        }
        else if (director.Phase == ScenarioPhase.Completed)
        {
            alertBannerText.text = "Status: Plant Restored";
            alertBannerText.color = new Color32(120, 216, 143, 255);
            if (statusPillBackground != null) statusPillBackground.color = ColorHudDark;
        }
        else if (director.Phase == ScenarioPhase.FailedOverflow)
        {
            alertBannerText.text = "ALARM: Crusher Overflow";
            alertBannerText.color = Color.white;
            if (statusPillBackground != null) statusPillBackground.color = ColorAlarmPulse;
        }
        else
        {
            alertBannerText.text = "Status: Standby";
            alertBannerText.color = new Color32(200, 200, 200, 255);
            if (statusPillBackground != null) statusPillBackground.color = ColorHudDark;
        }
    }

    private void UpdateProcessFlowStrip()
    {
        if (director == null || processFlowText == null) return;

        string feederChunk = FormatFlowNode(director.Feeder, "Feeder");
        string crusherChunk = FormatFlowNode(director.Crusher, "Crusher");
        string conveyorChunk = FormatFlowNode(director.Conveyor, "Conveyor");

        processFlowText.text = $"{feederChunk}  <color={HexMuted}>></color>  {crusherChunk}  <color={HexMuted}>></color>  {conveyorChunk}";
    }

    private void UpdateObjectiveCard()
    {
        if (director == null || objectiveHeaderText == null || objectiveBodyText == null) return;

        FeederNode feeder = director.Feeder;
        CrusherNode crusher = director.Crusher;
        ConveyorNode conveyor = director.Conveyor;

        bool feederStopped = feeder == null || !feeder.IsActive;
        bool crusherStopped = crusher == null || !crusher.IsActive;
        bool conveyorJammed = conveyor != null && conveyor.IsJammed;
        bool conveyorRunning = conveyor != null && conveyor.State == EquipmentState.Running;
        bool crusherRunning = crusher != null && crusher.State == EquipmentState.Running;
        bool feederRunning = feeder != null && feeder.State == EquipmentState.Running;

        bool hasSecondLine = false;

        if (director.Phase == ScenarioPhase.FaultActive && conveyorJammed && (!feederStopped || !crusherStopped))
        {
            objectiveHeaderText.text = $"<color={HexRed}>1/4 Stop upstream</color>";
            objectiveBodyText.text = $"{FormatCheck(feederStopped)} Feeder   {FormatCheck(crusherStopped)} Crusher";
            hasSecondLine = true;
        }
        else if (director.Phase == ScenarioPhase.FaultActive && conveyorJammed)
        {
            objectiveHeaderText.text = $"<color={HexAmber}>2/4 Clear jam at Conveyor [F]</color>";
            objectiveBodyText.text = string.Empty;
        }
        else if (director.Phase == ScenarioPhase.FaultActive && !conveyorRunning)
        {
            objectiveHeaderText.text = $"<color={HexAmber}>3/4 Reset & start Conveyor [E]</color>";
            objectiveBodyText.text = string.Empty;
        }
        else if (director.Phase == ScenarioPhase.FaultActive)
        {
            objectiveHeaderText.text = "4/4 Restart in order";
            objectiveBodyText.text = $"{FormatCheck(crusherRunning)} Crusher   {FormatCheck(feederRunning)} Feeder";
            hasSecondLine = true;
        }
        else
        {
            objectiveHeaderText.text = "Monitor plant ([E] check, [J] test jam)";
            objectiveBodyText.text = string.Empty;
        }

        objectiveBodyText.gameObject.SetActive(hasSecondLine);
        if (objectivePanel != null && objectivePanel.TryGetComponent(out RectTransform objRt))
            objRt.sizeDelta = new Vector2(objRt.sizeDelta.x, hasSecondLine ? 72f : 44f);
    }

    private void UpdateInteractionPrompt()
    {
        if (interactionPromptText == null || interactor == null) return;

        if (interactor.IsInspecting || interactor.NearestEquipment == null)
        {
            interactionPromptText.text = string.Empty;
            interactionPromptContainer?.SetActive(false);
            return;
        }

        EquipmentNode target = interactor.NearestEquipment;
        string stateLabel = FormatStateLabel(target.State);
        string stateHex = GetStateHex(target.State);

        string prompt = $"[E] Check {target.EquipmentName} (<color={stateHex}>{stateLabel}</color>)";
        if (target is ConveyorNode conv && conv.IsJammed)
        {
            if (conv.AreUpstreamMachinesStopped)
                prompt += $"  |  <color={HexGreen}>[F] Clear Jam</color>";
            else
                prompt += $"  |  <color={HexRed}>Stop Feeder & Crusher before clearing jam</color>";
        }

        interactionPromptText.text = prompt;
        interactionPromptContainer?.SetActive(true);
    }

    private void RefreshHMITelemetry()
    {
        EquipmentTelemetry t = currentHMINode.GetTelemetry();
        if (hmiTitleText != null) hmiTitleText.text = t.EquipmentName;

        string stateLabel = FormatStateLabel(t.State);
        string stateHex = GetStateHex(t.State);
        if (hmiStateText != null)
            hmiStateText.text = $"State: <color={stateHex}>{stateLabel}</color>";

        if (hmiTelemetryText != null)
        {
            sb.Clear();

            string primaryHex = GetPrimaryMetricHex(currentHMINode, t);
            string ampsHex = GetAmpsHex(t.Type, t.MotorAmps);
            string tempHex = t.MotorTempC >= 80f ? HexRed : (t.MotorTempC >= 65f ? HexAmber : HexWhite);

            if (t.Type == EquipmentType.Conveyor)
            {
                bool isJammed = (currentHMINode is ConveyorNode conv && conv.IsJammed) || t.SecondaryValue == "JAMMED";
                AppendTelemetryRow(sb, "Belt Speed", t.PrimaryValue, primaryHex);
                AppendTelemetryRow(sb, "Current", $"{t.MotorAmps:F1} A", ampsHex);
                AppendTelemetryRow(sb, "Belt", isJammed ? "Jammed" : "Clear", isJammed ? HexRed : HexWhite);
            }
            else
            {
                AppendTelemetryRow(sb, t.PrimaryLabel, t.PrimaryValue, primaryHex);
                AppendTelemetryRow(sb, "Current", $"{t.MotorAmps:F1} A", ampsHex);
                AppendTelemetryRow(sb, "Temp", $"{t.MotorTempC:F1} °C", tempHex);
            }

            if (!string.IsNullOrEmpty(t.FaultReason))
                AppendTelemetryRow(sb, "Fault", t.FaultReason, HexRed);

            hmiTelemetryText.text = sb.ToString();
        }
    }

    private void OnHMIStart()
    {
        if (currentHMINode == null) return;
        bool ok = currentHMINode.RequestStart(out string feedback);
        SetHmiFeedback(feedback, ok);
    }

    private void OnHMIStop()
    {
        if (currentHMINode == null) return;
        bool ok = currentHMINode.RequestStop(out string feedback);
        SetHmiFeedback(feedback, ok);
    }

    private void OnHMIResetFault()
    {
        if (currentHMINode == null) return;
        bool ok = currentHMINode.RequestFaultReset(out string feedback);
        SetHmiFeedback(feedback, ok);
    }

    private void SetHmiFeedback(string feedback, bool success)
    {
        if (hmiFeedbackText == null) return;
        hmiFeedbackText.text = feedback;
        hmiFeedbackText.color = success ? new Color32(230, 230, 230, 255) : new Color32(242, 193, 78, 255);
    }

    private void ShowDebrief(ScenarioScorecard card)
    {
        interactor?.CloseInspection();
        interactor?.SetGameplayInputEnabled(false);
        hudRoot?.SetActive(false);

        if (debriefHeadlineText != null)
        {
            string cleanHeadline = card.Passed ? "Shift Complete: Plant Restored" : "Shift Failed: Crusher Overflow";
            debriefHeadlineText.text = cleanHeadline;
            debriefHeadlineText.color = card.Passed ? new Color32(120, 216, 143, 255) : new Color32(240, 100, 100, 255);
        }

        if (debriefBodyText != null)
        {
            sb.Clear();
            string detectStr = card.DetectionSeconds >= 0f ? $"{card.DetectionSeconds:F1}s" : "Not inspected";
            sb.AppendLine($"<color={HexLabel}>Detection Time:</color> {detectStr}");
            sb.AppendLine($"<color={HexLabel}>Upstream Stopped Before Overflow:</color> {PassFailTag(card.IsolatedUpstreamInTime)}");
            sb.AppendLine($"<color={HexLabel}>Safe Jam Clearance:</color> {PassFailTag(card.SafeClearance)} (Unsafe attempts: {card.UnsafeAttempts})");
            sb.Append($"<color={HexLabel}>Restart Order:</color> {PassFailTag(card.ProperRestartSequence)} (Interlock blocks: {card.InterlockViolations})");

            debriefBodyText.text = sb.ToString();
        }

        debriefPanel?.SetActive(true);
    }

    private static void AppendTelemetryRow(StringBuilder builder, string label, string value, string valueHex)
    {
        string paddedLabel = (label + ":").PadRight(13);
        builder.Append("<mspace=0.56em><color=");
        builder.Append(HexLabel);
        builder.Append('>');
        builder.Append(paddedLabel);
        builder.Append("</color></mspace> <color=");
        builder.Append(valueHex);
        builder.Append('>');
        builder.Append(value);
        builder.AppendLine("</color>");
    }

    private static string FormatFlowNode(EquipmentNode node, string fallbackName)
    {
        string name = node != null ? node.EquipmentName : fallbackName;
        EquipmentState state = node != null ? node.State : EquipmentState.Stopped;
        string hex = GetStateHex(state);
        return $"<color={hex}>{name}</color>";
    }

    private static string FormatCheck(bool done)
    {
        return done ? $"<color={HexGreen}>[x]</color>" : $"<color={HexWhite}>[ ]</color>";
    }

    private static string PassFailTag(bool passed)
    {
        return passed ? $"<color={HexGreen}>PASS</color>" : $"<color={HexRed}>FAIL</color>";
    }

    private static string FormatStateLabel(EquipmentState state)
    {
        return state switch
        {
            EquipmentState.Running  => "Running",
            EquipmentState.Starting => "Starting",
            EquipmentState.Faulted  => "Fault",
            _                       => "Stopped"
        };
    }

    private static string GetStateHex(EquipmentState state)
    {
        return state switch
        {
            EquipmentState.Running  => HexGreen,
            EquipmentState.Starting => HexAmber,
            EquipmentState.Faulted  => HexRed,
            _                       => HexMuted
        };
    }

    private static string GetPrimaryMetricHex(EquipmentNode node, EquipmentTelemetry t)
    {
        if (node is CrusherNode crusher)
            return crusher.ChuteLevelPct >= 85f ? HexRed : (crusher.ChuteLevelPct >= 60f ? HexAmber : HexWhite);

        return t.State == EquipmentState.Faulted ? HexRed : HexWhite;
    }

    private static string GetAmpsHex(EquipmentType type, float amps)
    {
        if (amps <= 0.5f) return HexMuted;
        return type switch
        {
            EquipmentType.Crusher  => amps >= 95f ? HexRed : (amps >= 78f ? HexAmber : HexWhite),
            EquipmentType.Conveyor => amps >= 65f ? HexRed : (amps >= 42f ? HexAmber : HexWhite),
            _                      => amps >= 30f ? HexRed : (amps >= 23f ? HexAmber : HexWhite)
        };
    }
}
