using UnityEngine;

namespace WhisperingShadows
{
	/// <summary>
	/// Makes the ghost appear and attack immediately when player is seen
	/// Attach to ghost GameObject
	/// </summary>
	[RequireComponent(typeof(GhostController))]
	public class GhostAttack : MonoBehaviour
	{
		[Header("Attack Settings")]
		[SerializeField] private float attackDistance = 10f;
		[SerializeField] private float attackCooldown = 2f;
		[SerializeField] private float visibleDuration = 3f;
		[SerializeField] private bool attackOnStart = false;
		[SerializeField] private float fieldOfView = 60f; // Ghost's vision angle
		
		[Header("References")]
		[SerializeField] private Transform player;
		private GhostController ghostController;
		
		private float lastAttackTime = 0f;
		private bool hasAttacked = false;
		
		private void Start()
		{
			if (ghostController == null)
				ghostController = GetComponent<GhostController>();
			
			if (player == null)
			{
				GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
				if (playerObj != null)
					player = playerObj.transform;
			}
			
			// Make ghost visible initially so player can see it
			if (ghostController != null)
			{
				// Start visible but faded
				ghostController.Appear(999f); // Long duration
			}
			
			if (attackOnStart && ghostController != null)
			{
				Attack();
			}
		}
		
		private void Update()
		{
			if (player == null || ghostController == null) return;
			
			Vector3 directionToPlayer = (player.position - transform.position).normalized;
			float distance = Vector3.Distance(transform.position, player.position);
			
			// Check if player is in field of view
			float angle = Vector3.Angle(transform.forward, directionToPlayer);
			bool inFieldOfView = angle < fieldOfView / 2f;
			
			// Attack immediately when player is seen and close enough
			if (distance <= attackDistance && inFieldOfView && Time.time - lastAttackTime >= attackCooldown)
			{
				Attack();
				lastAttackTime = Time.time;
			}
			
			// Always face player when close
			if (distance <= attackDistance * 2f)
			{
				Vector3 lookDirection = directionToPlayer;
				lookDirection.y = 0; // Keep ghost upright
				if (lookDirection != Vector3.zero)
				{
					transform.rotation = Quaternion.Slerp(transform.rotation, 
						Quaternion.LookRotation(lookDirection), Time.deltaTime * 2f);
				}
			}
		}
		
		public void Attack()
		{
			if (ghostController != null)
			{
				ghostController.Appear(visibleDuration);
				ghostController.PlayWhisper();
			}
		}
		
		private void OnTriggerEnter(Collider other)
		{
			if (other.CompareTag("Player") && !hasAttacked)
			{
				Attack();
				hasAttacked = true;
			}
		}
		
		// Draw attack range in editor
		private void OnDrawGizmosSelected()
		{
			Gizmos.color = Color.red;
			Gizmos.DrawWireSphere(transform.position, attackDistance);
		}
	}
}
