using UnityEngine;

namespace WhisperingShadows.Interaction
{
	/// <summary>
	/// Optional companion interface for <see cref="IInteractable"/> to provide an icon for the HUD prompt.
	/// </summary>
	public interface IInteractableIconProvider
	{
		Sprite PromptIcon { get; }
	}
}

