using Fusion;
using Fusion.Addons.KCC;
using System;
using UnityEngine;

public enum AbilityMode : byte
{
    BreakBlock,
    Cage,
    Shove
}

public class Player : NetworkBehaviour
{
    [Header("Visual Components")]
    [SerializeField] private MeshRenderer[] modelParts;
    [SerializeField] private Transform camTarget;

    [Header("KCC References")]
    [SerializeField] private KCC kcc;
    [SerializeField] private KCCProcessor glideProcessor;
    [SerializeField] private KCCProcessor freezeProcessor;

    [Header("Audio")]
    [SerializeField] private AudioSource source;
    [SerializeField] private AudioClip shoveSound;

    [Header("Prefabs")]
    [SerializeField] private Cage cagePrefab;

    [Header("Look/Camera Settings")]
    [SerializeField] private float maxPitch = 85f;
    [SerializeField] private float lookSensitivity = 0.15f;
    [SerializeField] private float rotationSpeed = 10f;
    [SerializeField] private float isometricRotationSmoothness = 5f;

    [Header("Movement Settings")]
    [SerializeField] private Vector3 jumpImpulse = new(0f, 10f, 0f);
    [SerializeField] private float doubleJumpMuliplier = 0.75f;
    [SerializeField] private float maxGlideTime = 2f;

    [Header("Ability Settings")]
    [field: SerializeField] public float AbilityRange { get; private set; } = 25f;
    [SerializeField] private float shoveStrength = 20f;
    [SerializeField] private float grappleStrength = 12f;
    //[SerializeField] private float pushStrength = 5f;

    [Header("Cooldowns")]
    [SerializeField] private float breakBlockCD = 1.25f;
    [SerializeField] private float cageCD = 10f;
    [SerializeField] private float shoveCD = 2f;
    [SerializeField] private float grappleCD = 2f;
    [SerializeField] private float glideCD = 20f;
    [SerializeField] private float doubleJumpCD = 5f;

    [Header("Collision/Physics")]
    [SerializeField] private LayerMask lagCompLayers;
    [SerializeField] private LayerMask blockLayerMask;
    [SerializeField] private float skinWidth = 0.1f;

    public float BreakCDFactor => (BreakBlockCD.RemainingTime(Runner) ?? 0f) / breakBlockCD;
    public float CageCDFactor => (CageCD.RemainingTime(Runner) ?? 0f) / cageCD;
    public float ShoveCDFactor => (ShoveCD.RemainingTime(Runner) ?? 0f) / shoveCD;
    public float GrappleCDFactor => (GrappleCD.RemainingTime(Runner) ?? 0f) / grappleCD;
    public float GlideCDFactor => (GlideCD.RemainingTime(Runner) ?? 0f) / glideCD;
    public float DoubleJumpCDFactor => (DoubleJumpCD.RemainingTime(Runner) ?? 0f) / doubleJumpCD;
    public double Score => Math.Round(transform.position.y, 1);
    public bool IsReady;
    private bool CanGlide => !kcc.Data.IsGrounded && GlideCharge > 0f && !IsCaged;
    public AbilityMode SelectedAbility { get; private set; }
    public bool Teleported;

    [Networked] public string Name { get; set; }
    [Networked] public float GlideCharge { get; private set; }
    [Networked] public bool IsGliding { get; private set; }
    [Networked] public bool IsCaged { get; set; }
    [Networked] private TickTimer BreakBlockCD { get; set; }
    [Networked] private TickTimer CageCD { get; set; }
    [Networked] private TickTimer ShoveCD { get; set; }
    [Networked] private TickTimer GrappleCD { get; set; }
    [Networked] private TickTimer GlideCD { get; set; }
    [Networked] private TickTimer DoubleJumpCD { get; set; }
    [Networked] private NetworkButtons PreviousButtons { get; set; }
    [Networked, OnChangedRender(nameof(Jumped))] private int JumpSync { get; set; }
    [Networked, OnChangedRender(nameof(Shoved))] private int ShoveSync { get; set; }
    [Networked] public NetworkBool IsMovementFrozen { get; set; }

