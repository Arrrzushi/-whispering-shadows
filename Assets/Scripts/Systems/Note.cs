using UnityEngine;
using WhisperingShadows.Interaction;

namespace WhisperingShadows.Systems
{
	public class Note : MonoBehaviour, IInteractable
	{
		[TextArea]
		[SerializeField] private string text;
		[SerializeField] private string prompt = "Read Note";
		[SerializeField] private GameObject visual;

		public string PromptText => prompt;

		public void Interact(GameObject interactor)
		{
			var ui = FindFirstObjectByType<NoteUIController>(FindObjectsInactive.Include);
			if (ui == null) return;
			ui.Show(text);
		}
	}
}


