using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public static CameraFollow Singleton { get; private set; }

    [SerializeField] private Highlighter highlighter;

    public enum CameraMode { FirstPerson, IsometricPlayer, IsometricFixed }
    [SerializeField] public CameraMode currentMode = CameraMode.FirstPerson;

    [Header("Camera Settings")]
    [SerializeField] private float smoothSpeed = 5f;
    private Vector3 currentVelocity;

    [Header("Isometric Player Follow")]
    [SerializeField] private Vector3 playerOffset = new Vector3(0f, 10f, -10f);

    [Header("Isometric Fixed View")]
    [SerializeField] private Vector3 fixedPosition = new Vector3(0f, 15f, -10f);
    [SerializeField] private Vector3 fixedLookAt = Vector3.zero;
    [SerializeField] private float heightOffset;

    [Header("First Person")]
    [SerializeField] private Vector3 fpOffset = new Vector3(0f, 0.5f, 0f);

    private Transform playerTarget;
    private Player player;

    private void Awake()
    {
        if (Singleton == null)
        {
            Singleton = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void LateUpdate()
    {
        if (player != null)
        {
            switch (currentMode)
            {
                case CameraMode.FirstPerson:
                    UpdateFirstPerson();
                    break;
                case CameraMode.IsometricPlayer:
                    UpdateIsometricPlayer();
                    break;
                case CameraMode.IsometricFixed:
                    UpdateIsometricFixed();
                    break;
            }

            // Update highlighting
            if (highlighter != null)
            {
                highlighter.UpdateHighlightable(transform.position, transform.forward, player);
            }
        }
    }

    private void UpdateFirstPerson()
    {
        if (playerTarget == null) return;

        transform.position = playerTarget.position + playerTarget.TransformDirection(fpOffset);
        transform.rotation = playerTarget.rotation;
    }

    private void UpdateIsometricPlayer()
    {
        if (playerTarget == null) return;

        Vector3 desiredPosition = playerTarget.position + playerOffset;

        transform.position = Vector3.SmoothDamp(
            transform.position,
            desiredPosition,
            ref currentVelocity,
            smoothSpeed * Time.deltaTime
        );

        transform.LookAt(playerTarget.position);
    }

    private void UpdateIsometricFixed()
    {
        // CORRECTED: Apply height offset only to the target position
        Vector3 targetPosition = fixedPosition + Vector3.up * heightOffset;

        transform.position = Vector3.SmoothDamp(
            transform.position,
            targetPosition,
            ref currentVelocity,
            smoothSpeed * Time.deltaTime
        );

        // Look at the target point (with optional height offset for lookAt if needed)
        transform.LookAt(fixedLookAt);
    }

    // Public methods
    public void ToggleCameraMode()
    {
        currentMode = currentMode switch
        {
            CameraMode.FirstPerson => CameraMode.IsometricPlayer,
            CameraMode.IsometricPlayer => CameraMode.IsometricFixed,
            CameraMode.IsometricFixed => CameraMode.FirstPerson,
            _ => CameraMode.FirstPerson
        };
    }

    public void SetCameraMode(CameraMode mode)
    {
        currentMode = mode;
    }

    public void LookAtPuzzleCenter()
    {
        SetCameraMode(CameraMode.IsometricFixed);
    }

    public void LookAtPlayer()
    {
        SetCameraMode(CameraMode.IsometricPlayer);
    }

    public CameraMode GetCurrentMode()
    {
        return currentMode;
    }

    public void SetTarget(Transform target, Player player)
    {
        playerTarget = target;
        this.player = player;
    }

    public void SetFixedView(Vector3 position, Vector3 lookAt)
    {
        fixedPosition = position;
        fixedLookAt = lookAt;
    }
}