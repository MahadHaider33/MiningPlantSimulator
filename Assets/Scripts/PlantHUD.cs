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

    [Header("HUD")]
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

    [Header("Debrief Panel")]
    [SerializeField] private GameObject debriefPanel;
    [SerializeField] private TextMeshProUGUI debriefHeadlineText;
    [SerializeField] private TextMeshProUGUI debriefBodyText;
    [SerializeField] private Button restartShiftButton;

    private static readonly Color HudDark = new Color(0f, 0f, 0f, 0.65f);
    private static readonly Color AlarmDark = new Color(0.45f, 0.08f, 0.08f, 0.80f);
    private static readonly Color AlarmPulse = new Color(0.68f, 0.12f, 0.12f, 0.86f);
    private static readonly Color ToastWarn = new Color(0.42f, 0.10f, 0.10f, 0.80f);

    private const string White = "#F0F0F0";
    private const string Label = "#B5B5B5";
    private const string Muted = "#9A9A9A";
    private const string Green = "#78D88F";
    private const string Amber = "#F2C14E";
    private const string Red = "#F06464";

    private EquipmentNode currentNode;
    private float toastTimer;
    private bool showGuide = true;
    private readonly StringBuilder sb = new StringBuilder(256);

    private void Start()
    {
        startShiftButton?.onClick.AddListener(StartShift);
        restartShiftButton?.onClick.AddListener(StartShift);
        hmiStartButton?.onClick.AddListener(OnStartClicked);
        hmiStopButton?.onClick.AddListener(OnStopClicked);
        hmiResetFaultButton?.onClick.AddListener(OnResetClicked);
        hmiCloseButton?.onClick.AddListener(() => interactor?.CloseInspection());

        if (director != null)
            director.OnScenarioEnded += ShowDebrief;

        hmiPanel?.SetActive(false);
        debriefPanel?.SetActive(false);
        hudRoot?.SetActive(false);
        interactionPromptContainer?.SetActive(false);
        toastFeedbackContainer?.SetActive(false);
        startOverlayPanel?.SetActive(true);
        interactor?.SetGameplayInputEnabled(false);
        ApplyGuideVisibility();
    }

    private void OnDestroy()
    {
        if (director != null)
            director.OnScenarioEnded -= ShowDebrief;
    }

    private void Update()
    {
        if (director != null && (director.Phase == ScenarioPhase.RunningNormal || director.Phase == ScenarioPhase.FaultActive))
        {
            if (Input.GetKeyDown(KeyCode.H))
            {
                showGuide = !showGuide;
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

        UpdateStatus();
        UpdateProcessFlow();
        UpdateTaskBox();
        UpdatePrompt();
        if (currentNode != null) RefreshHMI();
    }

    private void StartShift()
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
        currentNode = node;
        if (hmiFeedbackText != null) hmiFeedbackText.text = string.Empty;
        hmiPanel?.SetActive(true);
        RefreshHMI();
    }

    public void HideHMIPanel()
    {
        currentNode = null;
        hmiPanel?.SetActive(false);
    }

    public void ShowToast(string message, float duration = 4f, bool isWarning = false)
    {
        if (toastFeedbackText == null) return;
        toastFeedbackText.text = message;
        toastFeedbackText.color = isWarning ? new Color(1f, 0.88f, 0.88f, 1f) : new Color(0.94f, 0.94f, 0.94f, 1f);
        if (toastBackgroundImage != null)
            toastBackgroundImage.color = isWarning ? ToastWarn : HudDark;

        toastTimer = duration;
        toastFeedbackContainer?.SetActive(!string.IsNullOrEmpty(message));
    }

    private void ApplyGuideVisibility()
    {
        if (objectivePanel != null) objectivePanel.SetActive(showGuide);
        if (guideHiddenBadge != null) guideHiddenBadge.SetActive(!showGuide);
    }

    private void UpdateStatus()
    {
        if (director == null || alertBannerText == null) return;

        bool jammed = director.Conveyor != null && director.Conveyor.IsJammed;

        if (director.Phase == ScenarioPhase.FaultActive && jammed)
        {
            alertBannerText.text = "ALARM: Conveyor Jammed";
            alertBannerText.color = Color.white;
            if (statusPillBackground != null)
                statusPillBackground.color = Color.Lerp(AlarmDark, AlarmPulse, 0.5f + 0.5f * Mathf.Sin(Time.time * 5.5f));
            return;
        }

        if (statusPillBackground != null)
            statusPillBackground.color = director.Phase == ScenarioPhase.FailedOverflow ? AlarmPulse : HudDark;

        switch (director.Phase)
        {
            case ScenarioPhase.FaultActive:
                alertBannerText.text = "Status: Recovering";
                alertBannerText.color = new Color32(242, 193, 78, 255);
                break;
            case ScenarioPhase.RunningNormal:
                alertBannerText.text = "Status: Running";
                alertBannerText.color = new Color32(240, 240, 240, 255);
                break;
            case ScenarioPhase.Completed:
                alertBannerText.text = "Status: Plant Restored";
                alertBannerText.color = new Color32(120, 216, 143, 255);
                break;
            case ScenarioPhase.FailedOverflow:
                alertBannerText.text = "ALARM: Crusher Overflow";
                alertBannerText.color = Color.white;
                break;
            default:
                alertBannerText.text = "Status: Standby";
                alertBannerText.color = new Color32(200, 200, 200, 255);
                break;
        }
    }

    private void UpdateProcessFlow()
    {
        if (director == null || processFlowText == null) return;

        string f = FlowName(director.Feeder, "Feeder");
        string c = FlowName(director.Crusher, "Crusher");
        string v = FlowName(director.Conveyor, "Conveyor");
        processFlowText.text = $"{f}  <color={Muted}>></color>  {c}  <color={Muted}>></color>  {v}";
    }

    private void UpdateTaskBox()
    {
        if (director == null || objectiveHeaderText == null || objectiveBodyText == null) return;

        FeederNode feeder = director.Feeder;
        CrusherNode crusher = director.Crusher;
        ConveyorNode conveyor = director.Conveyor;

        bool feederStopped = feeder == null || !feeder.IsActive;
        bool crusherStopped = crusher == null || !crusher.IsActive;
        bool jammed = conveyor != null && conveyor.IsJammed;
        bool conveyorRunning = conveyor != null && conveyor.State == EquipmentState.Running;
        bool crusherRunning = crusher != null && crusher.State == EquipmentState.Running;
        bool feederRunning = feeder != null && feeder.State == EquipmentState.Running;
        bool twoLines = false;

        if (director.Phase == ScenarioPhase.FaultActive && jammed && (!feederStopped || !crusherStopped))
        {
            objectiveHeaderText.text = $"<color={Red}>1/4 Stop upstream</color>";
            objectiveBodyText.text = $"{Check(feederStopped)} Feeder   {Check(crusherStopped)} Crusher";
            twoLines = true;
        }
        else if (director.Phase == ScenarioPhase.FaultActive && jammed)
        {
            objectiveHeaderText.text = $"<color={Amber}>2/4 Clear jam at Conveyor [F]</color>";
            objectiveBodyText.text = string.Empty;
        }
        else if (director.Phase == ScenarioPhase.FaultActive && !conveyorRunning)
        {
            objectiveHeaderText.text = $"<color={Amber}>3/4 Reset & start Conveyor [E]</color>";
            objectiveBodyText.text = string.Empty;
        }
        else if (director.Phase == ScenarioPhase.FaultActive)
        {
            objectiveHeaderText.text = "4/4 Restart in order";
            objectiveBodyText.text = $"{Check(crusherRunning)} Crusher   {Check(feederRunning)} Feeder";
            twoLines = true;
        }
        else
        {
            objectiveHeaderText.text = "Monitor plant ([E] check, [J] test jam)";
            objectiveBodyText.text = string.Empty;
        }

        objectiveBodyText.gameObject.SetActive(twoLines);
        if (objectivePanel != null && objectivePanel.TryGetComponent(out RectTransform rt))
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, twoLines ? 72f : 44f);
    }

    private void UpdatePrompt()
    {
        if (interactionPromptText == null || interactor == null) return;

        if (interactor.IsInspecting || interactor.NearestEquipment == null)
        {
            interactionPromptText.text = string.Empty;
            interactionPromptContainer?.SetActive(false);
            return;
        }

        EquipmentNode target = interactor.NearestEquipment;
        string prompt = $"[E] Check {target.EquipmentName} (<color={StateHex(target.State)}>{StateLabel(target.State)}</color>)";

        if (target is ConveyorNode conv && conv.IsJammed)
        {
            prompt += conv.AreUpstreamMachinesStopped
                ? $"  |  <color={Green}>[F] Clear Jam</color>"
                : $"  |  <color={Red}>Stop Feeder & Crusher before clearing jam</color>";
        }

        interactionPromptText.text = prompt;
        interactionPromptContainer?.SetActive(true);
    }

    private void RefreshHMI()
    {
        EquipmentTelemetry t = currentNode.GetTelemetry();
        if (hmiTitleText != null) hmiTitleText.text = t.EquipmentName;
        if (hmiStateText != null) hmiStateText.text = $"State: <color={StateHex(t.State)}>{StateLabel(t.State)}</color>";
        if (hmiTelemetryText == null) return;

        sb.Clear();
        string primaryHex = currentNode is CrusherNode crusher
            ? (crusher.ChuteLevelPct >= 85f ? Red : (crusher.ChuteLevelPct >= 60f ? Amber : White))
            : (t.State == EquipmentState.Faulted ? Red : White);
        string ampsHex = AmpsHex(t.Type, t.MotorAmps);
        string tempHex = t.MotorTempC >= 80f ? Red : (t.MotorTempC >= 65f ? Amber : White);

        if (t.Type == EquipmentType.Conveyor)
        {
            bool jammed = (currentNode is ConveyorNode conv && conv.IsJammed) || t.SecondaryValue == "JAMMED";
            AddRow("Belt Speed", t.PrimaryValue, primaryHex);
            AddRow("Current", $"{t.MotorAmps:F1} A", ampsHex);
            AddRow("Belt", jammed ? "Jammed" : "Clear", jammed ? Red : White);
        }
        else
        {
            AddRow(t.PrimaryLabel, t.PrimaryValue, primaryHex);
            AddRow("Current", $"{t.MotorAmps:F1} A", ampsHex);
            AddRow("Temp", $"{t.MotorTempC:F1} °C", tempHex);
        }

        if (!string.IsNullOrEmpty(t.FaultReason))
            AddRow("Fault", t.FaultReason, Red);

        hmiTelemetryText.text = sb.ToString();
    }

    private void OnStartClicked()
    {
        if (currentNode == null) return;
        bool ok = currentNode.RequestStart(out string msg);
        SetFeedback(msg, ok);
    }

    private void OnStopClicked()
    {
        if (currentNode == null) return;
        bool ok = currentNode.RequestStop(out string msg);
        SetFeedback(msg, ok);
    }

    private void OnResetClicked()
    {
        if (currentNode == null) return;
        bool ok = currentNode.RequestFaultReset(out string msg);
        SetFeedback(msg, ok);
    }

    private void SetFeedback(string message, bool ok)
    {
        if (hmiFeedbackText == null) return;
        hmiFeedbackText.text = message;
        hmiFeedbackText.color = ok ? new Color32(230, 230, 230, 255) : new Color32(242, 193, 78, 255);
    }

    private void ShowDebrief(ScenarioScorecard card)
    {
        interactor?.CloseInspection();
        interactor?.SetGameplayInputEnabled(false);
        hudRoot?.SetActive(false);

        if (debriefHeadlineText != null)
        {
            debriefHeadlineText.text = card.Passed ? "Shift Complete: Plant Restored" : "Shift Failed: Crusher Overflow";
            debriefHeadlineText.color = card.Passed ? new Color32(120, 216, 143, 255) : new Color32(240, 100, 100, 255);
        }

        if (debriefBodyText != null)
        {
            sb.Clear();
            string detect = card.DetectionSeconds >= 0f ? $"{card.DetectionSeconds:F1}s" : "Not inspected";
            sb.AppendLine($"<color={Label}>Detection Time:</color> {detect}");
            sb.AppendLine($"<color={Label}>Upstream Stopped Before Overflow:</color> {PassFail(card.IsolatedUpstreamInTime)}");
            sb.AppendLine($"<color={Label}>Safe Jam Clearance:</color> {PassFail(card.SafeClearance)} (Unsafe attempts: {card.UnsafeAttempts})");
            sb.Append($"<color={Label}>Restart Order:</color> {PassFail(card.ProperRestartSequence)} (Interlock blocks: {card.InterlockViolations})");
            debriefBodyText.text = sb.ToString();
        }

        debriefPanel?.SetActive(true);
    }

    private void AddRow(string label, string value, string valueHex)
    {
        sb.Append("<mspace=0.56em><color=");
        sb.Append(Label);
        sb.Append('>');
        sb.Append((label + ":").PadRight(13));
        sb.Append("</color></mspace> <color=");
        sb.Append(valueHex);
        sb.Append('>');
        sb.Append(value);
        sb.AppendLine("</color>");
    }

    private static string FlowName(EquipmentNode node, string fallback)
    {
        string name = node != null ? node.EquipmentName : fallback;
        EquipmentState state = node != null ? node.State : EquipmentState.Stopped;
        return $"<color={StateHex(state)}>{name}</color>";
    }

    private static string Check(bool done) => done ? $"<color={Green}>[x]</color>" : $"<color={White}>[ ]</color>";
    private static string PassFail(bool ok) => ok ? $"<color={Green}>PASS</color>" : $"<color={Red}>FAIL</color>";

    private static string StateLabel(EquipmentState state) => state switch
    {
        EquipmentState.Running  => "Running",
        EquipmentState.Starting => "Starting",
        EquipmentState.Faulted  => "Fault",
        _                       => "Stopped"
    };

    private static string StateHex(EquipmentState state) => state switch
    {
        EquipmentState.Running  => Green,
        EquipmentState.Starting => Amber,
        EquipmentState.Faulted  => Red,
        _                       => Muted
    };

    private static string AmpsHex(EquipmentType type, float amps)
    {
        if (amps <= 0.5f) return Muted;
        return type switch
        {
            EquipmentType.Crusher  => amps >= 95f ? Red : (amps >= 78f ? Amber : White),
            EquipmentType.Conveyor => amps >= 65f ? Red : (amps >= 42f ? Amber : White),
            _                      => amps >= 30f ? Red : (amps >= 23f ? Amber : White)
        };
    }
}
