using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class ArcadeSimVehicleController : MonoBehaviour
{
    [Serializable]
    public class RaycastWheel
    {
        public string label = "FL";
        public Transform mountPoint;
        public Transform wheelMesh;
        public Transform caliperMesh;
        public TrailRenderer skidTrail;
        public ParticleSystem driftSmoke;
        public bool isSteerable;
        public bool isDriven;
        public bool isRear;

        [HideInInspector] public float currentLength;
        [HideInInspector] public float prevCompression;
        [HideInInspector] public float spinAngle;
        [HideInInspector] public float currentSteerAngle;
        [HideInInspector] public float slipRatio;
        [HideInInspector] public bool isGrounded;
        [HideInInspector] public bool isGlbBoundWheel;
        [HideInInspector] public Vector3 glbBaseLocalPos;
    }

    [Header("Multi-Part Vehicle Anchors")]
    [SerializeField] private Transform driverSeatAnchor;
    [SerializeField] private Transform exitPointLeft;
    [SerializeField] private Transform doorPivotLeft;
    [SerializeField] private float maxDoorOpenAngle = 62f;
    [SerializeField] private Transform steeringWheelMesh;
    [SerializeField] private Transform leftHandIKTarget;
    [SerializeField] private Transform rightHandIKTarget;
    [SerializeField] private Transform cameraFocusPoint;
    [SerializeField] private RaycastWheel[] wheels = new RaycastWheel[4];

    [Header("Suspension & Chassis (Anti-Flip Tuned)")]
    [SerializeField] private Vector3 centerOfMassOffset = new Vector3(0f, -0.58f, 0.05f);
    [SerializeField] private float restLength = 0.50f;
    [SerializeField] private float wheelRadius = 0.35f;
    [SerializeField] private float springStiffness = 28000f;
    [SerializeField] private float damperStrength = 3600f;
    [SerializeField] private float antiRollStiffness = 6500f;
    [SerializeField] private LayerMask drivableMask = 1 << 8;

    [Header("Drivetrain & Stable Pacejka Tire Model")]
    [SerializeField] private float maxDriveForce = 12800f;
    [SerializeField] private float maxBrakeForce = 15500f;
    [SerializeField] private float maxSpeedKmh = 240f;
    [SerializeField] private float maxSteerAngleLowSpeed = 30f;
    [SerializeField] private float maxSteerAngleHighSpeed = 10f;
    [SerializeField] private float steerResponseSpeed = 8.5f;
    [SerializeField] private float pacejkaB = 7.5f;
    [SerializeField] private float pacejkaC = 1.45f;
    [SerializeField] private float pacejkaE = 0.25f;
    [SerializeField] private float baseTireFriction = 1.15f;
    [SerializeField] private float handbrakeRearFriction = 0.36f;
    [SerializeField] private float downforceFactor = 42f;

    [Header("Lights & Police Equipment")]
    [SerializeField] private bool isPoliceVehicle;
    [SerializeField] private Light[] headlights;
    [SerializeField] private Light[] brakeLights;
    [SerializeField] private Renderer taillightRenderer;
    [SerializeField] private Light policeRedLight;
    [SerializeField] private Light policeBlueLight;

    [Header("Damage & Destruction VFX")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float minImpactDamageSpeed = 7.5f;
    [SerializeField] private ParticleSystem hoodSmokeVfx;
    [SerializeField] private ParticleSystem engineFireVfx;
    [SerializeField] private ParticleSystem impactSparksVfx;
    [SerializeField] private ParticleSystem explosionVfx;
    [SerializeField] private float explosionRadius = 11f;
    [SerializeField] private float explosionForce = 750f;

    public Transform DriverSeatAnchor => driverSeatAnchor != null ? driverSeatAnchor : transform;
    public Transform LeftHandIKTarget => leftHandIKTarget;
    public Transform RightHandIKTarget => rightHandIKTarget;
    public Transform CameraFocusPoint => cameraFocusPoint != null ? cameraFocusPoint : transform;
    public Rigidbody Rb => _rb;
    public bool IsOccupied { get; private set; }
    public bool IsDestroyed { get; private set; }
    public bool IsPoliceVehicle => isPoliceVehicle;
    public bool SirenActive { get; private set; }
    public float SpeedMs { get; private set; }
    public float SpeedKmh => SpeedMs * 3.6f;

    private Rigidbody _rb;
    private float _health;
    private float _steerInput;
    private float _throttleInput;
    private float _brakeInput;
    private bool _handbrakeHeld;
    private bool _nitroHeld;
    private float _nitroFuel = 1f;
    private ParticleSystem _nitroFlameVfx;
    private float _smoothedSteer;
    private float _sirenTimer;
    private float _driftAccumulator;
    private float _nearMissCooldown;
    private bool _isAIControlled;
    private bool _isNightOrRain;
    private Quaternion _steeringWheelBaseRot = Quaternion.identity;
    private readonly Collider[] _overlapBuffer = new Collider[12];
    private MaterialPropertyBlock _tailMpb;
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _rb.centerOfMass = centerOfMassOffset;
        _rb.maxAngularVelocity = 3.2f;
        _rb.interpolation = RigidbodyInterpolation.Interpolate;
        _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        _health = maxHealth;
        _tailMpb = new MaterialPropertyBlock();
    }

    public void ConfigureRuntimeVehicle(
        bool police,
        float topSpeedKmh,
        float driveForce,
        Transform seat,
        Transform exitLeft,
        Transform doorPivot,
        Transform steerWheel,
        Transform lHandIK,
        Transform rHandIK,
        Transform camFocus,
        RaycastWheel[] runtimeWheels,
        Light[] heads,
        Light[] brakes,
        Renderer tailRend,
        Light redSiren,
        Light blueSiren,
        ParticleSystem hoodSmoke,
        ParticleSystem engineFire,
        ParticleSystem sparks,
        ParticleSystem explosion)
    {
        isPoliceVehicle = police;
        maxSpeedKmh = topSpeedKmh;
        maxDriveForce = driveForce;
        driverSeatAnchor = seat;
        exitPointLeft = exitLeft;
        doorPivotLeft = doorPivot;
        steeringWheelMesh = steerWheel;
        leftHandIKTarget = lHandIK;
        rightHandIKTarget = rHandIK;
        cameraFocusPoint = camFocus;
        wheels = runtimeWheels;
        headlights = heads;
        brakeLights = brakes;
        taillightRenderer = tailRend;
        policeRedLight = redSiren;
        policeBlueLight = blueSiren;
        hoodSmokeVfx = hoodSmoke;
        engineFireVfx = engineFire;
        impactSparksVfx = sparks;
        explosionVfx = explosion;

        SetVfxEmitting(hoodSmokeVfx, false);
        SetVfxEmitting(engineFireVfx, false);
        SetVfxEmitting(impactSparksVfx, false);
        SetVfxEmitting(explosionVfx, false);

        for (int i = 0; i < wheels.Length; i++)
        {
            if (wheels[i] != null)
            {
                wheels[i].currentLength = restLength;
                SetVfxEmitting(wheels[i].driftSmoke, false);
            }
        }
    }

    public void SetNitroFlameVfx(ParticleSystem flameVfx)
    {
        _nitroFlameVfx = flameVfx;
        SetVfxEmitting(_nitroFlameVfx, false);
    }

    public void AutoBindLoadedGlbParts(Transform glbRoot, Color paintColor)
    {
        if (glbRoot == null || wheels == null) return;

        Material bodyPaintMat = NeonSmoothMeshFactory.CreatePbrMaterial(paintColor, 0.78f, 0.94f);
        Material rimMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.84f, 0.87f, 0.92f), 0.92f, 0.88f);
        Material glassMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.08f, 0.12f, 0.18f, 0.72f), 0.25f, 0.96f);

        foreach (Transform node in glbRoot.GetComponentsInChildren<Transform>(true))
        {
            string n = node.name.ToLowerInvariant();

            if (n.Contains("steering"))
            {
                steeringWheelMesh = node;
                _steeringWheelBaseRot = node.localRotation;
            }
            else if (n.Contains("wheel"))
            {
                int idx = -1;
                if (n.Contains("fl") || (n.Contains("front") && n.Contains("left"))) idx = 0;
                else if (n.Contains("fr") || (n.Contains("front") && n.Contains("right"))) idx = 1;
                else if (n.Contains("rl") || (n.Contains("rear") && n.Contains("left"))) idx = 2;
                else if (n.Contains("rr") || (n.Contains("rear") && n.Contains("right"))) idx = 3;

                if (idx >= 0 && idx < wheels.Length && wheels[idx] != null)
                {
                    wheels[idx].wheelMesh = node;
                    wheels[idx].caliperMesh = null;
                    wheels[idx].isGlbBoundWheel = true;
                    wheels[idx].glbBaseLocalPos = node.localPosition;
                }
            }
            else if (n.Contains("door") && (n.Contains("fl") || n.Contains("left") || n.Contains("driver")))
            {
                doorPivotLeft = node;
            }

            Renderer rend = node.GetComponent<Renderer>();
            if (rend != null)
            {
                if (n == "body" || n.Contains("chassis") || n.Contains("paint")) rend.sharedMaterial = bodyPaintMat;
                else if (n.StartsWith("rim_") || n.Contains("alloy")) rend.sharedMaterial = rimMat;
                else if (n == "glass" || n.Contains("windshield") || n.Contains("window")) rend.sharedMaterial = glassMat;
            }
        }
    }

    private void OnEnable()
    {
        GameEventBus.OnTimeOfDayChanged += HandleTimeOfDayChanged;
        GameEventBus.RaiseRegisterMinimapBlip(transform, isPoliceVehicle ? BlipType.Police : BlipType.Vehicle);
    }

    private void OnDisable()
    {
        GameEventBus.OnTimeOfDayChanged -= HandleTimeOfDayChanged;
        GameEventBus.RaiseUnregisterMinimapBlip(transform);
    }

    private void Update()
    {
        if (_rb.isKinematic) return;

        if (IsOccupied && !_isAIControlled && InputRouter.Instance != null)
        {
            _steerInput = InputRouter.Instance.SteerInput;
            _throttleInput = InputRouter.Instance.ThrottleInput;
            _brakeInput = InputRouter.Instance.BrakeInput;
            _handbrakeHeld = InputRouter.Instance.HandbrakeHeld;
            _nitroHeld = InputRouter.Instance.NitroHeld;

            if (isPoliceVehicle && InputRouter.Instance.SirenTogglePressed)
            {
                SirenActive = !SirenActive;
            }
        }
        else if (!IsOccupied && !_isAIControlled)
        {
            _steerInput = 0f;
            _throttleInput = 0f;
            _brakeInput = 0.7f;
            _handbrakeHeld = true;
            _nitroHeld = false;
        }

        UpdateLightsAndSiren();
        UpdateSteeringWheelVisual();
    }

    private void FixedUpdate()
    {
        // Skip physics simulation completely on kinematic ambient traffic cars (huge mobile CPU win!)
        if (_rb.isKinematic) return;

        // Hard Floor Recovery Guard: IMPOSSIBLE to fall beneath the road
        if (transform.position.y < -1.0f)
        {
            transform.position = new Vector3(transform.position.x, 0.55f, transform.position.z);
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            SetLinearVelocity(Vector3.zero);
            _rb.angularVelocity = Vector3.zero;
            return;
        }

        Vector3 vel = GetLinearVelocity();
        SpeedMs = vel.magnitude;

        if (IsDestroyed)
        {
            SetVfxEmitting(_nitroFlameVfx, false);
            ApplyRollingDrag();
            return;
        }

        if (wheels == null || wheels.Length == 0) return;

        float speedRatio = Mathf.Clamp01(SpeedKmh / maxSpeedKmh);
        float maxSteer = Mathf.Lerp(maxSteerAngleLowSpeed, maxSteerAngleHighSpeed, speedRatio);
        _smoothedSteer = Mathf.MoveTowards(_smoothedSteer, _steerInput * maxSteer, steerResponseSpeed * maxSteer * Time.fixedDeltaTime);

        float maxWheelSlip = 0f;
        int groundedCount = 0;

        for (int i = 0; i < wheels.Length; i++)
        {
            RaycastWheel w = wheels[i];
            if (w == null || w.mountPoint == null) continue;

            SimulateWheel(w, speedRatio, out float wheelSlip);
            if (w.isGrounded) groundedCount++;
            if (wheelSlip > maxWheelSlip) maxWheelSlip = wheelSlip;
        }

        ApplyAntiRollBar(0, 1);
        ApplyAntiRollBar(2, 3);
        ApplyChassisUprightStabilizer(groundedCount);

        if (groundedCount > 0)
        {
            _rb.AddForce(-transform.up * (downforceFactor * SpeedMs), ForceMode.Force);

            bool boosting = IsOccupied && !_isAIControlled && _nitroHeld && _nitroFuel > 0.04f && SpeedKmh < maxSpeedKmh * 1.25f;
            if (boosting)
            {
                _nitroFuel = Mathf.Max(0f, _nitroFuel - 0.34f * Time.fixedDeltaTime);
                _rb.AddForce(transform.forward * (maxDriveForce * 0.85f), ForceMode.Force);
                SetVfxEmitting(_nitroFlameVfx, true);
            }
            else
            {
                _nitroFuel = Mathf.Min(1f, _nitroFuel + 0.14f * Time.fixedDeltaTime);
                SetVfxEmitting(_nitroFlameVfx, false);
            }
        }
        else
        {
            SetVfxEmitting(_nitroFlameVfx, false);
        }

        if (IsOccupied && !_isAIControlled)
        {
            EvaluateDriftAndNearMissRewards(maxWheelSlip);
            PublishTelemetry(maxWheelSlip);
        }
    }

    private void SimulateWheel(RaycastWheel w, float speedRatio, out float outSlip)
    {
        outSlip = 0f;
        w.currentSteerAngle = w.isSteerable ? _smoothedSteer : 0f;
        Quaternion steerRot = Quaternion.AngleAxis(w.currentSteerAngle, transform.up);
        Vector3 wheelFwd = steerRot * transform.forward;
        Vector3 wheelRight = steerRot * transform.right;

        const float rayHeadroom = 0.45f;
        Vector3 rayOrigin = w.mountPoint.position + transform.up * rayHeadroom;
        float rayLen = rayHeadroom + restLength + wheelRadius;
        if (Physics.Raycast(rayOrigin, -transform.up, out RaycastHit hit, rayLen, drivableMask, QueryTriggerInteraction.Ignore))
        {
            w.isGrounded = true;
            w.currentLength = Mathf.Clamp((hit.distance - rayHeadroom) - wheelRadius, 0.06f, restLength);

            float compression = restLength - w.currentLength;
            float compressionVel = Mathf.Clamp((compression - w.prevCompression) / Time.fixedDeltaTime, -4f, 4f);
            w.prevCompression = compression;

            // Strictly clamped suspension load eliminates damper explosion & tunneling!
            float maxWheelLoad = _rb.mass * 9.81f * 0.68f;
            float normalForce = Mathf.Clamp((compression * springStiffness) + (compressionVel * damperStrength), 0f, maxWheelLoad);
            Vector3 suspensionForce = transform.up * normalForce;

            Vector3 pointVel = _rb.GetPointVelocity(hit.point);
            float forwardVel = Vector3.Dot(pointVel, wheelFwd);
            float lateralVel = Vector3.Dot(pointVel, wheelRight);

            float frictionCoeff = (w.isRear && _handbrakeHeld) ? handbrakeRearFriction : baseTireFriction;
            if (_isNightOrRain) frictionCoeff *= 0.90f;

            float slipAngle = Mathf.Atan2(-lateralVel, Mathf.Abs(forwardVel) + 1.4f);
            float pacejkaLat = EvaluatePacejka(slipAngle, pacejkaB, pacejkaC, pacejkaE);
            float desiredLatForce = pacejkaLat * frictionCoeff * normalForce;

            // Velocity-safe clamp: never apply more lateral impulse in 1 frame than needed to cancel sideways slip!
            float maxSafeLatForce = (Mathf.Abs(lateralVel) * (_rb.mass * 0.22f)) / Time.fixedDeltaTime;
            float clampedLatForce = Mathf.Sign(desiredLatForce) * Mathf.Min(Mathf.Abs(desiredLatForce), maxSafeLatForce);
            Vector3 lateralForce = wheelRight * clampedLatForce;

            float longForceMag = 0f;
            if (w.isDriven && _throttleInput > 0.01f && SpeedKmh < maxSpeedKmh)
            {
                float torqueCurve = 1f - (speedRatio * 0.50f);
                longForceMag += _throttleInput * (maxDriveForce * 0.5f) * torqueCurve;
            }

            if (_brakeInput > 0.01f)
            {
                if (forwardVel > 1.2f) longForceMag -= _brakeInput * (maxBrakeForce * 0.25f);
                else if (w.isDriven && SpeedKmh < 55f) longForceMag -= _brakeInput * (maxDriveForce * 0.35f);
            }

            if (w.isRear && _handbrakeHeld)
            {
                longForceMag -= Mathf.Sign(forwardVel) * Mathf.Min(Mathf.Abs(forwardVel) * 1400f, maxBrakeForce * 0.32f);
            }

            longForceMag -= forwardVel * 45f;
            float maxLongGrip = normalForce * frictionCoeff * 1.1f;
            longForceMag = Mathf.Clamp(longForceMag, -maxLongGrip, maxLongGrip);

            // Apply suspension at wheel mount, and tire traction slightly raised to prevent roll-over flipping!
            Vector3 tractionPoint = hit.point + transform.up * 0.30f;
            _rb.AddForceAtPosition(suspensionForce, w.mountPoint.position, ForceMode.Force);
            _rb.AddForceAtPosition(lateralForce + (wheelFwd * longForceMag), tractionPoint, ForceMode.Force);

            float latSlipNorm = Mathf.Clamp01(Mathf.Abs(lateralVel) / 11f);
            bool wheelLock = w.isRear && _handbrakeHeld && SpeedMs > 6f;
            w.slipRatio = wheelLock ? Mathf.Max(latSlipNorm, 0.85f) : latSlipNorm;
            outSlip = w.slipRatio;

            if (!wheelLock) w.spinAngle += ((forwardVel / wheelRadius) * Mathf.Rad2Deg) * Time.fixedDeltaTime;
            UpdateWheelFX(w, hit.point + hit.normal * 0.025f, w.slipRatio > 0.42f && SpeedMs > 7f);
        }
        else
        {
            w.isGrounded = false;
            w.currentLength = Mathf.MoveTowards(w.currentLength, restLength, 3f * Time.fixedDeltaTime);
            w.prevCompression = 0f;
            w.slipRatio = 0f;
            UpdateWheelFX(w, Vector3.zero, false);
        }

        UpdateWheelTransforms(w);
    }

    private void ApplyChassisUprightStabilizer(int groundedCount)
    {
        // Pure PhysX-safe PD anti-roll & pitch stabilizer (zero MoveRotation fighting!)
        Vector3 tiltAxis = Vector3.Cross(transform.up, Vector3.up);
        float uprightStrength = groundedCount > 0 ? 6800f : 3200f;
        _rb.AddTorque(tiltAxis * uprightStrength, ForceMode.Force);

        // Damp local pitch & roll angular velocity while preserving snappy yaw turning
        Vector3 localAv = transform.InverseTransformDirection(_rb.angularVelocity);
        localAv.x *= 0.86f;
        localAv.z *= 0.80f;
        _rb.angularVelocity = transform.TransformDirection(localAv);
    }

    private static float NormalizeAngle(float deg)
    {
        deg %= 360f;
        if (deg > 180f) deg -= 360f;
        if (deg < -180f) deg += 360f;
        return deg;
    }

    private float EvaluatePacejka(float slip, float b, float c, float e)
    {
        float bs = b * slip;
        return Mathf.Sin(c * Mathf.Atan(bs - e * (bs - Mathf.Atan(bs))));
    }

    private void ApplyAntiRollBar(int leftIdx, int rightIdx)
    {
        if (leftIdx >= wheels.Length || rightIdx >= wheels.Length) return;
        RaycastWheel left = wheels[leftIdx];
        RaycastWheel right = wheels[rightIdx];
        if (left == null || right == null || left.mountPoint == null || right.mountPoint == null) return;

        float travelL = left.isGrounded ? (restLength - left.currentLength) / restLength : 0f;
        float travelR = right.isGrounded ? (restLength - right.currentLength) / restLength : 0f;
        float antiRollForce = Mathf.Clamp((travelL - travelR) * antiRollStiffness, -4500f, 4500f);

        if (left.isGrounded) _rb.AddForceAtPosition(-transform.up * antiRollForce, left.mountPoint.position);
        if (right.isGrounded) _rb.AddForceAtPosition(transform.up * antiRollForce, right.mountPoint.position);
    }

    private void UpdateWheelTransforms(RaycastWheel w)
    {
        Quaternion steerLocal = Quaternion.Euler(0f, w.currentSteerAngle, 0f);

        if (w.wheelMesh != null)
        {
            if (w.isGlbBoundWheel)
            {
                float compressionDelta = Mathf.Clamp(restLength - w.currentLength, -0.08f, 0.14f);
                w.wheelMesh.localPosition = w.glbBaseLocalPos + new Vector3(0f, compressionDelta, 0f);
                w.wheelMesh.localRotation = steerLocal * Quaternion.Euler(-w.spinAngle, 0f, 0f);
            }
            else
            {
                Vector3 wheelCenter = w.mountPoint.position - transform.up * w.currentLength;
                w.wheelMesh.position = wheelCenter;
                w.wheelMesh.localRotation = steerLocal * Quaternion.Euler(w.spinAngle, 0f, 0f);
            }
        }
        if (w.caliperMesh != null)
        {
            Vector3 wheelCenter = w.mountPoint.position - transform.up * w.currentLength;
            w.caliperMesh.position = wheelCenter;
            w.caliperMesh.localRotation = steerLocal;
        }
    }

    private void UpdateWheelFX(RaycastWheel w, Vector3 contactPos, bool emitting)
    {
        if (w.skidTrail != null)
        {
            w.skidTrail.emitting = emitting;
            if (emitting) w.skidTrail.transform.position = contactPos;
        }
        SetVfxEmitting(w.driftSmoke, emitting);
    }

    private void SetVfxEmitting(ParticleSystem ps, bool active)
    {
        if (ps == null) return;
        var em = ps.emission;
        em.enabled = active;
        if (active)
        {
            if (!ps.isPlaying) ps.Play();
        }
        else if (ps.isPlaying)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private void UpdateLightsAndSiren()
    {
        // Only burn per-pixel headlight spotlights at night or in rain (saves mobile GPU in daytime!)
        bool headOn = (IsOccupied || _isAIControlled) && !IsDestroyed && _isNightOrRain;
        if (headlights != null)
        {
            for (int i = 0; i < headlights.Length; i++)
            {
                if (headlights[i] != null) headlights[i].enabled = headOn;
            }
        }

        bool braking = (_brakeInput > 0.1f || _handbrakeHeld) && !IsDestroyed;
        if (brakeLights != null)
        {
            for (int i = 0; i < brakeLights.Length; i++)
            {
                if (brakeLights[i] != null) brakeLights[i].enabled = braking;
            }
        }
        if (taillightRenderer != null)
        {
            taillightRenderer.GetPropertyBlock(_tailMpb);
            _tailMpb.SetColor(EmissionColorId, braking ? Color.red * 4.5f : Color.red * 1.1f);
            taillightRenderer.SetPropertyBlock(_tailMpb);
        }

        if (isPoliceVehicle && policeRedLight != null && policeBlueLight != null)
        {
            if (SirenActive && !IsDestroyed)
            {
                _sirenTimer += Time.deltaTime * 10f;
                bool phase = Mathf.Sin(_sirenTimer) > 0f;
                policeRedLight.enabled = phase;
                policeBlueLight.enabled = !phase;
            }
            else
            {
                policeRedLight.enabled = false;
                policeBlueLight.enabled = false;
            }
        }
    }

    private void UpdateSteeringWheelVisual()
    {
        if (steeringWheelMesh == null) return;
        float wheelTurnZ = -(_smoothedSteer / maxSteerAngleLowSpeed) * 145f;
        steeringWheelMesh.localRotation = _steeringWheelBaseRot * Quaternion.Euler(0f, 0f, wheelTurnZ);
    }

    public void SpinKinematicWheels(float speedMs, float deltaTime)
    {
        if (wheels == null || speedMs <= 0.05f) return;
        float deltaDeg = ((speedMs / wheelRadius) * Mathf.Rad2Deg) * deltaTime;
        for (int i = 0; i < wheels.Length; i++)
        {
            RaycastWheel w = wheels[i];
            if (w == null || w.wheelMesh == null) continue;
            w.spinAngle += deltaDeg;
            if (w.isGlbBoundWheel)
                w.wheelMesh.localRotation = Quaternion.Euler(-w.spinAngle, 0f, 0f);
            else
                w.wheelMesh.localRotation = Quaternion.Euler(w.spinAngle, 0f, 0f);
        }
    }

    private void EvaluateDriftAndNearMissRewards(float maxSlip)
    {
        if (maxSlip > 0.45f && SpeedKmh > 45f)
        {
            _driftAccumulator += Time.fixedDeltaTime;
            if (_driftAccumulator >= 2.2f)
            {
                _driftAccumulator = 0f;
                WantedAndPoliceAI.AwardPlayerCash(500, "Drift Bonus");
            }
        }
        else
        {
            _driftAccumulator = Mathf.Max(0f, _driftAccumulator - Time.fixedDeltaTime);
        }

        if (_nearMissCooldown > 0f)
        {
            _nearMissCooldown -= Time.fixedDeltaTime;
        }
        else if (SpeedKmh > 105f)
        {
            int hitCount = Physics.OverlapSphereNonAlloc(transform.position, 4.2f, _overlapBuffer, 1 << 7);
            for (int i = 0; i < hitCount; i++)
            {
                if (_overlapBuffer[i].transform.root == transform) continue;
                _nearMissCooldown = 3.0f;
                WantedAndPoliceAI.AwardPlayerCash(250, "Near Miss");
                break;
            }
        }
    }

    private void PublishTelemetry(float maxSlip)
    {
        float forwardSpeed = Vector3.Dot(GetLinearVelocity(), transform.forward);
        bool isRev = forwardSpeed < -0.8f;
        int gear = isRev ? 0 : Mathf.Clamp(Mathf.FloorToInt(SpeedKmh / 42f) + 1, 1, 6);
        float gearMin = Mathf.Max(0, gear - 1) * 42f;
        float rpmNorm = isRev
            ? Mathf.Clamp01(0.25f + (SpeedKmh / 45f) * 0.75f)
            : Mathf.Clamp01(0.16f + ((SpeedKmh - gearMin) / 46f) * 0.84f);

        GameEventBus.RaiseVehicleTelemetryUpdated(new VehicleTelemetry
        {
            SpeedKmh = SpeedKmh,
            Gear = gear,
            IsReversing = isRev,
            RpmNormalized = rpmNorm,
            Throttle = _throttleInput,
            DriftSlip = maxSlip,
            NitroNormalized = _nitroFuel,
            HeadlightsOn = IsOccupied && !IsDestroyed,
            IsPoliceVehicle = isPoliceVehicle,
            SirenActive = SirenActive,
            HealthNormalized = _health / maxHealth
        });
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (_rb.isKinematic) return;
        float impactSpeed = collision.relativeVelocity.magnitude;
        if (impactSpeed < minImpactDamageSpeed) return;

        Vector3 hitPoint = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
        ApplyDamage((impactSpeed - minImpactDamageSpeed) * 1.8f, hitPoint);

        float intensity = Mathf.Clamp01(impactSpeed / 32f);
        if (IsOccupied)
        {
            GameEventBus.RaiseCameraTrauma(intensity * 0.75f);
            GameEventBus.RaiseImpactAudio(intensity, false);

            if (collision.collider.CompareTag("Police"))
                GameEventBus.RaiseCrimeCommitted(CrimeType.CopAssault, hitPoint, 35f);
            else if (collision.collider.CompareTag("Traffic"))
                GameEventBus.RaiseCrimeCommitted(CrimeType.RecklessCollision, hitPoint, 14f);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsOccupied && other.CompareTag("SafeZone"))
        {
            RepairFull();
            GameEventBus.RaiseSafehouseTriggered(other.transform.position);
        }
    }

    public void ApplyDamage(float amount, Vector3 hitPoint)
    {
        if (IsDestroyed || amount <= 0f) return;
        _health = Mathf.Max(0f, _health - amount);

        if (impactSparksVfx != null)
        {
            impactSparksVfx.transform.position = hitPoint;
            var em = impactSparksVfx.emission;
            em.enabled = true;
            impactSparksVfx.Play();
        }

        float hpRatio = _health / maxHealth;
        if (hpRatio <= 0.5f) SetVfxEmitting(hoodSmokeVfx, true);
        if (hpRatio <= 0.2f) SetVfxEmitting(engineFireVfx, true);
        if (_health <= 0f) DetonateVehicle();
    }

    private void DetonateVehicle()
    {
        IsDestroyed = true;
        SirenActive = false;
        SetVfxEmitting(_nitroFlameVfx, false);

        if (explosionVfx != null)
        {
            var em = explosionVfx.emission;
            em.enabled = true;
            explosionVfx.Play();
        }
        GameEventBus.RaiseImpactAudio(1f, true);
        GameEventBus.RaiseCameraTrauma(1f);

        _rb.AddForce(Vector3.up * explosionForce, ForceMode.Impulse);

        int victimCount = Physics.OverlapSphereNonAlloc(transform.position, explosionRadius, _overlapBuffer);
        for (int i = 0; i < victimCount; i++)
        {
            Rigidbody vrb = _overlapBuffer[i].attachedRigidbody;
            if (vrb != null && vrb != _rb && !vrb.isKinematic)
            {
                vrb.AddExplosionForce(explosionForce * 4f, transform.position, explosionRadius, 1.2f);
            }
        }
    }

    public void RepairFull()
    {
        IsDestroyed = false;
        _health = maxHealth;
        SetVfxEmitting(hoodSmokeVfx, false);
        SetVfxEmitting(engineFireVfx, false);
        SetVfxEmitting(_nitroFlameVfx, false);
    }

    public void SetPlayerOccupied(bool occupied)
    {
        IsOccupied = occupied;
        _isAIControlled = false;
        if (occupied && _rb != null && _rb.isKinematic)
        {
            _rb.isKinematic = false;
        }
        if (!occupied)
        {
            _steerInput = 0f;
            _throttleInput = 0f;
            _brakeInput = 0.75f;
            _nitroHeld = false;
            SetVfxEmitting(_nitroFlameVfx, false);
        }
    }

    public void ResetPhysicsState()
    {
        if (_rb == null) return;
        _rb.isKinematic = false;
        SetLinearVelocity(Vector3.zero);
        _rb.angularVelocity = Vector3.zero;
    }

    public void SetAIControl(float steer, float throttle, float brake, bool handbrake, bool siren)
    {
        _isAIControlled = true;
        IsOccupied = false;
        _steerInput = Mathf.Clamp(steer, -1f, 1f);
        _throttleInput = Mathf.Clamp01(throttle);
        _brakeInput = Mathf.Clamp01(brake);
        _handbrakeHeld = handbrake;
        if (isPoliceVehicle) SirenActive = siren;
    }

    public void SetDoorOpenRatio(float ratio)
    {
        if (doorPivotLeft == null) return;
        doorPivotLeft.localRotation = Quaternion.Euler(0f, -Mathf.Clamp01(ratio) * maxDoorOpenAngle, 0f);
    }

    public Vector3 GetSafeExitPosition()
    {
        int obstacleMask = (1 << 0) | (1 << 7); // Buildings + Other Vehicles
        Vector3 leftCandidate = exitPointLeft != null ? exitPointLeft.position : transform.position - transform.right * 2.1f;
        Vector3 rightCandidate = transform.position + transform.right * 2.1f;
        Vector3 chosen = !Physics.CheckSphere(leftCandidate + Vector3.up * 0.9f, 0.45f, obstacleMask, QueryTriggerInteraction.Ignore)
            ? leftCandidate
            : (!Physics.CheckSphere(rightCandidate + Vector3.up * 0.9f, 0.45f, obstacleMask, QueryTriggerInteraction.Ignore)
                ? rightCandidate
                : transform.position + Vector3.up * 2.0f);

        if (Physics.Raycast(chosen + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 5f, drivableMask, QueryTriggerInteraction.Ignore))
        {
            chosen.y = hit.point.y + 0.08f;
        }
        else if (chosen.y < 0.08f)
        {
            chosen.y = 0.08f;
        }
        return chosen;
    }

    private void ApplyRollingDrag()
    {
        SetLinearVelocity(Vector3.MoveTowards(GetLinearVelocity(), Vector3.zero, 4f * Time.fixedDeltaTime));
    }

    private void HandleTimeOfDayChanged(float normalized24h, bool isRaining)
    {
        _isNightOrRain = isRaining || normalized24h < 6.5f || normalized24h > 18.5f;
    }

    private Vector3 GetLinearVelocity()
    {
#if UNITY_6000_0_OR_NEWER
        return _rb.linearVelocity;
#else
        return _rb.velocity;
#endif
    }

    private void SetLinearVelocity(Vector3 v)
    {
#if UNITY_6000_0_OR_NEWER
        _rb.linearVelocity = v;
#else
        _rb.velocity = v;
#endif
    }
}
