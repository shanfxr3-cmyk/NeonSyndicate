using System.Collections;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class ThirdPersonCharacterController : MonoBehaviour
{
    public enum PlayerState
    {
        OnFoot,
        EnteringVehicle,
        Driving,
        ExitingVehicle
    }

    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private Transform cameraFollowTarget;
    [SerializeField] private LayerMask vehicleLayerMask = 1 << 7;
    [SerializeField] private LayerMask groundLayerMask = ~0;
    [SerializeField] private LayerMask combatHitMask = ~(1 << 6);

    [Header("Locomotion")]
    [SerializeField] private float walkSpeed = 2.4f;
    [SerializeField] private float jogSpeed = 5.4f;
    [SerializeField] private float sprintSpeed = 8.6f;
    [SerializeField] private float rotationSmoothSpeed = 14f;
    [SerializeField] private float acceleration = 13f;
    [SerializeField] private float jumpHeight = 1.48f;
    [SerializeField] private float gravity = -22f;
    [SerializeField] private float slopeSlideSpeed = 5.5f;

    [Header("Vitals & Stamina")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float maxArmor = 100f;
    [SerializeField] private float maxStamina = 100f;
    [SerializeField] private float staminaDrainRate = 22f;
    [SerializeField] private float staminaRegenRate = 18f;
    [SerializeField] private float staminaRegenDelay = 1.1f;

    [Header("Vehicle Interaction & IK")]
    [SerializeField] private float vehicleScanRadius = 3.5f;
    [SerializeField] private float enterExitDuration = 0.6f;
    [SerializeField] private float ikBlendSpeed = 10f;

    [Header("Combat")]
    [SerializeField] private float attackRange = 2.6f;
    [SerializeField] private float attackCooldown = 0.42f;
    [SerializeField] private float attackDamage = 30f;

    public PlayerState CurrentState { get; private set; } = PlayerState.OnFoot;
    public bool IsDriving => CurrentState == PlayerState.Driving || CurrentState == PlayerState.EnteringVehicle;
    public ArcadeSimVehicleController CurrentVehicle { get; private set; }
    public Transform CameraFollowTarget => cameraFollowTarget != null ? cameraFollowTarget : transform;
    public bool IsAlive => _health > 0f;

    // Legacy glTFast Animation Clips (Soldier.glb / Xbot.glb)
    private Animation _legacyAnimation;
    private string _clipIdle;
    private string _clipWalk;
    private string _clipRun;
    private string _activeLegacyClip;

    // Loaded Humanoid Bone Cache (world-space FromToRotation seated driving pose + anti-T-pose guard)
    private Transform _loadedModelRoot;
    private Transform _boneHips;
    private Transform _boneSpine;
    private Transform _boneLeftArm;
    private Transform _boneRightArm;
    private Transform _boneLeftForeArm;
    private Transform _boneRightForeArm;
    private Transform _boneLeftHand;
    private Transform _boneRightHand;
    private Transform _boneLeftUpLeg;
    private Transform _boneRightUpLeg;
    private Transform _boneLeftLeg;
    private Transform _boneRightLeg;
    private Transform _boneLeftFoot;
    private Transform _boneRightFoot;

    // Procedural Articulated Fallback Limb Pivots
    private Transform _torsoPivot;
    private Transform _leftArmPivot;
    private Transform _rightArmPivot;
    private Transform _leftLegPivot;
    private Transform _rightLegPivot;
    private float _gaitPhase;

    private CharacterController _cc;
    private Camera _mainCam;
    private ArcadeSimVehicleController _nearestVehicle;
    private readonly Collider[] _scanBuffer = new Collider[12];

    private float _health;
    private float _armor;
    private float _stamina;
    private float _staminaCooldownTimer;
    private float _currentHorizSpeed;
    private float _verticalVelocity;
    private float _nextAttackTime;
    private float _attackAnimTimer;
    private float _ikWeight;
    private float _scanTimer;
    private Vector3 _groundNormal = Vector3.up;
    private bool _isGrounded;

    private static readonly int HashSpeed = Animator.StringToHash("Speed");
    private static readonly int HashIsSprinting = Animator.StringToHash("IsSprinting");
    private static readonly int HashIsGrounded = Animator.StringToHash("IsGrounded");
    private static readonly int HashVertVel = Animator.StringToHash("VerticalVelocity");
    private static readonly int HashIsDriving = Animator.StringToHash("IsDriving");
    private static readonly int HashIsAiming = Animator.StringToHash("IsAiming");
    private static readonly int HashAttack = Animator.StringToHash("AttackTrigger");
    private static readonly int HashEnterVeh = Animator.StringToHash("EnterVehicle");
    private static readonly int HashExitVeh = Animator.StringToHash("ExitVehicle");

    private void Awake()
    {
        _cc = GetComponent<CharacterController>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        _health = maxHealth;
        _armor = maxArmor * 0.5f;
        _stamina = maxStamina;
    }

    public void ConfigureRuntimeRig(Transform camPivot, Transform torso, Transform lArm, Transform rArm, Transform lLeg, Transform rLeg)
    {
        cameraFollowTarget = camPivot;
        _torsoPivot = torso;
        _leftArmPivot = lArm;
        _rightArmPivot = rArm;
        _leftLegPivot = lLeg;
        _rightLegPivot = rLeg;
    }

    public void BindExternalAnimator(Animator externalAnimator)
    {
        animator = externalAnimator;
    }

    public void BindLoadedHumanoidRoot(Transform modelRoot)
    {
        _loadedModelRoot = modelRoot;
        if (modelRoot == null) return;

        foreach (Transform t in modelRoot.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (n.EndsWith("hips")) _boneHips = t;
            else if (n.EndsWith("spine1") || n.EndsWith("spine")) _boneSpine = t;
            else if (n.Contains("leftarm") && !n.Contains("fore")) _boneLeftArm = t;
            else if (n.Contains("rightarm") && !n.Contains("fore")) _boneRightArm = t;
            else if (n.Contains("leftforearm")) _boneLeftForeArm = t;
            else if (n.Contains("rightforearm")) _boneRightForeArm = t;
            else if (n.Contains("lefthand") && !n.Contains("thumb") && !n.Contains("index") && !n.Contains("middle") && !n.Contains("ring") && !n.Contains("pinky")) _boneLeftHand = t;
            else if (n.Contains("righthand") && !n.Contains("thumb") && !n.Contains("index") && !n.Contains("middle") && !n.Contains("ring") && !n.Contains("pinky")) _boneRightHand = t;
            else if (n.Contains("leftupleg")) _boneLeftUpLeg = t;
            else if (n.Contains("rightupleg")) _boneRightUpLeg = t;
            else if (n.Contains("leftleg") && !n.Contains("up")) _boneLeftLeg = t;
            else if (n.Contains("rightleg") && !n.Contains("up")) _boneRightLeg = t;
            else if (n.Contains("leftfoot") && !n.Contains("toe")) _boneLeftFoot = t;
            else if (n.Contains("rightfoot") && !n.Contains("toe")) _boneRightFoot = t;
        }
    }

    public void BindLegacyAnimation(Animation legacyAnim)
    {
        _legacyAnimation = legacyAnim;
        if (_legacyAnimation == null) return;

        string firstNonTpose = null;
        foreach (AnimationState state in _legacyAnimation)
        {
            state.wrapMode = WrapMode.Loop;
            string lower = state.name.ToLowerInvariant();
            if (!lower.Contains("tpose") && firstNonTpose == null) firstNonTpose = state.name;

            if (lower.Contains("idle")) _clipIdle = state.name;
            else if (lower.Contains("walk")) _clipWalk = state.name;
            else if (lower.Contains("run") || lower.Contains("sprint")) _clipRun = state.name;
        }

        if (string.IsNullOrEmpty(_clipIdle)) _clipIdle = firstNonTpose;
        if (string.IsNullOrEmpty(_clipWalk)) _clipWalk = _clipRun ?? _clipIdle;
        if (string.IsNullOrEmpty(_clipRun)) _clipRun = _clipWalk ?? _clipIdle;

        PlayLegacyClip(_clipIdle, 0f);
    }

    private void PlayLegacyClip(string clipName, float fadeSeconds = 0.16f)
    {
        if (_legacyAnimation == null || string.IsNullOrEmpty(clipName) || _activeLegacyClip == clipName) return;
        _activeLegacyClip = clipName;
        if (fadeSeconds <= 0.001f) _legacyAnimation.Play(clipName);
        else _legacyAnimation.CrossFade(clipName, fadeSeconds);
    }

    private void Start()
    {
        _mainCam = Camera.main;
        GameEventBus.RaisePlayerHealthChanged(_health, maxHealth);
        GameEventBus.RaisePlayerArmorStaminaChanged(_armor / maxArmor, _stamina / maxStamina);
    }

    private void Update()
    {
        if (!IsAlive || InputRouter.Instance == null) return;
        if (_mainCam == null) _mainCam = Camera.main;

        switch (CurrentState)
        {
            case PlayerState.OnFoot:
                HandleOnFootMovement();
                HandleCombat();
                ScanNearbyVehicles();
                if (InputRouter.Instance.InteractPressed && _nearestVehicle != null && !_nearestVehicle.IsDestroyed)
                {
                    StartCoroutine(EnterVehicleRoutine(_nearestVehicle));
                }
                break;

            case PlayerState.Driving:
                SyncDrivingTransform();
                if (InputRouter.Instance.InteractPressed || (CurrentVehicle != null && CurrentVehicle.IsDestroyed))
                {
                    StartCoroutine(ExitVehicleRoutine());
                }
                break;
        }

        UpdateAnimatorParameters();
        UpdateLegacyGlbAnimation();
        UpdateProceduralArticulation();
    }

    private void HandleOnFootMovement()
    {
        InputRouter input = InputRouter.Instance;
        Vector2 moveAxis = input.MoveInput;
        float inputMag = moveAxis.magnitude;

        Vector3 sphereOrigin = transform.position + Vector3.up * (_cc.radius + 0.08f);
        _isGrounded = _cc.isGrounded || Physics.SphereCast(sphereOrigin, _cc.radius * 0.9f, Vector3.down, out RaycastHit hit, 0.25f, groundLayerMask, QueryTriggerInteraction.Ignore);
        if (Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out hit, 0.65f, groundLayerMask, QueryTriggerInteraction.Ignore))
        {
            _groundNormal = hit.normal;
        }
        else
        {
            _groundNormal = Vector3.up;
        }

        bool wantsSprint = input.IsSprinting && inputMag > 0.35f && !input.IsAiming && _stamina > 2f;
        if (wantsSprint)
        {
            _stamina = Mathf.Max(0f, _stamina - staminaDrainRate * Time.deltaTime);
            _staminaCooldownTimer = staminaRegenDelay;
        }
        else
        {
            if (_staminaCooldownTimer > 0f) _staminaCooldownTimer -= Time.deltaTime;
            else _stamina = Mathf.Min(maxStamina, _stamina + staminaRegenRate * Time.deltaTime);
        }
        GameEventBus.RaisePlayerArmorStaminaChanged(_armor / maxArmor, _stamina / maxStamina);

        float targetSpeed = 0f;
        if (inputMag > 0.05f)
        {
            if (wantsSprint) targetSpeed = sprintSpeed;
            else if (input.IsAiming || inputMag < 0.45f) targetSpeed = walkSpeed;
            else targetSpeed = jogSpeed;
        }

        _currentHorizSpeed = Mathf.MoveTowards(_currentHorizSpeed, targetSpeed, acceleration * Time.deltaTime);

        Transform camRef = _mainCam != null ? _mainCam.transform : transform;
        Vector3 camFwd = Vector3.ProjectOnPlane(camRef.forward, Vector3.up).normalized;
        Vector3 camRight = Vector3.ProjectOnPlane(camRef.right, Vector3.up).normalized;
        Vector3 moveDir = (camFwd * moveAxis.y + camRight * moveAxis.x).normalized;

        if (input.IsAiming && camFwd.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(camFwd, Vector3.up), rotationSmoothSpeed * Time.deltaTime);
        }
        else if (moveDir.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDir, Vector3.up), rotationSmoothSpeed * Time.deltaTime);
        }

        Vector3 slopeSlide = Vector3.zero;
        float slopeAngle = Vector3.Angle(_groundNormal, Vector3.up);
        if (_isGrounded && slopeAngle > _cc.slopeLimit)
        {
            slopeSlide = Vector3.ProjectOnPlane(Vector3.down, _groundNormal).normalized * slopeSlideSpeed;
        }

        if (_isGrounded && _verticalVelocity < 0f)
        {
            _verticalVelocity = -3.5f;
        }
        if (_isGrounded && input.JumpPressed && slopeAngle <= _cc.slopeLimit)
        {
            _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            _isGrounded = false;
        }
        _verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = moveDir * _currentHorizSpeed + slopeSlide + Vector3.up * _verticalVelocity;
        _cc.Move(velocity * Time.deltaTime);

        // Hard world floor guard so player can never fall under the city
        if (transform.position.y < -1.2f)
        {
            _cc.enabled = false;
            transform.position = new Vector3(transform.position.x, 0.5f, transform.position.z);
            _verticalVelocity = 0f;
            _cc.enabled = true;
        }
    }

    private void HandleCombat()
    {
        if (_attackAnimTimer > 0f) _attackAnimTimer -= Time.deltaTime;
        if (!InputRouter.Instance.AttackPressed || Time.time < _nextAttackTime) return;

        _nextAttackTime = Time.time + attackCooldown;
        _attackAnimTimer = 0.28f;
        GameEventBus.RaisePlayerCombatAction();
        if (animator != null && animator.runtimeAnimatorController != null) animator.SetTrigger(HashAttack);

        Vector3 origin = transform.position + Vector3.up * 1.25f;
        if (Physics.SphereCast(origin, 0.35f, transform.forward, out RaycastHit hit, attackRange, combatHitMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.gameObject == gameObject) return;

            var vehicle = hit.collider.GetComponentInParent<ArcadeSimVehicleController>();
            if (vehicle != null)
            {
                vehicle.ApplyDamage(attackDamage * 0.5f, hit.point);
                GameEventBus.RaiseCrimeCommitted(CrimeType.PropertyDamage, hit.point, 12f);
            }
            else if (hit.collider.CompareTag("Police"))
            {
                GameEventBus.RaiseCrimeCommitted(CrimeType.CopAssault, hit.point, 45f);
            }

            GameEventBus.RaiseImpactAudio(0.45f, false);
            GameEventBus.RaiseCameraTrauma(0.18f);
        }
    }

    private void ScanNearbyVehicles()
    {
        _scanTimer -= Time.deltaTime;
        if (_scanTimer > 0f) return;
        _scanTimer = 0.15f;

        int count = Physics.OverlapSphereNonAlloc(transform.position, vehicleScanRadius, _scanBuffer, vehicleLayerMask, QueryTriggerInteraction.Ignore);
        ArcadeSimVehicleController closest = null;
        float minDistSqr = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            var veh = _scanBuffer[i].GetComponentInParent<ArcadeSimVehicleController>();
            if (veh == null || veh.IsDestroyed || veh.IsOccupied) continue;

            float dSqr = (veh.transform.position - transform.position).sqrMagnitude;
            if (dSqr < minDistSqr)
            {
                minDistSqr = dSqr;
                closest = veh;
            }
        }

        if (closest != _nearestVehicle)
        {
            _nearestVehicle = closest;
            GameEventBus.RaiseNearbyVehicleChanged(_nearestVehicle);
        }
    }

    private IEnumerator EnterVehicleRoutine(ArcadeSimVehicleController vehicle)
    {
        CurrentState = PlayerState.EnteringVehicle;
        CurrentVehicle = vehicle;
        _nearestVehicle = null;
        GameEventBus.RaiseNearbyVehicleChanged(null);

        _cc.enabled = false;
        if (animator != null && animator.runtimeAnimatorController != null) animator.SetTrigger(HashEnterVeh);

        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        Transform seat = vehicle.DriverSeatAnchor;

        float elapsed = 0f;
        while (elapsed < enterExitDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / enterExitDuration);
            float doorOpenRatio = t < 0.5f ? t * 2f : (1f - t) * 2f;
            vehicle.SetDoorOpenRatio(doorOpenRatio);

            transform.position = Vector3.Lerp(startPos, seat.position, t);
            transform.rotation = Quaternion.Slerp(startRot, seat.rotation, t);
            yield return null;
        }

        vehicle.SetDoorOpenRatio(0f);
        transform.SetParent(seat, true);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;

        // Lower visual root slightly inside sports car bucket seat so head sits cleanly behind windshield
        if (_loadedModelRoot != null)
        {
            _loadedModelRoot.localPosition = new Vector3(0f, -0.64f, -0.08f);
            _loadedModelRoot.localScale = new Vector3(0.84f, 0.84f, 0.84f);
        }

        CurrentState = PlayerState.Driving;
        vehicle.SetPlayerOccupied(true);
        GameEventBus.RaiseVehicleEntered(vehicle);

        if (vehicle.IsPoliceVehicle || vehicle.CompareTag("Traffic"))
        {
            GameEventBus.RaiseCrimeCommitted(CrimeType.VehicleTheft, vehicle.transform.position, vehicle.IsPoliceVehicle ? 55f : 22f);
        }
    }

    private IEnumerator ExitVehicleRoutine()
    {
        if (CurrentVehicle == null)
        {
            CurrentState = PlayerState.OnFoot;
            _cc.enabled = true;
            yield break;
        }

        ArcadeSimVehicleController vehicle = CurrentVehicle;
        CurrentState = PlayerState.ExitingVehicle;
        vehicle.SetPlayerOccupied(false);

        if (_loadedModelRoot != null)
        {
            _loadedModelRoot.localPosition = Vector3.zero;
            _loadedModelRoot.localScale = Vector3.one;
        }
        if (animator != null && animator.runtimeAnimatorController != null) animator.SetTrigger(HashExitVeh);
        transform.SetParent(null, true);

        Vector3 startPos = transform.position;
        Vector3 targetExit = vehicle.GetSafeExitPosition();
        Quaternion startRot = transform.rotation;
        Quaternion targetRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(vehicle.transform.forward, Vector3.up).normalized, Vector3.up);

        float elapsed = 0f;
        float exitDur = enterExitDuration * 0.85f;
        while (elapsed < exitDur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / exitDur);
            float doorOpenRatio = t < 0.55f ? t / 0.55f : (1f - t) / 0.45f;
            vehicle.SetDoorOpenRatio(doorOpenRatio);

            transform.position = Vector3.Lerp(startPos, targetExit, t);
            transform.rotation = Quaternion.Slerp(startRot, targetRot, t);
            yield return null;
        }

        vehicle.SetDoorOpenRatio(0f);
        _cc.enabled = true;
        _verticalVelocity = -2f;
        CurrentVehicle = null;
        CurrentState = PlayerState.OnFoot;
        GameEventBus.RaiseVehicleExited(vehicle);
    }

    private void SyncDrivingTransform()
    {
        if (CurrentVehicle == null || CurrentVehicle.DriverSeatAnchor == null) return;
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
    }

    private void UpdateLegacyGlbAnimation()
    {
        if (_legacyAnimation == null) return;

        if (CurrentState == PlayerState.Driving)
        {
            PlayLegacyClip(_clipIdle, 0.2f);
            return;
        }

        if (_currentHorizSpeed > jogSpeed + 0.6f)
        {
            PlayLegacyClip(_clipRun, 0.14f);
            if (!string.IsNullOrEmpty(_clipRun) && _legacyAnimation[_clipRun] != null)
                _legacyAnimation[_clipRun].speed = 1.25f;
        }
        else if (_currentHorizSpeed > 0.35f)
        {
            string clip = _currentHorizSpeed > 3.6f ? _clipRun : _clipWalk;
            PlayLegacyClip(clip, 0.16f);
            if (!string.IsNullOrEmpty(clip) && _legacyAnimation[clip] != null)
                _legacyAnimation[clip].speed = Mathf.Clamp(_currentHorizSpeed / 3.5f, 0.7f, 1.2f);
        }
        else
        {
            PlayLegacyClip(_clipIdle, 0.18f);
        }
    }

    private void UpdateAnimatorParameters()
    {
        bool driving = CurrentState == PlayerState.Driving;
        _ikWeight = Mathf.MoveTowards(_ikWeight, driving ? 1f : 0f, ikBlendSpeed * Time.deltaTime);

        if (animator == null || animator.runtimeAnimatorController == null) return;

        animator.SetBool(HashIsDriving, driving);
        animator.SetFloat(HashSpeed, driving ? 0f : _currentHorizSpeed, 0.1f, Time.deltaTime);
    }

    private void LateUpdate()
    {
        if (_loadedModelRoot == null) return;

        if (CurrentState == PlayerState.Driving && CurrentVehicle != null)
        {
            // Coordinate-axis-independent world-space seated driving pose!
            Transform v = CurrentVehicle.transform;
            Vector3 vFwd = v.forward;
            Vector3 vUp = v.up;
            Vector3 vRight = v.right;

            // Thighs forward in bucket seat, knees bent down toward pedals
            if (_boneLeftUpLeg != null && _boneLeftLeg != null)
                AimBone(_boneLeftUpLeg, _boneLeftLeg, (vFwd * 0.94f + vUp * 0.14f - vRight * 0.10f).normalized);
            if (_boneRightUpLeg != null && _boneRightLeg != null)
                AimBone(_boneRightUpLeg, _boneRightLeg, (vFwd * 0.94f + vUp * 0.14f + vRight * 0.10f).normalized);
            if (_boneLeftLeg != null && _boneLeftFoot != null)
                AimBone(_boneLeftLeg, _boneLeftFoot, (vFwd * 0.48f - vUp * 0.88f).normalized);
            if (_boneRightLeg != null && _boneRightFoot != null)
                AimBone(_boneRightLeg, _boneRightFoot, (vFwd * 0.48f - vUp * 0.88f).normalized);

            // Upper arms & forearms reaching cleanly forward onto the steering wheel!
            if (_boneLeftArm != null && _boneLeftForeArm != null)
                AimBone(_boneLeftArm, _boneLeftForeArm, (vFwd * 0.72f - vUp * 0.58f - vRight * 0.15f).normalized);
            if (_boneRightArm != null && _boneRightForeArm != null)
                AimBone(_boneRightArm, _boneRightForeArm, (vFwd * 0.72f - vUp * 0.58f + vRight * 0.15f).normalized);

            if (_boneLeftForeArm != null && _boneLeftHand != null)
            {
                Vector3 targetDir = CurrentVehicle.LeftHandIKTarget != null
                    ? (CurrentVehicle.LeftHandIKTarget.position - _boneLeftForeArm.position).normalized
                    : (vFwd * 0.92f + vUp * 0.18f + vRight * 0.22f).normalized;
                AimBone(_boneLeftForeArm, _boneLeftHand, targetDir);
            }
            if (_boneRightForeArm != null && _boneRightHand != null)
            {
                Vector3 targetDir = CurrentVehicle.RightHandIKTarget != null
                    ? (CurrentVehicle.RightHandIKTarget.position - _boneRightForeArm.position).normalized
                    : (vFwd * 0.92f + vUp * 0.18f - vRight * 0.22f).normalized;
                AimBone(_boneRightForeArm, _boneRightHand, targetDir);
            }
            return;
        }

        // Auto T-Pose Detector on foot: if arms are ever stuck horizontally outward, smoothly animate in world space!
        if (_boneLeftArm != null && _boneLeftForeArm != null && _boneRightArm != null && _boneRightForeArm != null)
        {
            Vector3 lDir = (_boneLeftForeArm.position - _boneLeftArm.position).normalized;
            Vector3 rDir = (_boneRightForeArm.position - _boneRightArm.position).normalized;
            bool isTPosed = (Vector3.Dot(lDir, Vector3.down) < 0.35f) && (Vector3.Dot(rDir, Vector3.down) < 0.35f);

            if (isTPosed)
            {
                float speedRatio = Mathf.Clamp01(_currentHorizSpeed / sprintSpeed);
                float swing = Mathf.Sin(_gaitPhase) * 0.52f * speedRatio;
                Vector3 fwd = transform.forward;
                Vector3 right = transform.right;

                AimBone(_boneLeftArm, _boneLeftForeArm, (Vector3.down - right * 0.16f + fwd * swing).normalized);
                AimBone(_boneRightArm, _boneRightForeArm, (Vector3.down + right * 0.16f - fwd * (_attackAnimTimer > 0f ? -0.95f : swing)).normalized);
                if (_boneLeftHand != null) AimBone(_boneLeftForeArm, _boneLeftHand, (Vector3.down + fwd * (0.16f + swing)).normalized);
                if (_boneRightHand != null) AimBone(_boneRightForeArm, _boneRightHand, (Vector3.down + fwd * (_attackAnimTimer > 0f ? 0.95f : (0.16f - swing))).normalized);

                if (_boneLeftUpLeg != null && _boneLeftLeg != null)
                    AimBone(_boneLeftUpLeg, _boneLeftLeg, (Vector3.down - fwd * (swing * 1.25f)).normalized);
                if (_boneRightUpLeg != null && _boneRightLeg != null)
                    AimBone(_boneRightUpLeg, _boneRightLeg, (Vector3.down + fwd * (swing * 1.25f)).normalized);
                if (_boneLeftLeg != null && _boneLeftFoot != null)
                    AimBone(_boneLeftLeg, _boneLeftFoot, (Vector3.down - fwd * Mathf.Max(0f, swing * 0.9f)).normalized);
                if (_boneRightLeg != null && _boneRightFoot != null)
                    AimBone(_boneRightLeg, _boneRightFoot, (Vector3.down - fwd * Mathf.Max(0f, -swing * 0.9f)).normalized);
            }
        }
    }

    private static void AimBone(Transform bone, Transform child, Vector3 desiredWorldDir)
    {
        Vector3 currentDir = child.position - bone.position;
        if (currentDir.sqrMagnitude < 0.0001f || desiredWorldDir.sqrMagnitude < 0.0001f) return;
        bone.rotation = Quaternion.FromToRotation(currentDir.normalized, desiredWorldDir.normalized) * bone.rotation;
    }

    private void UpdateProceduralArticulation()
    {
        float speedRatio = Mathf.Clamp01(_currentHorizSpeed / sprintSpeed);
        if (CurrentState == PlayerState.OnFoot && speedRatio > 0.05f && _isGrounded)
            _gaitPhase += Time.deltaTime * Mathf.Lerp(6.5f, 13.5f, speedRatio);
        else
            _gaitPhase = Mathf.Lerp(_gaitPhase, 0f, Time.deltaTime * 6f);

        if (_torsoPivot == null || _leftArmPivot == null || _rightArmPivot == null) return;

        if (CurrentState == PlayerState.Driving)
        {
            _torsoPivot.localRotation = Quaternion.Euler(8f, 0f, 0f);
            _leftArmPivot.localRotation = Quaternion.Euler(-58f, 14f, 0f);
            _rightArmPivot.localRotation = Quaternion.Euler(-58f, -14f, 0f);
            if (_leftLegPivot != null) _leftLegPivot.localRotation = Quaternion.Euler(-82f, 0f, 0f);
            if (_rightLegPivot != null) _rightLegPivot.localRotation = Quaternion.Euler(-82f, 0f, 0f);
            return;
        }

        float swing = Mathf.Sin(_gaitPhase) * 38f * speedRatio;
        float punch = _attackAnimTimer > 0f ? -85f : 0f;

        _torsoPivot.localRotation = Quaternion.Euler(speedRatio * 12f, 0f, 0f);
        _leftArmPivot.localRotation = Quaternion.Euler(-swing, 0f, 4f);
        _rightArmPivot.localRotation = Quaternion.Euler(punch != 0f ? punch : swing, 0f, -4f);
        if (_leftLegPivot != null) _leftLegPivot.localRotation = Quaternion.Euler(swing, 0f, 0f);
        if (_rightLegPivot != null) _rightLegPivot.localRotation = Quaternion.Euler(-swing, 0f, 0f);
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (animator == null) return;

        if (_ikWeight > 0.01f && CurrentVehicle != null)
        {
            Transform leftHand = CurrentVehicle.LeftHandIKTarget;
            Transform rightHand = CurrentVehicle.RightHandIKTarget;

            if (leftHand != null)
            {
                animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, _ikWeight);
                animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, _ikWeight);
                animator.SetIKPosition(AvatarIKGoal.LeftHand, leftHand.position);
                animator.SetIKRotation(AvatarIKGoal.LeftHand, leftHand.rotation);
            }
            if (rightHand != null)
            {
                animator.SetIKPositionWeight(AvatarIKGoal.RightHand, _ikWeight);
                animator.SetIKRotationWeight(AvatarIKGoal.RightHand, _ikWeight);
                animator.SetIKPosition(AvatarIKGoal.RightHand, rightHand.position);
                animator.SetIKRotation(AvatarIKGoal.RightHand, rightHand.rotation);
            }
        }
        else
        {
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("SafeZone"))
        {
            HealAndRestore();
            GameEventBus.RaiseSafehouseTriggered(other.transform.position);
        }
    }

    public void ApplyDamage(float amount)
    {
        if (!IsAlive || amount <= 0f) return;

        float armorAbsorb = Mathf.Min(_armor, amount * 0.65f);
        _armor -= armorAbsorb;
        _health = Mathf.Max(0f, _health - (amount - armorAbsorb));

        GameEventBus.RaisePlayerHealthChanged(_health, maxHealth);
        GameEventBus.RaisePlayerArmorStaminaChanged(_armor / maxArmor, _stamina / maxStamina);
        GameEventBus.RaiseCameraTrauma(Mathf.Clamp01(amount / 45f));
    }

    public void HealAndRestore()
    {
        _health = maxHealth;
        _armor = maxArmor;
        _stamina = maxStamina;
        GameEventBus.RaisePlayerHealthChanged(_health, maxHealth);
        GameEventBus.RaisePlayerArmorStaminaChanged(1f, 1f);
    }
}
