using UnityEngine;
using WhisperingShadows.Interaction;
using WhisperingShadows.UI;

[DisallowMultipleComponent]
public class CodexKeyPickupInteractable : MonoBehaviour, IInteractable, IInteractableIconProvider
{
	[SerializeField] private string keyName = "Key";
	[SerializeField] private Sprite promptIcon;
	[SerializeField] private AudioClip pickupSfx;
	[SerializeField] private GameObject visualRoot;

	public string PromptText => "Pick up " + keyName;
	public Sprite PromptIcon => promptIcon;

	private void Awake()
	{
		if (visualRoot == null) visualRoot = gameObject;
		if (pickupSfx == null)
			pickupSfx = Resources.Load<AudioClip>("Audio/Scares/key_pickup");
		EnsureCollider();
	}

	public void Interact(GameObject interactor)
	{
		var inv = FindInventory(interactor);
		if (inv == null)
		{
			Debug.LogWarning("[CodexKeyPickupInteractable] Inventory not found on player.");
			return;
		}

		inv.AddKey();

		if (pickupSfx != null)
			AudioSource.PlayClipAtPoint(pickupSfx, transform.position);

		if (SimpleOnScreenUI.Instance != null)
			SimpleOnScreenUI.Instance.ShowMessage("Collected " + keyName + "!", 2f);

		if (visualRoot != null) visualRoot.SetActive(false);
		else gameObject.SetActive(false);

		foreach (var col in GetComponentsInChildren<Collider>(true))
			col.enabled = false;
	}

	private static WhisperingShadows.Systems.Inventory FindInventory(GameObject interactor)
	{
		if (interactor != null)
		{
			var inv = interactor.GetComponent<WhisperingShadows.Systems.Inventory>();
			if (inv != null) return inv;
			inv = interactor.GetComponentInParent<WhisperingShadows.Systems.Inventory>();
			if (inv != null) return inv;
		}

		var player = GameObject.FindGameObjectWithTag("Player");
		if (player != null)
		{
			var inv = player.GetComponent<WhisperingShadows.Systems.Inventory>();
			if (inv != null) return inv;
		}

		return null;
	}

	private void EnsureCollider()
	{
		var col = GetComponentInChildren<Collider>(true);
		if (col != null) return;

		var box = gameObject.AddComponent<BoxCollider>();
		box.isTrigger = false;
		box.center = Vector3.zero;
		box.size = new Vector3(0.35f, 0.35f, 0.35f);
	}
}

