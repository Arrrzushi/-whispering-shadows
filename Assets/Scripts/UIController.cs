using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class UIController : MonoBehaviour
{
	[Header("References")]
	[SerializeField] private Text promptText;
	[SerializeField] private Text centerMessageText;
	[SerializeField] private GameObject codePanelRoot;
	[SerializeField] private InputField codeInputField;
	[SerializeField] private Text keyCountText;
	[SerializeField] private GameObject keyIcon1;
	[SerializeField] private GameObject keyIcon2;
	[SerializeField] private GameObject keyIcon3;

	private Action<string> onCodeSubmit;

	private void Start()
	{
		HidePrompt();
		HideCenterMessage();
		HideCodePanel();
	}

	public void ShowPrompt(string text)
	{
		if (promptText == null) return;
		promptText.gameObject.SetActive(true);
		promptText.text = text + " (E)";
	}

	public void HidePrompt()
	{
		if (promptText == null) return;
		promptText.gameObject.SetActive(false);
	}

	public void ShowCenterMessage(string text, float seconds = 2f)
	{
		if (centerMessageText == null) return;
		centerMessageText.gameObject.SetActive(true);
		centerMessageText.text = text;
		CancelInvoke(nameof(HideCenterMessage));
		Invoke(nameof(HideCenterMessage), seconds);
	}

	public void HideCenterMessage()
	{
		if (centerMessageText == null) return;
		centerMessageText.gameObject.SetActive(false);
	}

	public void ShowCodePanel(string placeholder, Action<string> onSubmit)
	{
		onCodeSubmit = onSubmit;
		if (codePanelRoot != null) codePanelRoot.SetActive(true);
		if (codeInputField != null)
		{
			codeInputField.text = string.Empty;
			codeInputField.placeholder.GetComponent<Text>().text = "Enter code (e.g. " + placeholder + ")";
		}
	}

	public void HideCodePanel()
	{
		if (codePanelRoot != null) codePanelRoot.SetActive(false);
	}
	
	public void UpdateKeyCount(int count)
	{
		if (keyCountText != null) keyCountText.text = $"Keys: {count}/3";
		if (keyIcon1 != null) keyIcon1.SetActive(count >= 1);
		if (keyIcon2 != null) keyIcon2.SetActive(count >= 2);
		if (keyIcon3 != null) keyIcon3.SetActive(count >= 3);
	}

	// Hook this to a UI Button on the code panel
	public void SubmitCode()
	{
		string value = codeInputField != null ? codeInputField.text : string.Empty;
		onCodeSubmit?.Invoke(value);
		HideCodePanel();
	}
}



