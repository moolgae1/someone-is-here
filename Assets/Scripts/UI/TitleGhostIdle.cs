using UnityEngine;

public class TitleGhostIdle : MonoBehaviour
{
    [SerializeField, Min(0f), Tooltip("위아래 이동 폭 (이미지 높이의 비율)")]
    private float amplitude = 0.04f;

    [SerializeField, Min(0.1f), Tooltip("한 번 왕복하는 시간(초)")]
    private float period = 2.6f;

    [SerializeField, Min(0f), Tooltip("활성화 후 움직이기까지 기다리는 시간(초)")]
    private float startDelay = 0f;

    private float motionStartTime;
    private RectTransform rect;
    private SpriteRenderer sprite;
    private Vector3 origin;
    private float phase;

    private void OnEnable()
    {
        rect = transform as RectTransform;
        sprite = GetComponent<SpriteRenderer>();
        origin = rect ? rect.anchoredPosition3D : transform.localPosition;
        phase = 0f;
        motionStartTime = Time.unscaledTime + startDelay;
    }

    private void Update()
    {
        if (Time.unscaledTime < motionStartTime) return;

        float height = rect ? rect.rect.height : sprite && sprite.sprite ? sprite.sprite.bounds.size.y : 1f;
        phase = Mathf.Repeat(phase + Time.unscaledDeltaTime / Mathf.Max(period, 0.1f), 1f);
        float offset = Mathf.Sin(phase * 2f * Mathf.PI) * amplitude * height * Mathf.Abs(transform.localScale.y);
        SetHeight(origin.y + offset);
    }

    private void OnDisable() => SetHeight(origin.y);

    private void SetHeight(float y)
    {
        Vector3 position = rect ? rect.anchoredPosition3D : transform.localPosition;
        position.y = y;
        if (rect) rect.anchoredPosition3D = position;
        else transform.localPosition = position;
    }
}
