using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class CodexPhotoCameraController : MonoBehaviour
{
    public static event Action<CodexPhotoCameraController> OnPhotoTakenGlobal;

    [Header("State")]
    [SerializeField] private bool hasCamera = false;
    [SerializeField] private bool cameraModeActive = false;

    [Header("Battery")]
    [SerializeField] private int maxFilm = 30;
    [SerializeField] private float batteryDrainPerSecond = 0.1f; // B&W mode drains battery
    private int filmRemaining;
    private float batteryCharge = 100f;

    [Header("Controls")]
    [SerializeField] private KeyCode toggleKey = KeyCode.C;
    [SerializeField] private int toggleMouseButton = 1; // Right click
    [SerializeField] private int shutterMouseButton = 0; // Left click

    [Header("Movement")]
    [Range(0.1f, 1f)]
    [SerializeField] private float cameraMoveSpeedMultiplier = 0.6f;

    [Header("Held Camera Model (optional)")]
    [SerializeField] private Transform holdParent;
    [SerializeField] private Vector3 heldLocalPosition = new Vector3(0.35f, -0.30f, 0.40f);
    [SerializeField] private Vector3 heldLocalEuler = new Vector3(-10f, -15f, 0f);

    [Header("Audio")]
    [SerializeField] private AudioClip shutterClip;
    [Range(0f, 1f)]
    [SerializeField] private float shutterVolume = 0.9f;

    [Header("Photo Save")]
    [SerializeField] private bool saveScreenshots = true;
    [SerializeField] private string screenshotFolderName = "Photos";

    [Header("HUD")]
    [SerializeField] private bool createHudIfMissing = true;
    [SerializeField] private bool showHudHints = true;
    [SerializeField] private Sprite viewfinderFrameSprite;
    [SerializeField] private Sprite shutterIconSprite;
    [SerializeField] private Sprite cameraIconSprite;

    public bool HasCamera => hasCamera;
    public bool CameraModeActive => cameraModeActive;

    private PlayerController playerController;
    private float baseMoveSpeed = -1f;

    private Camera playerViewCamera;
    private AudioSource oneShotSource;

    private GameObject heldCameraModel;

    private Volume bwVolume;
    private VolumeProfile bwProfile;

    private Canvas hudCanvas;
    private Text statusText;
    private Text hintText;
    private Text frameCounterText;
    private Text recText;
    private Image flashImage;
    private Image viewfinderImage;
    private Image shutterImage;
    private Image cameraIconImage;
    private Image borderTop;
    private Image borderBottom;
    private Image borderLeft;
    private Image borderRight;
    private Image cornerTL;
    private Image cornerTR;
    private Image cornerBL;
    private Image cornerBR;
    private Coroutine flashRoutine;
    private float statusUntilTime;
    private int photosTaken = 0;

    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        if (playerController != null)
            baseMoveSpeed = playerController.moveSpeed;

        playerViewCamera = FindBestPlayerCamera();
        if (holdParent == null && playerViewCamera != null)
            holdParent = playerViewCamera.transform;

        EnsureOneShotAudio();
        EnsureBwVolume();
        if (createHudIfMissing)
            EnsureHud();

        RefreshPresentation();
    }

    private void Update()
    {
        if (hasCamera && (IsTogglePressedThisFrame()))
        {
            if (cameraModeActive)
                SetCameraMode(false);
            else if (batteryCharge > 0f)
                SetCameraMode(true);
            else
                SetStatusTemporary("Battery dead!", 1.5f);
        }

        if (hasCamera && cameraModeActive)
        {
            // Drain battery in B&W mode
            batteryCharge -= batteryDrainPerSecond * Time.deltaTime;
            if (batteryCharge <= 0f)
            {
                batteryCharge = 0f;
                SetCameraMode(false);
                SetStatusTemporary("Battery dead!", 2f);
            }

            if (IsShutterPressedThisFrame())
            {
                if (filmRemaining > 0)
                    TakePhoto();
                else
                    SetStatusTemporary("No film left!", 1.5f);
            }
        }

        if (statusText != null && statusUntilTime > 0f && Time.unscaledTime > statusUntilTime)
        {
            statusUntilTime = 0f;
            RefreshHudText();
        }
    }

    private bool IsTogglePressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        try
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.cKey.wasPressedThisFrame)
                return true;

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && toggleMouseButton == 1 && mouse.rightButton.wasPressedThisFrame)
                return true;
        }
        catch { }
