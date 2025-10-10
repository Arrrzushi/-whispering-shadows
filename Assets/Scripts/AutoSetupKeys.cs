using UnityEngine;
using WhisperingShadows.Interactables;

namespace WhisperingShadows
{
	/// <summary>
	/// Automatically finds and sets up all keys in the scene
	/// Run this once or attach to a GameObject to auto-setup on Start
	/// </summary>
	public class AutoSetupKeys : MonoBehaviour
	{
		[Header("Auto Setup")]
		[SerializeField] private bool setupOnStart = true;
		[SerializeField] private bool findKeysByName = true;
		
		[Header("Key Names")]
		[SerializeField] private string[] keyNames = { "Key", "Key1", "Key2", "Key3" };
		
		private void Start()
		{
			if (setupOnStart)
				SetupAllKeys();
		}
		
		[ContextMenu("Setup All Keys")]
		public void SetupAllKeys()
		{
			int keysFound = 0;
			
			// Find all GameObjects with "Key" in name
			GameObject[] allObjects = FindObjectsOfType<GameObject>();
			
			foreach (GameObject obj in allObjects)
			{
				if (obj == null) continue;
				
				string objName = obj.name;
				bool isKey = false;
				
				// Check if name contains key identifiers
				foreach (string keyName in keyNames)
				{
					if (objName.Contains(keyName))
					{
						isKey = true;
						break;
					}
				}
				
				if (isKey)
				{
					// Add KeyItem component if not present
					KeyItem keyItem = obj.GetComponent<KeyItem>();
					if (keyItem == null)
					{
						keyItem = obj.AddComponent<KeyItem>();
						keysFound++;
					}
					
					// Ensure it has a trigger collider
					Collider col = obj.GetComponent<Collider>();
					if (col == null)
					{
						SphereCollider sphereCol = obj.AddComponent<SphereCollider>();
						sphereCol.isTrigger = true;
						sphereCol.radius = 0.5f;
					}
					else if (!col.isTrigger)
					{
						col.isTrigger = true;
					}
					
					Debug.Log($"Configured key: {objName}");
				}
			}
			
			Debug.Log($"AutoSetupKeys: Found and configured {keysFound} keys!");
		}
	}
}


