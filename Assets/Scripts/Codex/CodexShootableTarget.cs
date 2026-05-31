using System;
using UnityEngine;

/// <summary>
/// Attach to anything that can be damaged by CodexGunController.
/// Patients carry one — nurse and spider do NOT (they have no weakness to bullets).
/// </summary>
[DisallowMultipleComponent]
public class CodexShootableTarget : MonoBehaviour
{
	[SerializeField] private float maxHealth = 2f;
	private float health;
	public event Action<float, Vector3, Vector3, GameObject> OnHit; // (damage, point, normal, shooter)
	public event Action<GameObject> OnKilled;

	public bool IsDead => health <= 0f;

	private void Awake()
	{
		health = maxHealth;
	}

	public void ApplyHit(float damage, Vector3 point, Vector3 normal, GameObject shooter)
	{
		if (IsDead) return;
		health -= damage;
		OnHit?.Invoke(damage, point, normal, shooter);
		if (health <= 0f)
			OnKilled?.Invoke(shooter);
	}

	public void Reset(float newMax)
	{
		maxHealth = newMax;
		health = newMax;
	}
}
