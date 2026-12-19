using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMove : MonoBehaviour
{
    private enum Facing { Front = 0, Back = 1, Left = 2, Right = 3 }
    private static readonly int DirectionId = Animator.StringToHash("Direction");
    private Animator animator;
    private InputAction moveAction;

    // movement
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;
    [Tooltip("입력 해제 시, 속력이 0이 되기까지 걸리는 시간(초)")]
    [SerializeField] private float moveDecelTime = 0.2f;
    private bool canMove = true;

    [Header("Map Bounds")]
    [Tooltip("방 배경 SpriteRenderer를 연결하면 해당 영역 안으로 자동 제한됩니다.")]
    [SerializeField] private SpriteRenderer mapBoundsRenderer;
    [Tooltip("유령이 벽에 반쯤 걸치지 않도록 안쪽으로 두는 여백")]
    [SerializeField] private Vector2 boundsPadding = new Vector2(0.5f, 0.5f);

    private Vector2 velocity;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        moveAction = InputSystem.actions?.FindAction("Player/Move");
    }

    private void OnEnable()
    {
        moveAction?.Enable();
    }

    private void Update()
    {
        if (moveAction == null || !canMove) return;

        Vector2 moveInput = moveAction.ReadValue<Vector2>();
        if (moveInput.sqrMagnitude > 0f)
        {
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                Facing facing = Mathf.Abs(moveInput.x) >= Mathf.Abs(moveInput.y)
                    ? (moveInput.x < 0 ? Facing.Left : Facing.Right)
                    : (moveInput.y < 0 ? Facing.Front : Facing.Back);
                animator.SetInteger(DirectionId, (int)facing);
            }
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
        Vector2 min = (Vector2)bounds.min + boundsPadding;
        Vector2 max = (Vector2)bounds.max - boundsPadding;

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
    }

    public void TeleportTo(Vector2 targetPos)
    {
        velocity = Vector2.zero;
        Vector2 clamped = ClampToBounds(targetPos);
        transform.position = new Vector3(clamped.x, clamped.y, transform.position.z);
    }
}
