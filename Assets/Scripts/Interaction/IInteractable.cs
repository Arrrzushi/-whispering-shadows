using UnityEngine;

namespace WhisperingShadows.Interaction
{
	public interface IInteractable
	{
		string PromptText { get; }
		void Interact(GameObject interactor);
	}
}


