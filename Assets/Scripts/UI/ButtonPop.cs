using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class ButtonPop : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler
{
    [SerializeField, Range(1f, 1.25f)] private float hoverScale = 1.06f;
    [SerializeField, Range(0.8f, 1f)] private float pressedScale = 0.97f;
    [SerializeField, Min(0.01f)] private float duration = 0.13f;

    private RectTransform rect;
    private Selectable button;
    private Vector3 originalScale;
    private bool hovered, pressed;
    private float current = 1f, from, target = 1f, elapsed;

    private void OnEnable()
    {
        rect = transform as RectTransform;
        button = GetComponent<Selectable>();
        originalScale = transform.localScale;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        if (button && button.IsInteractable()) button.Select();
    }

    public void OnPointerExit(PointerEventData eventData) => hovered = false;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            pressed = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            pressed = false;
    }

    private void Update()
    {
        bool focused = EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject;
        bool active = (focused || hovered) && (!button || (button.isActiveAndEnabled && button.IsInteractable()));
        float next = active ? (pressed ? pressedScale : hoverScale) : 1f;
        if (next != target)
        {
            from = current;
            target = next;
            elapsed = 0f;
        }

        if (current == target) return;
        elapsed += Time.unscaledDeltaTime;
        float time = target == pressedScale ? duration * 0.5f : duration;
        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.001f, time));
        ApplyScale(t >= 1f ? target : Mathf.SmoothStep(from, target, t));
    }

    private void ApplyScale(float factor)
    {
        // 좌상단 피벗인 UI도 버튼 중심을 기준으로 확대한다.
        if (rect)
        {
            Vector3 center = Vector3.Scale(rect.rect.center, originalScale);
            rect.anchoredPosition3D += rect.localRotation * (center * (current - factor));
        }
        transform.localScale = new Vector3(originalScale.x * factor, originalScale.y * factor, originalScale.z);
        current = factor;
    }

    private void OnDisable()
    {
        if (current != 1f) ApplyScale(1f);
        hovered = pressed = false;
        target = 1f;
    }
}
