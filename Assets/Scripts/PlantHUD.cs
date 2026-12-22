using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlantHUD : MonoBehaviour
{
    [Header("Core References")]
    [SerializeField] private PlantDirector director;
    [SerializeField] private PlayerInteractor interactor;

    [Header("Setup Screen")]
    [SerializeField] private GameObject startOverlayPanel;
    [SerializeField] private Button startShiftButton;
    [SerializeField] private Button module1Button;
    [SerializeField] private Button module2Button;
    [SerializeField] private TextMeshProUGUI moduleDescriptionText;

    [Header("Session Menu")]
    [SerializeField] private GameObject sessionMenuPanel;
    [SerializeField] private Button sessionResumeButton;
    [SerializeField] private Button sessionReturnToSetupButton;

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
    [SerializeField] private Button debriefReturnToSetupButton;

    public bool IsSessionMenuOpen { get; private set; }

    private static readonly Color HudDark = new Color(0f, 0f, 0f, 0.65f);
    private static readonly Color AlarmDark = new Color(0.45f, 0.08f, 0.08f, 0.80f);
    private static readonly Color AlarmPulse = new Color(0.68f, 0.12f, 0.12f, 0.86f);
    private static readonly Color ToastWarn = new Color(0.42f, 0.10f, 0.10f, 0.80f);
    private static readonly Color32 ModuleSelectedColor = new Color32(255, 255, 255, 255);
    private static readonly Color32 ModuleUnselectedColor = new Color32(160, 160, 160, 255);

    private const string White = "#F0F0F0";
    private const string Label = "#B5B5B5";
    private const string Muted = "#9A9A9A";
    private const string Green = "#78D88F";
    private const string Amber = "#F2C14E";
    private const string Red = "#F06464";

    private const string Module1Desc =
        "Scenario: An ore blockage jams the Conveyor and risks overflowing the Crusher.\n\n" +
        "To solve this problem:\n" +
        "1. Stop Feeder and Crusher.\n" +
        "2. Press [F] at the Conveyor to clear the jam.\n" +
        "3. Reset and restart Conveyor > Crusher > Feeder.";

    private const string Module2Desc =
        "Scenario: The Crusher motor overheats and trips offline.\n\n" +
        "To solve this problem:\n" +
        "1. Stop Feeder (leave Conveyor running).\n" +
        "2. Wait until Crusher cools below 65 C.\n" +
        "3. Reset and restart Crusher > Feeder.";

    private TrainingModule selectedModule = TrainingModule.ConveyorJam;
    private EquipmentNode currentNode;
    private float toastTimer;
    private bool showGuide = true;
    private readonly StringBuilder sb = new StringBuilder(256);

    private void Start()
    {
        startShiftButton?.onClick.AddListener(BeginSelectedSession);
        restartShiftButton?.onClick.AddListener(RestartActiveModule);
        module1Button?.onClick.AddListener(() => SelectModule(TrainingModule.ConveyorJam));
        module2Button?.onClick.AddListener(() => SelectModule(TrainingModule.CrusherOverheat));
        sessionResumeButton?.onClick.AddListener(ResumeSession);
        sessionReturnToSetupButton?.onClick.AddListener(ReturnToSetup);
        debriefReturnToSetupButton?.onClick.AddListener(ReturnToSetup);

        hmiStartButton?.onClick.AddListener(OnStartClicked);
        hmiStopButton?.onClick.AddListener(OnStopClicked);
        hmiResetFaultButton?.onClick.AddListener(OnResetClicked);
        hmiCloseButton?.onClick.AddListener(() => interactor?.CloseInspection());

        if (director != null)
            director.OnScenarioEnded += ShowDebrief;

        SelectModule(TrainingModule.ConveyorJam);
        ReturnToSetup();
    }

    private void OnDestroy()
    {
        Time.timeScale = 1f;
        if (director != null)
            director.OnScenarioEnded -= ShowDebrief;
    }

    private void Update()
    {
        if (!IsSessionMenuOpen && director != null &&
            (director.Phase == ScenarioPhase.RunningNormal || director.Phase == ScenarioPhase.FaultActive))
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
        UpdateProcedureBox();
        UpdatePrompt();
        if (currentNode != null) RefreshHMI();
    }

    public void ToggleSessionMenu()
    {
        if (IsSessionMenuOpen)
            ResumeSession();
        else
            OpenSessionMenu();
    }

    private void OpenSessionMenu()
    {
        IsSessionMenuOpen = true;
        Time.timeScale = 0f;
        sessionMenuPanel?.SetActive(true);
        interactor?.SetGameplayInputEnabled(false);
    }

    private void ResumeSession()
    {
        IsSessionMenuOpen = false;
        Time.timeScale = 1f;
        sessionMenuPanel?.SetActive(false);
        interactor?.SetGameplayInputEnabled(true);
    }

    private void SelectModule(TrainingModule module)
    {
        selectedModule = module;

        if (module1Button != null && module1Button.targetGraphic != null)
            module1Button.targetGraphic.color = module == TrainingModule.ConveyorJam ? ModuleSelectedColor : ModuleUnselectedColor;

        if (module2Button != null && module2Button.targetGraphic != null)
            module2Button.targetGraphic.color = module == TrainingModule.CrusherOverheat ? ModuleSelectedColor : ModuleUnselectedColor;

        if (moduleDescriptionText != null)
            moduleDescriptionText.text = module == TrainingModule.ConveyorJam ? Module1Desc : Module2Desc;
    }

    private void BeginSelectedSession()
    {
        StartSession(selectedModule);
    }

    private void RestartActiveModule()
    {
        TrainingModule module = director != null ? director.ActiveModule : selectedModule;
        StartSession(module);
    }

    private void StartSession(TrainingModule module)
    {
        IsSessionMenuOpen = false;
        Time.timeScale = 1f;
        currentNode = null;
        toastTimer = 0f;

        if (toastFeedbackText != null) toastFeedbackText.text = string.Empty;
        toastFeedbackContainer?.SetActive(false);
        interactionPromptContainer?.SetActive(false);
        startOverlayPanel?.SetActive(false);
        sessionMenuPanel?.SetActive(false);
        debriefPanel?.SetActive(false);
        hmiPanel?.SetActive(false);
        hudRoot?.SetActive(true);
        ApplyGuideVisibility();

        director?.BeginSession(module);
        interactor?.SetGameplayInputEnabled(true);
    }

    private void ReturnToSetup()
    {
        IsSessionMenuOpen = false;
        Time.timeScale = 1f;
        currentNode = null;
        toastTimer = 0f;

        if (toastFeedbackText != null) toastFeedbackText.text = string.Empty;
        interactor?.CloseInspection();
        interactor?.SetGameplayInputEnabled(false);
        director?.ReturnToSetup();

        hmiPanel?.SetActive(false);
        sessionMenuPanel?.SetActive(false);
        debriefPanel?.SetActive(false);
        hudRoot?.SetActive(false);
        interactionPromptContainer?.SetActive(false);
        toastFeedbackContainer?.SetActive(false);
        startOverlayPanel?.SetActive(true);
        SelectModule(selectedModule);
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
        bool overheated = director.Crusher != null && director.Crusher.IsOverheated;

        if (director.Phase == ScenarioPhase.FaultActive && (jammed || overheated))
        {
            alertBannerText.text = director.ActiveModule == TrainingModule.CrusherOverheat
                ? "ALARM: Crusher Overheat"
                : "ALARM: Conveyor Jammed";
            alertBannerText.color = Color.white;
            if (statusPillBackground != null)
                statusPillBackground.color = Color.Lerp(AlarmDark, AlarmPulse, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.5f));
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

    private void UpdateProcedureBox()
    {
        if (director == null || objectiveHeaderText == null || objectiveBodyText == null) return;

        FeederNode feeder = director.Feeder;
        CrusherNode crusher = director.Crusher;
        ConveyorNode conveyor = director.Conveyor;

        bool feederStopped = feeder == null || !feeder.IsActive;
        bool crusherStopped = crusher == null || !crusher.IsActive;
        bool conveyorRunning = conveyor != null && conveyor.State == EquipmentState.Running;
        bool crusherRunning = crusher != null && crusher.State == EquipmentState.Running;
        bool feederRunning = feeder != null && feeder.State == EquipmentState.Running;
        bool twoLines = false;

        if (director.Phase != ScenarioPhase.FaultActive)
        {
            objectiveHeaderText.text = "Monitor plant ([E] check machine)";
            objectiveBodyText.text = string.Empty;
        }
        else if (director.ActiveModule == TrainingModule.CrusherOverheat)
        {
            bool overheated = crusher != null && crusher.IsOverheated;
            if (overheated && !feederStopped)
            {
                objectiveHeaderText.text = $"<color={Red}>1/4 Stop Feeder</color>";
                objectiveBodyText.text = $"{Check(false)} Feeder";
                twoLines = true;
            }
            else if (overheated && crusher.MotorTempC > CrusherNode.SafeResetTempC)
            {
                objectiveHeaderText.text = $"<color={Amber}>2/4 Cool Crusher (keep Conveyor on)</color>";
                objectiveBodyText.text = conveyorRunning
                    ? $"Temp: {crusher.MotorTempC:F1} C (target < 65 C)"
                    : $"<color={Amber}>Temp: {crusher.MotorTempC:F1} C - Start Conveyor to cool faster</color>";
                twoLines = true;
            }
            else if (!crusherRunning)
            {
                objectiveHeaderText.text = $"<color={Amber}>3/4 Reset & start Crusher [E]</color>";
                if (!conveyorRunning)
                {
                    objectiveBodyText.text = $"<color={Amber}>Start Conveyor first [E]</color>";
                    twoLines = true;
                }
                else
                {
                    objectiveBodyText.text = string.Empty;
                }
            }
            else
            {
                objectiveHeaderText.text = "4/4 Start Feeder [E]";
                objectiveBodyText.text = string.Empty;
            }
        }
        else
        {
            bool jammed = conveyor != null && conveyor.IsJammed;
            if (jammed && (!feederStopped || !crusherStopped))
            {
                objectiveHeaderText.text = $"<color={Red}>1/4 Stop upstream</color>";
                objectiveBodyText.text = $"{Check(feederStopped)} Feeder   {Check(crusherStopped)} Crusher";
                twoLines = true;
            }
            else if (jammed)
            {
                objectiveHeaderText.text = $"<color={Amber}>2/4 Clear jam at Conveyor [F]</color>";
                objectiveBodyText.text = string.Empty;
            }
            else if (!conveyorRunning)
            {
                objectiveHeaderText.text = $"<color={Amber}>3/4 Reset & start Conveyor [E]</color>";
                objectiveBodyText.text = string.Empty;
            }
            else
            {
                objectiveHeaderText.text = "4/4 Restart in order";
                objectiveBodyText.text = $"{Check(crusherRunning)} Crusher   {Check(feederRunning)} Feeder";
                twoLines = true;
            }
        }

        objectiveBodyText.gameObject.SetActive(twoLines);
        if (objectivePanel != null && objectivePanel.TryGetComponent(out RectTransform rt))
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, twoLines ? 90f : 64f);
    }

    private void UpdatePrompt()
    {
        if (interactionPromptText == null || interactor == null) return;

        if (IsSessionMenuOpen || interactor.IsInspecting || interactor.NearestEquipment == null)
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
        string tempHex = t.MotorTempC >= 80f ? Red : (t.MotorTempC > CrusherNode.SafeResetTempC ? Amber : White);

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
            AddRow("Temp", $"{t.MotorTempC:F1} C", tempHex);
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
        IsSessionMenuOpen = false;
        Time.timeScale = 1f;
        sessionMenuPanel?.SetActive(false);
        interactor?.CloseInspection();
        interactor?.SetGameplayInputEnabled(false);
        hudRoot?.SetActive(false);

        if (debriefHeadlineText != null)
        {
            debriefHeadlineText.text = card.Headline;
            debriefHeadlineText.color = card.Passed ? new Color32(120, 216, 143, 255) : new Color32(240, 100, 100, 255);
        }

        if (debriefBodyText != null)
        {
            sb.Clear();
            string detect = card.DetectionSeconds >= 0f ? $"{card.DetectionSeconds:F1}s" : "Not inspected";
            sb.AppendLine($"<color={Label}>Detection Time:</color> {detect}");

            if (card.Module == TrainingModule.CrusherOverheat)
            {
                sb.AppendLine($"<color={Label}>Conveyor Kept Running for Cooling:</color> {PassFail(card.KeptConveyorRunning)}");
                sb.AppendLine($"<color={Label}>Safe Overheat Reset:</color> {PassFail(card.SafeClearance)} (Premature resets: {card.UnsafeAttempts})");
                sb.Append($"<color={Label}>Restart Order:</color> {PassFail(card.ProperRestartSequence)} (Interlock blocks: {card.InterlockViolations})");
            }
            else
            {
                sb.AppendLine($"<color={Label}>Upstream Stopped Before Overflow:</color> {PassFail(card.IsolatedUpstreamInTime)}");
                sb.AppendLine($"<color={Label}>Safe Jam Clearance:</color> {PassFail(card.SafeClearance)} (Unsafe attempts: {card.UnsafeAttempts})");
                sb.Append($"<color={Label}>Restart Order:</color> {PassFail(card.ProperRestartSequence)} (Interlock blocks: {card.InterlockViolations})");
            }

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
