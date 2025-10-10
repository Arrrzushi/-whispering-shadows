using UnityEngine;

public class TriggerEvent : MonoBehaviour
{
	public enum TriggerType { MirrorScare, DoorSlam, HallwayApparition }

	[SerializeField] private TriggerType type;
	[SerializeField] private AudioClip sfx;
	[SerializeField] private GameObject spawnObject; // e.g., ghost prefab or object to show briefly
	[SerializeField] private float apparitionDuration = 1.2f;

	private bool triggered;

	private void Reset()
	{
		EnsureTriggerCollider();
	}

	private void Awake()
	{
		EnsureTriggerCollider();
	}

	private void EnsureTriggerCollider()
	{
		BoxCollider box = GetComponent<BoxCollider>();
		if (box == null) box = gameObject.AddComponent<BoxCollider>();
		box.isTrigger = true;
	}

	private void OnTriggerEnter(Collider other)
	{
		if (triggered) return;
		if (!other.CompareTag("Player")) return;
		triggered = true;
		if (sfx != null) AudioSource.PlayClipAtPoint(sfx, transform.position);
		switch (type)
		{
			case TriggerType.MirrorScare:
				ShowObjectBriefly();
				break;
			case TriggerType.DoorSlam:
				SlamNearestDoor();
				break;
			case TriggerType.HallwayApparition:
				ShowObjectBriefly();
				break;
		}
	}

	private void ShowObjectBriefly()
	{
		if (spawnObject == null) return;
		spawnObject.SetActive(true);
		Invoke(nameof(HideSpawn), apparitionDuration);
	}

	private void HideSpawn()
	{
		if (spawnObject != null) spawnObject.SetActive(false);
	}

	private void SlamNearestDoor()
	{
		Animator door = GetComponentInParent<Animator>();
		if (door != null)
		{
			door.SetTrigger("Slam");
		}
	}
}


