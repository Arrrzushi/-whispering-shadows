using UnityEngine;
using UnityEngine.UI;

namespace WhisperingShadows.UI
{
	/// <summary>
	/// Simple on-screen text display using Unity's built-in UI Text (no TextMeshPro required)
	/// </summary>
	public class SimpleOnScreenUI_NoTMP : MonoBehaviour
	{
		[Header("UI References")]
		[SerializeField] private Text centerText;
		[SerializeField] private Text keyCounterText;
		[SerializeField] private Text interactPromptText;
		
		[Header("Settings")]
		[SerializeField] private float messageDisplayTime = 3f;
		
		private float messageTimer = 0f;
		private static SimpleOnScreenUI_NoTMP instance;
		
		public static SimpleOnScreenUI_NoTMP Instance
		{
			get
			{
				if (instance == null)
					instance = FindObjectOfType<SimpleOnScreenUI_NoTMP>();
				return instance;
			}
		}
		
		private void Awake()
		{
			if (instance == null)
				instance = this;
			else if (instance != this)
				Destroy(gameObject);
		}
		
		private void Update()
		{
			if (messageTimer > 0f)
			{
				messageTimer -= Time.deltaTime;
				if (messageTimer <= 0f && centerText != null)
				{
					centerText.text = "";
				}
			}
		}
		
		public void ShowMessage(string message, float duration = -1f)
		{
			if (centerText == null) return;
			centerText.text = message;
			messageTimer = duration > 0 ? duration : messageDisplayTime;
		}
		
		public void UpdateKeyCounter(int current, int total)
		{
			if (keyCounterText == null) return;
			keyCounterText.text = "Keys: " + current + "/" + total;
		}
		
		public void ShowInteractPrompt(string text)
		{
			if (interactPromptText == null) return;
			interactPromptText.text = text;
		}
		
		public void HideInteractPrompt()
		{
			if (interactPromptText == null) return;
			interactPromptText.text = "";
		}
		
		[ContextMenu("Create UI Elements")]
		public void CreateUIElements()
		{
			Canvas canvas = GetComponent<Canvas>();
			if (canvas == null)
				canvas = FindObjectOfType<Canvas>();
			
			if (canvas == null)
			{
				GameObject canvasObj = new GameObject("Canvas");
				canvas = canvasObj.AddComponent<Canvas>();
				canvas.renderMode = RenderMode.ScreenSpaceOverlay;
				canvasObj.AddComponent<CanvasScaler>();
				canvasObj.AddComponent<GraphicRaycaster>();
			}
			
			// Center Message
			if (centerText == null)
			{
				GameObject centerObj = new GameObject("CenterMessage");
				centerObj.transform.SetParent(canvas.transform, false);
				RectTransform centerRect = centerObj.AddComponent<RectTransform>();
				centerRect.anchorMin = new Vector2(0.5f, 0.5f);
				centerRect.anchorMax = new Vector2(0.5f, 0.5f);
				centerRect.sizeDelta = new Vector2(600, 100);
				centerRect.anchoredPosition = Vector2.zero;
				
				centerText = centerObj.AddComponent<Text>();
				centerText.text = "";
				centerText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
				centerText.fontSize = 32;
				centerText.color = Color.white;
				centerText.alignment = TextAnchor.MiddleCenter;
			}
			
			// Key Counter
			if (keyCounterText == null)
			{
				GameObject keyObj = new GameObject("KeyCounter");
				keyObj.transform.SetParent(canvas.transform, false);
				RectTransform keyRect = keyObj.AddComponent<RectTransform>();
				keyRect.anchorMin = new Vector2(0.05f, 0.9f);
				keyRect.anchorMax = new Vector2(0.05f, 0.9f);
				keyRect.sizeDelta = new Vector2(200, 50);
				keyRect.anchoredPosition = Vector2.zero;
				
				keyCounterText = keyObj.AddComponent<Text>();
				keyCounterText.text = "Keys: 0/3";
				keyCounterText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
				keyCounterText.fontSize = 24;
				keyCounterText.color = Color.yellow;
				keyCounterText.alignment = TextAnchor.MiddleLeft;
			}
			
			// Interact Prompt
			if (interactPromptText == null)
			{
				GameObject promptObj = new GameObject("InteractPrompt");
				promptObj.transform.SetParent(canvas.transform, false);
				RectTransform promptRect = promptObj.AddComponent<RectTransform>();
				promptRect.anchorMin = new Vector2(0.5f, 0.2f);
				promptRect.anchorMax = new Vector2(0.5f, 0.2f);
				promptRect.sizeDelta = new Vector2(400, 50);
				promptRect.anchoredPosition = Vector2.zero;
				
				interactPromptText = promptObj.AddComponent<Text>();
				interactPromptText.text = "";
				interactPromptText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
				interactPromptText.fontSize = 24;
				interactPromptText.color = Color.white;
				interactPromptText.alignment = TextAnchor.MiddleCenter;
			}
			
			Debug.Log("UI Elements created!");
		}
	}
}


