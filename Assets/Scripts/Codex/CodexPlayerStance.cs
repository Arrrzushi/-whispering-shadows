using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public class CodexPlayerStance : MonoBehaviour
{
	[SerializeField] private KeyCode crouchKey = KeyCode.LeftControl;
	[SerializeField] private bool holdToCrouch = true;
	[SerializeField] private float crouchHeightMultiplier = 0.55f;
	[SerializeField] private float crouchSpeedMultiplier = 0.75f;

	private CharacterController cc;
	private PlayerController pc;
	private float baseHeight;
	private Vector3 baseCenter;
	private float baseMoveSpeed;

	// Footstep noise for ghost detection
	private float footstepNoiseTimer;
	private const float WalkNoiseInterval = 1.5f;
	private const float SprintNoiseInterval = 0.8f;
	private const float WalkNoiseLoudness = 0.3f;
	private const float SprintNoiseLoudness = 0.7f;

	public bool IsCrouching { get; private set; }

	private void Awake()
	{
		cc = GetComponent<CharacterController>();
		pc = GetComponent<PlayerController>();

		baseHeight = cc.height;
		baseCenter = cc.center;
		if (pc != null) baseMoveSpeed = pc.moveSpeed;
	}

	private void Update()
	{
		bool wantsCrouch = IsCrouchInputActive();
		SetCrouch(wantsCrouch);
		EmitFootstepNoise();
	}

	private void EmitFootstepNoise()
	{
		if (IsCrouching) return;
		if (cc == null || cc.velocity.sqrMagnitude < 0.5f) return;

		float speed = cc.velocity.magnitude;
		bool sprinting = speed > (baseMoveSpeed > 0.01f ? baseMoveSpeed * 1.1f : 4f);
		float interval = sprinting ? SprintNoiseInterval : WalkNoiseInterval;
		float loudness = sprinting ? SprintNoiseLoudness : WalkNoiseLoudness;

		footstepNoiseTimer += Time.deltaTime;
		if (footstepNoiseTimer >= interval)
		{
			footstepNoiseTimer = 0f;
			CodexNoiseSystem.ReportNoise(transform.position, loudness, gameObject);
		}
	}

	private bool IsCrouchInputActive()
	{
#if ENABLE_INPUT_SYSTEM
		try
		{
			var kb = UnityEngine.InputSystem.Keyboard.current;
			if (kb != null)
			{
				bool pressed = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
				if (holdToCrouch) return pressed;
				if (kb.leftCtrlKey.wasPressedThisFrame || kb.rightCtrlKey.wasPressedThisFrame)
					return !IsCrouching;
			}
		}
		catch { }
#endif

		try
		{
			if (holdToCrouch)
				return Input.GetKey(crouchKey);
			if (Input.GetKeyDown(crouchKey))
				return !IsCrouching;
		}
		catch { }

		return IsCrouching;
	}

	private void SetCrouch(bool crouch)
	{
		if (IsCrouching == crouch) return;
		IsCrouching = crouch;

		float targetHeight = baseHeight * (crouch ? crouchHeightMultiplier : 1f);
		cc.height = Mathf.Max(0.5f, targetHeight);

		// Keep feet on ground: shift center down when crouching.
		var c = baseCenter;
		if (crouch)
			c.y = baseCenter.y - (baseHeight - cc.height) * 0.5f;
		cc.center = c;

		if (pc != null && baseMoveSpeed > 0.01f)
			pc.moveSpeed = crouch ? baseMoveSpeed * crouchSpeedMultiplier : baseMoveSpeed;
	}
}

