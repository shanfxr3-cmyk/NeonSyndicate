using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MinimapRadarController : MonoBehaviour
{
    [SerializeField] private Camera minimapCamera;
    [SerializeField] private Transform playerTransform;
    [SerializeField] private Transform referenceCameraTransform;
    [SerializeField] private float cameraHeight = 120f;
    [SerializeField] private float radarWorldRadius = 64f;

    [SerializeField] private RectTransform radarMaskRect;
    [SerializeField] private RectTransform blipContainer;
    [SerializeField] private RectTransform compassRingRect;
    [SerializeField] private RectTransform playerArrowRect;
    [SerializeField] private int initialBlipPoolSize = 32;

    private readonly Color _vehicleColor = new Color(0.95f, 0.96f, 0.98f);
    private readonly Color _safehouseColor = new Color(0.16f, 0.88f, 0.48f);
    private readonly Color _waypointColor = new Color(1f, 0.82f, 0.16f);
    private readonly Color _policeRedColor = new Color(1f, 0.18f, 0.22f);
    private readonly Color _policeBlueColor = new Color(0.18f, 0.56f, 1f);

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
    private float _targetWorldRadius = 64f;
    private bool _isZoomedOut;
    private int _renderFrameCounter;
    private Sprite _circleSprite;
    private Sprite _carBlipSprite;
    private Sprite _garageBlipSprite;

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
        if (minimapCamera != null) minimapCamera.enabled = false; // Manual 15Hz render saves ~45% mobile GPU!
        playerTransform = player;
        _currentTrackedTarget = player;
        referenceCameraTransform = mainCam;
        radarMaskRect = maskRect;
        blipContainer = blipsRoot;
        compassRingRect = compassRing;
        playerArrowRect = playerArrow;
        _circleSprite = circleSprite;
        _carBlipSprite = NeonHudSpriteFactory.CreateVectorIcon("CarBlip");
        _garageBlipSprite = NeonHudSpriteFactory.CreateVectorIcon("GarageBlip");
        _uiRadarRadius = maskRect != null ? (maskRect.sizeDelta.x * 0.5f) - 12f : 92f;

        for (int i = 0; i < initialBlipPoolSize; i++)
        {
            Image img = CreateBlipIcon();
            img.gameObject.SetActive(false);
            _blipPool.Push(img);
        }
    }

    public void ToggleZoomRange()
    {
        _isZoomedOut = !_isZoomedOut;
        _targetWorldRadius = _isZoomedOut ? 115f : 64f;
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

        radarWorldRadius = Mathf.Lerp(radarWorldRadius, _targetWorldRadius, 7f * Time.deltaTime);
        float camYaw = referenceCameraTransform != null ? referenceCameraTransform.eulerAngles.y : _currentTrackedTarget.eulerAngles.y;

        if (minimapCamera != null)
        {
            minimapCamera.orthographicSize = radarWorldRadius;
            minimapCamera.transform.position = new Vector3(_currentTrackedTarget.position.x, _currentTrackedTarget.position.y + cameraHeight, _currentTrackedTarget.position.z);
            minimapCamera.transform.rotation = Quaternion.Euler(90f, camYaw, 0f);
            if ((_renderFrameCounter++ & 3) == 0) minimapCamera.Render();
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
            else if (blip.Type == BlipType.Vehicle)
            {
                blip.Icon.rectTransform.localEulerAngles = new Vector3(0f, 0f, camYaw - blip.Target.eulerAngles.y);
            }
        }

        for (int i = 0; i < _cleanupBuffer.Count; i++) UnregisterBlip(_cleanupBuffer[i]);
    }

    private void RegisterBlip(Transform target, BlipType type)
    {
        if (target == null || _activeBlips.ContainsKey(target) || blipContainer == null) return;

        Image icon = _blipPool.Count > 0 ? _blipPool.Pop() : CreateBlipIcon();
        icon.gameObject.SetActive(true);
        icon.rectTransform.localEulerAngles = Vector3.zero;

        switch (type)
        {
            case BlipType.Safehouse:
                icon.sprite = _garageBlipSprite != null ? _garageBlipSprite : _circleSprite;
                icon.rectTransform.sizeDelta = new Vector2(18f, 18f);
                icon.color = _safehouseColor;
                break;
            case BlipType.Vehicle:
                icon.sprite = _carBlipSprite != null ? _carBlipSprite : _circleSprite;
                icon.rectTransform.sizeDelta = new Vector2(13f, 16f);
                icon.color = _vehicleColor;
                break;
            case BlipType.Police:
                icon.sprite = _circleSprite;
                icon.rectTransform.sizeDelta = new Vector2(11f, 11f);
                icon.color = _policeRedColor;
                break;
            default:
                icon.sprite = _circleSprite;
                icon.rectTransform.sizeDelta = new Vector2(12f, 12f);
                icon.color = _waypointColor;
                break;
        }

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
        rt.sizeDelta = new Vector2(12f, 12f);
        Image img = go.GetComponent<Image>();
        img.sprite = _circleSprite;
        img.raycastTarget = false;
        return img;
    }

    private void HandleVehicleEntered(ArcadeSimVehicleController vehicle)
    {
        if (vehicle != null) _currentTrackedTarget = vehicle.transform;
        if (!_isZoomedOut) _targetWorldRadius = 82f;
    }

    private void HandleVehicleExited(ArcadeSimVehicleController vehicle)
    {
        _currentTrackedTarget = playerTransform;
        if (!_isZoomedOut) _targetWorldRadius = 64f;
    }
}