    private InputManager inputManager;
    private Vector2 baseLookRotation;
    private float glideDrain;
    private Vector3 storedVelocity;
    private Vector3 lastMovementDirection;
    [SerializeField] private Animator animator;

    // Animation Paramaters
    private const string SPEED = "Speed";
    private const string IS_GROUNDED = "IsGrounded";
    private const string FREE_FALL = "FreeFall";
    private const string JUMP = "Jump";

    public override void Spawned()
    {
        glideDrain = 1f / (maxGlideTime * Runner.TickRate);
        GlideCharge = 1f;

        if (HasInputAuthority)
        {
            if (CameraFollow.Singleton.currentMode == CameraFollow.CameraMode.FirstPerson)
                foreach (MeshRenderer renderer in modelParts)
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;

            inputManager = Runner.GetComponent<InputManager>();
            inputManager.LocalPlayer = this;
            Name = PlayerPrefs.GetString("Photon.Menu.Username");
            RPC_PlayerName(Name);
            CameraFollow.Singleton.SetTarget(camTarget, this);
            UIManager.Singleton.LocalPlayer = this;
        }
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        if (HasInputAuthority)
        {
            CameraFollow.Singleton.SetTarget(null, null);
            UIManager.Singleton.LocalPlayer = null;
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (GameSceneManager.Singleton.IsLoading) return;

        UpdateAnimator();

        if (GetInput(out NetInput input))
        {
            bool isFirstPerson = CameraFollow.Singleton != null &&
                CameraFollow.Singleton.GetCurrentMode() == CameraFollow.CameraMode.FirstPerson;

            // Handle looking based on camera mode
            if (isFirstPerson)
            {
                // First person: use mouse input for rotation
                kcc.AddLookRotation(input.LookDelta * lookSensitivity, -maxPitch, maxPitch);
            }
            // In isometric view, rotation is handled by HandleIsometricRotation

            UpdateCamTarget();
            CheckWorldInput(input);

            if (!IsMovementFrozen)
            {
                SelectedAbility = input.AbilityMode;
                CheckGlide(input);
                CheckJump(input);

                Vector3 lookDirection = camTarget.forward;

                if (input.Buttons.WasPressed(PreviousButtons, InputButton.Grapple))
                    TryGrapple(lookDirection);

                if (IsGliding && !CanGlide)
                    ToggleGlide(false);

                SetInputDirection(input);
                CheckAbilities(input, lookDirection);

                PreviousButtons = input.Buttons;
            }

            baseLookRotation = kcc.GetLookRotation();

            if (Runner.IsServer)
                if (Physics.Raycast(transform.position + Vector3.up * 0.25f, transform.forward, out RaycastHit hit, 1.5f))
                {
                    if (hit.collider.TryGetComponent<PushableBox>(out var box))
                    {
                        if (box.CanBePushed())
                            box.Push(transform.forward, this);
                    }
                }
        }
    }

    public override void Render()
    {
        if (kcc.IsPredictingLookRotation && CameraFollow.Singleton.GetCurrentMode() == CameraFollow.CameraMode.FirstPerson)
        {
            Vector2 predictedLookRotation = baseLookRotation + inputManager.AccumulatedMouseDelta * lookSensitivity;
            kcc.SetLookRotation(predictedLookRotation);
        }

        UpdateCamTarget();
    }

    private void CheckGlide(NetInput input)
    {
        if (input.Buttons.WasPressed(PreviousButtons, InputButton.Glide) && GlideCD.ExpiredOrNotRunning(Runner) && CanGlide)
            ToggleGlide(true);
        else if (input.Buttons.WasReleased(PreviousButtons, InputButton.Glide) && IsGliding)
            ToggleGlide(false);
    }

    private void CheckJump(NetInput input)
    {
        if (input.Buttons.WasPressed(PreviousButtons, InputButton.Jump))
        {
            if (kcc.FixedData.IsGrounded)
            {
                kcc.Jump(jumpImpulse);
                animator.SetTrigger(JUMP);
                JumpSync++;
            }
            else if (DoubleJumpCD.ExpiredOrNotRunning(Runner))
            {
                kcc.Jump(jumpImpulse * doubleJumpMuliplier);
                DoubleJumpCD = TickTimer.CreateFromSeconds(Runner, doubleJumpCD);
                ToggleGlide(false);
                JumpSync++;
            }
        }
    }

    private void UpdateAnimator()
    {
        if (animator == null) return;

        float speed = kcc.Data.RealVelocity.magnitude;

        // Set animation parameters
        animator.SetFloat(SPEED, speed);
        animator.SetBool(IS_GROUNDED, kcc.Data.IsGrounded);

        // Handle free fall state - only true when falling (not jumping)
        bool isFalling = !kcc.Data.IsGrounded && kcc.Data.DynamicVelocity.y < -0.1f;
        animator.SetBool(FREE_FALL, isFalling);

        if (kcc.Data.IsGrounded)
        {
            animator.ResetTrigger(JUMP);
        }
    }

    private void UpdateCamTarget()
    {
        camTarget.localRotation = Quaternion.Euler(kcc.GetLookRotation().x, 0f, 0f);
    }

    private void SetInputDirection(NetInput input)
    {
        // If in air AND not gliding, DON'T call SetInputDirection at all
        if (!kcc.FixedData.IsGrounded && !IsGliding)
        {
            return; // Skip entirely - maintain current momentum
        }

        Vector3 worldDirection;

        if (IsGliding)
        {
            GlideCharge = Mathf.Max(0f, GlideCharge - glideDrain);
            worldDirection = kcc.Data.TransformDirection;
        }
        else
        {
            Vector3 inputDirection = input.Direction.X0Y();

            // ALWAYS use camera-relative movement when not in first person
            if (CameraFollow.Singleton != null &&
                CameraFollow.Singleton.GetCurrentMode() != CameraFollow.CameraMode.FirstPerson)
            {
                worldDirection = GetCameraRelativeMovement(inputDirection);

                // Store movement direction for rotation
                if (worldDirection.magnitude > 0.1f)
                {
                    lastMovementDirection = worldDirection;
                }

                // Handle rotation based on movement direction
                HandleIsometricRotation(worldDirection);
            }
            else
            {
                // First person: use player's rotation
                worldDirection = kcc.Data.TransformRotation * inputDirection;
            }
        }

        kcc.SetInputDirection(worldDirection);
    }

    private Vector3 GetCameraRelativeMovement(Vector3 inputDirection)
    {
        if (Camera.main == null)
            return inputDirection;

        Transform cameraTransform = Camera.main.transform;

        // Get camera forward and right, flatten them
        Vector3 forward = cameraTransform.forward;
        Vector3 right = cameraTransform.right;

        forward.y = 0f;
        right.y = 0f;

        forward.Normalize();
        right.Normalize();

        // Combine input with camera axes
        Vector3 movement = (forward * inputDirection.z) + (right * inputDirection.x);

        // Normalize to prevent faster diagonal movement
        if (movement.magnitude > 1f)
            movement.Normalize();

        return movement;
    }

    private void HandleIsometricRotation(Vector3 moveDirection)
    {
        if (moveDirection.magnitude > 0.1f)
        {
            // Calculate target rotation based on movement direction
            Quaternion targetRotation = Quaternion.LookRotation(moveDirection);

            // Get current look rotation
            Vector2 currentLook = kcc.GetLookRotation();

            // Convert target rotation to look rotation (yaw only)
            float targetYaw = targetRotation.eulerAngles.y;

            // Smoothly rotate towards movement direction
            float smoothYaw = Mathf.LerpAngle(currentLook.y, targetYaw,
                isometricRotationSmoothness * Runner.DeltaTime);

            // Only update yaw (horizontal rotation), keep pitch as is
            kcc.SetLookRotation(new Vector2(currentLook.x, smoothYaw));
        }
        // When not moving, maintain last movement direction
        else if (lastMovementDirection.magnitude > 0.1f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(lastMovementDirection);
            Vector2 currentLook = kcc.GetLookRotation();
            float targetYaw = targetRotation.eulerAngles.y;

            // Keep facing last movement direction
            kcc.SetLookRotation(new Vector2(currentLook.x, targetYaw));
        }
    }

    private void CheckAbilities(NetInput input, Vector3 lookDirection)
    {
        if (!HasStateAuthority || !input.Buttons.WasPressed(PreviousButtons, InputButton.UseAbility))
            return;

        switch (input.AbilityMode)
        {
            case AbilityMode.BreakBlock:
                TryBreakBlock(lookDirection);
                break;
            case AbilityMode.Cage:
                TryCage(lookDirection);
                break;
            case AbilityMode.Shove:
                TryShove(lookDirection);
                break;
            default:
                break;
        }
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.InputAuthority | RpcTargets.StateAuthority)]
    public void RPC_SetReady()
    {
        IsReady = true;
        if (HasInputAuthority)
            UIManager.Singleton.DidSetReady();
    }

