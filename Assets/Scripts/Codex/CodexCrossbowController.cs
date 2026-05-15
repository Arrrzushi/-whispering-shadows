using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public class CodexCrossbowController : MonoBehaviour
{
	[SerializeField] private bool hasCrossbow = false;
	[SerializeField] private int shootMouseButton = 0;
	[SerializeField] private float range = 25f;
	[SerializeField] private float stunSeconds = 4f;

	[Header("Held Model (optional)")]
	[SerializeField] private Transform holdParent;
	[SerializeField] private Vector3 heldLocalPosition = new Vector3(0.20f, -0.22f, 0.55f);
	[SerializeField] private Vector3 heldLocalEuler = new Vector3(0f, 0f, 0f);

	private Camera viewCam;
	private GameObject heldModel;

	public bool HasCrossbow => hasCrossbow;

	private void Awake()
	{
		viewCam = GetComponentInChildren<Camera>(true);
		if (holdParent == null && viewCam != null) holdParent = viewCam.transform;
	}

	private void Update()
	{
		if (!hasCrossbow) return;
		if (!IsShootPressedThisFrame()) return;

		Shoot();
	}

	public void GiveCrossbow(GameObject modelRoot)
	{
		hasCrossbow = true;
		if (modelRoot != null)
		{
			heldModel = modelRoot;
			AttachHeldModel();
		}
	}

	private void AttachHeldModel()
	{
		if (heldModel == null || holdParent == null) return;

		heldModel.transform.SetParent(holdParent, false);
		heldModel.transform.localPosition = heldLocalPosition;
		heldModel.transform.localRotation = Quaternion.Euler(heldLocalEuler);

		foreach (var col in heldModel.GetComponentsInChildren<Collider>(true))
			col.enabled = false;
	}

	private void Shoot()
	{
		if (viewCam == null) viewCam = Camera.main;
		if (viewCam == null) return;

		var ray = viewCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
		if (Physics.Raycast(ray, out var hit, range, ~0, QueryTriggerInteraction.Ignore))
		{
			var brain = hit.collider.GetComponentInParent<CodexGhostBrain>();
			if (brain != null)
				StartCoroutine(StunGhostRoutine(brain));
		}
	}

	private IEnumerator StunGhostRoutine(CodexGhostBrain brain)
	{
		if (brain == null) yield break;
		brain.enabled = false;
		yield return new WaitForSeconds(stunSeconds);
		if (brain != null) brain.enabled = true;
	}

	private bool IsShootPressedThisFrame()
	{
#if ENABLE_INPUT_SYSTEM
		try
		{
			var mouse = UnityEngine.InputSystem.Mouse.current;
			if (mouse != null && shootMouseButton == 0 && mouse.leftButton.wasPressedThisFrame)
				return true;
		}
		catch { }
#endif

		try { return Input.GetMouseButtonDown(shootMouseButton); }
		catch { return false; }
	}
}