#endif

        try
        {
            return Input.GetKeyDown(toggleKey) || Input.GetMouseButtonDown(toggleMouseButton);
        }
        catch
        {
            return false;
        }
    }

    private bool IsShutterPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        try
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && shutterMouseButton == 0 && mouse.leftButton.wasPressedThisFrame)
                return true;
        }
        catch { }
#endif

        try
        {
            return Input.GetMouseButtonDown(shutterMouseButton);
        }
        catch
        {
            return false;
        }
    }

    public void GiveCamera(GameObject cameraModelRoot = null)
    {
        hasCamera = true;
        filmRemaining = maxFilm;
        batteryCharge = 100f;

        if (cameraModelRoot != null)
        {
            heldCameraModel = cameraModelRoot;
            AttachHeldModel();
        }

        SetStatusTemporary("Picked up camera", 2f);
        RefreshPresentation();
    }

    private void AttachHeldModel()
    {
        if (heldCameraModel == null) return;
        if (holdParent == null) return;

        // Parent to camera
        heldCameraModel.transform.SetParent(holdParent, false);
        heldCameraModel.transform.localPosition = heldLocalPosition;
        heldCameraModel.transform.localRotation = Quaternion.Euler(heldLocalEuler);

        // Force a tiny scale. Sketchfab GLBs are typically 100x too big.
        // 0.001 makes a ~100-unit model into ~0.1 units (palm-sized).
        heldCameraModel.transform.localScale = Vector3.one * 0.001f;

        foreach (var col in heldCameraModel.GetComponentsInChildren<Collider>(true))
            col.enabled = false;

        var rb = heldCameraModel.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        heldCameraModel.SetActive(cameraModeActive);
    }

    private static float MeasureModelSize(GameObject model)
    {
        var renderers = model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return 0f;

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            b.Encapsulate(renderers[i].bounds);

        return Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
    }

    public void SetCameraMode(bool enabled)
    {
        if (!hasCamera && enabled)
            return;

        cameraModeActive = enabled;
        RefreshPresentation();
    }

    // Floor 3/4 hand-swap support — when stowed, the camera behaves as if not held
    // (no toggle, no shutter, no HUD). Restores cleanly when un-stowed.
    private bool stowed;
    private bool stowedRememberedHadCamera;

    public bool IsStowed => stowed;

    public void SetStowed(bool stow)
    {
        if (stow == stowed) return;

        if (stow)
        {
            stowedRememberedHadCamera = hasCamera;
            if (cameraModeActive) SetCameraMode(false);
            hasCamera = false;
            stowed = true;
        }
        else
        {
            hasCamera = stowedRememberedHadCamera;
            stowed = false;
        }

        RefreshPresentation();
    }

    private void RefreshPresentation()
    {
        if (bwVolume != null)
            bwVolume.enabled = cameraModeActive;

        if (heldCameraModel != null)
            heldCameraModel.SetActive(cameraModeActive);

        if (playerController != null)
        {
            if (baseMoveSpeed < 0f)
                baseMoveSpeed = playerController.moveSpeed;

            playerController.moveSpeed = cameraModeActive
                ? baseMoveSpeed * cameraMoveSpeedMultiplier
                : baseMoveSpeed;
        }

        // Toggle viewfinder overlay (borders, corners, REC, frame counter)
        SetViewfinderHudVisible(hasCamera && cameraModeActive);

        if (frameCounterText != null)
            frameCounterText.text = $"FRAME {photosTaken:D4}";

        if (recText != null && cameraModeActive)
            recText.text = "\u25CF REC"; // ● REC

        RefreshHudText();
        RefreshHudIcons();
    }

    private void RefreshHudIcons()
    {
        if (viewfinderImage != null)
            viewfinderImage.enabled = hasCamera && cameraModeActive && viewfinderFrameSprite != null;
        if (shutterImage != null)
            shutterImage.enabled = hasCamera && cameraModeActive && shutterIconSprite != null;
        if (cameraIconImage != null)
            cameraIconImage.enabled = hasCamera && !cameraModeActive && cameraIconSprite != null;
    }

    private void TakePhoto()
    {
        filmRemaining--;
        photosTaken++;
        if (frameCounterText != null)
            frameCounterText.text = $"FILM {filmRemaining}/{maxFilm}";

        if (oneShotSource != null && shutterClip != null)
            oneShotSource.PlayOneShot(shutterClip, shutterVolume);

        Flash();

        OnPhotoTakenGlobal?.Invoke(this);

        if (saveScreenshots)
        {
            try
            {
                var dir = Path.Combine(Application.persistentDataPath, screenshotFolderName);
                Directory.CreateDirectory(dir);
                string fileName = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png";
                string path = Path.Combine(dir, fileName);
                ScreenCapture.CaptureScreenshot(path);
                SetStatusTemporary("Photo saved", 1.2f);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CodexPhotoCameraController] Failed to save screenshot: " + e.Message);
            }
        }
    }

    private void EnsureOneShotAudio()
    {
        oneShotSource = GetComponent<AudioSource>();
        if (oneShotSource == null)
            oneShotSource = gameObject.AddComponent<AudioSource>();

        oneShotSource.playOnAwake = false;
        oneShotSource.spatialBlend = 0f;
        oneShotSource.loop = false;
    }

    private void EnsureBwVolume()
    {
        // IMPORTANT: do NOT grab any random Volume in the scene (other systems may use Volumes too).
        // Create/own a dedicated child Volume for camera B/W mode.
        var existing = transform.Find("B/W Volume");
        if (existing != null)
            bwVolume = existing.GetComponent<Volume>();

        if (bwVolume == null)
        {
            var go = new GameObject("B/W Volume");
            go.transform.SetParent(transform, false);
            bwVolume = go.AddComponent<Volume>();
        }

        bwVolume.isGlobal = true;
        bwVolume.priority = 999;

        if (bwVolume.profile == null)
            bwVolume.profile = ScriptableObject.CreateInstance<VolumeProfile>();

        bwProfile = bwVolume.profile;

        if (!bwProfile.TryGet(out ColorAdjustments color))
            color = bwProfile.Add<ColorAdjustments>(true);
        color.saturation.Override(-100f);
        color.contrast.Override(20f);

        if (!bwProfile.TryGet(out Vignette vig))
            vig = bwProfile.Add<Vignette>(true);
        vig.intensity.Override(0.4f);
        vig.smoothness.Override(0.6f);

        if (!bwProfile.TryGet(out FilmGrain grain))
            grain = bwProfile.Add<FilmGrain>(true);
        grain.type.Override(FilmGrainLookup.Medium3);
        grain.intensity.Override(0.4f);
        grain.response.Override(0.6f);

        bwVolume.enabled = false;
    }

    private void EnsureHud()
    {
        if (hudCanvas != null) return;

        var hudGo = new GameObject("PhotoCameraHUD");
        hudGo.transform.SetParent(transform, false);

        hudCanvas = hudGo.AddComponent<Canvas>();
        hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        hudCanvas.sortingOrder = 1000;

        var scaler = hudGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        hudGo.AddComponent<GraphicRaycaster>();

        // ── Viewfinder border bars (black bars around edges) ──
        Color borderColor = new Color(0f, 0f, 0f, 0.85f);
        float barThick = 40f;

        borderTop = CreateBorderBar("BorderTop", hudCanvas.transform,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -barThick / 2f), new Vector2(0, barThick), borderColor);
        borderBottom = CreateBorderBar("BorderBottom", hudCanvas.transform,
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, barThick / 2f), new Vector2(0, barThick), borderColor);
        borderLeft = CreateBorderBar("BorderLeft", hudCanvas.transform,
            new Vector2(0, 0), new Vector2(0, 1), new Vector2(barThick / 2f, 0), new Vector2(barThick, 0), borderColor);
        borderRight = CreateBorderBar("BorderRight", hudCanvas.transform,
            new Vector2(1, 0), new Vector2(1, 1), new Vector2(-barThick / 2f, 0), new Vector2(barThick, 0), borderColor);

        // ── Corner brackets (L-shaped corners) ──
        float cornerSize = 60f;
        float cornerThick = 3f;
        Color cornerColor = new Color(1f, 1f, 1f, 0.7f);
        float inset = barThick + 10f;

        cornerTL = CreateCornerBracket("CornerTL", hudCanvas.transform, new Vector2(0, 1), new Vector2(inset, -inset), cornerSize, cornerThick, cornerColor, true, true);
        cornerTR = CreateCornerBracket("CornerTR", hudCanvas.transform, new Vector2(1, 1), new Vector2(-inset, -inset), cornerSize, cornerThick, cornerColor, false, true);
        cornerBL = CreateCornerBracket("CornerBL", hudCanvas.transform, new Vector2(0, 0), new Vector2(inset, inset), cornerSize, cornerThick, cornerColor, true, false);
        cornerBR = CreateCornerBracket("CornerBR", hudCanvas.transform, new Vector2(1, 0), new Vector2(-inset, inset), cornerSize, cornerThick, cornerColor, false, false);

        // ── REC indicator (top-left) ──
        recText = CreateText("REC", hudCanvas.transform, new Vector2(barThick + 15f, -(barThick + 10f)), TextAnchor.UpperLeft, 20);
        recText.color = new Color(1f, 0.2f, 0.2f, 0.9f);

        // ── Frame counter (top-right) ──
        frameCounterText = CreateText("FrameCount", hudCanvas.transform, new Vector2(0f, 0f), TextAnchor.UpperRight, 18);
        var fcRect = frameCounterText.GetComponent<RectTransform>();
        fcRect.anchorMin = new Vector2(1f, 1f);
        fcRect.anchorMax = new Vector2(1f, 1f);
        fcRect.pivot = new Vector2(1f, 1f);
        fcRect.anchoredPosition = new Vector2(-(barThick + 15f), -(barThick + 10f));
        frameCounterText.color = new Color(1f, 1f, 1f, 0.7f);

        // ── Status + hint text ──
        statusText = CreateText("Status", hudCanvas.transform, new Vector2(barThick + 15f, -(barThick + 35f)), TextAnchor.UpperLeft, 16);
        hintText = CreateText("Hints", hudCanvas.transform, new Vector2(0f, barThick + 14f), TextAnchor.LowerCenter, 16);

        // ── Viewfinder sprite (if provided) ──
        viewfinderImage = CreateFullScreenImage("Viewfinder", hudCanvas.transform);
        viewfinderImage.sprite = viewfinderFrameSprite;
        viewfinderImage.preserveAspect = true;
        viewfinderImage.color = Color.white;
        viewfinderImage.enabled = false;

        shutterImage = CreateAnchoredImage("ShutterIcon", hudCanvas.transform, new Vector2(0.5f, 0.06f), new Vector2(0.5f, 0.06f), new Vector2(64f, 64f), Vector2.zero);
        shutterImage.sprite = shutterIconSprite;
        shutterImage.preserveAspect = true;
        shutterImage.color = Color.white;
        shutterImage.enabled = false;

        cameraIconImage = CreateAnchoredImage("CameraIcon", hudCanvas.transform, new Vector2(0.02f, 0.90f), new Vector2(0.02f, 0.90f), new Vector2(64f, 64f), Vector2.zero);
        cameraIconImage.sprite = cameraIconSprite;
        cameraIconImage.preserveAspect = true;
        cameraIconImage.color = Color.white;
        cameraIconImage.enabled = false;

        // ── Flash overlay ──
        var flashGo = new GameObject("Flash");
        flashGo.transform.SetParent(hudCanvas.transform, false);
        var flashRect = flashGo.AddComponent<RectTransform>();
        flashRect.anchorMin = Vector2.zero;
        flashRect.anchorMax = Vector2.one;
        flashRect.sizeDelta = Vector2.zero;
        flashRect.anchoredPosition = Vector2.zero;
        flashImage = flashGo.AddComponent<Image>();
        flashImage.color = new Color(1f, 1f, 1f, 0f);
        flashImage.raycastTarget = false;

        // Start hidden
        SetViewfinderHudVisible(false);
    }

    private Image CreateBorderBar(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = sizeDelta;
        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private Image CreateCornerBracket(string name, Transform parent, Vector2 anchor, Vector2 offset,
        float size, float thick, Color color, bool leftSide, bool topSide)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);

        // Horizontal line
        var hGo = new GameObject("H");
        hGo.transform.SetParent(go.transform, false);
        var hRect = hGo.AddComponent<RectTransform>();
        hRect.anchorMin = hRect.anchorMax = anchor;
        hRect.pivot = new Vector2(leftSide ? 0f : 1f, topSide ? 1f : 0f);
        hRect.anchoredPosition = offset;
        hRect.sizeDelta = new Vector2(size, thick);
        var hImg = hGo.AddComponent<Image>();
        hImg.color = color;
        hImg.raycastTarget = false;

        // Vertical line
        var vGo = new GameObject("V");
        vGo.transform.SetParent(go.transform, false);
        var vRect = vGo.AddComponent<RectTransform>();
        vRect.anchorMin = vRect.anchorMax = anchor;
        vRect.pivot = new Vector2(leftSide ? 0f : 1f, topSide ? 1f : 0f);
        vRect.anchoredPosition = offset;
        vRect.sizeDelta = new Vector2(thick, size);
        var vImg = vGo.AddComponent<Image>();
        vImg.color = color;
        vImg.raycastTarget = false;

        return hImg; // return any image for enable/disable
    }

    private void SetViewfinderHudVisible(bool visible)
    {
        if (borderTop != null) borderTop.gameObject.SetActive(visible);
        if (borderBottom != null) borderBottom.gameObject.SetActive(visible);
        if (borderLeft != null) borderLeft.gameObject.SetActive(visible);
        if (borderRight != null) borderRight.gameObject.SetActive(visible);
        if (cornerTL != null) cornerTL.transform.parent.gameObject.SetActive(visible);
        if (cornerTR != null) cornerTR.transform.parent.gameObject.SetActive(visible);
        if (cornerBL != null) cornerBL.transform.parent.gameObject.SetActive(visible);
        if (cornerBR != null) cornerBR.transform.parent.gameObject.SetActive(visible);
        if (recText != null) recText.gameObject.SetActive(visible);
        if (frameCounterText != null) frameCounterText.gameObject.SetActive(visible);
    }

    private Image CreateFullScreenImage(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        var img = go.AddComponent<Image>();
        img.raycastTarget = false;
        return img;
    }

    private Image CreateAnchoredImage(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 size, Vector2 anchoredPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = anchoredPos;
        var img = go.AddComponent<Image>();
        img.raycastTarget = false;
        return img;
    }

    private Text CreateText(string name, Transform parent, Vector2 anchoredPos, TextAnchor anchor, int size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();

        if (anchor == TextAnchor.UpperLeft)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
        }
        else if (anchor == TextAnchor.LowerCenter)
        {
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
        }
        else
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
        }

        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = new Vector2(900f, 120f);

        var t = go.AddComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        t.fontSize = size;
        t.color = Color.white;
        t.alignment = anchor;
        t.raycastTarget = false;
        t.text = "";
        return t;
    }

    private void RefreshHudText()
    {
        if (statusText != null)
        {
            if (!hasCamera)
                statusText.text = "No Camera";
            else if (cameraModeActive)
                statusText.text = $"CAMERA [B/W]  Battery: {batteryCharge:F0}%  Film: {filmRemaining}";
            else
                statusText.text = "Camera Ready (C / Right Click)";
        }

        if (hintText != null)
        {
            if (!showHudHints)
            {
                hintText.text = "";
                return;
            }

            if (!hasCamera)
                hintText.text = "Find the camera to start taking photos";
            else if (cameraModeActive)
                hintText.text = "Left Click: Shutter   |   C / Right Click: Exit";
            else
                hintText.text = "C / Right Click: Use camera";
        }
    }

    private void Flash()
    {
        if (flashImage == null) return;
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        flashImage.color = new Color(1f, 1f, 1f, 0.9f);
        yield return new WaitForSecondsRealtime(0.05f);

        float t = 0f;
        const float dur = 0.25f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float a = Mathf.Lerp(0.9f, 0f, t / dur);
            flashImage.color = new Color(1f, 1f, 1f, a);
            yield return null;
        }

        flashImage.color = new Color(1f, 1f, 1f, 0f);
        flashRoutine = null;
    }

    private void SetStatusTemporary(string message, float seconds)
    {
        if (statusText == null) return;
        statusText.text = message;
        statusUntilTime = Time.unscaledTime + Mathf.Max(0.1f, seconds);
    }

    private Camera FindBestPlayerCamera()
    {
        var cams = GetComponentsInChildren<Camera>(true);
        if (cams == null || cams.Length == 0) return null;

        for (int i = 0; i < cams.Length; i++)
        {
            var c = cams[i];
            if (c == null) continue;
            if (c.enabled && c.gameObject.CompareTag("MainCamera"))
                return c;
        }

        for (int i = 0; i < cams.Length; i++)
        {
            var c = cams[i];
            if (c == null) continue;
            if (c.enabled)
                return c;
        }

        return cams[0];
    }
}
