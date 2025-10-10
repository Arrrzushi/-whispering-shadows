using UnityEngine;

public class KeyItem : Interactable
{
	[SerializeField] private AudioClip pickupSfx;
	[SerializeField] private GameObject visualRoot;

	public override void Interact(GameObject interactor)
	{
		Inventory inv = interactor.GetComponent<Inventory>();
		if (inv == null) inv = interactor.AddComponent<Inventory>();
		inv.AddKey();
		if (pickupSfx != null)
		{
			AudioSource.PlayClipAtPoint(pickupSfx, transform.position);
		}
		
		if (GameManager.Instance != null)
		{
			GameManager.Instance.OnKeyCollected();
		}
		
		if (visualRoot != null) visualRoot.SetActive(false);
		else gameObject.SetActive(false);
	}
}



