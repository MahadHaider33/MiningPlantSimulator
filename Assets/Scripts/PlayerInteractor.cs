using UnityEngine;

public class PlayerInteractor : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlantDirector plantDirector;
    [SerializeField] private PlantHUD plantHUD;
    [SerializeField] private MonoBehaviour playerMovementScript;

    [Header("Interaction Settings")]
    [SerializeField] private float interactRadius = 3.2f;
    [SerializeField] private LayerMask equipmentLayer = ~0;

    public EquipmentNode NearestEquipment { get; private set; }
    public EquipmentNode InspectedEquipment { get; private set; }
    public bool IsInspecting => InspectedEquipment != null;

    private bool gameplayInputEnabled;

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (IsInspecting)
            {
                CloseInspection();
                return;
            }

            bool activeSession = plantDirector != null &&
                (plantDirector.Phase == ScenarioPhase.RunningNormal || plantDirector.Phase == ScenarioPhase.FaultActive);
            if (plantHUD != null && (plantHUD.IsSessionMenuOpen || activeSession))
            {
                plantHUD.ToggleSessionMenu();
                return;
            }
        }

        if (Input.GetKeyDown(KeyCode.J) && plantDirector != null && (plantHUD == null || !plantHUD.IsSessionMenuOpen))
            plantDirector.TriggerActiveFault();

        if (!gameplayInputEnabled) return;

        if (IsInspecting)
        {
            if (Input.GetKeyDown(KeyCode.E))
                CloseInspection();
            return;
        }

        FindNearestEquipment();

        if (NearestEquipment == null) return;

        if (Input.GetKeyDown(KeyCode.E))
        {
            OpenInspection(NearestEquipment);
        }
        else if (Input.GetKeyDown(KeyCode.F) && NearestEquipment is ConveyorNode conveyor && conveyor.IsJammed)
        {
            bool cleared = conveyor.TryClearJam(out string feedback);
            if (plantHUD != null) plantHUD.ShowToast(feedback, 4.5f, !cleared);
        }
    }

    public void SetGameplayInputEnabled(bool enabled)
    {
        gameplayInputEnabled = enabled;
        bool canMove = enabled && !IsInspecting;
        if (playerMovementScript != null)
            playerMovementScript.enabled = canMove;

        Cursor.lockState = canMove ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !canMove;
    }

    public void OpenInspection(EquipmentNode node)
    {
        InspectedEquipment = node;
        if (playerMovementScript != null) playerMovementScript.enabled = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        plantDirector?.NotifyEquipmentInspected(node);
        plantHUD?.ShowHMIPanel(node);
    }

    public void CloseInspection()
    {
        InspectedEquipment = null;
        plantHUD?.HideHMIPanel();

        if (gameplayInputEnabled)
        {
            if (playerMovementScript != null) playerMovementScript.enabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void FindNearestEquipment()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, interactRadius, equipmentLayer);
        EquipmentNode closest = null;
        float bestDistSq = float.MaxValue;

        for (int i = 0; i < hits.Length; i++)
        {
            EquipmentNode node = hits[i].GetComponentInParent<EquipmentNode>();
            if (node == null) continue;

            float dSq = (node.transform.position - transform.position).sqrMagnitude;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                closest = node;
            }
        }

        NearestEquipment = closest;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, interactRadius);
    }
}
