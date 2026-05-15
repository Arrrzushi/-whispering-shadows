using UnityEngine;

[RequireComponent(typeof(Light))]
public class ElevatorCabinLightFlicker : MonoBehaviour
{
    [SerializeField] private float baseIntensity = 1.2f;
    [SerializeField] private float flickerAmplitude = 0.25f;
    [SerializeField] private float flickerSpeed = 12f;
    [SerializeField] private bool enableFlicker = true;

    private Light l;

    private void Awake()
    {
        l = GetComponent<Light>();
        if (l != null) l.intensity = baseIntensity;
    }

    private void Update()
    {
        if (l == null) return;
        if (!enableFlicker)
        {
            l.intensity = baseIntensity;
            return;
        }

        float n = Mathf.PerlinNoise(Time.time * flickerSpeed, 0.0f);
        l.intensity = baseIntensity + (n - 0.5f) * 2f * flickerAmplitude;
    }
}
