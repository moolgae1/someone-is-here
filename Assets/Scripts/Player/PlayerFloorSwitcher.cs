using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerFloorSwitcher : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerMove playerMove;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private Transform floor1Root;
    [SerializeField] private Transform floor2Root;
    [SerializeField] private Transform stairs1F;
    [SerializeField] private Transform stairs2F;
    [SerializeField] private SpriteRenderer bounds1F;
    [SerializeField] private SpriteRenderer bounds2F;

    [Header("Interaction")]
    [SerializeField] private Key interactKey = Key.Space;
    [SerializeField] private float interactRadius = 2.2f;
    [SerializeField] private Vector2 arrivalOffset = new Vector2(0f, -1.6f);
    [SerializeField] private float switchCooldown = 0.25f;

    private int currentFloor = 1;
    private float nextSwitchTime;

    public int CurrentFloor => currentFloor;

    private void Awake()
    {
        if (playerMove == null) playerMove = GetComponent<PlayerMove>();
        if (targetCamera == null) targetCamera = Camera.main;

        if (floor1Root != null && floor2Root != null)
        {
            float midX = (floor1Root.position.x + floor2Root.position.x) * 0.5f;
            currentFloor = transform.position.x >= midX ? 2 : 1;
        }
    }

    private void Update()
    {
        if (Time.time < nextSwitchTime) return;
        Keyboard kb = Keyboard.current;
        if (kb == null || !kb[interactKey].wasPressedThisFrame) return;

        Transform activeStairs = currentFloor == 1 ? stairs1F : stairs2F;
        if (activeStairs == null) return;

        float distSqr = ((Vector2)transform.position - (Vector2)activeStairs.position).sqrMagnitude;
        if (distSqr > interactRadius * interactRadius) return;

        SwitchFloor(currentFloor == 1 ? 2 : 1);
    }

    public void SwitchFloor(int targetFloor)
    {
        targetFloor = targetFloor == 2 ? 2 : 1;
        Transform targetStairs = targetFloor == 1 ? stairs1F : stairs2F;
        Transform targetRoot = targetFloor == 1 ? floor1Root : floor2Root;
        SpriteRenderer targetBounds = targetFloor == 1 ? bounds1F : bounds2F;

        if (targetStairs == null || targetRoot == null) return;

        currentFloor = targetFloor;
        nextSwitchTime = Time.time + switchCooldown;

        Vector2 destination = (Vector2)targetStairs.position + arrivalOffset;
        if (playerMove != null)
        {
            playerMove.SetMapBounds(targetBounds);
            playerMove.TeleportTo(destination);
        }
        else
        {
            transform.position = new Vector3(destination.x, destination.y, transform.position.z);
        }

        Camera cam = targetCamera != null ? targetCamera : Camera.main;
        if (cam != null)
        {
            Vector3 camPos = cam.transform.position;
            cam.transform.position = new Vector3(targetRoot.position.x, targetRoot.position.y, camPos.z);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.55f, 1f, 0.85f, 0.8f);
        if (stairs1F != null) Gizmos.DrawWireSphere(stairs1F.position, interactRadius);
        if (stairs2F != null) Gizmos.DrawWireSphere(stairs2F.position, interactRadius);
    }
}
