using HouseParty;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class TitleMenu : MonoBehaviour
{
    [SerializeField] Font regular, bold;
    [SerializeField] Texture2D[] sparkleFrames;
    RawImage sparkles;
    static readonly Color Ink = new Color32(23, 15, 31, 255);
    static readonly Color Plum = new Color32(48, 31, 50, 255);
    static readonly Color Paper = new Color32(255, 249, 229, 255);
    static readonly Color Aqua = new Color32(125, 249, 240, 255);
    static readonly Color Gold = new Color32(255, 226, 127, 255);
    static readonly Color Muted = new Color32(193, 177, 196, 255);

    Button[] titleButtons;
    GameObject previousSelection;
    RectTransform overlay, panel;

    void Awake()
    {
        // Same typeface as the game scene.
        if (PartyFont.Round) regular = bold = PartyFont.Round;
        titleButtons = GetComponentsInChildren<Button>();
        if (sparkleFrames == null || sparkleFrames.Length == 0) return;
        sparkles = GraphicAt<RawImage>(transform, "Title sparkles", 0, 0, 1190, 540, Color.clear);
        var rect = sparkles.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.anchoredPosition = new Vector2(-875, 294);
        rect.SetSiblingIndex(1); // Above the background, below the ghost, lettering and interactive UI.
    }

    void Update()
    {
        if (sparkles)
        {
            float phase = Mathf.Repeat(Time.unscaledTime * .72f, sparkleFrames.Length);
            int frame = (int)phase;
            sparkles.texture = sparkleFrames[frame];
            sparkles.color = new Color(.83f, 1f, 1f, .72f * Mathf.Sin(Mathf.PI * (phase - frame)));
        }
        if (!EventSystem.current || !EventSystem.current.enabled) return;
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
            Gamepad.current?.buttonEast.wasPressedThisFrame == true)
        {
            if (overlay) Close();
            else ShowQuit();
        }
    }

    public void ShowHelp()
    {
        if (!Open("게임 방법", 1060, 700)) return;
        Label(panel, "자정 전에 친구가 2층 옷장을 열게 해 보세요.", 60, 112, 940, 56, 35, Gold, true);
        Label(panel, "유령이 물건을 움직이면 친구들의 행동이 달라져요. 자정이 되면 밤 9시로 돌아갑니다.",
            60, 171, 960, 44, 24, Paper);
        Control(0, "WASD  /  방향키", "유령 이동");
        Control(1, "Space", "노란 테두리가 나타난 물건 조작 또는 계단 이용");
        Control(2, "Tab", "근처에 있는 다른 물건 선택");
        Control(3, "H  /  Esc", "기억 노트 열기  /  창 닫기 또는 일시정지");
        Control(4, "Enter", "엔딩을 본 뒤 새 회차 시작");
        ActionButton("닫기", 426, 594, Close).Select();
    }

    void Control(int index, string keys, string action)
    {
        int y = 245 + index * 64;
        Box(panel, "Key", 60, y, 245, 48, Ink);
        Label(panel, keys, 60, y, 245, 48, 24, Aqua, true, TextAnchor.MiddleCenter);
        Label(panel, action, 340, y, 660, 48, 26, Paper);
    }

    public void ShowRecords()
    {
        if (!Open("기록 보기", 1060, 700)) return;
        var endings = PartyActions.Data.Endings;
        int found = 0;
        for (int i = 0; i < endings.Length; i++)
        {
            var ending = endings[i];
            bool known = PartyProgress.IsDiscovered(ending.Ending);
            if (known) found++;
            int y = 194 + 96 * i;
            Box(panel, "Memory", 60, y, 940, 84, Ink);
            Box(panel, "Status", 60, y, 6, 84, known ? Gold : Muted);
            Label(panel, (i + 1).ToString("00"), 92, y, 68, 84, 24, known ? Gold : Muted, true);
            Label(panel, known ? ending.Name : "???", 170, y, 150, 84, 28, known ? Aqua : Muted, true);
            Label(panel, known ? ending.Discovery.Replace('\n', ' ') : "아직 발견하지 못한 엔딩",
                328, y, 650, 84, 23, known ? Paper : Muted);
        }
        Label(panel, $"발견한 엔딩    {found} / {endings.Length}", 60, 113, 940, 54, 31, Gold, true);
        if (PartyProgress.TrueEndingUnlocked)
        {
            ActionButton("닫기", 298, 594, Close);
            ActionButton(PartyProgress.TrueEndingSeen ? "진엔딩 다시 보기" : "진엔딩 보기",
                554, 594, PartySimulationManager.ReplayTrueEnding).Select();
        }
        else ActionButton("닫기", 426, 594, Close).Select();
    }

    public void ShowQuit()
    {
        if (!Open("나가기", 800, 370)) return;
        Label(panel, "게임을 종료할까요?", 40, 118, 720, 62, 36, Paper, true, TextAnchor.MiddleCenter);
        Label(panel, "발견한 엔딩은 기록에 남아요.", 40, 181, 720, 46, 24, Muted, false, TextAnchor.MiddleCenter);
        ActionButton("종료", 416, 258, Quit);
        ActionButton("취소", 176, 258, Close).Select();
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    bool Open(string title, int width, int height)
    {
        if (overlay) return false;
        previousSelection = EventSystem.current.currentSelectedGameObject;
        foreach (var button in titleButtons) button.interactable = false;

        var shade = Box(transform, "Dialog backdrop", 0, 0, 0, 0, new Color32(8, 4, 15, 190));
        shade.raycastTarget = true;
        overlay = shade.rectTransform;
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;

        // Title letters are SpriteRenderers at order 0, above the main Canvas (-1).
        var popupCanvas = overlay.gameObject.AddComponent<Canvas>();
        popupCanvas.overrideSorting = true;
        popupCanvas.sortingOrder = 1;
        overlay.gameObject.AddComponent<GraphicRaycaster>();

        panel = Box(overlay, title, 0, 0, width, height, Ink).rectTransform;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
        panel.anchoredPosition = Vector2.zero;
        Box(panel, "Rim", 6, 6, width - 12, height - 12, Aqua);
        Box(panel, "Paper", 10, 10, width - 20, height - 20, Plum);
        Box(panel, "Heading", 10, 10, width - 20, 85, Ink);
        Box(panel, "Star", 57, 34, 10, 38, Aqua);
        Box(panel, "Star", 43, 48, 38, 10, Aqua);
        Label(panel, title, 105, 10, width - 310, 84, 37, Paper, true);
        Label(panel, "Esc  닫기", width - 220, 10, 166, 84, 22, Muted, false, TextAnchor.MiddleRight);
        return true;
    }

    void Close()
    {
        overlay.gameObject.SetActive(false);
        Destroy(overlay.gameObject);
        overlay = null;
        foreach (var button in titleButtons) button.interactable = true;
        EventSystem.current.SetSelectedGameObject(previousSelection ? previousSelection : titleButtons[0].gameObject);
    }

    Button ActionButton(string caption, int x, int y, UnityAction callback)
    {
        Box(panel, "Shadow", x, y + 6, 208, 62, Ink);
        var face = Box(panel, caption, x, y, 208, 62, Color.white);
        face.raycastTarget = true;
        var button = face.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        var palette = button.colors;
        palette.normalColor = Paper;
        palette.selectedColor = palette.highlightedColor = Gold;
        palette.pressedColor = Aqua;
        button.colors = palette;
        Label(face.transform, caption, 0, 0, 208, 62, 26, Ink, true, TextAnchor.MiddleCenter);
        button.onClick.AddListener(callback);
        return button;
    }

    void Label(Transform parent, string value, int x, int y, int width, int height,
        int size, Color color, bool strong = false, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var label = GraphicAt<Text>(parent, "Text", x, y, width, height, color);
        label.font = strong ? bold : regular;
        label.fontSize = size;
        label.alignment = alignment;
        label.text = value;
    }

    static Image Box(Transform parent, string name, int x, int y, int width, int height, Color color) =>
        GraphicAt<Image>(parent, name, x, y, width, height, color);

    static T GraphicAt<T>(Transform parent, string name, int x, int y, int width, int height, Color color) where T : Graphic
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(T)) { layer = parent.gameObject.layer };
        var graphic = go.GetComponent<T>();
        graphic.raycastTarget = false;
        graphic.color = color;
        var rect = graphic.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, -y);
        return graphic;
    }
}
