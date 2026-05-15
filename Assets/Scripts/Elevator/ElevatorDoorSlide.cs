using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ElevatorDoorSlide : MonoBehaviour
{
    [Header("Door Transforms")]
    [SerializeField] private Transform leftDoor;
    [SerializeField] private Transform rightDoor;

    [Header("Motion")]
    [SerializeField] private Vector3 localSlideAxis = Vector3.right;
    [SerializeField] private float openDistance = 0.55f;
    [SerializeField] private float durationSeconds = 0.9f;
    [SerializeField] private AnimationCurve ease = null;

    [Header("State")]
    [SerializeField] private bool startOpen = false;

    private Vector3 leftClosedLocalPos;
    private Vector3 rightClosedLocalPos;
    private Coroutine routine;
    private bool isOpen;

    // Door collider references — toggled alongside animation so player
    // can walk through when open, blocked when closed.
    private Collider leftCollider;
    private Collider rightCollider;

    // Extra colliders on the mesh objects (when bones are used for sliding,
    // the physical door colliders live on the mesh objects, not the bones)
    private List<Collider> extraDoorColliders = new List<Collider>();

    public bool IsOpen => isOpen;
    public bool IsAnimating => routine != null;

    private void Reset()
    {
        ease = AnimationCurve.EaseInOut(0, 0, 1, 1);
    }

    private void Awake()
    {
        if (ease == null || ease.length == 0)
            ease = AnimationCurve.EaseInOut(0, 0, 1, 1);

        if (leftDoor != null) leftClosedLocalPos = leftDoor.localPosition;
        if (rightDoor != null) rightClosedLocalPos = rightDoor.localPosition;

        CacheColliders();

        if (startOpen)
            ForceOpen(true);
        else
            ForceOpen(false);
    }

    public void SetDoors(Transform left, Transform right)
    {
        leftDoor = left;
        rightDoor = right;
        if (leftDoor != null) leftClosedLocalPos = leftDoor.localPosition;
        if (rightDoor != null) rightClosedLocalPos = rightDoor.localPosition;
        CacheColliders();
    }

    public void SetSlideAxis(Vector3 axis) => localSlideAxis = axis;
    public void SetOpenDistance(float distance) => openDistance = distance;

    public void Toggle()
    {
        if (isOpen) Close();
        else Open();
    }

    public void Open()
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Animate(open: true));
        CodexNoiseSystem.ReportNoise(transform.position, loudness: 1.1f, source: gameObject);
    }

    public void Close()
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Animate(open: false));
        CodexNoiseSystem.ReportNoise(transform.position, loudness: 1.1f, source: gameObject);
    }

    public void ForceOpen(bool open)
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        isOpen = open;
        Apply(openT: open ? 1f : 0f);
        SetCollidersEnabled(!open);
    }

    private void CacheColliders()
    {
        leftCollider = leftDoor != null ? leftDoor.GetComponent<Collider>() : null;
        rightCollider = rightDoor != null ? rightDoor.GetComponent<Collider>() : null;
    }

    public void RegisterExtraDoorColliders(params Collider[] colliders)
    {
        foreach (var c in colliders)
        {
            if (c != null && !extraDoorColliders.Contains(c))
                extraDoorColliders.Add(c);
        }
    }

    private void SetCollidersEnabled(bool enabled)
    {
        if (leftCollider != null) leftCollider.enabled = enabled;
        if (rightCollider != null) rightCollider.enabled = enabled;
        foreach (var c in extraDoorColliders)
        {
            if (c != null) c.enabled = enabled;
        }
    }

    private IEnumerator Animate(bool open)
    {
        isOpen = open;

        // Enable colliders during close animation (block player),
        // disable at END of open animation (let player through)
        if (!open) SetCollidersEnabled(true);

        float from = open ? 0f : 1f;
        float to = open ? 1f : 0f;

        float t = 0f;
        while (t < durationSeconds)
        {
            t += Time.deltaTime;
            float a = Mathf.Clamp01(durationSeconds <= 0f ? 1f : t / durationSeconds);
            float eased = ease.Evaluate(a);
            float v = Mathf.Lerp(from, to, eased);
            Apply(v);
            yield return null;
        }

        Apply(to);

        if (open) SetCollidersEnabled(false);

        routine = null;
    }

    private void Apply(float openT)
    {
        var axis = localSlideAxis.sqrMagnitude < 0.0001f ? Vector3.right : localSlideAxis.normalized;
        if (leftDoor != null)
            leftDoor.localPosition = leftClosedLocalPos + axis * (-openDistance * openT);
        if (rightDoor != null)
            rightDoor.localPosition = rightClosedLocalPos + axis * (openDistance * openT);
    }
}
