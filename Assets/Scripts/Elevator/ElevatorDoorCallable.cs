using UnityEngine;
using WhisperingShadows.Interaction;

/// <summary>
/// Placed on elevator door proxy objects.
/// Shows context-sensitive prompts:
/// - Outside, doors closed, elevator not here: "Call Elevator"
/// - Outside, doors closed, elevator here: "Open Doors"
/// - Inside, doors open: "Close Doors"
/// - Inside, doors closed: "Open Doors"
/// - Busy/animating: no prompt
/// </summary>
public class ElevatorDoorCallable : MonoBehaviour, IInteractable
{
    private ElevatorFloorRig _rig;
    private ElevatorDoorSlide _doorSlide;

    public string PromptText
    {
        get
        {
            EnsureRefs();
            if (_rig == null) return null;

            var sys = ElevatorSystem.Instance;
            if (sys == null) return null;
            if (sys.Busy) return null;
            if (_doorSlide != null && _doorSlide.IsAnimating) return null;

            bool isOnThisFloor = sys.CurrentFloorNumber == _rig.FloorNumber;

            if (_doorSlide != null && _doorSlide.IsOpen)
                return isOnThisFloor ? "Close Doors" : null;

            // Doors are closed
            if (isOnThisFloor)
                return "Open Doors";
            return "Call Elevator";
        }
    }

    public void Interact(GameObject interactor)
    {
        EnsureRefs();
        if (_rig == null) return;

        var sys = ElevatorSystem.Instance;
        if (sys == null || sys.Busy) return;
        if (_doorSlide != null && _doorSlide.IsAnimating) return;

        bool isOnThisFloor = sys.CurrentFloorNumber == _rig.FloorNumber;

        if (isOnThisFloor)
        {
            // Toggle doors on current floor
            if (_doorSlide != null && _doorSlide.IsOpen)
                sys.CloseDoorsCurrentFloor();
            else
                sys.OpenDoorsCurrentFloor();
        }
        else
        {
            // Call elevator to this floor
            sys.CallToFloor(_rig.FloorNumber);
        }
    }

    private void Awake() => EnsureRefs();

    private void EnsureRefs()
    {
        if (_rig == null)
            _rig = GetComponentInParent<ElevatorFloorRig>();
        if (_doorSlide == null)
            _doorSlide = GetComponentInParent<ElevatorDoorSlide>();
        if (_doorSlide == null && _rig != null)
            _doorSlide = _rig.GetComponentInChildren<ElevatorDoorSlide>(true);
    }
}
