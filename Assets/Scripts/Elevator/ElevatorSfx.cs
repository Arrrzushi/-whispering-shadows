using UnityEngine;

public class ElevatorSfx : MonoBehaviour
{
    [Header("Clips")]
    [SerializeField] private AudioClip doorOpen;
    [SerializeField] private AudioClip doorClose;
    [SerializeField] private AudioClip ding;
    [SerializeField] private AudioClip buttonPress;
    [SerializeField] private AudioClip motorLoop;

    [Header("Audio Sources")]
    [SerializeField] private AudioSource oneShotSource;
    [SerializeField] private AudioSource loopSource;

    private void Reset()
    {
        EnsureSources();
    }

    private void Awake()
    {
        EnsureSources();
    }

    private void EnsureSources()
    {
        if (oneShotSource == null)
        {
            oneShotSource = GetComponent<AudioSource>();
            if (oneShotSource == null) oneShotSource = gameObject.AddComponent<AudioSource>();
        }

        if (loopSource == null)
        {
            loopSource = gameObject.AddComponent<AudioSource>();
        }

        oneShotSource.playOnAwake = false;
        oneShotSource.spatialBlend = 1f;
        oneShotSource.rolloffMode = AudioRolloffMode.Logarithmic;
        oneShotSource.maxDistance = 18f;

        loopSource.playOnAwake = false;
        loopSource.loop = true;
        loopSource.spatialBlend = 1f;
        loopSource.rolloffMode = AudioRolloffMode.Logarithmic;
        loopSource.maxDistance = 18f;
    }

    public void PlayButtonPress()
    {
        PlayOneShot(buttonPress, 0.8f);
    }

    public void PlayDoorOpen()
    {
        PlayOneShot(doorOpen, 1.0f);
    }

    public void PlayDoorClose()
    {
        PlayOneShot(doorClose != null ? doorClose : doorOpen, 1.0f);
    }

    public void StartTravel()
    {
        if (loopSource == null) return;
        if (motorLoop == null) return;

        loopSource.clip = motorLoop;
        if (!loopSource.isPlaying)
            loopSource.Play();
    }

    public void StopTravel()
    {
        if (loopSource == null) return;
        if (loopSource.isPlaying)
            loopSource.Stop();
        loopSource.clip = null;
    }

    public void PlayDing()
    {
        PlayOneShot(ding, 1.0f);
    }

    private void PlayOneShot(AudioClip clip, float volume)
    {
        if (oneShotSource == null) return;
        if (clip == null) return;
        oneShotSource.PlayOneShot(clip, volume);
    }

    public void SetClips(AudioClip open, AudioClip close, AudioClip dingClip, AudioClip press, AudioClip motor)
    {
        doorOpen = open;
        doorClose = close;
        ding = dingClip;
        buttonPress = press;
        motorLoop = motor;
    }
}
