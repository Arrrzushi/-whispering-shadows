using UnityEngine;
using WhisperingShadows.Interaction;

public class ElevatorButtonTrigger : MonoBehaviour, IInteractable
{
    public enum ButtonType
    {
        CallToThisFloor,
        TravelToFloor
    }

    [SerializeField] private ButtonType type = ButtonType.CallToThisFloor;
    [SerializeField] private int thisFloorNumber = 1;
    [SerializeField] private int targetFloorNumber = 1;
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private KeyCode key = KeyCode.E;

    private Transform player;

    public string PromptText
    {
        get
        {
            if (type == ButtonType.CallToThisFloor)
                return $"Call Elevator (Floor {thisFloorNumber})";
            return $"Go To Floor {targetFloorNumber}";
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;
        player = other.transform;
    }

    private void OnTriggerExit(Collider other)
    {
        if (player != null && other.transform == player)
            player = null;
    }

    private void Update()
    {
        if (player == null) return;
        if (!IsPressedThisFrame()) return;
        Activate(player);
    }

    public void Interact(GameObject interactor)
    {
        if (interactor == null) return;
        Activate(interactor.transform);
    }

    private void Activate(Transform playerTransform)
    {
        var sys = ElevatorSystem.Instance;
        if (sys == null)
        {
            Debug.LogWarning("[ElevatorButtonTrigger] ElevatorSystem not found in scene.");
            return;
        }

        // Don't travel to the floor we're already on
        if (type == ButtonType.TravelToFloor && sys.CurrentFloorNumber == targetFloorNumber)
            return;

        // Don't call elevator if it's already here
        if (type == ButtonType.CallToThisFloor && sys.CurrentFloorNumber == thisFloorNumber)
        {
            // Just open doors
            sys.CallToFloor(thisFloorNumber);
            return;
        }

        // Floor gating — can't travel to a floor you haven't unlocked
        if (type == ButtonType.TravelToFloor)
        {
            var gate = CodexFloorGateSystem.Instance;
            if (gate != null && !gate.CanTravelToFloor(targetFloorNumber))
            {
                Debug.Log($"[ElevatorButton] Floor {targetFloorNumber} is LOCKED. Need more evidence.");
                var ui = FindObjectOfType<WhisperingShadows.UI.SimpleOnScreenUI>();
                if (ui != null)
                    ui.ShowMessage($"Floor {targetFloorNumber} locked — collect more evidence!", 2f);
                return;
            }
        }

        var sfx = GetComponentInParent<ElevatorSfx>();
        sfx?.PlayButtonPress();

        if (type == ButtonType.CallToThisFloor)
            sys.CallToFloor(thisFloorNumber);
        else
            sys.TravelPlayerToFloor(targetFloorNumber, playerTransform);
    }

    private bool IsPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        try
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame)
                return true;
        }
        catch { }
#endif

        try { return Input.GetKeyDown(key); }
        catch { return false; }
    }

    public void ConfigureCall(int floorNumber)
    {
        type = ButtonType.CallToThisFloor;
        thisFloorNumber = floorNumber;
    }

    public void ConfigureTravel(int floorNumber)
    {
        type = ButtonType.TravelToFloor;
        targetFloorNumber = floorNumber;
    }
}

