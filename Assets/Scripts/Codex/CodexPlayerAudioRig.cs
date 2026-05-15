using UnityEngine;

[DisallowMultipleComponent]
public class CodexPlayerAudioRig : MonoBehaviour
{
    [Header("Clips")]
    [SerializeField] private AudioClip walkingLoop;
    [SerializeField] private AudioClip breathingLoop;
    [SerializeField] private AudioClip heartbeatLoop;
    [SerializeField] private AudioClip backgroundLoop;

    [Header("Volumes")]
    [Range(0f, 1f)] [SerializeField] private float walkingVolume = 0.35f;
    [Range(0f, 1f)] [SerializeField] private float breathingVolume = 0.22f;
    [Range(0f, 1f)] [SerializeField] private float heartbeatVolume = 0.18f;
    [Range(0f, 1f)] [SerializeField] private float backgroundVolume = 0.14f;

    [Header("Walking Detection")]
    [SerializeField] private float moveThreshold = 0.12f;
    [SerializeField] private bool requireGrounded = true;

    private CharacterController characterController;

    private AudioSource walkingSource;
    private AudioSource breathingSource;
    private AudioSource heartbeatSource;
    private AudioSource backgroundSource;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();

        walkingSource = EnsureChildLoopSource("WalkingLoop", walkingVolume);
        breathingSource = EnsureChildLoopSource("BreathingLoop", breathingVolume);
        heartbeatSource = EnsureChildLoopSource("HeartbeatLoop", heartbeatVolume);
        backgroundSource = EnsureChildLoopSource("HorrorBackgroundLoop", backgroundVolume);

        if (walkingLoop != null) walkingSource.clip = walkingLoop;
        if (breathingLoop != null) breathingSource.clip = breathingLoop;
        if (heartbeatLoop != null) heartbeatSource.clip = heartbeatLoop;
        if (backgroundLoop != null) backgroundSource.clip = backgroundLoop;
    }

    private void Start()
    {
        PlayIfReady(breathingSource);
        PlayIfReady(heartbeatSource);
        PlayIfReady(backgroundSource);
    }

    private void Update()
    {
        UpdateWalking();
    }

    private void UpdateWalking()
    {
        if (walkingSource == null || walkingSource.clip == null) return;

        bool moving = false;
        bool grounded = true;

        if (characterController != null)
        {
            var v = characterController.velocity;
            v.y = 0f;
            moving = v.magnitude >= moveThreshold;
            grounded = characterController.isGrounded;
        }
        else
        {
            float x = Input.GetAxis("Horizontal");
            float z = Input.GetAxis("Vertical");
            moving = (x * x + z * z) > 0.01f;
        }

        if (requireGrounded && !grounded)
            moving = false;

        if (moving)
        {
            if (!walkingSource.isPlaying)
                walkingSource.Play();
        }
        else
        {
            if (walkingSource.isPlaying)
                walkingSource.Stop();
        }
    }

    private static void PlayIfReady(AudioSource src)
    {
        if (src == null) return;
        if (src.clip == null) return;
        if (!src.isPlaying) src.Play();
    }

    private AudioSource EnsureChildLoopSource(string name, float volume)
    {
        Transform t = transform.Find(name);
        if (t == null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            t = go.transform;
        }

        var src = t.GetComponent<AudioSource>();
        if (src == null)
            src = t.gameObject.AddComponent<AudioSource>();

        src.playOnAwake = false;
        src.loop = true;
        src.spatialBlend = 0f; // 2D
        src.volume = volume;
        return src;
    }
}

