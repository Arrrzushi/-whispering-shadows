using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Floor 4 terrace escape sequence.
/// Player uses 3 keys on the helicopter in a 3-step ignition:
/// Fuel Valve → Battery → Ignition → Escape!
/// Ghost chases during the entire sequence.
/// </summary>
[DisallowMultipleComponent]
public class CodexTerraceEscape : MonoBehaviour
{
    [Header("Helicopter")]
    [SerializeField] private float interactDistance = 2.5f;
    [SerializeField] private float stepDuration = 3.5f;

    [Header("Audio")]
    [SerializeField] private AudioClip chopperStartClip;
    [SerializeField] private AudioClip chopperLoopClip;
    [SerializeField] private AudioClip windClip;

    private GameObject helicopterModel;
    private AudioSource chopperAudio;
    private AudioSource windAudio;
    private int currentStep = 0; // 0=not started, 1=fuel, 2=battery, 3=ignition
    private bool escaping;
    private bool escaped;
    private bool isPerformingStep;

    // HUD
    private Canvas escapeCanvas;
    private Text stepText;
    private Text winText;
    private Image progressBar;
    private Image progressBg;

    private void Start()
    {
        // Only active on Floor 4
        var sys = ElevatorSystem.Instance;
        if (sys == null || sys.CurrentFloorNumber != 4)
        {
            enabled = false;
            return;
        }

        SpawnHelicopter();
        SetupAudio();
        EnsureHud();

        // Play wind ambience
        var wClip = windClip ?? Resources.Load<AudioClip>("Audio/World/wind_rooftop");
        if (wClip != null && windAudio != null)
        {
            windAudio.clip = wClip;
            windAudio.loop = true;
            windAudio.volume = 0.4f;
            windAudio.Play();
        }
    }

    private void OnEnable()
    {
        // Re-check floor when elevator arrives
        if (ElevatorSystem.Instance != null)
            ElevatorSystem.Instance.OnTravelArrive += OnFloorArrive;
    }

    private void OnDisable()
    {
        if (ElevatorSystem.Instance != null)
            ElevatorSystem.Instance.OnTravelArrive -= OnFloorArrive;
    }

    private void OnFloorArrive(int floor)
    {
        if (floor == 4 && helicopterModel == null)
        {
            enabled = true;
            SpawnHelicopter();
            SetupAudio();
            EnsureHud();
        }
    }

    private void Update()
    {
        if (escaped || escaping) return;
        if (helicopterModel == null) return;

        // Check if player is near helicopter
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;

        float dist = Vector3.Distance(player.transform.position, helicopterModel.transform.position);
        if (dist > interactDistance)
        {
            if (stepText != null)
                stepText.text = "";
            return;
        }

        // Check key count
        var inv = player.GetComponent<WhisperingShadows.Systems.Inventory>();
        int keys = inv != null ? inv.KeysCollected : 0;

        if (currentStep == 0 && keys < 3)
        {
            if (stepText != null)
                stepText.text = $"Need 3 keys to start helicopter (have {keys}/3)";
            return;
        }

        // Show current step prompt
        string stepName = currentStep switch
        {
            0 => "Press E: Insert Fuel Valve (Key 1)",
            1 => "Press E: Connect Battery (Key 2)",
            2 => "Press E: Turn Ignition (Key 3)",
            _ => ""
        };

        if (stepText != null && !isPerformingStep)
            stepText.text = stepName;

        // E to perform step
        if (!isPerformingStep && IsInteractPressed())
        {
            StartCoroutine(PerformStep());
        }
    }

    private IEnumerator PerformStep()
    {
        isPerformingStep = true;
        currentStep++;

        string stepName = currentStep switch
        {
            1 => "Inserting Fuel Valve...",
            2 => "Connecting Battery...",
            3 => "Turning Ignition...",
            _ => "..."
        };

        if (stepText != null) stepText.text = stepName;

        // Show progress bar
        if (progressBg != null) progressBg.enabled = true;
        if (progressBar != null) progressBar.enabled = true;

        float t = 0f;
        while (t < stepDuration)
        {
            t += Time.deltaTime;
            if (progressBar != null)
                progressBar.fillAmount = t / stepDuration;
            yield return null;
        }

        if (progressBg != null) progressBg.enabled = false;
        if (progressBar != null) { progressBar.fillAmount = 0f; progressBar.enabled = false; }

        isPerformingStep = false;

        if (currentStep >= 3)
        {
            // ALL STEPS DONE — ESCAPE!
            StartCoroutine(EscapeSequence());
        }
    }

    private IEnumerator EscapeSequence()
    {
        escaping = true;

        // Play chopper start
        var startClip = chopperStartClip ?? Resources.Load<AudioClip>("Audio/World/chopper_start");
        if (startClip != null && chopperAudio != null)
            chopperAudio.PlayOneShot(startClip);

        if (stepText != null) stepText.text = "Helicopter starting...";

        yield return new WaitForSeconds(3f);

        // Play chopper loop
        var loopClip = chopperLoopClip ?? Resources.Load<AudioClip>("Audio/World/chopper_loop");
        if (loopClip != null && chopperAudio != null)
        {
            chopperAudio.clip = loopClip;
            chopperAudio.loop = true;
            chopperAudio.Play();
        }

        if (stepText != null) stepText.text = "GET IN! GO GO GO!";

        yield return new WaitForSeconds(2f);

        // WIN
        escaped = true;
        ShowWinScreen();
    }

