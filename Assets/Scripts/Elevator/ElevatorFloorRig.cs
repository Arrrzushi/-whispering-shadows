using UnityEngine;

public class ElevatorFloorRig : MonoBehaviour
{
    [SerializeField] private int floorNumber = 1;
    [SerializeField] private ElevatorDoorSlide door;
    [SerializeField] private Transform insideSpawn;
    [SerializeField] private Transform outsideSpawn;
    [SerializeField] private ElevatorSfx sfx;

    public int FloorNumber => floorNumber;
    public Transform InsideSpawn => insideSpawn;
    public Transform OutsideSpawn => outsideSpawn;
    public ElevatorSfx Sfx => sfx;

    private void Reset()
    {
        door = GetComponentInChildren<ElevatorDoorSlide>(true);
        sfx = GetComponentInChildren<ElevatorSfx>(true);
    }

    private void Awake()
    {
        if (door == null) door = GetComponentInChildren<ElevatorDoorSlide>(true);
        if (sfx == null) sfx = GetComponentInChildren<ElevatorSfx>(true);
    }

    public void SetFloorNumber(int value) => floorNumber = value;

    public void SetDoor(ElevatorDoorSlide slide) => door = slide;

    public void SetSfx(ElevatorSfx elevatorSfx) => sfx = elevatorSfx;

    public void SetSpawns(Transform inside, Transform outside)
    {
        insideSpawn = inside;
        outsideSpawn = outside;
    }

    public void OpenDoors()
    {
        if (door != null) door.Open();
    }

    public void CloseDoors()
    {
        if (door != null) door.Close();
    }
}
