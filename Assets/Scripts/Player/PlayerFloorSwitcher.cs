using UnityEngine;
using UnityEngine.InputSystem;
using HouseParty;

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
    [Tooltip("회차가 시작될 때 유령이 깨어나는 2층 월드 좌표")]
    [SerializeField] private Vector2 startPosition2F = new Vector2(23.61f, -.89f);

    [Header("Interaction")]
    [SerializeField] private Key interactKey = Key.Space;
    [SerializeField] private float interactRadius = 2.2f;
    [SerializeField] private Vector2 arrivalOffset = new Vector2(0f, -1.6f);
    [SerializeField] private float switchCooldown = 0.25f;

    private float nextSwitchTime;
    private PartySimulationManager party;

    public int CurrentFloor { get; private set; } = 2;
    internal Vector2 InteractionCenter => playerMove != null ? playerMove.InteractionCenter : (Vector2)transform.position;

    public bool InStairRange
    {
        get
        {
            Transform stairs = CurrentFloor == 1 ? stairs1F : stairs2F;
            return stairs != null &&
                (InteractionCenter - (Vector2)stairs.position).sqrMagnitude <= interactRadius * interactRadius;
        }
    }

    private void Awake()
    {
        party = FindAnyObjectByType<PartySimulationManager>();
        ResetToStart();
    }

    public void ResetToStart()
    {
        nextSwitchTime = 0f;
        MoveToFloor(2, startPosition2F, viaStairs: false);
    }

    private void Update()
    {
        // In the party scene, only the selected action receives the key press.
        if (party == null) HandleStairInput();
    }

    internal void HandleStairInput()
    {
        if (Time.time < nextSwitchTime || (party != null && !party.CanUseWorld)) return;
        Keyboard kb = Keyboard.current;
        if (kb == null || !kb[interactKey].wasPressedThisFrame || !InStairRange) return;
        SwitchFloor(CurrentFloor == 1 ? 2 : 1);
    }

    public void SwitchFloor(int targetFloor)
    {
        targetFloor = targetFloor == 2 ? 2 : 1;
        Transform targetStairs = targetFloor == 1 ? stairs1F : stairs2F;
        if (targetStairs == null) return;
        nextSwitchTime = Time.time + switchCooldown;
        MoveToFloor(targetFloor, (Vector2)targetStairs.position + arrivalOffset, viaStairs: true);
    }

    private void MoveToFloor(int floor, Vector2 destination, bool viaStairs)
    {
        // PartySimulationManager.OnEnable can reset the run before this component's Awake.
        if (playerMove == null) playerMove = GetComponent<PlayerMove>();
        if (targetCamera == null) targetCamera = Camera.main;
        CurrentFloor = floor;
        if (playerMove != null)
        {
            playerMove.SetMapBounds(floor == 1 ? bounds1F : bounds2F);
            playerMove.TeleportTo(destination, viaStairs);
        }
        else
        {
            transform.position = new Vector3(destination.x, destination.y, transform.position.z);
        }

        Transform targetRoot = floor == 1 ? floor1Root : floor2Root;
        if (targetCamera != null && targetRoot != null)
        {
            Vector3 center = targetRoot.position;
            center.z = targetCamera.transform.position.z;
            targetCamera.transform.position = center;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.55f, 1f, 0.85f, 0.8f);
        if (stairs1F != null) Gizmos.DrawWireSphere(stairs1F.position, interactRadius);
        if (stairs2F != null) Gizmos.DrawWireSphere(stairs2F.position, interactRadius);
    }
}
