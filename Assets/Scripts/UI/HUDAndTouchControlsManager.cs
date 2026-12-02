using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class HUDAndTouchControlsManager : MonoBehaviour
{
    private Image[] _wantedStarIcons = new Image[5];
    private Image _evasionProgressBar;
    private Image _healthBarFill;
    private Image _armorBarFill;
    private Image _staminaBarFill;
    private Text _cashText;
    private RectTransform _cashPopupContainer;

    private CanvasGroup _speedometerGroup;
    private Text _speedKmhText;
    private Text _gearText;
    private Image _rpmBarFill;

    private Button _inputModeToggleButton;
    private Text _inputModeLabel;
    private CanvasGroup _touchControlsRoot;
    private CanvasGroup _onFootControlsGroup;
    private CanvasGroup _drivingControlsGroup;
    private CanvasGroup _enterVehicleGroup;

    private RectTransform _leftJoystickZone;
    private RectTransform _joystickBase;
    private RectTransform _joystickHandle;
    private float _joystickMaxRadius = 92f;
    private float _joystickDeadzone = 0.12f;
    private float _sprintLockThreshold = 0.86f;

    private class CashPopup
    {
        public Text Label;
        public float Elapsed;
        public Vector2 StartPos;
    }

    private readonly List<CashPopup> _activePopups = new List<CashPopup>();
    private Font _uiFont;
    private Sprite _circleSprite;
    private Canvas _rootCanvas;

    private float _targetHealthNorm = 1f;
    private float _targetArmorNorm = 0.5f;
    private float _targetStaminaNorm = 1f;
    private int _wantedStars;
    private bool _isSpotted;
    private bool _isDriving;
    private bool _hasNearbyVehicle;
    private bool _isTouchMode;

    private bool _steerLeftHeld;
    private bool _steerRightHeld;
    private Vector2 _joystickOriginLocal;
    private Vector2 _lastLookTouchPos;

    public MinimapRadarController BuildRuntimeHudAndRadar(Camera minimapCam, RenderTexture minimapRT, Transform player, Transform mainCam)
    {
        _rootCanvas = GetComponent<Canvas>();
        _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _circleSprite = NeonSmoothMeshFactory.CreateCircleSprite(128);
        Sprite triSprite = NeonSmoothMeshFactory.CreateTriangleSprite(64);

        // 1. Touch Look Orbit Pad (right 55% of screen behind buttons)
        GameObject lookPad = CreatePanel("TouchLookPad", transform, new Vector2(0.45f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0));
        BindEvent(lookPad, EventTriggerType.PointerDown, d => _lastLookTouchPos = ((PointerEventData)d).position);
        BindEvent(lookPad, EventTriggerType.Drag, d =>
        {
            var ped = (PointerEventData)d;
            Vector2 delta = ped.position - _lastLookTouchPos;
            _lastLookTouchPos = ped.position;
            InputRouter.Instance?.AddTouchLookDelta(delta);
        });

        // 2. Circular Minimap Radar (Top-Left)
        GameObject radarRoot = CreateAnchoredBox("MinimapRoot", transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(138f, -138f), new Vector2(226f, 226f), new Color(0.04f, 0.08f, 0.14f, 0.85f), _circleSprite);
        GameObject maskGo = CreateAnchoredBox("RadarMask", radarRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(208f, 208f), Color.white, _circleSprite);
        Mask mask = maskGo.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        GameObject rawFeedGo = new GameObject("RadarFeed", typeof(RectTransform), typeof(RawImage));
        rawFeedGo.transform.SetParent(maskGo.transform, false);
        RectTransform rawRt = rawFeedGo.GetComponent<RectTransform>();
        rawRt.anchorMin = Vector2.zero;
        rawRt.anchorMax = Vector2.one;
        rawRt.offsetMin = Vector2.zero;
        rawRt.offsetMax = Vector2.zero;
        RawImage rawImg = rawFeedGo.GetComponent<RawImage>();
        rawImg.texture = minimapRT;
        rawImg.raycastTarget = false;

        GameObject blipsGo = new GameObject("BlipContainer", typeof(RectTransform));
        blipsGo.transform.SetParent(maskGo.transform, false);
        RectTransform blipsRt = blipsGo.GetComponent<RectTransform>();
        blipsRt.anchoredPosition = Vector2.zero;
        blipsRt.sizeDelta = new Vector2(208f, 208f);

        GameObject compassGo = new GameObject("CompassRing", typeof(RectTransform));
        compassGo.transform.SetParent(radarRoot.transform, false);
        RectTransform compassRt = compassGo.GetComponent<RectTransform>();
        compassRt.sizeDelta = new Vector2(222f, 222f);
        CreateLabel("N", compassGo.transform, new Vector2(0f, 102f), 16, new Color(0.2f, 0.95f, 1f), TextAnchor.MiddleCenter);
        CreateLabel("S", compassGo.transform, new Vector2(0f, -102f), 14, Color.white, TextAnchor.MiddleCenter);
        CreateLabel("E", compassGo.transform, new Vector2(102f, 0f), 14, Color.white, TextAnchor.MiddleCenter);
        CreateLabel("W", compassGo.transform, new Vector2(-102f, 0f), 14, Color.white, TextAnchor.MiddleCenter);

        GameObject arrowGo = CreateAnchoredBox("PlayerArrow", radarRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20f, 20f), new Color(0.15f, 0.95f, 1f), triSprite);

        MinimapRadarController radar = radarRoot.AddComponent<MinimapRadarController>();
        radar.ConfigureRuntimeRadar(minimapCam, player, mainCam, maskGo.GetComponent<RectTransform>(), blipsRt, compassRt, arrowGo.GetComponent<RectTransform>(), _circleSprite);

        // 3. Status Cluster (Top-Right)
        GameObject statusRoot = CreateAnchoredBox("StatusCluster", transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-195f, -110f), new Vector2(340f, 175f), new Color(0.04f, 0.07f, 0.12f, 0.72f), null);

        for (int i = 0; i < 5; i++)
        {
            GameObject star = CreateAnchoredBox($"Star_{i}", statusRoot.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f + i * 38f, -26f), new Vector2(26f, 26f), Color.white, triSprite);
            _wantedStarIcons[i] = star.GetComponent<Image>();
            _wantedStarIcons[i].enabled = false;
        }
        _evasionProgressBar = CreateBar(statusRoot.transform, "EvasionBar", new Vector2(0f, -48f), new Vector2(300f, 6f), new Color(0.25f, 0.85f, 1f));
        _evasionProgressBar.gameObject.SetActive(false);

        _healthBarFill = CreateBar(statusRoot.transform, "HealthBar", new Vector2(0f, -72f), new Vector2(300f, 15f), new Color(0.16f, 0.9f, 0.45f));
        _armorBarFill = CreateBar(statusRoot.transform, "ArmorBar", new Vector2(0f, -94f), new Vector2(300f, 12f), new Color(0.22f, 0.65f, 1f));
        _staminaBarFill = CreateBar(statusRoot.transform, "StaminaBar", new Vector2(0f, -114f), new Vector2(300f, 10f), new Color(1f, 0.78f, 0.18f));

        _cashText = CreateLabel("$2,500", statusRoot.transform, new Vector2(0f, -148f), 28, new Color(0.32f, 1f, 0.58f), TextAnchor.MiddleRight, new Vector2(300f, 38f));
        GameObject popupRoot = new GameObject("CashPopupContainer", typeof(RectTransform));
        popupRoot.transform.SetParent(statusRoot.transform, false);
        _cashPopupContainer = popupRoot.GetComponent<RectTransform>();
        _cashPopupContainer.anchoredPosition = new Vector2(0f, -185f);

        // 4. Input Mode Toggle Button (Top-Center)
        GameObject modeBtnGo = CreateAnchoredBox("InputModeBtn", transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(185f, 40f), new Color(0.08f, 0.14f, 0.24f, 0.82f), null);
        _inputModeToggleButton = modeBtnGo.AddComponent<Button>();
        _inputModeLabel = CreateLabel("MODE: TOUCH", modeBtnGo.transform, Vector2.zero, 16, Color.white, TextAnchor.MiddleCenter, new Vector2(180f, 36f));
        _inputModeToggleButton.onClick.AddListener(() => InputRouter.Instance?.ToggleInputMode());

        // 5. Digital Speedometer Cluster (Bottom-Center/Right)
        GameObject speedoGo = CreateAnchoredBox("SpeedometerGroup", transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 88f), new Vector2(240f, 96f), new Color(0.04f, 0.08f, 0.14f, 0.78f), null);
        _speedometerGroup = speedoGo.AddComponent<CanvasGroup>();
        _speedometerGroup.alpha = 0f;
        _speedKmhText = CreateLabel("000 KM/H", speedoGo.transform, new Vector2(-24f, 14f), 30, new Color(0.18f, 0.95f, 1f), TextAnchor.MiddleCenter, new Vector2(180f, 44f));
        _gearText = CreateLabel("G1", speedoGo.transform, new Vector2(82f, 14f), 26, new Color(1f, 0.28f, 0.55f), TextAnchor.MiddleCenter, new Vector2(56f, 44f));
        _rpmBarFill = CreateBar(speedoGo.transform, "RpmBar", new Vector2(0f, -24f), new Vector2(204f, 12f), new Color(1f, 0.24f, 0.52f));

        // 6. Context-Sensitive Touch Controls Root
        GameObject touchRootGo = CreatePanel("TouchControlsRoot", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0));
        touchRootGo.GetComponent<Image>().raycastTarget = false;
        _touchControlsRoot = touchRootGo.AddComponent<CanvasGroup>();

        BuildOnFootTouchGroup(touchRootGo.transform);
        BuildDrivingTouchGroup(touchRootGo.transform);

        // Immediately sync Touch vs Desktop mode on Frame 1 (prevents any Android startup race)
        _isTouchMode = Application.isMobilePlatform || (InputRouter.Instance != null && InputRouter.Instance.CurrentMode == InputMode.Touch);
        if (_inputModeLabel != null) _inputModeLabel.text = _isTouchMode ? "MODE: TOUCH" : "MODE: DESKTOP";
        if (_touchControlsRoot != null)
        {
            _touchControlsRoot.alpha = _isTouchMode ? 1f : 0f;
            _touchControlsRoot.interactable = _isTouchMode;
            _touchControlsRoot.blocksRaycasts = _isTouchMode;
        }
        if (_onFootControlsGroup != null)
        {
            _onFootControlsGroup.alpha = _isTouchMode ? 1f : 0f;
            _onFootControlsGroup.interactable = _isTouchMode;
            _onFootControlsGroup.blocksRaycasts = _isTouchMode;
        }

        return radar;
    }

    private void BuildOnFootTouchGroup(Transform parent)
    {
        GameObject onFootGo = CreatePanel("OnFootGroup", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0));
        onFootGo.GetComponent<Image>().raycastTarget = false;
        _onFootControlsGroup = onFootGo.AddComponent<CanvasGroup>();

        // Floating Dynamic Virtual Joystick Zone (Left 44% of screen)
        GameObject joyZone = CreatePanel("LeftJoystickZone", onFootGo.transform, new Vector2(0f, 0f), new Vector2(0.44f, 0.72f), Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0));
        _leftJoystickZone = joyZone.GetComponent<RectTransform>();

        GameObject baseGo = CreateAnchoredBox("JoystickBase", joyZone.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(185f, 185f), new Color(0.18f, 0.85f, 1f, 0.25f), _circleSprite);
        baseGo.GetComponent<Image>().raycastTarget = false;
        _joystickBase = baseGo.GetComponent<RectTransform>();

        GameObject handleGo = CreateAnchoredBox("JoystickHandle", baseGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78f, 78f), new Color(0.25f, 0.95f, 1f, 0.82f), _circleSprite);
        handleGo.GetComponent<Image>().raycastTarget = false;
        _joystickHandle = handleGo.GetComponent<RectTransform>();
        _joystickBase.gameObject.SetActive(false);

        BindEvent(joyZone, EventTriggerType.PointerDown, OnJoystickPointerDown);
        BindEvent(joyZone, EventTriggerType.Drag, OnJoystickDrag);
        BindEvent(joyZone, EventTriggerType.PointerUp, OnJoystickPointerUp);

        // Ergonomic Right-Thumb Tactile Action Arc
        GameObject attackBtn = CreateTactileButton("ATK", onFootGo.transform, new Vector2(-115f, 125f), new Vector2(108f, 108f), new Color(1f, 0.22f, 0.36f, 0.78f));
        GameObject jumpBtn = CreateTactileButton("JUMP", onFootGo.transform, new Vector2(-238f, 95f), new Vector2(92f, 92f), new Color(0.16f, 0.75f, 1f, 0.75f));
        GameObject sprintBtn = CreateTactileButton("SPRINT", onFootGo.transform, new Vector2(-225f, 215f), new Vector2(88f, 88f), new Color(1f, 0.72f, 0.15f, 0.75f));
        GameObject enterBtn = CreateTactileButton("DRIVE", onFootGo.transform, new Vector2(-110f, 258f), new Vector2(104f, 104f), new Color(0.16f, 0.92f, 0.48f, 0.88f));
        _enterVehicleGroup = enterBtn.AddComponent<CanvasGroup>();
        _enterVehicleGroup.alpha = 0f;

        BindTap(attackBtn, () => InputRouter.Instance?.TriggerTouchAttack());
        BindTap(jumpBtn, () => InputRouter.Instance?.TriggerTouchJump());
        BindHold(sprintBtn, held => InputRouter.Instance?.SetTouchSprint(held));
        BindTap(enterBtn, () => InputRouter.Instance?.TriggerTouchInteract());
    }

    private void BuildDrivingTouchGroup(Transform parent)
    {
        GameObject drivingGo = CreatePanel("DrivingGroup", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0));
        drivingGo.GetComponent<Image>().raycastTarget = false;
        _drivingControlsGroup = drivingGo.AddComponent<CanvasGroup>();
        _drivingControlsGroup.alpha = 0f;

        // Left Steering Buttons
        GameObject leftBtn = CreateTactileButton("<", drivingGo.transform, new Vector2(115f, 115f), new Vector2(118f, 104f), new Color(0.15f, 0.8f, 1f, 0.72f), true);
        GameObject rightBtn = CreateTactileButton(">", drivingGo.transform, new Vector2(252f, 115f), new Vector2(118f, 104f), new Color(0.15f, 0.8f, 1f, 0.72f), true);
        BindHold(leftBtn, held => _steerLeftHeld = held);
        BindHold(rightBtn, held => _steerRightHeld = held);

        // Right Progressive Pedals & Controls
        GameObject gasBtn = CreateTactileButton("GAS", drivingGo.transform, new Vector2(-95f, 145f), new Vector2(98f, 175f), new Color(0.15f, 0.92f, 0.45f, 0.8f));
        GameObject brakeBtn = CreateTactileButton("BRK", drivingGo.transform, new Vector2(-212f, 115f), new Vector2(96f, 125f), new Color(1f, 0.25f, 0.32f, 0.8f));
        GameObject driftBtn = CreateTactileButton("DRIFT", drivingGo.transform, new Vector2(-325f, 100f), new Vector2(92f, 92f), new Color(1f, 0.72f, 0.14f, 0.82f));
        GameObject nitroBtn = CreateTactileButton("NITRO", drivingGo.transform, new Vector2(-325f, 212f), new Vector2(92f, 92f), new Color(0.08f, 0.88f, 1f, 0.86f));
        GameObject sirenBtn = CreateTactileButton("SIREN", drivingGo.transform, new Vector2(-212f, 250f), new Vector2(88f, 68f), new Color(0.2f, 0.55f, 1f, 0.82f));
        GameObject exitBtn = CreateTactileButton("EXIT", drivingGo.transform, new Vector2(-95f, 290f), new Vector2(88f, 68f), new Color(0.95f, 0.35f, 0.25f, 0.85f));

        BindProgressivePedal(gasBtn.GetComponent<RectTransform>(), p => InputRouter.Instance?.SetTouchThrottle(p));
        BindProgressivePedal(brakeBtn.GetComponent<RectTransform>(), p => InputRouter.Instance?.SetTouchBrake(p));
        BindHold(driftBtn, held => InputRouter.Instance?.SetTouchHandbrake(held));
        BindHold(nitroBtn, held => InputRouter.Instance?.SetTouchNitro(held));
        BindTap(exitBtn, () => InputRouter.Instance?.TriggerTouchInteract());
        BindEvent(sirenBtn, EventTriggerType.PointerDown, _ =>
        {
            InputRouter.Instance?.TriggerTouchSiren();
            InputRouter.Instance?.SetTouchHorn(true);
        });
        BindEvent(sirenBtn, EventTriggerType.PointerUp, _ => InputRouter.Instance?.SetTouchHorn(false));
    }

    private void OnEnable()
    {
        GameEventBus.OnPlayerHealthChanged += HandleHealthChanged;
        GameEventBus.OnPlayerArmorStaminaChanged += HandleArmorStaminaChanged;
        GameEventBus.OnCashChanged += HandleCashChanged;
        GameEventBus.OnWantedStateChanged += HandleWantedChanged;
        GameEventBus.OnVehicleEntered += HandleVehicleEntered;
        GameEventBus.OnVehicleExited += HandleVehicleExited;
        GameEventBus.OnNearbyVehicleChanged += HandleNearbyVehicleChanged;
        GameEventBus.OnVehicleTelemetryUpdated += HandleTelemetryUpdated;
        GameEventBus.OnInputModeChanged += HandleInputModeChanged;
    }

    private void OnDisable()
    {
        GameEventBus.OnPlayerHealthChanged -= HandleHealthChanged;
        GameEventBus.OnPlayerArmorStaminaChanged -= HandleArmorStaminaChanged;
        GameEventBus.OnCashChanged -= HandleCashChanged;
        GameEventBus.OnWantedStateChanged -= HandleWantedChanged;
        GameEventBus.OnVehicleEntered -= HandleVehicleEntered;
        GameEventBus.OnVehicleExited -= HandleVehicleExited;
        GameEventBus.OnNearbyVehicleChanged -= HandleNearbyVehicleChanged;
        GameEventBus.OnVehicleTelemetryUpdated -= HandleTelemetryUpdated;
        GameEventBus.OnInputModeChanged -= HandleInputModeChanged;
    }

    private void Update()
    {
        float dt = Time.deltaTime * 10f;
        if (_healthBarFill != null) _healthBarFill.fillAmount = Mathf.Lerp(_healthBarFill.fillAmount, _targetHealthNorm, dt);
        if (_armorBarFill != null) _armorBarFill.fillAmount = Mathf.Lerp(_armorBarFill.fillAmount, _targetArmorNorm, dt);
        if (_staminaBarFill != null) _staminaBarFill.fillAmount = Mathf.Lerp(_staminaBarFill.fillAmount, _targetStaminaNorm, dt);

        AnimateWantedStars();
        AnimateLayoutTransitions();
        UpdateFloatingCashPopups();

        if (_isTouchMode && _isDriving)
        {
            InputRouter.Instance?.SetTouchSteer((_steerRightHeld ? 1f : 0f) - (_steerLeftHeld ? 1f : 0f));
        }
    }

    private void OnJoystickPointerDown(BaseEventData data)
    {
        var ped = (PointerEventData)data;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_leftJoystickZone, ped.position, GetEventCam(), out _joystickOriginLocal)) return;
        _joystickBase.gameObject.SetActive(true);
        _joystickBase.anchoredPosition = _joystickOriginLocal;
        _joystickHandle.anchoredPosition = Vector2.zero;
    }

    private void OnJoystickDrag(BaseEventData data)
    {
        var ped = (PointerEventData)data;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_leftJoystickZone, ped.position, GetEventCam(), out Vector2 currentLocal)) return;

        Vector2 clamped = Vector2.ClampMagnitude(currentLocal - _joystickOriginLocal, _joystickMaxRadius);
        _joystickHandle.anchoredPosition = clamped;

        Vector2 norm = clamped / _joystickMaxRadius;
        if (norm.magnitude < _joystickDeadzone) InputRouter.Instance?.SetTouchMove(Vector2.zero, false);
        else InputRouter.Instance?.SetTouchMove(norm, norm.magnitude >= _sprintLockThreshold);
    }

    private void OnJoystickPointerUp(BaseEventData data)
    {
        _joystickBase.gameObject.SetActive(false);
        _joystickHandle.anchoredPosition = Vector2.zero;
        InputRouter.Instance?.SetTouchMove(Vector2.zero, false);
    }

    private void BindProgressivePedal(RectTransform pedalRect, System.Action<float> onPressure)
    {
        void Sample(BaseEventData data)
        {
            var ped = (PointerEventData)data;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(pedalRect, ped.position, GetEventCam(), out Vector2 local))
            {
                float normY = Mathf.Clamp01((local.y - pedalRect.rect.yMin) / Mathf.Max(1f, pedalRect.rect.height));
                onPressure?.Invoke(Mathf.Lerp(0.35f, 1f, normY));
            }
            else onPressure?.Invoke(1f);
        }

        BindEvent(pedalRect.gameObject, EventTriggerType.PointerDown, Sample);
        BindEvent(pedalRect.gameObject, EventTriggerType.Drag, Sample);
        BindEvent(pedalRect.gameObject, EventTriggerType.PointerUp, _ => onPressure?.Invoke(0f));
    }

    private void AnimateWantedStars()
    {
        bool flashRed = Mathf.Sin(Time.time * 12f) > 0f;
        float slowPulse = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.time * 3.5f));
        for (int i = 0; i < _wantedStarIcons.Length; i++)
        {
            if (_wantedStarIcons[i] == null) continue;
            bool active = i < _wantedStars;
            _wantedStarIcons[i].enabled = active;
            if (!active) continue;
            _wantedStarIcons[i].color = _isSpotted
                ? (flashRed ? new Color(1f, 0.2f, 0.25f) : new Color(0.2f, 0.6f, 1f))
                : new Color(1f, 1f, 1f, slowPulse);
        }
    }

    private void AnimateLayoutTransitions()
    {
        float step = 8f * Time.deltaTime;
        if (_speedometerGroup != null)
        {
            _speedometerGroup.alpha = Mathf.MoveTowards(_speedometerGroup.alpha, _isDriving ? 1f : 0f, step);
            _speedometerGroup.blocksRaycasts = _isDriving;
        }
        if (_touchControlsRoot != null)
        {
            _touchControlsRoot.alpha = Mathf.MoveTowards(_touchControlsRoot.alpha, _isTouchMode ? 1f : 0f, step);
            _touchControlsRoot.interactable = _isTouchMode;
            _touchControlsRoot.blocksRaycasts = _isTouchMode;
        }
        if (_onFootControlsGroup != null)
        {
            float target = (_isTouchMode && !_isDriving) ? 1f : 0f;
            _onFootControlsGroup.alpha = Mathf.MoveTowards(_onFootControlsGroup.alpha, target, step);
            _onFootControlsGroup.interactable = target > 0.5f;
            _onFootControlsGroup.blocksRaycasts = target > 0.5f;
        }
        if (_drivingControlsGroup != null)
        {
            float target = (_isTouchMode && _isDriving) ? 1f : 0f;
            _drivingControlsGroup.alpha = Mathf.MoveTowards(_drivingControlsGroup.alpha, target, step);
            _drivingControlsGroup.interactable = target > 0.5f;
            _drivingControlsGroup.blocksRaycasts = target > 0.5f;
        }
        if (_enterVehicleGroup != null)
        {
            float target = (!_isDriving && _hasNearbyVehicle) ? 1f : 0f;
            _enterVehicleGroup.alpha = Mathf.MoveTowards(_enterVehicleGroup.alpha, target, step * 1.4f);
            _enterVehicleGroup.interactable = target > 0.5f;
            _enterVehicleGroup.blocksRaycasts = target > 0.5f;
            _enterVehicleGroup.transform.localScale = Vector3.one * Mathf.Lerp(0.75f, 1f, _enterVehicleGroup.alpha);
        }
    }

    private void UpdateFloatingCashPopups()
    {
        for (int i = _activePopups.Count - 1; i >= 0; i--)
        {
            CashPopup p = _activePopups[i];
            p.Elapsed += Time.deltaTime;
            float t = p.Elapsed / 1.85f;
            if (t >= 1f)
            {
                Destroy(p.Label.gameObject);
                _activePopups.RemoveAt(i);
                continue;
            }
            p.Label.rectTransform.anchoredPosition = p.StartPos + Vector2.up * (t * 68f);
            Color c = p.Label.color;
            c.a = 1f - t;
            p.Label.color = c;
        }
    }

    private void HandleHealthChanged(float current, float max) => _targetHealthNorm = max > 0f ? current / max : 0f;
    private void HandleArmorStaminaChanged(float armorNorm, float staminaNorm) { _targetArmorNorm = armorNorm; _targetStaminaNorm = staminaNorm; }

    private void HandleCashChanged(int totalCash, int delta, string reason)
    {
        if (_cashText != null) _cashText.text = $"${totalCash:N0}";
        if ((delta != 0 || !string.IsNullOrEmpty(reason)) && _cashPopupContainer != null)
        {
            string txt = delta != 0 ? $"{(delta > 0 ? "+" : "-")}${Mathf.Abs(delta):N0} {reason}" : reason;
            Vector2 startPos = new Vector2(0f, -_activePopups.Count * 28f);
            Text label = CreateLabel(txt, _cashPopupContainer, startPos, 20, delta >= 0 ? new Color(0.25f, 1f, 0.55f) : new Color(1f, 0.35f, 0.35f), TextAnchor.MiddleRight, new Vector2(320f, 30f));
            _activePopups.Add(new CashPopup { Label = label, Elapsed = 0f, StartPos = startPos });
        }
    }

    private void HandleWantedChanged(int stars, float heat, bool isSpotted, float evasionProgress)
    {
        _wantedStars = stars;
        _isSpotted = isSpotted;
        if (_evasionProgressBar != null)
        {
            _evasionProgressBar.gameObject.SetActive(stars > 0 && !isSpotted);
            _evasionProgressBar.fillAmount = evasionProgress;
        }
    }

    private void HandleVehicleEntered(ArcadeSimVehicleController vehicle)
    {
        _isDriving = true;
        _steerLeftHeld = false;
        _steerRightHeld = false;
        InputRouter.Instance?.SetTouchMove(Vector2.zero, false);
    }

    private void HandleVehicleExited(ArcadeSimVehicleController vehicle)
    {
        _isDriving = false;
        _steerLeftHeld = false;
        _steerRightHeld = false;
        InputRouter.Instance?.SetTouchSteer(0f);
        InputRouter.Instance?.SetTouchThrottle(0f);
        InputRouter.Instance?.SetTouchBrake(0f);
        InputRouter.Instance?.SetTouchNitro(false);
    }

    private void HandleNearbyVehicleChanged(ArcadeSimVehicleController vehicle) => _hasNearbyVehicle = vehicle != null;

    private void HandleTelemetryUpdated(VehicleTelemetry t)
    {
        if (_speedKmhText != null) _speedKmhText.text = $"{Mathf.RoundToInt(t.SpeedKmh):000} KM/H";
        if (_gearText != null) _gearText.text = $"G{t.Gear}";
        if (_rpmBarFill != null) _rpmBarFill.fillAmount = t.RpmNormalized;
    }

    private void HandleInputModeChanged(InputMode mode)
    {
        _isTouchMode = mode == InputMode.Touch;
        if (_inputModeLabel != null) _inputModeLabel.text = _isTouchMode ? "MODE: TOUCH" : "MODE: DESKTOP";
    }

    // UI Construction Helpers
    private GameObject CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        go.GetComponent<Image>().color = color;
        return go;
    }

    private GameObject CreateAnchoredBox(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color color, Sprite sprite)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        Image img = go.GetComponent<Image>();
        img.color = color;
        if (sprite != null) img.sprite = sprite;
        return go;
    }

    private Image CreateBar(Transform parent, string name, Vector2 pos, Vector2 size, Color fillColor)
    {
        GameObject bg = CreateAnchoredBox(name + "_BG", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), pos, size, new Color(0.05f, 0.08f, 0.12f, 0.9f), null);
        bg.GetComponent<Image>().raycastTarget = false;
        GameObject fill = CreatePanel(name + "_Fill", bg.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, fillColor);
        Image img = fill.GetComponent<Image>();
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.raycastTarget = false;
        return img;
    }

    private Text CreateLabel(string content, Transform parent, Vector2 pos, int fontSize, Color color, TextAnchor align, Vector2? size = null)
    {
        GameObject go = new GameObject("Label_" + content, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size ?? new Vector2(80f, 30f);
        Text txt = go.GetComponent<Text>();
        txt.font = _uiFont;
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = FontStyle.Bold;
        txt.color = color;
        txt.alignment = align;
        txt.raycastTarget = false;
        return txt;
    }

    private GameObject CreateTactileButton(string label, Transform parent, Vector2 anchoredPos, Vector2 size, Color color, bool anchorBottomLeft = false)
    {
        Vector2 anchor = anchorBottomLeft ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
        GameObject btn = CreateAnchoredBox("Btn_" + label, parent, anchor, anchor, anchoredPos, size, color, _circleSprite);
        CreateLabel(label, btn.transform, Vector2.zero, 20, Color.white, TextAnchor.MiddleCenter, size);
        return btn;
    }

    private void BindTap(GameObject target, System.Action cb) => BindEvent(target, EventTriggerType.PointerDown, _ => cb?.Invoke());

    private void BindHold(GameObject target, System.Action<bool> cb)
    {
        BindEvent(target, EventTriggerType.PointerDown, _ => cb?.Invoke(true));
        BindEvent(target, EventTriggerType.PointerUp, _ => cb?.Invoke(false));
        BindEvent(target, EventTriggerType.PointerExit, _ => cb?.Invoke(false));
    }

    private void BindEvent(GameObject target, EventTriggerType type, System.Action<BaseEventData> action)
    {
        EventTrigger trigger = target.GetComponent<EventTrigger>();
        if (trigger == null) trigger = target.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(d => action(d));
        trigger.triggers.Add(entry);
    }

    private Camera GetEventCam() => _rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? _rootCanvas.worldCamera : null;
}
