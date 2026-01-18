using Fusion;
using System.Collections.Generic;
using UnityEngine;

public class MovingObject : NetworkBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private Transform pointA;
    [SerializeField] private Transform pointB;
    [SerializeField] private float speed = 5f;
    [SerializeField] private AnimationCurve movementCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [SerializeField] private bool rotateToFaceDirection = false;
    [SerializeField] private float rotationSpeed = 5f;

    [Header("Chase Settings")]
    [SerializeField] private bool chasePlayers = false;
    [SerializeField] private float detectionRadius = 10f;
    [SerializeField] private float chaseSpeedMultiplier = 1.5f;
    [SerializeField] private float chaseRotationSpeed = 10f;
    [SerializeField] private LayerMask playerLayerMask;
    [SerializeField] private float maxChaseDistance = 30f;
    [SerializeField] private float returnToPathDelay = 2f;

    [Networked] private float JourneyFraction { get; set; }
    [Networked] private int Direction { get; set; } = 1;
    [Networked] private TickTimer PauseTimer { get; set; }
    [Networked] private TickTimer ReturnToPathTimer { get; set; }
    [Networked] private bool IsPaused { get; set; }
    [Networked] private bool IsChasing { get; set; }
    [Networked] private bool IsReturningToPath { get; set; }
    [Networked] private Vector3 ChaseTargetPosition { get; set; }
    [Networked] private PlayerRef ChaseTargetPlayer { get; set; }
    [Networked] private Vector3 LastPathPosition { get; set; }
    [Networked] private float CurrentSpeed { get; set; }

    private Vector3 targetPosition;
    private Collider[] detectedPlayers = new Collider[10];
    private List<Player> playersInRange = new List<Player>();

    public override void Spawned()
    {
        if (pointA == null || pointB == null)
        {
            Debug.LogError("MovingObject: PointA and PointB must be assigned!");
            enabled = false;
            return;
        }

        transform.position = pointA.position;
        JourneyFraction = 0f;
        CurrentSpeed = speed;
        LastPathPosition = pointA.position;
    }

    public override void FixedUpdateNetwork()
    {
        if (pointA == null || pointB == null || IsPaused) return;

        if (WorldManager.Singleton.IsFrozen) return;

        // Check for players if chasing is enabled
        if (chasePlayers && HasStateAuthority)
        {
            CheckForPlayers();
        }

        // Handle movement based on state
        if (IsChasing)
        {
            HandleChaseMovement();
        }
        else if (IsReturningToPath)
        {
            HandleReturnToPath();
        }
        else
        {
            HandlePatrolMovement();
        }

        // Check return timer
        if (IsChasing && ReturnToPathTimer.Expired(Runner))
        {
            StartReturnToPath();
        }
    }

    private void HandlePatrolMovement()
    {
        // Reset to normal speed
        CurrentSpeed = speed;

        // Calculate movement
        float distance = Vector3.Distance(pointA.position, pointB.position);
        if (distance <= 0) return;

        // Update journey fraction
        JourneyFraction += Direction * (Runner.DeltaTime * speed / distance);

        // Clamp journey fraction
        JourneyFraction = Mathf.Clamp01(JourneyFraction);

        // Apply easing curve
        float easedFraction = movementCurve.Evaluate(JourneyFraction);

        // Calculate new position
        targetPosition = Vector3.Lerp(pointA.position, pointB.position, easedFraction);
        transform.position = targetPosition;
        LastPathPosition = targetPosition;

        // Handle rotation if enabled
        if (rotateToFaceDirection)
        {
            Vector3 moveDirection = (pointB.position - pointA.position).normalized * Direction;
            if (moveDirection.magnitude > 0.1f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(moveDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Runner.DeltaTime);
            }
        }

        // Handle direction change at endpoints
        if (JourneyFraction >= 1f)
        {
            Direction = -1;
        }
        else if (JourneyFraction <= 0f)
        {
            Direction = 1;
        }
    }

    private void HandleChaseMovement()
    {
        // Set chase speed
        CurrentSpeed = speed * chaseSpeedMultiplier;

        // Move towards chase target
        Vector3 directionToTarget = (ChaseTargetPosition - transform.position).normalized;
        targetPosition = transform.position + directionToTarget * (CurrentSpeed * Runner.DeltaTime);
        transform.position = targetPosition;

        // Rotate to face chase target
        if (rotateToFaceDirection)
        {
            if (directionToTarget.magnitude > 0.1f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(directionToTarget);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, chaseRotationSpeed * Runner.DeltaTime);
            }
        }

        // Check if we're too far from path
        float distanceFromPath = Vector3.Distance(transform.position, LastPathPosition);
        if (distanceFromPath > maxChaseDistance)
        {
            StartReturnToPath();
        }
    }

    private void HandleReturnToPath()
    {
        // Move back to last path position
        Vector3 directionToPath = (LastPathPosition - transform.position).normalized;
        targetPosition = transform.position + directionToPath * (CurrentSpeed * Runner.DeltaTime);
        transform.position = targetPosition;

        // Rotate to face return direction
        if (rotateToFaceDirection)
        {
            if (directionToPath.magnitude > 0.1f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(directionToPath);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Runner.DeltaTime);
            }
        }

        // Check if we've returned close enough to the path
        float distanceToPath = Vector3.Distance(transform.position, LastPathPosition);
        if (distanceToPath < 0.5f)
        {
            IsReturningToPath = false;
            IsChasing = false;

            // Resume patrol from closest point
            float distanceToA = Vector3.Distance(transform.position, pointA.position);
            float distanceToB = Vector3.Distance(transform.position, pointB.position);

            if (distanceToA < distanceToB)
            {
                JourneyFraction = 0f;
                Direction = 1;
            }
            else
            {
                JourneyFraction = 1f;
                Direction = -1;
            }
        }
    }

    private void CheckForPlayers()
    {
        if (!chasePlayers || IsReturningToPath) return;

        // Clear previous list
        playersInRange.Clear();

        // Use Physics.OverlapSphere to detect players
        int playerCount = Physics.OverlapSphereNonAlloc(
            transform.position,
            detectionRadius,
            detectedPlayers,
            playerLayerMask,
            QueryTriggerInteraction.Collide
        );

        // Check if we have any players in range
        bool hasPlayersInRange = false;
        Player closestPlayer = null;
        Vector3 closestPlayerPosition = Vector3.zero;
        PlayerRef closestPlayerRef = default;
        float closestDistance = float.MaxValue;

        for (int i = 0; i < playerCount; i++)
        {
            if (detectedPlayers[i].TryGetComponent<Player>(out Player player))
            {
                // Skip caged players or frozen players
                if (player.IsCaged || player.IsMovementFrozen) continue;

                float distance = Vector3.Distance(transform.position, detectedPlayers[i].transform.position);
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestPlayer = player;
                    closestPlayerPosition = detectedPlayers[i].transform.position;
                    closestPlayerRef = player.Object.InputAuthority;
                }

                playersInRange.Add(player);
                hasPlayersInRange = true;
            }
        }

        if (hasPlayersInRange)
        {
            if (!IsChasing && closestPlayer != null)
            {
                StartChase(closestPlayerPosition, closestPlayerRef);
            }
            else if (IsChasing && closestPlayer != null)
            {
                // Update chase target position
                ChaseTargetPosition = closestPlayerPosition;
                ChaseTargetPlayer = closestPlayerRef;
                ReturnToPathTimer = TickTimer.CreateFromSeconds(Runner, returnToPathDelay);
            }
        }
        else if (IsChasing)
        {
            // No players in range, but still chasing (target might have left radius)
            // Continue chasing last known position
        }
    }

    private void StartChase(Vector3 targetPosition, PlayerRef targetPlayer)
    {
        IsChasing = true;
        IsReturningToPath = false;
        ChaseTargetPosition = targetPosition;
        ChaseTargetPlayer = targetPlayer;
        ReturnToPathTimer = TickTimer.CreateFromSeconds(Runner, returnToPathDelay);

        // Store where we left the path
        LastPathPosition = transform.position;
    }

    private void StartReturnToPath()
    {
        IsChasing = false;
        IsReturningToPath = true;
        ReturnToPathTimer = TickTimer.None;
    }

    public void SetPaused(bool paused, float pauseDuration = 0f)
    {
        if (HasStateAuthority)
        {
            IsPaused = paused;
            if (pauseDuration > 0)
            {
                PauseTimer = TickTimer.CreateFromSeconds(Runner, pauseDuration);
            }
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (pointA == null || pointB == null) return;

        // Draw patrol path
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(pointA.position, 0.3f);
        Gizmos.DrawWireSphere(pointB.position, 0.3f);

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(pointA.position, pointB.position);

        // Draw movement curve visualization
        Vector3 prevPos = pointA.position;
        for (int i = 1; i <= 20; i++)
        {
            float t = i / 20f;
            float easedT = movementCurve.Evaluate(t);
            Vector3 pos = Vector3.Lerp(pointA.position, pointB.position, easedT);
            Gizmos.DrawLine(prevPos, pos);
            prevPos = pos;
        }

        // Draw detection sphere
        if (chasePlayers)
        {
            Gizmos.color = IsChasing ? Color.red : new Color(1f, 0.5f, 0f, 0.5f); // Orange when not chasing
            Gizmos.DrawWireSphere(transform.position, detectionRadius);

            // Draw max chase distance
            if (Application.isPlaying && IsChasing)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(LastPathPosition, maxChaseDistance);

                // Draw line to chase target
                Gizmos.color = Color.red;
                Gizmos.DrawLine(transform.position, ChaseTargetPosition);
            }
        }

        // Draw current state indicator
        if (Application.isPlaying)
        {
            Vector3 indicatorPos = transform.position + Vector3.up * 2;

            if (IsChasing)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(indicatorPos, 0.3f);
            }
            else if (IsReturningToPath)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(indicatorPos, 0.3f);
            }
            else
            {
                Gizmos.color = Color.green;
                Gizmos.DrawWireSphere(indicatorPos, 0.2f);
            }
        }
    }
#endif

    // Public methods for other scripts to interact with
    public void ForceStartChase(Vector3 targetPosition)
    {
        if (HasStateAuthority)
        {
            StartChase(targetPosition, default);
        }
    }

    public void ForceReturnToPath()
    {
        if (HasStateAuthority)
        {
            StartReturnToPath();
        }
    }

    public bool IsCurrentlyChasing()
    {
        return IsChasing;
    }

    public Vector3 GetChaseTargetPosition()
    {
        return ChaseTargetPosition;
    }

    public float GetCurrentSpeed()
    {
        return CurrentSpeed;
    }
}