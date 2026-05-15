using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class ElevatorSystem : MonoBehaviour
{
    [Serializable]
    public class Floor
    {
        public int floorNumber;
        public ElevatorFloorRig rig;
    }

    [Header("Floors")]
    [SerializeField] private List<Floor> floors = new List<Floor>();

    [Header("Timing")]
    [SerializeField] private float doorCloseSeconds = 1.2f;
    [SerializeField] private float travelSeconds = 2.5f;
    [SerializeField] private float doorOpenSeconds = 1.2f;
    [SerializeField] private float doorHoldOpenSeconds = 5f;

    [Header("Rules")]
    [SerializeField] private bool requirePlayerInsideToTravel = true;
    [SerializeField] private float insideDistanceThreshold = 2.5f;

    private bool busy;
    private int currentFloorNumber = 1;
    private int targetFloorNumber = -1;
    private bool doorsOpenOnCurrentFloor;

    public static ElevatorSystem Instance { get; private set; }

    public int CurrentFloorNumber => currentFloorNumber;
    public int TargetFloorNumber => targetFloorNumber;
    public bool Busy => busy;
    public bool DoorsOpen => doorsOpenOnCurrentFloor;

    // Events for indicator / camera shake / etc.
    public event Action<int> OnTravelStart;     // target floor
    public event Action<int> OnTravelArrive;    // arrived floor
    public event Action OnDoorsOpening;
    public event Action OnDoorsClosing;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (floors == null || floors.Count == 0)
        {
            var rigs = FindObjectsOfType<ElevatorFloorRig>(true);
            if (rigs != null && rigs.Length > 0)
                RegisterFloors(rigs);
        }

        floors = floors
            .Where(f => f != null && f.rig != null)
            .GroupBy(f => f.floorNumber)
            .Select(g => g.First())
            .OrderBy(f => f.floorNumber)
            .ToList();

        if (floors.Count > 0)
            currentFloorNumber = floors[0].floorNumber;
    }

    public void RegisterFloors(IEnumerable<ElevatorFloorRig> rigs)
    {
        floors.Clear();
        foreach (var r in rigs)
        {
            if (r == null) continue;
            floors.Add(new Floor { floorNumber = r.FloorNumber, rig = r });
        }
        floors = floors.OrderBy(f => f.floorNumber).ToList();
        if (floors.Count > 0)
            currentFloorNumber = floors[0].floorNumber;
    }

    // ─── Public commands ────────────────────────────────────────────────

    public void CallToFloor(int floorNumber)
    {
        if (busy) return;

        if (floorNumber == currentFloorNumber)
        {
            var rig = GetRig(floorNumber);
            if (rig != null)
            {
                rig.Sfx?.PlayDing();
                rig.OpenDoors();
                rig.Sfx?.PlayDoorOpen();
                doorsOpenOnCurrentFloor = true;
                OnDoorsOpening?.Invoke();
            }
            return;
        }

        StartCoroutine(CallRoutine(floorNumber));
    }

    public void TravelPlayerToFloor(int floorNumber, Transform player)
    {
        if (busy) return;
        if (player == null) return;
        StartCoroutine(TravelRoutine(floorNumber, player));
    }

    public void OpenDoorsCurrentFloor()
    {
        if (busy) return;
        var rig = GetRig(currentFloorNumber);
        if (rig == null) return;
        rig.OpenDoors();
        rig.Sfx?.PlayDoorOpen();
        doorsOpenOnCurrentFloor = true;
        OnDoorsOpening?.Invoke();
    }

    public void CloseDoorsCurrentFloor()
    {
        if (busy) return;
        var rig = GetRig(currentFloorNumber);
        if (rig == null) return;
        rig.CloseDoors();
        rig.Sfx?.PlayDoorClose();
        doorsOpenOnCurrentFloor = false;
        OnDoorsClosing?.Invoke();
    }

    // ─── Routines ───────────────────────────────────────────────────────

    private IEnumerator CallRoutine(int targetFloor)
    {
        var target = GetRig(targetFloor);
        if (target == null) yield break;

        busy = true;
        targetFloorNumber = targetFloor;
        OnTravelStart?.Invoke(targetFloor);

        var current = GetRig(currentFloorNumber);
        if (current != null && current != target)
        {
            OnDoorsClosing?.Invoke();
            current.CloseDoors();
            current.Sfx?.PlayDoorClose();
            doorsOpenOnCurrentFloor = false;
        }

        yield return new WaitForSeconds(doorCloseSeconds);

        // Travel
        current?.Sfx?.StartTravel();
        yield return new WaitForSeconds(travelSeconds);
        current?.Sfx?.StopTravel();

        currentFloorNumber = targetFloor;
        targetFloorNumber = -1;

        // Arrive
        OnTravelArrive?.Invoke(targetFloor);
        target.Sfx?.PlayDing();

        OnDoorsOpening?.Invoke();
        target.OpenDoors();
        target.Sfx?.PlayDoorOpen();
        doorsOpenOnCurrentFloor = true;

        yield return new WaitForSeconds(doorOpenSeconds);
        busy = false;
    }

    private IEnumerator TravelRoutine(int targetFloor, Transform player)
    {
        var target = GetRig(targetFloor);
        if (target == null) yield break;

        var current = GetRig(currentFloorNumber);
        if (current == null) yield break;

        if (requirePlayerInsideToTravel)
        {
            var inside = current.InsideSpawn != null ? current.InsideSpawn.position : current.transform.position;
            if (Vector3.Distance(player.position, inside) > insideDistanceThreshold)
            {
                Debug.Log("[ElevatorSystem] Player not inside elevator; travel blocked.");
                yield break;
            }
        }

        busy = true;
        targetFloorNumber = targetFloor;

        // Close doors
        OnDoorsClosing?.Invoke();
        current.CloseDoors();
        current.Sfx?.PlayDoorClose();
        doorsOpenOnCurrentFloor = false;
        yield return new WaitForSeconds(doorCloseSeconds);

        // Travel with motor sound
        OnTravelStart?.Invoke(targetFloor);
        current.Sfx?.StartTravel();
        yield return new WaitForSeconds(travelSeconds);
        current.Sfx?.StopTravel();

        // Teleport player
        currentFloorNumber = targetFloor;
        targetFloorNumber = -1;

        if (target.InsideSpawn != null)
            TeleportPlayer(player, target.InsideSpawn.position);
        else
            TeleportPlayer(player, target.transform.position);

        // Arrive
        OnTravelArrive?.Invoke(targetFloor);
        target.Sfx?.PlayDing();

        OnDoorsOpening?.Invoke();
        target.OpenDoors();
        target.Sfx?.PlayDoorOpen();
        doorsOpenOnCurrentFloor = true;

        yield return new WaitForSeconds(doorOpenSeconds);
        busy = false;
    }

    private static void TeleportPlayer(Transform player, Vector3 pos)
    {
        if (player == null) return;
        pos += Vector3.up * 0.15f;

        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        var rb = player.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.position = pos;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        else
        {
            player.position = pos;
        }

        if (cc != null) cc.enabled = true;
    }

    private ElevatorFloorRig GetRig(int floorNumber)
    {
        foreach (var f in floors)
        {
            if (f != null && f.floorNumber == floorNumber)
                return f.rig;
        }
        return null;
    }
}
