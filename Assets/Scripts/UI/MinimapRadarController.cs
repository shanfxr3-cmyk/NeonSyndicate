using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MinimapRadarController : MonoBehaviour
{
    [SerializeField] private Camera minimapCamera;
    [SerializeField] private Transform playerTransform;
    [SerializeField] private Transform referenceCameraTransform;
    [SerializeField] private float cameraHeight = 120f;
    [SerializeField] private float radarWorldRadius = 68f;

    [SerializeField] private RectTransform radarMaskRect;
    [SerializeField] private RectTransform blipContainer;
    [SerializeField] private RectTransform compassRingRect;
    [SerializeField] private RectTransform playerArrowRect;
    [SerializeField] private int initialBlipPoolSize = 32;

    private readonly Color _vehicleColor = Color.white;
    private readonly Color _safehouseColor = new Color(0.15f, 0.95f, 0.45f);
    private readonly Color _waypointColor = new Color(1f, 0.85f, 0.1f);
    private readonly Color _policeRedColor = new Color(1f, 0.15f, 0.2f);
    private readonly Color _policeBlueColor = new Color(0.15f, 0.55f, 1f);

    private class ActiveBlip
    {
        public Transform Target;
        public BlipType Type;
        public Image Icon;
    }

    private readonly Stack<Image> _blipPool = new Stack<Image>();
    private readonly Dictionary<Transform, ActiveBlip> _activeBlips = new Dictionary<Transform, ActiveBlip>();
    private readonly List<Transform> _cleanupBuffer = new List<Transform>();

    private Transform _currentTrackedTarget;
    private float _uiRadarRadius = 92f;
    private Sprite _circleSprite;

    public void ConfigureRuntimeRadar(
        Camera miniCam,
        Transform player,
        Transform mainCam,
        RectTransform maskRect,
        RectTransform blipsRoot,
        RectTransform compassRing,
        RectTransform playerArrow,
        Sprite circleSprite)
    {
        minimapCamera = miniCam;
        playerTransform = player;
        _currentTrackedTarget = player;
        referenceCameraTransform = mainCam;
        radarMaskRect = maskRect;
        blipContainer = blipsRoot;
        compassRingRect = compassRing;
        playerArrowRect = playerArrow;
        _circleSprite = circleSprite;
        _uiRadarRadius = maskRect != null ? (maskRect.sizeDelta.x * 0.5f) - 10f : 92f;

        for (int i = 0; i < initialBlipPoolSize; i++)
        {
            Image img = CreateBlipIcon();
            img.gameObject.SetActive(false);
            _blipPool.Push(img);
        }
    }

    private void OnEnable()
    {
        GameEventBus.OnRegisterMinimapBlip += RegisterBlip;
        GameEventBus.OnUnregisterMinimapBlip += UnregisterBlip;
        GameEventBus.OnVehicleEntered += HandleVehicleEntered;
        GameEventBus.OnVehicleExited += HandleVehicleExited;
    }

    private void OnDisable()
    {
        GameEventBus.OnRegisterMinimapBlip -= RegisterBlip;
        GameEventBus.OnUnregisterMinimapBlip -= UnregisterBlip;
        GameEventBus.OnVehicleEntered -= HandleVehicleEntered;
        GameEventBus.OnVehicleExited -= HandleVehicleExited;
    }

    private void LateUpdate()
    {
        if (_currentTrackedTarget == null) return;

        float camYaw = referenceCameraTransform != null ? referenceCameraTransform.eulerAngles.y : _currentTrackedTarget.eulerAngles.y;

        if (minimapCamera != null)
        {
            minimapCamera.orthographicSize = radarWorldRadius;
            minimapCamera.transform.position = new Vector3(_currentTrackedTarget.position.x, _currentTrackedTarget.position.y + cameraHeight, _currentTrackedTarget.position.z);
            minimapCamera.transform.rotation = Quaternion.Euler(90f, camYaw, 0f);
        }

        if (compassRingRect != null) compassRingRect.localEulerAngles = new Vector3(0f, 0f, camYaw);
        if (playerArrowRect != null) playerArrowRect.localEulerAngles = new Vector3(0f, 0f, camYaw - _currentTrackedTarget.eulerAngles.y);

        UpdateEdgeClampedBlips(camYaw);
    }

    private void UpdateEdgeClampedBlips(float camYaw)
    {
        _cleanupBuffer.Clear();
        Vector3 center = _currentTrackedTarget.position;
        float rad = camYaw * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        bool policeFlashPhase = Mathf.Sin(Time.time * 12f) > 0f;

        foreach (var kvp in _activeBlips)
        {
            ActiveBlip blip = kvp.Value;
            if (blip.Target == null)
            {
                _cleanupBuffer.Add(kvp.Key);
                continue;
            }

            bool visible = blip.Target.gameObject.activeInHierarchy && blip.Target != _currentTrackedTarget;
            blip.Icon.gameObject.SetActive(visible);
            if (!visible) continue;

            float dx = blip.Target.position.x - center.x;
            float dz = blip.Target.position.z - center.z;
            float rx = dx * cos - dz * sin;
            float ry = dx * sin + dz * cos;

            Vector2 normalized = new Vector2(rx / radarWorldRadius, ry / radarWorldRadius);
            if (normalized.sqrMagnitude > 1f)
            {
                bool clampToEdge = blip.Type == BlipType.Police || blip.Type == BlipType.Safehouse || blip.Type == BlipType.Waypoint;
                if (!clampToEdge)
                {
                    blip.Icon.gameObject.SetActive(false);
                    continue;
                }
                normalized.Normalize();
            }

            blip.Icon.rectTransform.anchoredPosition = normalized * _uiRadarRadius;
            if (blip.Type == BlipType.Police) blip.Icon.color = policeFlashPhase ? _policeRedColor : _policeBlueColor;
        }

        for (int i = 0; i < _cleanupBuffer.Count; i++) UnregisterBlip(_cleanupBuffer[i]);
    }

    private void RegisterBlip(Transform target, BlipType type)
    {
        if (target == null || _activeBlips.ContainsKey(target) || blipContainer == null) return;

        Image icon = _blipPool.Count > 0 ? _blipPool.Pop() : CreateBlipIcon();
        icon.gameObject.SetActive(true);
        icon.color = type switch
        {
            BlipType.Police => _policeRedColor,
            BlipType.Safehouse => _safehouseColor,
            BlipType.Waypoint => _waypointColor,
            _ => _vehicleColor
        };
        _activeBlips[target] = new ActiveBlip { Target = target, Type = type, Icon = icon };
    }

    private void UnregisterBlip(Transform target)
    {
        if (target == null || !_activeBlips.TryGetValue(target, out ActiveBlip blip)) return;
        if (blip.Icon != null)
        {
            blip.Icon.gameObject.SetActive(false);
            _blipPool.Push(blip.Icon);
        }
        _activeBlips.Remove(target);
    }

    private Image CreateBlipIcon()
    {
        GameObject go = new GameObject("RadarBlip", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(blipContainer, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(11f, 11f);
        Image img = go.GetComponent<Image>();
        img.sprite = _circleSprite;
        img.raycastTarget = false;
        return img;
    }

    private void HandleVehicleEntered(ArcadeSimVehicleController vehicle)
    {
        if (vehicle != null) _currentTrackedTarget = vehicle.transform;
    }

    private void HandleVehicleExited(ArcadeSimVehicleController vehicle) => _currentTrackedTarget = playerTransform;
}
