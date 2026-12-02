using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(Camera))]
public class DynamicThirdPersonCamera : MonoBehaviour
{
    [Header("Targets")]
    [SerializeField] private ThirdPersonCharacterController playerController;
    [SerializeField] private LayerMask collisionMask = ~((1 << 6) | (1 << 7) | (1 << 9) | (1 << 10));

    [Header("GTA 5 / GTA 6 Framing Offsets (relative to shoulder / car roof pivot)")]
    [SerializeField] private Vector3 onFootOffset = new Vector3(0.52f, 0.14f, -3.15f);
    [SerializeField] private Vector3 aimOffset = new Vector3(0.72f, 0.12f, -1.95f);
    [SerializeField] private Vector3 drivingOffset = new Vector3(0f, 0.72f, -4.85f);
    [SerializeField] private float minPitch = -22f;
    [SerializeField] private float maxPitch = 48f;
    [SerializeField] private float drivingAutoAlignDelay = 1.25f;
    [SerializeField] private float drivingAutoAlignSpeed = 4.2f;

    [Header("Speed FOV & Subtle URP Motion Blur")]
    [SerializeField] private float baseFov = 60f;
    [SerializeField] private float maxSpeedFov = 80f;
    [SerializeField] private float fovSmoothSpeed = 6f;
    [SerializeField] private Volume postProcessVolume;
    [SerializeField] private float maxMotionBlurIntensity = 0.28f;

    [Header("Spring-Arm & Trauma Shake")]
    [SerializeField] private float collisionRadius = 0.25f;
    [SerializeField] private float positionSmoothSpeed = 16f;
    [SerializeField] private float traumaDecayRate = 1.65f;
    [SerializeField] private float maxShakePos = 0.28f;
    [SerializeField] private float maxShakeAngle = 2.2f;

    private Camera _cam;
    private MotionBlur _motionBlur;
    private ArcadeSimVehicleController _activeVehicle;
    private float _yaw;
    private float _pitch = 7.5f;
    private float _trauma;
    private float _manualLookCooldown;
    private float _currentArmLength;
    private int _cameraPresetIndex; // 0 = Standard GTA, 1 = Wide Chase, 2 = Close / Hood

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
        GameEventBus.OnCameraCycleRequested += HandleCameraCycle;
    }

    private void OnDisable()
    {
        GameEventBus.OnVehicleEntered -= HandleVehicleEntered;
        GameEventBus.OnVehicleExited -= HandleVehicleExited;
        GameEventBus.OnCameraTrauma -= HandleCameraTrauma;
        GameEventBus.OnCameraCycleRequested -= HandleCameraCycle;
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
            else if (_activeVehicle.SpeedKmh > 8f)
            {
                _yaw = Mathf.LerpAngle(_yaw, _activeVehicle.transform.eulerAngles.y, drivingAutoAlignSpeed * Time.deltaTime);
                _pitch = Mathf.Lerp(_pitch, 9.5f, drivingAutoAlignSpeed * Time.deltaTime);
            }
        }

        float speedNorm = isDriving ? Mathf.Clamp01(_activeVehicle.SpeedKmh / 220f) : 0f;
        bool isAiming = !isDriving && InputRouter.Instance != null && InputRouter.Instance.IsAiming;

        Vector3 presetDriving = _cameraPresetIndex switch
        {
            1 => new Vector3(0f, 1.15f, -6.1f),
            2 => new Vector3(0f, 0.42f, -1.65f),
            _ => drivingOffset
        };
        Vector3 presetFoot = _cameraPresetIndex switch
        {
            1 => new Vector3(0.58f, 0.25f, -4.15f),
            2 => new Vector3(0.42f, 0.08f, -2.35f),
            _ => onFootOffset
        };

        Vector3 targetOffset = isDriving
            ? presetDriving + new Vector3(0f, 0f, -speedNorm * 0.9f)
            : (isAiming ? aimOffset : presetFoot);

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

        // Keep camera cleanly above ground level
        if (desiredPos.y < 0.45f) desiredPos.y = 0.45f;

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
        _manualLookCooldown = 0.15f;
        _pitch = 9.5f;
    }

    private void HandleVehicleExited(ArcadeSimVehicleController vehicle)
    {
        _activeVehicle = null;
        _pitch = 7.5f;
    }

    private void HandleCameraTrauma(float amount) => _trauma = Mathf.Clamp01(_trauma + amount);

    private void HandleCameraCycle()
    {
        _cameraPresetIndex = (_cameraPresetIndex + 1) % 3;
    }
}