    public void Teleport(Vector3 position, Quaternion rotation)
    {
        kcc.SetPosition(position);
        kcc.SetLookRotation(rotation);
    }

    public void ResetCooldowns()
    {
        BreakBlockCD = TickTimer.None;
        CageCD = TickTimer.None;
        ShoveCD = TickTimer.None;
        GrappleCD = TickTimer.None;
        GlideCD = TickTimer.None;
        DoubleJumpCD = TickTimer.None;
    }

    private void TryBreakBlock(Vector3 lookDirection)
    {
        if (BreakBlockCD.ExpiredOrNotRunning(Runner) && Physics.Raycast(camTarget.position, lookDirection, out RaycastHit hitInfo, AbilityRange))
        {
            if (hitInfo.collider.TryGetComponent(out Block block))
            {
                BreakBlockCD = TickTimer.CreateFromSeconds(Runner, breakBlockCD);
                block.Disable();
            }
        }
    }

    private void TryCage(Vector3 lookDirection)
    {
        if (CageCD.ExpiredOrNotRunning(Runner) && Runner.LagCompensation.Raycast(camTarget.position, lookDirection, AbilityRange, Object.InputAuthority, out LagCompensatedHit hit, lagCompLayers, HitOptions.IncludePhysX | HitOptions.IgnoreInputAuthority))
        {
            if (hit.Hitbox != null && hit.Hitbox.TryGetComponent(out Player other) && !other.IsCaged)
            {
                CageCD = TickTimer.CreateFromSeconds(Runner, cageCD);
                other.Cage();
            }
        }
    }