    private void ShowWinScreen()
    {
        // Disable player
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            var pc = player.GetComponent<PlayerController>();
            if (pc != null) pc.enabled = false;
        }

        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (winText != null)
        {
            winText.enabled = true;
            winText.text = "YOU ESCAPED\n\n<size=24><color=#aaaaaa>You survived the Whispering Shadows.</color></size>\n\n<size=18><color=#666666>Press R to play again</color></size>";
        }
        if (stepText != null) stepText.enabled = false;

        StartCoroutine(WaitForRestart());
    }

    private IEnumerator WaitForRestart()
    {
        while (true)
        {
            bool restart = false;
#if ENABLE_INPUT_SYSTEM
            try { var kb = UnityEngine.InputSystem.Keyboard.current; if (kb != null && kb.rKey.wasPressedThisFrame) restart = true; } catch { }
#endif
            try { if (Input.GetKeyDown(KeyCode.R)) restart = true; } catch { }

            if (restart)
            {
                Time.timeScale = 1f;
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
            }
            yield return null;
        }
    }

    private void SpawnHelicopter()
    {
        if (helicopterModel != null) return;

        var prefab = Resources.Load<GameObject>("Models/helicopter");
        if (prefab != null)
        {
            helicopterModel = Instantiate(prefab);
            helicopterModel.name = "Helicopter_Escape";
        }
        else
        {
            // Placeholder cube
            helicopterModel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            helicopterModel.name = "Helicopter_Escape";
            helicopterModel.transform.localScale = new Vector3(3f, 1.5f, 6f);
            var r = helicopterModel.GetComponent<Renderer>();
            if (r != null)
            {
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.SetColor("_BaseColor", new Color(0.2f, 0.25f, 0.2f));
                r.material = mat;
            }
        }

        // Position on the terrace (near Floor 4 elevator exit)
        Vector3 pos = Vector3.zero;
        var rigs = FindObjectsOfType<ElevatorFloorRig>(true);
        foreach (var rig in rigs)
        {
            if (rig != null && rig.FloorNumber == 4 && rig.OutsideSpawn != null)
            {
                pos = rig.OutsideSpawn.position + rig.OutsideSpawn.forward * 5f;
                break;
            }
        }
        pos.y += 0.5f;
        helicopterModel.transform.position = pos;

        // Add a collider for the player to stand near
        if (helicopterModel.GetComponent<Collider>() == null)
        {
            var box = helicopterModel.AddComponent<BoxCollider>();
            box.isTrigger = false;
        }

        Debug.Log($"[TerraceEscape] Helicopter spawned at {pos}");
    }

    private void SetupAudio()
    {
        if (chopperAudio == null)
        {
            chopperAudio = gameObject.AddComponent<AudioSource>();
            chopperAudio.playOnAwake = false;
            chopperAudio.spatialBlend = 0f;
            chopperAudio.loop = false;
        }

        if (windAudio == null)
        {
            windAudio = gameObject.AddComponent<AudioSource>();
            windAudio.playOnAwake = false;
            windAudio.spatialBlend = 0f;
        }
    }

    private void EnsureHud()
    {
        if (escapeCanvas != null) return;

        var go = new GameObject("EscapeHUD");
        go.transform.SetParent(transform, false);
        escapeCanvas = go.AddComponent<Canvas>();
        escapeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        escapeCanvas.sortingOrder = 900;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        go.AddComponent<GraphicRaycaster>();

        // Step text (bottom center)
        stepText = MakeText("StepText", go.transform, new Vector2(0.5f, 0.15f), 24, Color.white);

        // Progress bar background
        var bgGo = new GameObject("ProgressBg");
        bgGo.transform.SetParent(go.transform, false);
        var bgRt = bgGo.AddComponent<RectTransform>();
        bgRt.anchorMin = new Vector2(0.3f, 0.08f);
        bgRt.anchorMax = new Vector2(0.7f, 0.1f);
        bgRt.offsetMin = bgRt.offsetMax = Vector2.zero;
        progressBg = bgGo.AddComponent<Image>();
        progressBg.color = new Color(0.2f, 0.2f, 0.2f, 0.8f);
        progressBg.enabled = false;

        // Progress bar fill
        var fillGo = new GameObject("ProgressFill");
        fillGo.transform.SetParent(bgGo.transform, false);
        var fillRt = fillGo.AddComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = fillRt.offsetMax = Vector2.zero;
        progressBar = fillGo.AddComponent<Image>();
        progressBar.color = new Color(0.2f, 1f, 0.3f, 0.9f);
        progressBar.type = Image.Type.Filled;
        progressBar.fillMethod = Image.FillMethod.Horizontal;
        progressBar.fillAmount = 0f;
        progressBar.enabled = false;

        // Win text (center, hidden)
        winText = MakeText("WinText", go.transform, new Vector2(0.5f, 0.5f), 52, new Color(0.2f, 1f, 0.3f));
        winText.supportRichText = true;
        winText.enabled = false;
    }

    private Text MakeText(string name, Transform parent, Vector2 anchor, int size, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(900f, 200f);
        rt.anchoredPosition = Vector2.zero;
        var t = go.AddComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        t.fontSize = size;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = color;
        t.raycastTarget = false;
        return t;
    }

    private bool IsInteractPressed()
    {
#if ENABLE_INPUT_SYSTEM
        try { var kb = UnityEngine.InputSystem.Keyboard.current; if (kb != null && kb.eKey.wasPressedThisFrame) return true; } catch { }
#endif
        try { return Input.GetKeyDown(KeyCode.E); } catch { return false; }
    }
}
