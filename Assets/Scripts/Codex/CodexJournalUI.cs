using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Journal overlay — press TAB to open/close.
/// Shows collected evidence per floor, keys found, and objectives.
/// </summary>
[DisallowMultipleComponent]
public class CodexJournalUI : MonoBehaviour
{
    private bool isOpen;
    private Canvas journalCanvas;
    private Image background;
    private Text titleText;
    private Text[] floorTexts = new Text[4];
    private Text keysText;
    private Text objectiveText;
    private Text closeHintText;

    private void Update()
    {
        if (IsTabPressed())
            ToggleJournal();

        if (isOpen)
            RefreshContent();
    }

    private bool IsTabPressed()
    {
#if ENABLE_INPUT_SYSTEM
        try
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.tabKey.wasPressedThisFrame) return true;
        }
        catch { }
#endif
        try { return Input.GetKeyDown(KeyCode.Tab); } catch { return false; }
    }

    private void ToggleJournal()
    {
        isOpen = !isOpen;

        if (journalCanvas == null)
            CreateJournalUI();

        journalCanvas.gameObject.SetActive(isOpen);

        // Pause/unpause
        Time.timeScale = isOpen ? 0f : 1f;
        Cursor.lockState = isOpen ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = isOpen;
    }

    private void RefreshContent()
    {
        var gate = CodexFloorGateSystem.Instance;
        int req = 5;

        for (int f = 0; f < 4; f++)
        {
            if (floorTexts[f] == null) continue;
            int floor = f + 1;
            int evidence = gate != null ? gate.GetEvidenceOnFloor(floor) : 0;
            bool unlocked = gate != null ? gate.CanTravelToFloor(floor) : true;
            string status = unlocked ? "<color=#44ff44>UNLOCKED</color>" : "<color=#ff4444>LOCKED</color>";
            string floorName = floor switch
            {
                1 => "Floor 1 — The Presence",
                2 => "Floor 2 — Mind Games",
                3 => "Floor 3 — The Stalker",
                4 => "Terrace — Escape",
                _ => $"Floor {floor}"
            };
            floorTexts[f].text = $"{floorName}\n  Evidence: {evidence}/{req}  {status}";
        }

        // Keys
        var inv = GetComponent<WhisperingShadows.Systems.Inventory>();
        int keys = inv != null ? inv.KeysCollected : 0;
        if (keysText != null)
            keysText.text = $"Keys: {keys}/3";

        // Objective
        if (objectiveText != null)
        {
            int currentFloor = gate != null ? gate.GetCurrentFloor() : 1;
            int evidence = gate != null ? gate.GetEvidenceOnFloor(currentFloor) : 0;
            if (evidence >= req)
                objectiveText.text = "Find the key and take the elevator to the next floor.";
            else
                objectiveText.text = $"Photograph {req - evidence} more haunted events on this floor.";
        }
    }

    private void CreateJournalUI()
    {
        var go = new GameObject("JournalCanvas");
        go.transform.SetParent(transform, false);

        journalCanvas = go.AddComponent<Canvas>();
        journalCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        journalCanvas.sortingOrder = 1500;

        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        go.AddComponent<GraphicRaycaster>();

        // Dark background
        var bgGo = new GameObject("Background");
        bgGo.transform.SetParent(go.transform, false);
        var bgRt = bgGo.AddComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;
        background = bgGo.AddComponent<Image>();
        background.color = new Color(0.02f, 0.02f, 0.05f, 0.92f);
        background.raycastTarget = true;

        // Title
        titleText = MakeText("JOURNAL", go.transform, new Vector2(0.5f, 0.92f), 42, new Color(0.9f, 0.85f, 0.7f));

        // Floor entries
        float startY = 0.78f;
        for (int i = 0; i < 4; i++)
        {
            floorTexts[i] = MakeText("", go.transform, new Vector2(0.5f, startY - i * 0.14f), 22, new Color(0.8f, 0.8f, 0.8f));
            floorTexts[i].alignment = TextAnchor.MiddleLeft;
            var rt = floorTexts[i].GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.2f, startY - i * 0.14f - 0.05f);
            rt.anchorMax = new Vector2(0.8f, startY - i * 0.14f + 0.05f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        // Keys
        keysText = MakeText("Keys: 0/3", go.transform, new Vector2(0.5f, 0.2f), 28, new Color(1f, 0.85f, 0.3f));

        // Objective
        objectiveText = MakeText("", go.transform, new Vector2(0.5f, 0.13f), 20, new Color(0.6f, 0.8f, 1f));

        // Close hint
        closeHintText = MakeText("Press TAB to close", go.transform, new Vector2(0.5f, 0.04f), 16, new Color(0.5f, 0.5f, 0.5f));

        go.SetActive(false);
    }

    private Text MakeText(string content, Transform parent, Vector2 anchor, int size, Color color)
    {
        var go = new GameObject(content.Length > 0 ? content : "Text");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1000f, 80f);
        rt.anchoredPosition = Vector2.zero;

        var t = go.AddComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
              ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        t.fontSize = size;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = color;
        t.text = content;
        t.raycastTarget = false;
        t.supportRichText = true;
        return t;
    }
}
