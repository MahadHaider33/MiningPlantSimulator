using UnityEngine;

public class PlayerInteractor : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlantDirector plantDirector;
    [SerializeField] private PlantHUD plantHUD;
    [Tooltip("Drag the ThirdPersonController script from PlayerArmature here to pause movement during HMI inspection.")]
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
        // Demo shortcut to trigger the conveyor jam immediately
        if (Input.GetKeyDown(KeyCode.J) && plantDirector != null)
            plantDirector.TriggerFaultNow();

        if (!gameplayInputEnabled) return;

        if (IsInspecting)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.E))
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
        if (playerMovementScript != null)
            playerMovementScript.enabled = enabled && !IsInspecting;

        Cursor.lockState = (enabled && !IsInspecting) ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !enabled || IsInspecting;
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

        foreach (Collider col in hits)
        {
            EquipmentNode node = col.GetComponentInParent<EquipmentNode>();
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