    private void TryShove(Vector3 lookDirection)
    {
        if (ShoveCD.ExpiredOrNotRunning(Runner) && Runner.LagCompensation.Raycast(camTarget.position, lookDirection, AbilityRange, Object.InputAuthority, out LagCompensatedHit hit, lagCompLayers, HitOptions.IncludePhysX | HitOptions.IgnoreInputAuthority))
        {
            if (hit.Hitbox != null && hit.Hitbox.TryGetComponent(out Player other))
            {
                ShoveCD = TickTimer.CreateFromSeconds(Runner, shoveCD);
                other.Shove(lookDirection, shoveStrength);
            }
        }
    }

    private void TryGrapple(Vector3 lookDirection)
    {
        if (GrappleCD.ExpiredOrNotRunning(Runner) && Physics.Raycast(camTarget.position, lookDirection, out RaycastHit hitInfo, AbilityRange))
        {
            if (hitInfo.collider.TryGetComponent(out Block _))
            {
                GrappleCD = TickTimer.CreateFromSeconds(Runner, grappleCD);
                Vector3 grappleVector = Vector3.Normalize(hitInfo.point - transform.position);
                if (grappleVector.y > 0f)
                    grappleVector = Vector3.Normalize(grappleVector + Vector3.up);

                kcc.Jump(grappleVector * grappleStrength);
                ToggleGlide(false);
            }
        }
    }

