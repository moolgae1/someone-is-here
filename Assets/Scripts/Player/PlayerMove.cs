using UnityEngine;
using UnityEngine.InputSystem;
using HouseParty;

public class PlayerMove : MonoBehaviour
{
    private InputAction moveAction;
    private PartySprite visuals;
    private PartySimulationManager party;

    [Tooltip("유령의 앞·왼쪽·뒤 방향 이미지를 각각 01~04 순서로 연결합니다. 오른쪽은 왼쪽을 반전합니다.")]
    [SerializeField] internal Sprite[] ghostFrames;

    // movement
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;
    [Tooltip("입력 해제 시, 속력이 0이 되기까지 걸리는 시간(초)")]
    [SerializeField] private float moveDecelTime = 0.2f;
    private bool canMove = true;

    [Header("Map Bounds")]
    [Tooltip("방 배경 SpriteRenderer를 연결하면 해당 영역 안으로 자동 제한됩니다.")]
    [SerializeField] private SpriteRenderer mapBoundsRenderer;
    [Tooltip("유령 스프라이트 가장자리와 방 경계 사이의 여백")]
    [SerializeField] private Vector2 boundsPadding = new Vector2(.2f, .25f);

    private Vector2 velocity;
    private Vector2 halfSize, centerOffset;
    internal Vector2 InteractionCenter => (Vector2)transform.position + centerOffset;

    private void Awake()
    {
        party = FindAnyObjectByType<PartySimulationManager>();
        SetMapBounds(mapBoundsRenderer);
        visuals = gameObject.AddComponent<PartySprite>();
        moveAction = InputSystem.actions?.FindAction("Player/Move");
    }

    public void Interact(int objectId, Vector2 target) => visuals?.Interact(objectId, target);

    private void OnEnable()
    {
        moveAction?.Enable();
    }

    private void Update()
    {
        if (moveAction == null || !canMove || (party && !party.CanUseWorld))
        {
            velocity = Vector2.zero;
            return;
        }

        Vector2 moveInput = moveAction.ReadValue<Vector2>();
        if (moveInput.sqrMagnitude > 0f)
        {
            visuals.FaceMovement(moveInput);
            velocity = Vector2.ClampMagnitude(moveInput, 1f) * moveSpeed;
        }
        else if (moveDecelTime > 0f)
        {
            float decelRate = moveSpeed / moveDecelTime;
            velocity = Vector2.MoveTowards(velocity, Vector2.zero, decelRate * Time.deltaTime);
        }
        else velocity = Vector2.zero;

        Vector2 nextPos = (Vector2)transform.position + (Vector2)(velocity * Time.deltaTime);
        // 벽 밖으로 나가는것 방지
        nextPos = ClampToBounds(nextPos);
        transform.position = nextPos;
    }

    // 벽 탈출 방지 함수
    private Vector2 ClampToBounds(Vector2 pos)
    {
        if (mapBoundsRenderer == null)
            return pos;

        Bounds bounds = mapBoundsRenderer.bounds;
        Vector2 min = (Vector2)bounds.min + boundsPadding + halfSize - centerOffset;
        Vector2 max = (Vector2)bounds.max - boundsPadding - halfSize - centerOffset;

        if (min.x <= max.x)
        {
            float clampedX = Mathf.Clamp(pos.x, min.x, max.x);
            if (!Mathf.Approximately(clampedX, pos.x))
                velocity.x = 0f;
            pos.x = clampedX;
        }

        if (min.y <= max.y)
        {
            float clampedY = Mathf.Clamp(pos.y, min.y, max.y);
            if (!Mathf.Approximately(clampedY, pos.y))
                velocity.y = 0f;
            pos.y = clampedY;
        }

        return pos;
    }

    public void SetMapBounds(SpriteRenderer boundsRenderer)
    {
        mapBoundsRenderer = boundsRenderer;
        // All 12 frames share a canvas and pivot. Ignore animation changes when aiming.
        if (ghostFrames == null || ghostFrames.Length == 0 || !ghostFrames[0]) return;
        var frame = ghostFrames[0];
        Vector2 units = (Vector2)transform.lossyScale / frame.pixelsPerUnit;
        halfSize = Vector2.Scale(frame.rect.size * .5f, units);
        centerOffset = halfSize - Vector2.Scale(frame.pivot, units);
    }

    public void TeleportTo(Vector2 targetPos, bool viaStairs = true)
    {
        velocity = Vector2.zero;
        Vector2 clamped = ClampToBounds(targetPos);
        transform.position = new Vector3(clamped.x, clamped.y, transform.position.z);
        if (viaStairs) Interact(13, clamped + Vector2.up);
    }
}
