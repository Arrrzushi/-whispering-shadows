using UnityEngine;
using WhisperingShadows.UI;
using WhisperingShadows.Systems;
using WhisperingShadows.Interactables;

/// <summary>
/// Simple setup script without TextMeshPro dependencies
/// Use this if SimpleOnScreenUI has compilation errors
/// </summary>
public class SimpleSetup : MonoBehaviour
{
	[ContextMenu("Quick Setup")]
	public void QuickSetup()
	{
		Debug.Log("=== QUICK SETUP STARTING ===");
		
		// Setup Canvas
		Canvas canvas = FindObjectOfType<Canvas>();
		if (canvas == null)
		{
			GameObject canvasObj = new GameObject("Canvas");
			canvas = canvasObj.AddComponent<Canvas>();
			canvas.renderMode = RenderMode.ScreenSpaceOverlay;
			canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
			canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();
		}
		
		// Fix Keys
		KeyItem[] keys = FindObjectsOfType<KeyItem>(true);
		foreach (var key in keys)
		{
			if (!key.gameObject.activeSelf)
				key.gameObject.SetActive(true);
			
			Collider col = key.GetComponent<Collider>();
			if (col == null)
			{
				BoxCollider boxCol = key.gameObject.AddComponent<BoxCollider>();
				boxCol.isTrigger = true;
			}
			else if (!col.isTrigger)
			{
				col.isTrigger = true;
			}
		}
		Debug.Log($"Fixed {keys.Length} keys");
		
		// Fix Ghost
		GameObject ghost = GameObject.Find("Demo_Ghost");
		if (ghost != null)
		{
			Renderer[] renderers = ghost.GetComponentsInChildren<Renderer>(true);
			foreach (var renderer in renderers)
			{
				if (renderer != null)
					renderer.enabled = true;
			}
			Debug.Log("Ghost made visible");
		}
		
		Debug.Log("=== QUICK SETUP COMPLETE ===");
	}
}


