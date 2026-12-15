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
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private TextMeshProUGUI alertBannerText;
    [SerializeField] private TextMeshProUGUI interactionPromptText;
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

    private EquipmentNode currentHMINode;
    private float toastTimer;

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
            director.OnAlertChanged += msg => { if (alertBannerText != null) alertBannerText.text = msg; };
            director.OnScenarioEnded += ShowDebrief;
        }

        hmiPanel?.SetActive(false);
        debriefPanel?.SetActive(false);
        startOverlayPanel?.SetActive(true);
        interactor?.SetGameplayInputEnabled(false);
    }

    private void Update()
    {
        if (director != null && timerText != null)
            timerText.text = $"SHIFT TIME: {director.ShiftElapsedSeconds:000.0}s";

        if (toastTimer > 0f)
        {
            toastTimer -= Time.deltaTime;
            if (toastTimer <= 0f && toastFeedbackText != null)
                toastFeedbackText.text = string.Empty;
        }

        UpdateInteractionPrompt();
        if (currentHMINode != null) RefreshHMITelemetry();
    }

    private void OnStartShiftClicked()
    {
        startOverlayPanel?.SetActive(false);
        debriefPanel?.SetActive(false);
        hmiPanel?.SetActive(false);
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

    public void ShowToast(string message, float duration = 4f)
    {
        if (toastFeedbackText == null) return;
        toastFeedbackText.text = message;
        toastTimer = duration;
    }

    private void UpdateInteractionPrompt()
    {
        if (interactionPromptText == null || interactor == null) return;

        if (interactor.IsInspecting || interactor.NearestEquipment == null)
        {
            interactionPromptText.text = string.Empty;
            return;
        }

        EquipmentNode target = interactor.NearestEquipment;
        string prompt = $"[E] Inspect {target.EquipmentName}";
        if (target is ConveyorNode conv && conv.IsJammed)
            prompt += "   |   [F] Clear Physical Blockage";

        interactionPromptText.text = prompt;
    }

    private void RefreshHMITelemetry()
    {
        EquipmentTelemetry t = currentHMINode.GetTelemetry();
        if (hmiTitleText != null) hmiTitleText.text = t.EquipmentName;
        if (hmiStateText != null) hmiStateText.text = $"STATE: {t.State}";

        if (hmiTelemetryText != null)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{t.PrimaryLabel}: {t.PrimaryValue}");
            sb.AppendLine($"{t.SecondaryLabel}: {t.SecondaryValue}");
            sb.AppendLine($"Motor Current: {t.MotorAmps:F1} A");
            sb.AppendLine($"Motor Temp: {t.MotorTempC:F1} °C");
            if (!string.IsNullOrEmpty(t.FaultReason))
                sb.AppendLine($"ACTIVE FAULT: {t.FaultReason}");
            hmiTelemetryText.text = sb.ToString();
        }
    }

    private void OnHMIStart()
    {
        if (currentHMINode == null) return;
        currentHMINode.RequestStart(out string feedback);
        if (hmiFeedbackText != null) hmiFeedbackText.text = feedback;
    }

    private void OnHMIStop()
    {
        if (currentHMINode == null) return;
        currentHMINode.RequestStop(out string feedback);
        if (hmiFeedbackText != null) hmiFeedbackText.text = feedback;
    }

    private void OnHMIResetFault()
    {
        if (currentHMINode == null) return;
        currentHMINode.RequestFaultReset(out string feedback);
        if (hmiFeedbackText != null) hmiFeedbackText.text = feedback;
    }

    private void ShowDebrief(ScenarioScorecard card)
    {
        interactor?.CloseInspection();
        interactor?.SetGameplayInputEnabled(false);

        if (debriefHeadlineText != null) debriefHeadlineText.text = card.Headline;

        if (debriefBodyText != null)
        {
            var sb = new StringBuilder();
            string detectStr = card.DetectionSeconds >= 0f ? $"{card.DetectionSeconds:F1}s" : "Not inspected";
            sb.AppendLine($"Detection Time: {detectStr}");
            sb.AppendLine($"Upstream Isolated Before Overflow: {(card.IsolatedUpstreamInTime ? "PASS" : "FAIL")}");
            sb.AppendLine($"Safe Jam Clearance: {(card.SafeClearance ? "PASS" : "FAIL")} (Unsafe attempts: {card.UnsafeAttempts})");
            sb.AppendLine($"Downstream-to-Upstream Restart: {(card.ProperRestartSequence ? "PASS" : "CHECK LOG")} (Interlock blocks: {card.InterlockViolations})");
            sb.AppendLine();
            sb.AppendLine("--- SHIFT EVENT LOG ---");
            int startIdx = Mathf.Max(0, card.ActionLog.Count - 8);
            for (int i = startIdx; i < card.ActionLog.Count; i++)
                sb.AppendLine(card.ActionLog[i]);

            debriefBodyText.text = sb.ToString();
        }

        debriefPanel?.SetActive(true);
    }
}