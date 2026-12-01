using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(Camera))]
public class DynamicThirdPersonCamera : MonoBehaviour
{
    [Header("Targets")]
    [SerializeField] private ThirdPersonCharacterController playerController;
    [SerializeField] private LayerMask collisionMask = ~((1 << 6) | (1 << 7) | (1 << 9) | (1 << 10));

    [Header("On-Foot & Driving Offsets")]
    [SerializeField] private Vector3 onFootOffset = new Vector3(0.45f, 1.6f, -3.9f);
    [SerializeField] private Vector3 aimOffset = new Vector3(0.75f, 1.62f, -2.1f);
    [SerializeField] private Vector3 drivingOffset = new Vector3(0f, 2.25f, -6.4f);
    [SerializeField] private float minPitch = -32f;
    [SerializeField] private float maxPitch = 62f;
    [SerializeField] private float drivingAutoAlignDelay = 1.4f;
    [SerializeField] private float drivingAutoAlignSpeed = 3.8f;

    [Header("Speed FOV & URP Post-Processing")]
    [SerializeField] private float baseFov = 64f;
    [SerializeField] private float maxSpeedFov = 88f;
    [SerializeField] private float fovSmoothSpeed = 6f;
    [SerializeField] private Volume postProcessVolume;
    [SerializeField] private float maxMotionBlurIntensity = 0.45f;

    [Header("Spring-Arm & Trauma Shake")]
    [SerializeField] private float collisionRadius = 0.28f;
    [SerializeField] private float positionSmoothSpeed = 14f;
    [SerializeField] private float traumaDecayRate = 1.55f;
    [SerializeField] private float maxShakePos = 0.35f;
    [SerializeField] private float maxShakeAngle = 2.8f;

    private Camera _cam;
    private MotionBlur _motionBlur;
    private ArcadeSimVehicleController _activeVehicle;
    private float _yaw;
    private float _pitch = 14f;
    private float _trauma;
    private float _manualLookCooldown;
    private float _currentArmLength;

    private void Awake()
    {
        _cam = GetComponent<Camera>();
        _currentArmLength = Mathf.Abs(onFootOffset.z);
    }

    public void ConfigureRuntimeCamera(ThirdPersonCharacterController player, Volume ppVolume)
    {
        playerController = player;
        postProcessVolume = ppVolume;
        if (postProcessVolume != null && postProcessVolume.profile != null)
        {
            postProcessVolume.profile.TryGet(out _motionBlur);
        }
    }

    private void OnEnable()
    {
        GameEventBus.OnVehicleEntered += HandleVehicleEntered;
        GameEventBus.OnVehicleExited += HandleVehicleExited;
        GameEventBus.OnCameraTrauma += HandleCameraTrauma;
    }

    private void OnDisable()
    {
        GameEventBus.OnVehicleEntered -= HandleVehicleEntered;
        GameEventBus.OnVehicleExited -= HandleVehicleExited;
        GameEventBus.OnCameraTrauma -= HandleCameraTrauma;
    }

    private void LateUpdate()
    {
        if (playerController == null) return;

        bool isDriving = _activeVehicle != null && playerController.IsDriving;
        Transform pivot = isDriving ? _activeVehicle.CameraFocusPoint : playerController.CameraFollowTarget;

        Vector2 look = InputRouter.Instance != null ? InputRouter.Instance.LookInput : Vector2.zero;
        if (look.sqrMagnitude > 0.001f)
        {
            _yaw += look.x;
            _pitch = Mathf.Clamp(_pitch - look.y, minPitch, maxPitch);
            _manualLookCooldown = drivingAutoAlignDelay;
        }
        else if (isDriving)
        {
            if (_manualLookCooldown > 0f) _manualLookCooldown -= Time.deltaTime;
            else if (_activeVehicle.SpeedKmh > 10f)
            {
                _yaw = Mathf.LerpAngle(_yaw, _activeVehicle.transform.eulerAngles.y, drivingAutoAlignSpeed * Time.deltaTime);
                _pitch = Mathf.Lerp(_pitch, 12f, drivingAutoAlignSpeed * Time.deltaTime);
            }
        }

        float speedNorm = isDriving ? Mathf.Clamp01(_activeVehicle.SpeedKmh / 220f) : 0f;
        bool isAiming = !isDriving && InputRouter.Instance != null && InputRouter.Instance.IsAiming;

        Vector3 targetOffset = isDriving
            ? drivingOffset + new Vector3(0f, 0f, -speedNorm * 1.15f)
            : (isAiming ? aimOffset : onFootOffset);

        Quaternion orbitRot = Quaternion.Euler(_pitch, _yaw, 0f);
        Vector3 anchorPos = pivot.position + Vector3.up * targetOffset.y + orbitRot * new Vector3(targetOffset.x, 0f, 0f);
        Vector3 backDir = orbitRot * Vector3.back;
        float desiredArm = Mathf.Abs(targetOffset.z);

        float targetArm = desiredArm;
        if (Physics.SphereCast(anchorPos, collisionRadius, backDir, out RaycastHit hit, desiredArm, collisionMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.root != playerController.transform && (_activeVehicle == null || hit.transform.root != _activeVehicle.transform))
            {
                targetArm = Mathf.Max(0.85f, hit.distance - 0.1f);
            }
        }

        float smoothRate = targetArm < _currentArmLength ? positionSmoothSpeed * 2.5f : positionSmoothSpeed;
        _currentArmLength = Mathf.Lerp(_currentArmLength, targetArm, smoothRate * Time.deltaTime);

        Vector3 desiredPos = anchorPos + backDir * _currentArmLength;

        Vector3 shakeOffset = Vector3.zero;
        Quaternion shakeRot = Quaternion.identity;
        if (_trauma > 0.001f)
        {
            float shake = _trauma * _trauma;
            float t = Time.time * 28f;
            shakeOffset = new Vector3(
                (Mathf.PerlinNoise(t, 1.3f) - 0.5f) * 2f * maxShakePos * shake,
                (Mathf.PerlinNoise(2.7f, t) - 0.5f) * 2f * maxShakePos * shake,
                0f);
            shakeRot = Quaternion.Euler(
                (Mathf.PerlinNoise(t, 4.1f) - 0.5f) * 2f * maxShakeAngle * shake,
                (Mathf.PerlinNoise(5.9f, t) - 0.5f) * 2f * maxShakeAngle * shake,
                (Mathf.PerlinNoise(t, 8.2f) - 0.5f) * 2f * maxShakeAngle * shake);
            _trauma = Mathf.Max(0f, _trauma - traumaDecayRate * Time.deltaTime);
        }

        transform.position = desiredPos + orbitRot * shakeOffset;
        transform.rotation = orbitRot * shakeRot;

        float targetFov = isAiming ? baseFov - 14f : Mathf.Lerp(baseFov, maxSpeedFov, speedNorm);
        _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, fovSmoothSpeed * Time.deltaTime);

        if (_motionBlur != null)
        {
            _motionBlur.intensity.Override(speedNorm * maxMotionBlurIntensity);
        }
    }

    private void HandleVehicleEntered(ArcadeSimVehicleController vehicle)
    {
        _activeVehicle = vehicle;
        _manualLookCooldown = 0.25f;
    }

    private void HandleVehicleExited(ArcadeSimVehicleController vehicle) => _activeVehicle = null;
    private void HandleCameraTrauma(float amount) => _trauma = Mathf.Clamp01(_trauma + amount);
}
