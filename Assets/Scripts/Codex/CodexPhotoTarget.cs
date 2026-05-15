using UnityEngine;

[DisallowMultipleComponent]
public class CodexPhotoTarget : MonoBehaviour
{
	[SerializeField] private int floorNumber = 0;
	[SerializeField] private string targetId = "abnormal";
	[SerializeField] private bool captured = false;

	public int FloorNumber => floorNumber;
	public string TargetId => targetId;
	public bool Captured => captured;

	public void Configure(int floor, string id)
	{
		floorNumber = floor;
		targetId = string.IsNullOrWhiteSpace(id) ? "abnormal" : id;
	}

	public void MarkCaptured()
	{
		if (captured) return;
		captured = true;
	}
}

