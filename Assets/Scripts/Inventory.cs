using UnityEngine;

public class Inventory : MonoBehaviour
{
	[SerializeField] private int keysCollected = 0;
	public int KeysCollected => keysCollected;

	public void AddKey()
	{
		keysCollected++;
		UpdateUI();
	}
	
	private void UpdateUI()
	{
		UIController ui = FindObjectOfType<UIController>();
		if (ui != null)
		{
			ui.UpdateKeyCount(keysCollected);
		}
	}
}