    private void Cage()
    {
        Runner.Spawn(cagePrefab, transform.position, Quaternion.identity, Object.InputAuthority).Init(this);
        IsCaged = true;
        ToggleGlide(false);
    }

    private void Shove(Vector3 direction, float strength)
    {
        kcc.AddExternalImpulse(direction * strength);
        ShoveSync++;
    }

    private void ToggleGlide(bool isGliding)
    {
        if (IsGliding == isGliding)
            return;

        if (isGliding)
        {
            kcc.AddModifier(glideProcessor);
            Vector3 velocity = kcc.Data.DynamicVelocity;
            velocity.y *= 0.25f;
            kcc.SetDynamicVelocity(velocity);
        }
        else
        {
            kcc.RemoveModifier(glideProcessor);
            GlideCharge = 1f;
            GlideCD = TickTimer.CreateFromSeconds(Runner, glideCD);
        }

        IsGliding = isGliding;
    }

    private void Jumped()
    {
        source.Play();
    }

    private void Shoved()
    {
        source.PlayOneShot(shoveSound);
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_PlayerName(string name)
    {
        Name = name;
    }

    private void CheckWorldInput(NetInput input)
    {
        // Switch to next world
        if (input.Buttons.WasPressed(PreviousButtons, InputButton.NextWorld))
        {
            TrySwitchWorld(true);
        }

        // Switch to previous world (optional)
        if (input.Buttons.WasPressed(PreviousButtons, InputButton.PrevWorld))
        {
            TrySwitchWorld(false);
        }

        // Freeze world (optional)
        if (input.Buttons.WasPressed(PreviousButtons, InputButton.Freeze))
        {
            TryFreezeWorld();
        }
    }

    private void TrySwitchWorld(bool next)
    {
        if (!HasInputAuthority) return;

        if (WorldManager.Singleton != null)
        {
            if (next)
                WorldManager.Singleton.RequestNextWorld(Object.InputAuthority);
            else
                WorldManager.Singleton.RequestPrevWorld(Object.InputAuthority);
        }
    }

    private void TryFreezeWorld()
    {
        if (!HasInputAuthority) return;

        if (WorldManager.Singleton != null)
        {
            WorldManager.Singleton.RequestFreezeWorld(Object.InputAuthority);
        }
    }

    public void FreezeMovement()
    {
        IsMovementFrozen = true;
        storedVelocity = kcc.Data.DynamicVelocity;
        kcc.AddModifier(freezeProcessor);
        kcc.SetDynamicVelocity(Vector3.zero);
    }

    public void UnFreezeMovement()
    {
        IsMovementFrozen = false;
        kcc.RemoveModifier(freezeProcessor);
        kcc.SetDynamicVelocity(storedVelocity);
    }

    public bool CheckStuck()
    {
        if (kcc == null) return false;

        CapsuleCollider Collider = kcc.Collider;
        if (Collider != null)
        {

            // Use KCC's collider info
            Vector3 bottomCenter = Collider.transform.position;
            float height = Collider.height;
            float radius = Collider.radius;

            Vector3 topSphereCenter = bottomCenter + Vector3.up * (height - radius);
            Vector3 bottomSphereCenter = bottomCenter + Vector3.up * radius;

            // Use OverlapCapsule for overlap detection
            Collider[] overlappingColliders = Physics.OverlapCapsule(
                topSphereCenter,
                bottomSphereCenter,
                radius - skinWidth,
                blockLayerMask,
                QueryTriggerInteraction.Collide
            );

            foreach (Collider collider in overlappingColliders)
            {
                if (collider != null && collider.GetComponent<Block>() != null)
                {
                    return true;
                }
            }
        }

        return false;
    }
}

