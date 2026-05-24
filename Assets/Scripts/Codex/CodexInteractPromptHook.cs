using UnityEngine;
using WhisperingShadows.UI;

// Small bridge so hide-zone / interactable code can show the on-screen "[E] Hide"
// prompt without taking a hard dependency on the UI prefab.
public static class CodexInteractPromptHook
{
	private static InteractPromptUI cached;

	private static InteractPromptUI Get()
	{
		if (cached != null) return cached;
		cached = Object.FindFirstObjectByType<InteractPromptUI>(FindObjectsInactive.Include);
		return cached;
	}

	public static void Show(string text)
	{
		var ui = Get();
		if (ui != null) ui.Show(text);
	}

	public static void Hide()
	{
		var ui = Get();
		if (ui != null) ui.Hide();
	}
}
