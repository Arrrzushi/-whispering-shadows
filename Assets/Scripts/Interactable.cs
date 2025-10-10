using UnityEngine;

public abstract class Interactable : MonoBehaviour
{
	[SerializeField] private string promptText = "Interact";

	public string PromptText => promptText;

	public abstract void Interact(GameObject interactor);
}



