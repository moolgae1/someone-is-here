using TMPro;
using UnityEngine;

namespace HouseParty.UI
{
    [DisallowMultipleComponent]
    public sealed class SpeechBubbleView : MonoBehaviour
    {
        [SerializeField] RectTransform rootRect;
        [SerializeField] CanvasGroup canvasGroup;
        [SerializeField] TMP_Text speakerText;
        [SerializeField] TMP_Text messageText;
        [SerializeField] UnityEngine.UI.LayoutElement messageLayout;
        [SerializeField] UnityEngine.UI.Image backgroundImage;
        [SerializeField] UnityEngine.UI.Image tailImage;
        [SerializeField] float maxMessageWidth = 360f;
        [SerializeField] float popInDuration = 0.14f;
        [SerializeField] float fadeOutDuration = 0.25f;
        [Tooltip("대사가 한 글자씩 나타나는 속도 (초당 글자 수). 0이면 한 번에 표시")]
        [SerializeField] float charactersPerSecond = 26f;
        float typingSeconds;

        float elapsed;
        float duration;
        bool active;
        bool visibleOnFloor = true;

        public bool IsActive => active;
        public RectTransform RootRect => rootRect != null ? rootRect : (RectTransform)transform;
        public string CurrentSpeaker => speakerText != null ? speakerText.text : string.Empty;
        public string CurrentMessage => messageText != null ? messageText.text : string.Empty;

        void Awake()
        {
            if (rootRect == null) rootRect = (RectTransform)transform;
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            DisableRaycasts();
            UseSharedFont();
        }

        // Bubbles use the same typeface as the HUD. The original font asset stays as the
        // fallback for glyphs Jua lacks, such as the ellipsis.
        static TMP_FontAsset sharedFont;
        static bool sharedFontTried;
        void UseSharedFont()
        {
            if (!sharedFontTried)
            {
                sharedFontTried = true;
                try
                {
                    var source = PartyFont.Round;
                    if (source != null) sharedFont = TMP_FontAsset.CreateFontAsset(source);
                    if (sharedFont != null && messageText != null && messageText.font != null)
                        sharedFont.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { messageText.font };
                }
                catch (System.Exception error)
                {
                    sharedFont = null;
                    Debug.LogWarning("말풍선 폰트를 바꾸지 못했습니다. " + error.Message, this);
                }
            }
            if (sharedFont == null) return;
            if (speakerText != null) speakerText.font = sharedFont;
            if (messageText != null) messageText.font = sharedFont;
        }

        public void ConfigureReferences(
            RectTransform root,
            CanvasGroup group,
            TMP_Text speaker,
            TMP_Text message,
            UnityEngine.UI.LayoutElement layout,
            UnityEngine.UI.Image background,
            UnityEngine.UI.Image tail)
        {
            rootRect = root;
            canvasGroup = group;
            speakerText = speaker;
            messageText = message;
            messageLayout = layout;
            backgroundImage = background;
            tailImage = tail;
            DisableRaycasts();
        }

        public void Show(string speakerName, Color speakerColor, string message, float displaySeconds)
        {
            if (speakerText != null)
            {
                speakerText.text = speakerName;
                speakerText.color = speakerColor;
            }

            if (messageText != null)
            {
                string formatted = FormatKeepAll(message);
                messageText.text = formatted;
                if (messageLayout != null)
                {
                    Vector2 measured = messageText.GetPreferredValues(formatted);
                    messageLayout.preferredWidth = measured.x > maxMessageWidth ? maxMessageWidth : -1f;
                }
            }

            // Lay the bubble out for the whole line, then reveal it letter by letter.
            int letters = string.IsNullOrEmpty(message) ? 0 : message.Length;
            typingSeconds = charactersPerSecond > 0f ? letters / charactersPerSecond : 0f;
            if (messageText != null) messageText.maxVisibleCharacters = typingSeconds > 0f ? 0 : 99999;
            elapsed = 0f;
            duration = Mathf.Max(0.5f, displaySeconds) + typingSeconds;
            active = true;
            visibleOnFloor = true;

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(RootRect);
            ApplyVisualState();
        }

        public void HideImmediate()
        {
            active = false;
            elapsed = 0f;
            duration = 0f;
            if (canvasGroup != null) canvasGroup.alpha = 0f;
            gameObject.SetActive(false);
        }

        public void SetVisibleOnFloor(bool visible)
        {
            if (visibleOnFloor == visible) return;
            visibleOnFloor = visible;
            if (active) gameObject.SetActive(visible);
        }

        public bool Tick(float deltaTime)
        {
            if (!active) return false;
            elapsed += deltaTime;
            if (elapsed >= duration)
            {
                HideImmediate();
                return false;
            }

            ApplyVisualState();
            return true;
        }

        public void SetAnchoredPositionAndTail(Vector2 anchoredPos, float tailOffsetX)
        {
            RootRect.anchoredPosition = anchoredPos;
            if (tailImage != null)
            {
                RectTransform tailRect = tailImage.rectTransform;
                float halfBody = Mathf.Max(0f, RootRect.rect.width * 0.5f - 22f);
                float clampedX = Mathf.Clamp(tailOffsetX, -halfBody, halfBody);
                tailRect.anchoredPosition = new Vector2(clampedX, tailRect.anchoredPosition.y);
            }
        }

        void ApplyVisualState()
        {
            float popT = popInDuration > 0f ? Mathf.Clamp01(elapsed / popInDuration) : 1f;
            float easedPop = 1f - (1f - popT) * (1f - popT);
            float scale = Mathf.Lerp(0.88f, 1f, easedPop);
            RootRect.localScale = new Vector3(scale, scale, 1f);

            float remaining = duration - elapsed;
            float fadeAlpha = fadeOutDuration > 0f && remaining < fadeOutDuration
                ? Mathf.Clamp01(remaining / fadeOutDuration)
                : 1f;
            float alpha = Mathf.Min(easedPop, fadeAlpha);

            if (canvasGroup != null) canvasGroup.alpha = alpha;
            if (messageText != null && typingSeconds > 0f)
            {
                float typed = Mathf.Max(0f, elapsed - popInDuration) * charactersPerSecond;
                // Line breaks added by FormatKeepAll count as characters too.
                messageText.maxVisibleCharacters = elapsed - popInDuration >= typingSeconds ? 99999 : (int)typed;
            }
        }

        string FormatKeepAll(string raw)
        {
            if (string.IsNullOrEmpty(raw) || messageText == null || raw.Contains("\n"))
                return raw;

            if (messageText.GetPreferredValues(raw).x <= maxMessageWidth)
                return raw;

            string[] words = raw.Split(' ');
            if (words.Length <= 1) return raw;

            var sb = new System.Text.StringBuilder(raw.Length + 4);
            string currentLine = words[0];

            for (int i = 1; i < words.Length; i++)
            {
                string candidate = currentLine + " " + words[i];
                if (messageText.GetPreferredValues(candidate).x <= maxMessageWidth)
                {
                    currentLine = candidate;
                }
                else
                {
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(currentLine);
                    currentLine = words[i];
                }
            }

            if (sb.Length > 0) sb.Append('\n');
            sb.Append(currentLine);
            return sb.ToString();
        }

        void DisableRaycasts()
        {
            if (backgroundImage != null) backgroundImage.raycastTarget = false;
            if (tailImage != null) tailImage.raycastTarget = false;
            if (speakerText != null) speakerText.raycastTarget = false;
            if (messageText != null) messageText.raycastTarget = false;
            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }
        }
    }
}
