using System.Collections.Generic;
using UnityEngine;

namespace HouseParty.UI
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    public sealed class SpeechBubbleController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] PartySimulationManager simulationManager;
        [SerializeField] Camera targetCamera;
        [SerializeField] RectTransform canvasRect;
        [SerializeField] SpeechBubbleView bubblePrefab;

        [Header("Placement")]
        [SerializeField] Vector3 worldHeadOffset = new Vector3(0f, 0.82f, 0f);
        [SerializeField] Vector2 screenSafeMargin = new Vector2(28f, 28f);
        [SerializeField] float floor2ThresholdX = 12.5f;

        [Header("Timing")]
        [SerializeField] bool singleBubbleMode = true;
        [SerializeField] float baseDisplaySeconds = 2.6f;
        [SerializeField] float secondsPerChar = 0.045f;
        [SerializeField] float maxDisplaySeconds = 4.2f;

        static readonly Dictionary<Guest, (string label, Color color)> SpeakerPalette = new()
        {
            [Guest.Jamie] = ("제이미", new Color(0.247f, 0.318f, 0.459f, 1f)), // #3F5175
            [Guest.Dylan] = ("딜런", new Color(0.651f, 0.110f, 0.204f, 1f)),   // #A61C34
            [Guest.Jess]  = ("제스", new Color(0.102f, 0.459f, 0.369f, 1f)),   // #1A755E
            [Guest.Noah]  = ("노아", new Color(0.290f, 0.259f, 0.600f, 1f)),   // #4A4299
            [Guest.Max]   = ("맥스", new Color(0.690f, 0.369f, 0.024f, 1f)),   // #B05E06
        };

        readonly Dictionary<Guest, SpeechBubbleView> pool = new();
        readonly Dictionary<Guest, PartyNpc> speakers = new();
        bool initialized;
        int lastSimTick = -1;

        void Awake()
        {
            if (canvasRect == null) canvasRect = GetComponent<RectTransform>();
            if (targetCamera == null) targetCamera = Camera.main;
            EnsurePool();
        }

        void OnEnable()
        {
            if (simulationManager != null)
            {
                simulationManager.Dialogue += ShowDialogue;
            }
        }

        void OnDisable()
        {
            if (simulationManager != null)
            {
                simulationManager.Dialogue -= ShowDialogue;
            }
        }

        public void ShowDialogue(PartyNpc npc, string line)
        {
            if (npc == null || string.IsNullOrWhiteSpace(line)) return;
            EnsurePool();
            if (!pool.TryGetValue(npc.identity, out SpeechBubbleView view) || view == null) return;

            (string label, Color color) style = SpeakerPalette.TryGetValue(npc.identity, out var entry)
                ? entry
                : (npc.name, new Color(0.106f, 0.090f, 0.165f, 1f));

            float duration = Mathf.Clamp(baseDisplaySeconds + line.Length * secondsPerChar, baseDisplaySeconds, maxDisplaySeconds);
            if (singleBubbleMode) HideAll();
            if (simulationManager != null && simulationManager.State != null)
                lastSimTick = simulationManager.State.Now;
            speakers[npc.identity] = npc;
            view.Show(style.label, style.color, line, duration);
            UpdateBubblePlacement(npc, view, GetCameraFloor());
        }

        public void HideAll()
        {
            foreach (var kvp in pool)
            {
                if (kvp.Value != null) kvp.Value.HideImmediate();
            }
        }

        public SpeechBubbleView GetBubbleView(Guest guest)
        {
            EnsurePool();
            return pool.TryGetValue(guest, out SpeechBubbleView view) ? view : null;
        }

        void LateUpdate()
        {
            if (canvasRect == null) return;
            if (simulationManager != null && simulationManager.State != null)
            {
                int now = simulationManager.State.Now;
                if (lastSimTick > now) HideAll();
                lastSimTick = now;
            }
            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null) return;

            int currentFloor = cam.transform.position.x >= floor2ThresholdX ? 2 : 1;
            // Cinematics hold the party clock but lines still play.
            float dt = simulationManager != null && simulationManager.Paused && !simulationManager.InCinematic ? 0f : Time.deltaTime;

            foreach (var kvp in pool)
            {
                SpeechBubbleView view = kvp.Value;
                if (view == null || !view.IsActive) continue;
                if (!view.Tick(dt)) continue;

                if (speakers.TryGetValue(kvp.Key, out PartyNpc npc) && npc != null)
                {
                    UpdateBubblePlacement(npc, view, currentFloor);
                }
            }
        }

        int GetCameraFloor()
        {
            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            return cam != null && cam.transform.position.x >= floor2ThresholdX ? 2 : 1;
        }

        void UpdateBubblePlacement(PartyNpc npc, SpeechBubbleView view, int currentFloor)
        {
            bool sameFloor = npc.Floor == currentFloor;
            view.SetVisibleOnFloor(sameFloor);
            if (!sameFloor) return;

            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null || canvasRect == null) return;

            Vector3 worldPos = npc.transform.position + worldHeadOffset;
            if (simulationManager != null)
                worldPos.y += (simulationManager.characterScale - 1f) * 1.08f;
            Vector3 screenPos = cam.WorldToScreenPoint(worldPos);
            if (screenPos.z < 0f)
            {
                view.SetVisibleOnFloor(false);
                return;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPos, null, out Vector2 localPos))
                return;

            // The overlay canvas spans the display, including the black bars.
            Rect viewport = cam.rect;
            Rect canvas = canvasRect.rect;
            Rect bounds = new Rect(Rect.NormalizedToPoint(canvas, viewport.min),
                Vector2.Scale(canvas.size, viewport.size));
            Vector2 bubbleSize = view.RootRect.rect.size;
            float halfW = bubbleSize.x * 0.5f;
            float height = bubbleSize.y;

            float minX = bounds.xMin + screenSafeMargin.x + halfW;
            float maxX = bounds.xMax - screenSafeMargin.x - halfW;
            float minY = bounds.yMin + screenSafeMargin.y;
            float maxY = bounds.yMax - screenSafeMargin.y - height;

            Vector2 clamped = new Vector2(
                minX <= maxX ? Mathf.Clamp(localPos.x, minX, maxX) : 0f,
                minY <= maxY ? Mathf.Clamp(localPos.y, minY, maxY) : 0f);

            float tailOffsetX = localPos.x - clamped.x;
            view.SetAnchoredPositionAndTail(clamped, tailOffsetX);
        }

        void EnsurePool()
        {
            if (initialized) return;
            initialized = true;

            if (bubblePrefab == null || canvasRect == null) return;

            foreach (Guest guest in System.Enum.GetValues(typeof(Guest)))
            {
                SpeechBubbleView instance = Instantiate(bubblePrefab, canvasRect, false);
                instance.name = $"SpeechBubble_{guest}";
                instance.HideImmediate();
                pool[guest] = instance;
            }
        }
    }
}
