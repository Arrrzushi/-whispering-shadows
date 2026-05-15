using System;
using UnityEngine;

/// <summary>
/// Simple global noise bus. Call <see cref="ReportNoise"/> from doors / props and let ghosts react.
/// </summary>
public class CodexNoiseSystem : MonoBehaviour
{
	public struct NoiseEvent
	{
		public Vector3 position;
		public float loudness;
		public GameObject source;
		public float time;
	}

	public static CodexNoiseSystem Instance { get; private set; }
	public static event Action<NoiseEvent> OnNoise;

	public NoiseEvent LastNoise { get; private set; }

	private void Awake()
	{
		if (Instance != null && Instance != this)
		{
			Destroy(gameObject);
			return;
		}
		Instance = this;
		DontDestroyOnLoad(gameObject);
	}

	public static void ReportNoise(Vector3 position, float loudness, GameObject source = null)
	{
		if (loudness <= 0f) loudness = 1f;
		var e = new NoiseEvent
		{
			position = position,
			loudness = loudness,
			source = source,
			time = Time.time
		};

		if (Instance != null)
			Instance.LastNoise = e;

		OnNoise?.Invoke(e);
	}
}

