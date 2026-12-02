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

    [Header("Suspension & Chassis")]
    [SerializeField] private Vector3 centerOfMassOffset = new Vector3(0f, -0.45f, 0.1f);
    [SerializeField] private float restLength = 0.56f;
    [SerializeField] private float wheelRadius = 0.37f;
    [SerializeField] private float springStiffness = 34000f;
    [SerializeField] private float damperStrength = 4300f;
    [SerializeField] private float antiRollStiffness = 9500f;
    [SerializeField] private LayerMask drivableMask = ~((1 << 6) | (1 << 7) | (1 << 9) | (1 << 10));

    [Header("Drivetrain & Pacejka Tire Model")]
    [SerializeField] private float maxDriveForce = 12800f;
    [SerializeField] private float maxBrakeForce = 15500f;
    [SerializeField] private float maxSpeedKmh = 240f;
    [SerializeField] private float maxSteerAngleLowSpeed = 35f;
    [SerializeField] private float maxSteerAngleHighSpeed = 12f;
    [SerializeField] private float steerResponseSpeed = 9f;
    [SerializeField] private float pacejkaB = 10f;
    [SerializeField] private float pacejkaC = 1.65f;
    [SerializeField] private float pacejkaE = 0.35f;
    [SerializeField] private float baseTireFriction = 1.25f;
    [SerializeField] private float handbrakeRearFriction = 0.36f;
    [SerializeField] private float downforceFactor = 36f;

    [Header("Lights & Police Equipment")]
    [SerializeField] private bool isPoliceVehicle;
    [SerializeField] private Light[] headlights;
    [SerializeField] private Light[] brakeLights;
    [SerializeField] private Renderer taillightRenderer;
    [SerializeField] private Light policeRedLight;
    [SerializeField] private Light policeBlueLight;

    [Header("Damage & Destruction VFX")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float minImpactDamageSpeed = 6.5f;
    [SerializeField] private ParticleSystem hoodSmokeVfx;
    [SerializeField] private ParticleSystem engineFireVfx;
    [SerializeField] private ParticleSystem impactSparksVfx;
    [SerializeField] private ParticleSystem explosionVfx;
    [SerializeField] private float explosionRadius = 11f;
    [SerializeField] private float explosionForce = 950f;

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
    private bool _isNightOrRain = true;
    private MaterialPropertyBlock _tailMpb;
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _rb.centerOfMass = centerOfMassOffset;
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

        for (int i = 0; i < wheels.Length; i++)
        {
            if (wheels[i] != null) wheels[i].currentLength = restLength;
        }
    }

    /// <summary>
    /// Automatically binds separate wheel, door, and steering wheel sub-meshes when a real .glb vehicle is mounted.
    /// </summary>
    public void AutoBindLoadedGlbParts(Transform glbRoot, Color paintColor)
    {
        if (glbRoot == null || wheels == null) return;

        Material bodyPaintMat = NeonSmoothMeshFactory.CreatePbrMaterial(paintColor, 0.78f, 0.94f);
        Material rimMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.84f, 0.87f, 0.92f), 0.92f, 0.88f);
        Material glassMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.05f, 0.08f, 0.14f, 0.72f), 0.25f, 0.96f);

        foreach (Transform node in glbRoot.GetComponentsInChildren<Transform>(true))
        {
            string n = node.name.ToLowerInvariant();

            if (n.Contains("steering"))
            {
                steeringWheelMesh = node;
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
                if (n == "body" || n.Contains("chassis") || n.Contains("paint"))
                {
                    rend.sharedMaterial = bodyPaintMat;
                }
                else if (n.StartsWith("rim_") || n.Contains("alloy"))
                {
                    rend.sharedMaterial = rimMat;
                }
                else if (n == "glass" || n.Contains("windshield") || n.Contains("window"))
                {
                    rend.sharedMaterial = glassMat;
                }
            }
        }
    }

    public void SetNitroFlameVfx(ParticleSystem flameVfx) => _nitroFlameVfx = flameVfx;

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
            _brakeInput = 0.65f;
            _handbrakeHeld = true;
        }

        UpdateLightsAndSiren();
        UpdateSteeringWheelVisual();
    }

    private void FixedUpdate()
    {
        Vector3 vel = GetLinearVelocity();
        SpeedMs = vel.magnitude;

        if (IsDestroyed)
        {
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

        if (groundedCount > 0)
        {
            _rb.AddForce(-transform.up * (downforceFactor * SpeedMs), ForceMode.Force);

            bool boosting = IsOccupied && !_isAIControlled && _nitroHeld && _nitroFuel > 0.04f && SpeedKmh < maxSpeedKmh * 1.28f;
            if (boosting)
            {
                _nitroFuel = Mathf.Max(0f, _nitroFuel - 0.34f * Time.fixedDeltaTime);
                _rb.AddForce(transform.forward * (maxDriveForce * 0.92f), ForceMode.Force);
                if (_nitroFlameVfx != null && !_nitroFlameVfx.isPlaying) _nitroFlameVfx.Play();
            }
            else
            {
                _nitroFuel = Mathf.Min(1f, _nitroFuel + 0.14f * Time.fixedDeltaTime);
                if (_nitroFlameVfx != null && _nitroFlameVfx.isPlaying) _nitroFlameVfx.Stop();
            }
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

        float rayLen = restLength + wheelRadius;
        if (Physics.Raycast(w.mountPoint.position, -transform.up, out RaycastHit hit, rayLen, drivableMask, QueryTriggerInteraction.Ignore))
        {
            w.isGrounded = true;
            w.currentLength = Mathf.Clamp(hit.distance - wheelRadius, 0.05f, restLength);

            float compression = restLength - w.currentLength;
            float compressionVel = (compression - w.prevCompression) / Time.fixedDeltaTime;
            w.prevCompression = compression;

            float normalForce = Mathf.Max(0f, (compression * springStiffness) + (compressionVel * damperStrength));
            Vector3 suspensionForce = transform.up * normalForce;

            Vector3 pointVel = _rb.GetPointVelocity(hit.point);
            float forwardVel = Vector3.Dot(pointVel, wheelFwd);
            float lateralVel = Vector3.Dot(pointVel, wheelRight);

            float frictionCoeff = (w.isRear && _handbrakeHeld) ? handbrakeRearFriction : baseTireFriction;
            if (_isNightOrRain) frictionCoeff *= 0.88f;

            float slipAngle = Mathf.Atan2(-lateralVel, Mathf.Abs(forwardVel) + 0.75f);
            float pacejkaLat = EvaluatePacejka(slipAngle, pacejkaB, pacejkaC, pacejkaE);
            Vector3 lateralForce = wheelRight * (pacejkaLat * frictionCoeff * normalForce);

            float longForceMag = 0f;
            if (w.isDriven && _throttleInput > 0.01f && SpeedKmh < maxSpeedKmh)
            {
                float torqueCurve = 1f - (speedRatio * 0.52f);
                longForceMag += _throttleInput * (maxDriveForce * 0.5f) * torqueCurve;
            }

            if (_brakeInput > 0.01f)
            {
                if (forwardVel > 1.2f) longForceMag -= _brakeInput * (maxBrakeForce * 0.25f);
                else if (w.isDriven && SpeedKmh < 55f) longForceMag -= _brakeInput * (maxDriveForce * 0.35f);
            }

            if (w.isRear && _handbrakeHeld)
            {
                longForceMag -= Mathf.Sign(forwardVel) * Mathf.Min(Mathf.Abs(forwardVel) * 1800f, maxBrakeForce * 0.35f);
            }

            longForceMag -= forwardVel * 45f;
            float maxLongGrip = normalForce * frictionCoeff * 1.15f;
            longForceMag = Mathf.Clamp(longForceMag, -maxLongGrip, maxLongGrip);

            _rb.AddForceAtPosition(suspensionForce + lateralForce + (wheelFwd * longForceMag), hit.point, ForceMode.Force);

            float latSlipNorm = Mathf.Clamp01(Mathf.Abs(lateralVel) / 11f);
            bool wheelLock = w.isRear && _handbrakeHeld && SpeedMs > 4f;
            w.slipRatio = wheelLock ? Mathf.Max(latSlipNorm, 0.85f) : latSlipNorm;
            outSlip = w.slipRatio;

            if (!wheelLock) w.spinAngle += ((forwardVel / wheelRadius) * Mathf.Rad2Deg) * Time.fixedDeltaTime;
            UpdateWheelFX(w, hit.point + hit.normal * 0.025f, w.slipRatio > 0.35f && SpeedMs > 5f);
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
        float antiRollForce = (travelL - travelR) * antiRollStiffness;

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
                float compressionDelta = Mathf.Clamp(restLength - w.currentLength, -0.14f, 0.22f);
                w.wheelMesh.localPosition = w.glbBaseLocalPos + new Vector3(0f, compressionDelta, 0f);
                // GLB parent is rotated 180 on Y, so spin around local X is negated for forward rolling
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
        if (w.driftSmoke != null)
        {
            var emission = w.driftSmoke.emission;
            emission.enabled = emitting;
            if (emitting && !w.driftSmoke.isPlaying) w.driftSmoke.Play();
        }
    }

    private void UpdateLightsAndSiren()
    {
        bool headOn = (IsOccupied || _isAIControlled) && !IsDestroyed;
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
            _tailMpb.SetColor(EmissionColorId, braking ? Color.red * 5.5f : Color.red * 1.4f);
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
        steeringWheelMesh.localRotation = Quaternion.Euler(0f, 0f, wheelTurnZ);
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
            Collider[] hits = Physics.OverlapSphere(transform.position, 4.2f, 1 << 7);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].transform.root == transform) continue;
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
        float impactSpeed = collision.relativeVelocity.magnitude;
        if (impactSpeed < minImpactDamageSpeed) return;

        Vector3 hitPoint = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
        ApplyDamage((impactSpeed - minImpactDamageSpeed) * 2.1f, hitPoint);

        float intensity = Mathf.Clamp01(impactSpeed / 32f);
        if (IsOccupied)
        {
            GameEventBus.RaiseCameraTrauma(intensity * 0.85f);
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
            impactSparksVfx.Play();
        }

        float hpRatio = _health / maxHealth;
        if (hpRatio <= 0.5f && hoodSmokeVfx != null && !hoodSmokeVfx.isPlaying) hoodSmokeVfx.Play();
        if (hpRatio <= 0.2f && engineFireVfx != null && !engineFireVfx.isPlaying) engineFireVfx.Play();
        if (_health <= 0f) DetonateVehicle();
    }

    private void DetonateVehicle()
    {
        IsDestroyed = true;
        SirenActive = false;

        if (explosionVfx != null) explosionVfx.Play();
        GameEventBus.RaiseImpactAudio(1f, true);
        GameEventBus.RaiseCameraTrauma(1f);

        _rb.AddForce(Vector3.up * explosionForce * 1.4f, ForceMode.Impulse);
        _rb.AddTorque(UnityEngine.Random.insideUnitSphere * explosionForce, ForceMode.Impulse);

        Collider[] victims = Physics.OverlapSphere(transform.position, explosionRadius);
        for (int i = 0; i < victims.Length; i++)
        {
            if (victims[i].attachedRigidbody != null && victims[i].attachedRigidbody != _rb)
            {
                victims[i].attachedRigidbody.AddExplosionForce(explosionForce * 6f, transform.position, explosionRadius, 1.5f);
            }
        }
    }

    public void RepairFull()
    {
        IsDestroyed = false;
        _health = maxHealth;
        if (hoodSmokeVfx != null) hoodSmokeVfx.Stop();
        if (engineFireVfx != null) engineFireVfx.Stop();
    }

    public void SetPlayerOccupied(bool occupied)
    {
        IsOccupied = occupied;
        _isAIControlled = false;
        if (!occupied)
        {
            _steerInput = 0f;
            _throttleInput = 0f;
            _brakeInput = 0.75f;
        }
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
        if (exitPointLeft != null && !Physics.CheckSphere(exitPointLeft.position + Vector3.up * 0.8f, 0.45f, drivableMask))
        {
            return exitPointLeft.position;
        }
        return transform.position + transform.right * 2.1f + Vector3.up * 0.25f;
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
