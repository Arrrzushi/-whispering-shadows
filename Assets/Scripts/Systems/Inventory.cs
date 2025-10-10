using UnityEngine;

namespace WhisperingShadows.Systems
{
	public class Inventory : MonoBehaviour
	{
		[SerializeField] private int totalKeysRequired = 3;
		[SerializeField] private UI.KeyCounterUI keyCounterUI;

		public int KeysCollected { get; private set; }
		public int TotalKeysRequired => totalKeysRequired;

		public void AddKey()
		{
			KeysCollected++;
			if (keyCounterUI != null)
			{
				keyCounterUI.UpdateCount(KeysCollected, totalKeysRequired);
			}
		}

		public bool HasAllKeys()
		{
			return KeysCollected >= totalKeysRequired;
		}
	}
}


