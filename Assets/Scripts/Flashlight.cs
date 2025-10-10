using UnityEngine;

public class Flashlight : MonoBehaviour
{
	[SerializeField] private KeyCode toggleKey = KeyCode.F;
	[SerializeField] private Light flashLight;
	[SerializeField] private bool startOn = true;

	private void Awake()
	{
		if (flashLight == null)
		{
			flashLight = GetComponentInChildren<Light>(true);
			if (flashLight == null)
			{
				GameObject l = new GameObject("Flashlight");
				l.transform.SetParent(transform, false);
				flashLight = l.AddComponent<Light>();
				flashLight.type = LightType.Spot;
				flashLight.spotAngle = 60f;
				flashLight.range = 15f;
				flashLight.intensity = 2f;
			}
		}
		flashLight.enabled = startOn;
	}

	private void Update()
	{
		if (Input.GetKeyDown(toggleKey))
		{
			flashLight.enabled = !flashLight.enabled;
		}
	}
}



