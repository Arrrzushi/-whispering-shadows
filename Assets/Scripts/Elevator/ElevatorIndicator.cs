using UnityEngine;

/// <summary>
/// Updates the floor indicator display in real-time.
/// Shows: floor number when idle, "↑3" or "↓1" when traveling, flashes on arrival.
/// </summary>
public class ElevatorIndicator : MonoBehaviour
{
    [SerializeField] private TextMesh textMesh;
    [SerializeField] private Color idleColor = new Color(1f, 0.2f, 0.2f);
    [SerializeField] private Color movingColor = new Color(1f, 0.6f, 0.1f);
    [SerializeField] private Color arriveColor = new Color(0.2f, 1f, 0.3f);

    private float arriveFlashTimer;
    private const float ARRIVE_FLASH_DURATION = 1.5f;

    private void Reset()
    {
        textMesh = GetComponentInChildren<TextMesh>();
    }

    private void Awake()
    {
        if (textMesh == null) textMesh = GetComponentInChildren<TextMesh>();

        // Fix TextMesh rendering through walls: use a depth-tested shader
        if (textMesh != null)
        {
            var r = textMesh.GetComponent<MeshRenderer>();
            if (r != null)
            {
                // Use a standard font material that respects depth
                var mat = new Material(Shader.Find("GUI/Text Shader"));
                if (mat != null && mat.shader != null)
                {
                    // Enable depth testing so it gets occluded by walls
                    mat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
                    mat.SetInt("_ZWrite", 0);
                    mat.renderQueue = 3000; // Geometry queue, not overlay
                    if (r.sharedMaterial != null && r.sharedMaterial.mainTexture != null)
                        mat.mainTexture = r.sharedMaterial.mainTexture;
                    mat.color = textMesh.color;
                    r.material = mat;
                }
            }
        }
    }

    private void Start()
    {
        var sys = ElevatorSystem.Instance;
        if (sys != null)
        {
            sys.OnTravelArrive += OnArrive;
        }
    }

    private void OnDestroy()
    {
        var sys = ElevatorSystem.Instance;
        if (sys != null)
        {
            sys.OnTravelArrive -= OnArrive;
        }
    }

    private void OnArrive(int floor)
    {
        arriveFlashTimer = ARRIVE_FLASH_DURATION;
    }

    private void Update()
    {
        if (textMesh == null) return;
        var sys = ElevatorSystem.Instance;
        if (sys == null)
        {
            textMesh.text = "?";
            return;
        }

        // Arrival flash
        if (arriveFlashTimer > 0f)
        {
            arriveFlashTimer -= Time.deltaTime;
            float blink = Mathf.PingPong(arriveFlashTimer * 4f, 1f);
            textMesh.color = Color.Lerp(idleColor, arriveColor, blink);
            textMesh.text = sys.CurrentFloorNumber.ToString();
            return;
        }

        if (sys.Busy && sys.TargetFloorNumber > 0)
        {
            int target = sys.TargetFloorNumber;
            int current = sys.CurrentFloorNumber;
            string arrow = target > current ? "\u25b2" : "\u25bc"; // ▲ or ▼
            textMesh.text = $"{arrow}{target}";
            textMesh.color = movingColor;
        }
        else
        {
            textMesh.text = sys.CurrentFloorNumber.ToString();
            textMesh.color = idleColor;
        }
    }
}
