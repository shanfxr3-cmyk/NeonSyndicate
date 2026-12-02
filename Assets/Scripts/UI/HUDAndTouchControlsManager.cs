using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class HUDAndTouchControlsManager : MonoBehaviour
{
    // Top-Left Docked Radar, Vitals, Rank & District Clock
    private MinimapRadarController _radarController;
    private Transform _trackedActor;
    private Image _healthBarFill;
    private Image _armorBarFill;
    private Image _staminaBarFill;
    private Text _radarDistText;
    private Text _districtClockText;
    private Text _rankText;
    private Image _rankXpFill;

    // Top-Center Contextual Active Objective Banner
    private CanvasGroup _objectiveGroup;
    private Text _objectiveTitleText;
    private Text _objectiveDistText;
    private float _introObjectiveTimer = 9f;

    // Top-Right Contextual Wanted Stars, Cash, Utility Bar & Combat Stance Pill
    private CanvasGroup _wantedGroup;
    private Image[] _wantedStarIcons = new Image[5];
    private Image _evasionProgressBar;
    private Text _cashText;
    private RectTransform _cashPopupContainer;
    private Text _fpsReadoutText;
    private Text _inputModeLabel;
    private CanvasGroup _combatPillGroup;
    private float _combatPillFadeTimer;

    // Bottom-Center Contextual Speedometer (ONLY visible while driving!)
    private CanvasGroup _speedometerGroup;
    private Text _speedValueText;
    private Text _gearText;
    private Image _rpmArcFill;
    private Image _nosBarFill;
    private Image _headlightIcon;
    private Image _engineStatusIcon;

    // Touch Controls (Strictly Contextual On-Foot <-> Driving!)
    private CanvasGroup _touchControlsRoot;
    private CanvasGroup _onFootControlsGroup;
    private CanvasGroup _drivingControlsGroup;
    private CanvasGroup _enterVehicleGroup;
    private CanvasGroup _sirenBtnGroup;

    // Floating Frosted Joystick
    private RectTransform _leftJoystickZone;
    private RectTransform _joystickBase;
    private RectTransform _joystickHandle;
    private Vector2 _joystickRestPos;
    private Vector2 _joystickOriginLocal;
    private bool _joystickActive;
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
    private Sprite _roundedCard;
    private Sprite _pillSprite;
    private Sprite _circleSprite;
    private Sprite _glassBtnSprite;
    private Canvas _rootCanvas;

    private float _targetHealthNorm = 1f;
    private float _targetArmorNorm = 0.5f;
    private float _targetStaminaNorm = 1f;
    private int _wantedStars;
    private bool _isSpotted;
    private bool _isDriving;
    private bool _isDrivingPolice;
    private bool _hasNearbyVehicle;
    private bool _isTouchMode;
    private float _vehicleHealthNorm = 1f;

    private int _playerRank = 1;
    private float _rankXpNorm = 0.25f;
    private float _fpsTimer;
    private int _fpsFrames;

    private bool _steerLeftHeld;
    private bool _steerRightHeld;
    private Vector2 _lastLookTouchPos;
    private int _activeLookPointerId = -999;
    private int _activeJoystickPointerId = -999;

    // GTA 6 / Ocean Drive Modern Palette
    private static readonly Color FrostedDark = new Color(0.11f, 0.13f, 0.16f, 0.82f);
    private static readonly Color FrostedGlass = new Color(0.14f, 0.16f, 0.20f, 0.72f);
    private static readonly Color FrostedTouchGlass = new Color(0.24f, 0.27f, 0.32f, 0.52f);
    private static readonly Color EmeraldAccent = new Color(0.16f, 0.84f, 0.48f, 1f);
    private static readonly Color SkyArmorBlue = new Color(0.26f, 0.66f, 0.96f, 1f);
    private static readonly Color WarmAmber = new Color(0.95f, 0.72f, 0.26f, 1f);

    public MinimapRadarController BuildRuntimeHudAndRadar(Camera minimapCam, RenderTexture minimapRT, Transform player, Transform mainCam)
    {
        _rootCanvas = GetComponent<Canvas>();
        _trackedActor = player;
        _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _roundedCard = NeonHudSpriteFactory.GetRoundedCardSprite();
        _pillSprite = NeonHudSpriteFactory.GetPillSprite();
        _circleSprite = NeonSmoothMeshFactory.CreateCircleSprite(128);
        _glassBtnSprite = NeonHudSpriteFactory.GetGlassCircleButtonSprite();
        Sprite triSprite = NeonSmoothMeshFactory.CreateTriangleSprite(64);

        // 1. Touch Look Orbit Pad (right 56% of screen behind touch controls)
        GameObject lookPad = CreateStretchPanel("TouchLookPad", transform, new Vector2(0.44f, 0f), new Vector2(1f, 1f), new Color(0, 0, 0, 0));
        BindEvent(lookPad, EventTriggerType.PointerDown, d =>
        {
            var ped = (PointerEventData)d;
            if (_activeLookPointerId == -999)
            {
                _activeLookPointerId = ped.pointerId;
                _lastLookTouchPos = ped.position;
            }
        });
        BindEvent(lookPad, EventTriggerType.Drag, d =>
        {
            var ped = (PointerEventData)d;
            if (ped.pointerId != _activeLookPointerId) return;
            Vector2 delta = Vector2.ClampMagnitude(ped.position - _lastLookTouchPos, 85f);
            _lastLookTouchPos = ped.position;
            InputRouter.Instance?.AddTouchLookDelta(delta);
        });
        BindEvent(lookPad, EventTriggerType.PointerUp, d =>
        {
            if (((PointerEventData)d).pointerId == _activeLookPointerId) _activeLookPointerId = -999;
        });

        // 2. TOP-LEFT: Docked GTA 6 Radar + Rank Badge + Vitals Dock + Ocean Drive Clock Pill
        _radarController = BuildTopLeftRadarAndVitalsDock(minimapCam, minimapRT, player, mainCam, triSprite);

        // 3. TOP-CENTER: Contextual Active Objective Banner
        BuildTopCenterObjectiveBanner();

        // 4. TOP-RIGHT: Contextual Wanted Stars + Cash Readout + Utility Strip + Contextual Combat Stance
        BuildTopRightCluster();

        // 5. BOTTOM-CENTER: Contextual Driving-Only Digital Speedometer + Curved RPM & NOS Arc
        BuildBottomCenterSpeedometer();

        // 6. TOUCH CONTROLS ROOT: Floating Joystick + Contextual On-Foot Arc <-> Driving Pedals
        GameObject touchRootGo = CreateStretchPanel("TouchControlsRoot", transform, Vector2.zero, Vector2.one, new Color(0, 0, 0, 0));
        touchRootGo.GetComponent<Image>().raycastTarget = false;
        _touchControlsRoot = touchRootGo.AddComponent<CanvasGroup>();

        BuildOnFootTouchGroup(touchRootGo.transform);
        BuildDrivingTouchGroup(touchRootGo.transform);

        // Immediate Frame-1 Sync
        _isTouchMode = Application.isMobilePlatform || (InputRouter.Instance != null && InputRouter.Instance.CurrentMode == InputMode.Touch);
        if (_inputModeLabel != null) _inputModeLabel.text = _isTouchMode ? "TOUCH" : "PC";
        ApplyImmediateCanvasGroup(_touchControlsRoot, _isTouchMode);
        ApplyImmediateCanvasGroup(_onFootControlsGroup, _isTouchMode);
        ApplyImmediateCanvasGroup(_drivingControlsGroup, false);
        ApplyImmediateCanvasGroup(_speedometerGroup, false);
        ApplyImmediateCanvasGroup(_wantedGroup, false);
        ApplyImmediateCanvasGroup(_enterVehicleGroup, false);
        ApplyImmediateCanvasGroup(_sirenBtnGroup, false);
        ApplyImmediateCanvasGroup(_combatPillGroup, false);

        return _radarController;
    }

    private MinimapRadarController BuildTopLeftRadarAndVitalsDock(
        Camera minimapCam,
        RenderTexture minimapRT,
        Transform player,
        Transform mainCam,
        Sprite triSprite)
    {
        // Docked Frosted Vitals Housing below circular radar (exact 1000003122.png silhouette)
        GameObject dockCard = CreateCard("RadarVitalsDock", transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150f, -245f), new Vector2(236f, 224f), FrostedDark);
        dockCard.GetComponent<Image>().raycastTarget = false;

        // Vitals Bars docked cleanly inside lower card
        _healthBarFill = CreateSleekBar(dockCard.transform, "HealthBar", new Vector2(0f, -142f), new Vector2(204f, 10f), EmeraldAccent);
        _armorBarFill = CreateSleekBar(dockCard.transform, "ArmorBar", new Vector2(0f, -162f), new Vector2(204f, 10f), SkyArmorBlue);
        _staminaBarFill = CreateSleekBar(dockCard.transform, "StaminaBar", new Vector2(0f, -182f), new Vector2(204f, 10f), WarmAmber);

        // Rank Badge docked neatly to top-right of radar bezel
        GameObject rankCard = CreateCard("RankBadge", transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(292f, -66f), new Vector2(118f, 48f), FrostedDark);
        rankCard.GetComponent<Image>().raycastTarget = false;
        _rankText = CreateLabel("RANK 1", rankCard.transform, new Vector2(0f, 7f), 17, WarmAmber, TextAnchor.MiddleCenter, new Vector2(106f, 24f));
        _rankXpFill = CreateSleekBar(rankCard.transform, "RankXpBar", new Vector2(0f, -34f), new Vector2(92f, 6f), WarmAmber);
        _rankXpFill.fillAmount = _rankXpNorm;

        // Circular Radar sitting smoothly over top of Vitals Dock
        GameObject radarRoot = CreateAnchoredImg("MinimapRoot", transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150f, -142f), new Vector2(238f, 238f), new Color(0.10f, 0.12f, 0.15f, 0.96f), _circleSprite);
        radarRoot.GetComponent<Image>().raycastTarget = false;

        GameObject maskGo = CreateAnchoredImg("RadarMask", radarRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(194f, 194f), Color.white, _circleSprite);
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
        blipsGo.GetComponent<RectTransform>().sizeDelta = new Vector2(194f, 194f);

        // Precision Ticked Bezel Overlay
        GameObject bezel = CreateAnchoredImg("RadarBezel", radarRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(238f, 238f), Color.white, NeonHudSpriteFactory.GetRadarBezelSprite());
        bezel.GetComponent<Image>().raycastTarget = false;

        // Rotating Compass Ring (N/E/S/W)
        GameObject compassGo = new GameObject("CompassRing", typeof(RectTransform));
        compassGo.transform.SetParent(radarRoot.transform, false);
        compassGo.GetComponent<RectTransform>().sizeDelta = new Vector2(226f, 226f);
        CreateLabel("N", compassGo.transform, new Vector2(0f, 108f), 15, Color.white, TextAnchor.MiddleCenter);
        CreateLabel("S", compassGo.transform, new Vector2(0f, -108f), 14, new Color(0.85f, 0.88f, 0.92f), TextAnchor.MiddleCenter);
        CreateLabel("E", compassGo.transform, new Vector2(108f, 0f), 14, new Color(0.85f, 0.88f, 0.92f), TextAnchor.MiddleCenter);
        CreateLabel("W", compassGo.transform, new Vector2(-108f, 0f), 14, new Color(0.85f, 0.88f, 0.92f), TextAnchor.MiddleCenter);

        // Center Player Arrow + Safehouse Distance Readout inside bottom of radar
        GameObject arrowGo = CreateAnchoredImg("PlayerArrow", radarRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20f, 22f), Color.white, triSprite);
        arrowGo.GetComponent<Image>().raycastTarget = false;

        _radarDistText = CreateLabel("0.4km", radarRoot.transform, new Vector2(0f, -70f), 14, EmeraldAccent, TextAnchor.MiddleCenter, new Vector2(84f, 20f));

        MinimapRadarController radar = radarRoot.AddComponent<MinimapRadarController>();
        radar.ConfigureRuntimeRadar(minimapCam, player, mainCam, maskGo.GetComponent<RectTransform>(), blipsGo.GetComponent<RectTransform>(), compassGo.GetComponent<RectTransform>(), arrowGo.GetComponent<RectTransform>(), _circleSprite);

        // Interactive Mini Camera-Angle & Radar-Zoom Buttons mounted ABOVE radarRoot on lower bezel corners!
        GameObject camBtn = CreateMiniIconButton("Btn_CamCycle", radarRoot.transform, new Vector2(-94f, -94f), new Vector2(38f, 38f), "Camera", Color.white);
        BindTap(camBtn, () => GameEventBus.RaiseCameraCycleRequested());

        GameObject zoomBtn = CreateMiniIconButton("Btn_RadarZoom", radarRoot.transform, new Vector2(94f, -94f), new Vector2(38f, 38f), "Expand", Color.white);
        BindTap(zoomBtn, () => radar.ToggleZoomRange());

        // Location & Live Clock Pill directly under Vitals Dock ("OCEAN DRIVE | 2:30 PM")
        GameObject locPill = CreateCard("LocationClockPill", transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150f, -380f), new Vector2(236f, 34f), FrostedDark);
        locPill.GetComponent<Image>().raycastTarget = false;
        _districtClockText = CreateLabel("OCEAN DRIVE  |  2:30 PM", locPill.transform, Vector2.zero, 14, new Color(0.92f, 0.94f, 0.96f), TextAnchor.MiddleCenter, new Vector2(224f, 28f));

        return radar;
    }

    private void BuildTopCenterObjectiveBanner()
    {
        GameObject banner = CreateCard("ObjectiveBanner", transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(410f, 76f), FrostedGlass);
        banner.GetComponent<Image>().raycastTarget = false;
        _objectiveGroup = banner.AddComponent<CanvasGroup>();
        _objectiveGroup.blocksRaycasts = false;

        CreateLabel("ACTIVE OBJECTIVE:", banner.transform, new Vector2(0f, 18f), 13, new Color(0.78f, 0.83f, 0.88f), TextAnchor.MiddleCenter, new Vector2(380f, 20f));
        _objectiveTitleText = CreateLabel("EXPLORE OCEAN DRIVE", banner.transform, new Vector2(0f, -6f), 22, Color.white, TextAnchor.MiddleCenter, new Vector2(390f, 30f));

        GameObject distPill = CreateCard("ObjectiveDistPill", banner.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -15f), new Vector2(88f, 26f), FrostedDark);
        distPill.GetComponent<Image>().raycastTarget = false;
        _objectiveDistText = CreateLabel("320m", distPill.transform, Vector2.zero, 14, WarmAmber, TextAnchor.MiddleCenter, new Vector2(80f, 22f));
    }

    private void BuildTopRightCluster()
    {
        // 1. Contextual 5-Point Wanted Stars Row (HIDDEN at 0 stars!)
        GameObject wantedRow = new GameObject("WantedCluster", typeof(RectTransform));
        wantedRow.transform.SetParent(transform, false);
        RectTransform wrt = wantedRow.GetComponent<RectTransform>();
        wrt.anchorMin = new Vector2(1f, 1f);
        wrt.anchorMax = new Vector2(1f, 1f);
        wrt.anchoredPosition = new Vector2(-155f, -52f);
        wrt.sizeDelta = new Vector2(250f, 44f);
        _wantedGroup = wantedRow.AddComponent<CanvasGroup>();
        _wantedGroup.blocksRaycasts = false;

        Sprite starSprite = NeonHudSpriteFactory.GetFivePointStarSprite();
        for (int i = 0; i < 5; i++)
        {
            GameObject star = CreateAnchoredImg($"WantedStar_{i}", wantedRow.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f + i * 48f, 6f), new Vector2(36f, 36f), Color.white, starSprite);
            star.GetComponent<Image>().raycastTarget = false;
            _wantedStarIcons[i] = star.GetComponent<Image>();
        }
        _evasionProgressBar = CreateSleekBar(wantedRow.transform, "EvasionCooldownBar", new Vector2(0f, -38f), new Vector2(236f, 6f), SkyArmorBlue);
        _evasionProgressBar.gameObject.SetActive(false);

        // 2. Crisp Cash Pill ($2,500) + Floating Bonus Popups
        GameObject cashCard = CreateCard("CashPill", transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-128f, -108f), new Vector2(196f, 54f), FrostedDark);
        cashCard.GetComponent<Image>().raycastTarget = false;
        _cashText = CreateLabel("<color=#29D67A>$</color>2,500", cashCard.transform, Vector2.zero, 32, Color.white, TextAnchor.MiddleCenter, new Vector2(186f, 48f));
        _cashText.supportRichText = true;

        GameObject popupRoot = new GameObject("CashPopupContainer", typeof(RectTransform));
        popupRoot.transform.SetParent(transform, false);
        RectTransform prt = popupRoot.GetComponent<RectTransform>();
        prt.anchorMin = new Vector2(1f, 1f);
        prt.anchorMax = new Vector2(1f, 1f);
        prt.anchoredPosition = new Vector2(-170f, -152f);
        _cashPopupContainer = prt;

        // 3. Sleek Compact Utility Row (Cam View | Touch/PC Toggle | Live FPS Pill)
        GameObject camUtil = CreateCard("Util_Cam", transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-216f, -192f), new Vector2(54f, 44f), FrostedDark);
        CreateCenteredIcon(camUtil.transform, "Camera", new Vector2(26f, 26f), Color.white);
        BindTap(camUtil, () => GameEventBus.RaiseCameraCycleRequested());

        GameObject modeUtil = CreateCard("Util_Mode", transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-150f, -192f), new Vector2(68f, 44f), FrostedDark);
        _inputModeLabel = CreateLabel("TOUCH", modeUtil.transform, Vector2.zero, 14, Color.white, TextAnchor.MiddleCenter, new Vector2(64f, 30f));
        BindTap(modeUtil, () => InputRouter.Instance?.ToggleInputMode());

        GameObject fpsUtil = CreateCard("Util_FPS", transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-72f, -192f), new Vector2(74f, 44f), FrostedDark);
        fpsUtil.GetComponent<Image>().raycastTarget = false;
        _fpsReadoutText = CreateLabel("60 FPS", fpsUtil.transform, Vector2.zero, 14, EmeraldAccent, TextAnchor.MiddleCenter, new Vector2(70f, 30f));

        // 4. Contextual Combat Stance Pill (ONLY fades in during on-foot combat!)
        GameObject combatPill = CreateCard("CombatStancePill", transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-140f, -264f), new Vector2(210f, 64f), FrostedGlass);
        combatPill.GetComponent<Image>().raycastTarget = false;
        _combatPillGroup = combatPill.AddComponent<CanvasGroup>();
        _combatPillGroup.blocksRaycasts = false;
        CreateAnchoredImg("FistIcon", combatPill.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(38f, 38f), Color.white, NeonHudSpriteFactory.CreateVectorIcon("Fist"));
        CreateLabel("MELEE COMBAT", combatPill.transform, new Vector2(22f, 10f), 14, Color.white, TextAnchor.MiddleLeft, new Vector2(130f, 22f));
        CreateLabel("READY", combatPill.transform, new Vector2(22f, -12f), 13, EmeraldAccent, TextAnchor.MiddleLeft, new Vector2(130f, 20f));
    }

    private void BuildBottomCenterSpeedometer()
    {
        // Sleek GTA 6 Digital Speedometer + Curved RPM Bar + NOS Bar (STRICTLY DRIVING ONLY!)
        GameObject speedo = CreateCard("SpeedometerGroup", transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 76f), new Vector2(276f, 114f), FrostedDark);
        speedo.GetComponent<Image>().raycastTarget = false;
        _speedometerGroup = speedo.AddComponent<CanvasGroup>();
        _speedometerGroup.blocksRaycasts = false;

        // Green Headlight Indicator (Left of speed readout)
        GameObject headGo = CreateAnchoredImg("HeadlightIcon", speedo.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 16f), new Vector2(32f, 32f), EmeraldAccent, NeonHudSpriteFactory.CreateVectorIcon("Headlight"));
        _headlightIcon = headGo.GetComponent<Image>();
        _headlightIcon.raycastTarget = false;

        // Large Bold Digital Speed + KM/H + Amber Gear Badge
        _speedValueText = CreateLabel("000", speedo.transform, new Vector2(-6f, 20f), 42, Color.white, TextAnchor.MiddleCenter, new Vector2(124f, 48f));
        CreateLabel("KM/H", speedo.transform, new Vector2(-6f, -8f), 14, new Color(0.75f, 0.80f, 0.86f), TextAnchor.MiddleCenter, new Vector2(90f, 20f));

        GameObject gearBox = CreateCard("GearBadge", speedo.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-42f, 16f), new Vector2(48f, 38f), new Color(0.22f, 0.24f, 0.28f, 0.9f));
        gearBox.GetComponent<Image>().raycastTarget = false;
        _gearText = CreateLabel("G1", gearBox.transform, Vector2.zero, 22, WarmAmber, TextAnchor.MiddleCenter, new Vector2(44f, 34f));

        // Curved RPM Gauge Arc at Bottom
        Sprite arcSprite = NeonHudSpriteFactory.GetCurvedRpmArcSprite();
        GameObject rpmBg = CreateAnchoredImg("RpmArcBG", speedo.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(246f, 32f), new Color(1f, 1f, 1f, 0.16f), arcSprite);
        rpmBg.GetComponent<Image>().raycastTarget = false;

        GameObject rpmFillGo = CreateAnchoredImg("RpmArcFill", speedo.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(246f, 32f), Color.white, arcSprite);
        _rpmArcFill = rpmFillGo.GetComponent<Image>();
        _rpmArcFill.type = Image.Type.Filled;
        _rpmArcFill.fillMethod = Image.FillMethod.Horizontal;
        _rpmArcFill.fillAmount = 0.2f;
        _rpmArcFill.raycastTarget = false;

        // Flanking Left Engine Health Indicator & Right Amber NOS Gauge (just like 1000003122.png!)
        GameObject engineCard = CreateCard("EngineStatusWing", speedo.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(-42f, 30f), new Vector2(62f, 54f), FrostedDark);
        engineCard.GetComponent<Image>().raycastTarget = false;
        GameObject engIco = CreateAnchoredImg("EngIco", engineCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 28f), WarmAmber, NeonHudSpriteFactory.CreateVectorIcon("Nitro"));
        _engineStatusIcon = engIco.GetComponent<Image>();
        _engineStatusIcon.raycastTarget = false;

        GameObject nosCard = CreateCard("NosWing", speedo.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(48f, 30f), new Vector2(74f, 54f), FrostedDark);
        nosCard.GetComponent<Image>().raycastTarget = false;
        _nosBarFill = CreateSleekBar(nosCard.transform, "NosFuelBar", new Vector2(0f, -14f), new Vector2(54f, 8f), WarmAmber);
        CreateLabel("NOS", nosCard.transform, new Vector2(0f, -12f), 13, WarmAmber, TextAnchor.MiddleCenter, new Vector2(56f, 20f));
    }

    private void BuildOnFootTouchGroup(Transform parent)
    {
        GameObject onFootGo = CreateStretchPanel("OnFootGroup", parent, Vector2.zero, Vector2.one, new Color(0, 0, 0, 0));
        onFootGo.GetComponent<Image>().raycastTarget = false;
        _onFootControlsGroup = onFootGo.AddComponent<CanvasGroup>();

        // Left-Thumb Floating Dynamic Frosted Joystick (rests softly at bottom-left, moves wherever thumb touches!)
        GameObject joyZone = CreateStretchPanel("LeftJoystickZone", onFootGo.transform, new Vector2(0f, 0f), new Vector2(0.42f, 0.62f), new Color(0, 0, 0, 0));
        _leftJoystickZone = joyZone.GetComponent<RectTransform>();

        GameObject baseGo = CreateAnchoredImg("JoystickBase", joyZone.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(185f, 165f), new Vector2(210f, 210f), Color.white, NeonHudSpriteFactory.GetJoystickRingSprite());
        baseGo.GetComponent<Image>().raycastTarget = false;
        _joystickBase = baseGo.GetComponent<RectTransform>();
        _joystickRestPos = _joystickBase.anchoredPosition;

        GameObject handleGo = CreateAnchoredImg("JoystickHandle", baseGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(82f, 82f), new Color(1f, 1f, 1f, 0.78f), _glassBtnSprite);
        handleGo.GetComponent<Image>().raycastTarget = false;
        _joystickHandle = handleGo.GetComponent<RectTransform>();

        BindEvent(joyZone, EventTriggerType.PointerDown, OnJoystickPointerDown);
        BindEvent(joyZone, EventTriggerType.Drag, OnJoystickDrag);
        BindEvent(joyZone, EventTriggerType.PointerUp, OnJoystickPointerUp);

        // Ergonomic Frosted-Glass Right-Thumb Action Arc with Vector Icons (matches 1000003122.png!)
        GameObject attackBtn = CreateIconCircleButton("Btn_Attack", onFootGo.transform, new Vector2(-108f, 118f), 112f, FrostedTouchGlass, "Fist", Color.white);
        GameObject jumpBtn = CreateIconCircleButton("Btn_Jump", onFootGo.transform, new Vector2(-238f, 108f), 96f, FrostedTouchGlass, "Jump", Color.white);
        GameObject sprintBtn = CreateIconCircleButton("Btn_Sprint", onFootGo.transform, new Vector2(-232f, 232f), 94f, FrostedTouchGlass, "Sprint", Color.white);

        // Context-Sensitive Emerald DRIVE Button (ONLY pops in within 3.5m of a drivable vehicle!)
        GameObject driveBtn = CreateIconCircleButton("Btn_Drive", onFootGo.transform, new Vector2(-118f, 268f), 114f, new Color(0.10f, 0.68f, 0.42f, 0.92f), "CarDoor", Color.white, "DRIVE");
        _enterVehicleGroup = driveBtn.AddComponent<CanvasGroup>();

        BindTap(attackBtn, () => InputRouter.Instance?.TriggerTouchAttack());
        BindTap(jumpBtn, () => InputRouter.Instance?.TriggerTouchJump());
        BindHold(sprintBtn, held => InputRouter.Instance?.SetTouchSprint(held));
        BindTap(driveBtn, () => InputRouter.Instance?.TriggerTouchInteract());
    }

    private void BuildDrivingTouchGroup(Transform parent)
    {
        GameObject drivingGo = CreateStretchPanel("DrivingGroup", parent, Vector2.zero, Vector2.one, new Color(0, 0, 0, 0));
        drivingGo.GetComponent<Image>().raycastTarget = false;
        _drivingControlsGroup = drivingGo.AddComponent<CanvasGroup>();

        // Left Frosted-Glass Steering Buttons with Directional Chevrons
        GameObject leftBtn = CreateCard("Btn_SteerLeft", drivingGo.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(118f, 128f), new Vector2(126f, 112f), FrostedTouchGlass);
        CreateCenteredIcon(leftBtn.transform, "SteerLeft", new Vector2(56f, 56f), Color.white);

        GameObject rightBtn = CreateCard("Btn_SteerRight", drivingGo.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(262f, 128f), new Vector2(126f, 112f), FrostedTouchGlass);
        CreateCenteredIcon(rightBtn.transform, "SteerRight", new Vector2(56f, 56f), Color.white);

        BindHold(leftBtn, held => _steerLeftHeld = held);
        BindHold(rightBtn, held => _steerRightHeld = held);

        // Right Realistic Grooved Metallic-Glass Gas & Brake Pedals (exact 1000003122.png styling!)
        GameObject gasBtn = CreateCard("Btn_GasPedal", drivingGo.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-92f, 152f), new Vector2(106f, 186f), FrostedTouchGlass);
        CreateCenteredIcon(gasBtn.transform, "GasPedal", new Vector2(82f, 156f), new Color(0.95f, 0.97f, 1f, 0.92f));

        GameObject brakeBtn = CreateCard("Btn_BrakePedal", drivingGo.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-228f, 116f), new Vector2(126f, 112f), FrostedTouchGlass);
        CreateCenteredIcon(brakeBtn.transform, "BrakePedal", new Vector2(98f, 82f), new Color(0.95f, 0.97f, 1f, 0.92f));

        // Tactile Drift / NOS / Contextual Police Siren / Exit Cluster
        GameObject driftBtn = CreateIconCircleButton("Btn_Drift", drivingGo.transform, new Vector2(-346f, 112f), 88f, FrostedTouchGlass, "Drift", Color.white);
        GameObject nitroBtn = CreateIconCircleButton("Btn_Nitro", drivingGo.transform, new Vector2(-228f, 232f), 86f, new Color(0.90f, 0.56f, 0.14f, 0.85f), "Nitro", Color.white);
        GameObject exitBtn = CreateIconCircleButton("Btn_ExitCar", drivingGo.transform, new Vector2(-92f, 294f), 86f, new Color(0.84f, 0.24f, 0.24f, 0.88f), "CarDoor", Color.white, "EXIT");

        // Police Siren Button — STRICTLY hidden in civilian cars, pops in ONLY in Police/SWAT vehicles!
        GameObject sirenBtn = CreateIconCircleButton("Btn_Siren", drivingGo.transform, new Vector2(-346f, 224f), 82f, new Color(0.18f, 0.44f, 0.92f, 0.90f), "Siren", Color.white);
        _sirenBtnGroup = sirenBtn.AddComponent<CanvasGroup>();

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
        GameEventBus.OnPlayerCombatAction += HandlePlayerCombatAction;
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
        GameEventBus.OnPlayerCombatAction -= HandlePlayerCombatAction;
        GameEventBus.OnWantedStateChanged -= HandleWantedChanged;
        GameEventBus.OnVehicleEntered -= HandleVehicleEntered;
        GameEventBus.OnVehicleExited -= HandleVehicleExited;
        GameEventBus.OnNearbyVehicleChanged -= HandleNearbyVehicleChanged;
        GameEventBus.OnVehicleTelemetryUpdated -= HandleTelemetryUpdated;
        GameEventBus.OnInputModeChanged -= HandleInputModeChanged;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        float barLerp = dt * 10f;
        if (_healthBarFill != null) _healthBarFill.fillAmount = Mathf.Lerp(_healthBarFill.fillAmount, _targetHealthNorm, barLerp);
        if (_armorBarFill != null) _armorBarFill.fillAmount = Mathf.Lerp(_armorBarFill.fillAmount, _targetArmorNorm, barLerp);
        if (_staminaBarFill != null) _staminaBarFill.fillAmount = Mathf.Lerp(_staminaBarFill.fillAmount, _targetStaminaNorm, barLerp);
        if (_rankXpFill != null) _rankXpFill.fillAmount = Mathf.Lerp(_rankXpFill.fillAmount, _rankXpNorm, dt * 5f);

        UpdateFpsAndDistrictClock(dt);
        UpdateContextualObjectiveBanner(dt);
        AnimateWantedStars();
        AnimateContextualLayouts(dt);
        UpdateFloatingCashPopups(dt);

        if (_isTouchMode && _isDriving)
        {
            InputRouter.Instance?.SetTouchSteer((_steerRightHeld ? 1f : 0f) - (_steerLeftHeld ? 1f : 0f));
        }
    }

    private void UpdateFpsAndDistrictClock(float dt)
    {
        _fpsTimer += dt;
        _fpsFrames++;
        if (_fpsTimer >= 0.5f)
        {
            int fps = Mathf.RoundToInt(_fpsFrames / _fpsTimer);
            if (_fpsReadoutText != null) _fpsReadoutText.text = $"{fps} FPS";
            _fpsTimer = 0f;
            _fpsFrames = 0;

            if (_trackedActor != null)
            {
                Vector3 pos = _trackedActor.position;
                float safeDist = WantedAndPoliceAI.GetNearestSafehouseDistanceMeters(pos);
                string distStr = safeDist >= 0f ? (safeDist >= 1000f ? $"{safeDist / 1000f:0.0}km" : $"{Mathf.RoundToInt(safeDist)}m") : "";
                if (_radarDistText != null) _radarDistText.text = distStr;
                if (_objectiveDistText != null) _objectiveDistText.text = distStr;

                if (_districtClockText != null)
                {
                    string district = ResolveDistrictName(pos);
                    float hr24 = WantedAndPoliceAI.CurrentHour24;
                    int hInt = Mathf.FloorToInt(hr24) % 24;
                    int mInt = Mathf.FloorToInt((hr24 - Mathf.Floor(hr24)) * 60f);
                    string ampm = hInt >= 12 ? "PM" : "AM";
                    int h12 = hInt % 12;
                    if (h12 == 0) h12 = 12;
                    _districtClockText.text = $"{district}  |  {h12}:{mInt:00} {ampm}";
                }
            }
        }
    }

    private string ResolveDistrictName(Vector3 pos)
    {
        if (Mathf.Abs(pos.z + 31f) < 16f && Mathf.Abs(pos.x) < 70f) return "COASTAL OVERPASS";
        if (pos.x < -38f && pos.z < -20f) return "WEST HARBOR";
        if (pos.x > 48f && pos.z > 48f) return "NORTH CUSTOMS";
        if (pos.magnitude < 34f) return "OCEAN DRIVE";
        return pos.z > 0f ? "DOWNTOWN PLAZA" : "PALM BOULEVARD";
    }

    private void UpdateContextualObjectiveBanner(float dt)
    {
        if (_objectiveGroup == null) return;

        bool showBanner = false;
        if (_wantedStars > 0)
        {
            showBanner = true;
            if (_objectiveTitleText != null)
                _objectiveTitleText.text = _isSpotted ? "EVADE POLICE / REACH SAFEHOUSE" : "STAY HIDDEN TO LOSE HEAT";
        }
        else if (_isDriving && _vehicleHealthNorm < 0.42f)
        {
            showBanner = true;
            if (_objectiveTitleText != null) _objectiveTitleText.text = "REPAIR AT CUSTOMS GARAGE";
        }
        else if (_introObjectiveTimer > 0f)
        {
            _introObjectiveTimer -= dt;
            showBanner = true;
            if (_objectiveTitleText != null)
                _objectiveTitleText.text = _isDriving ? "CRUISE OCEAN DRIVE" : "ENTER A VEHICLE OR EXPLORE";
        }

        _objectiveGroup.alpha = Mathf.MoveTowards(_objectiveGroup.alpha, showBanner ? 1f : 0f, 3.5f * dt);
    }

    private void AnimateWantedStars()
    {
        if (_wantedStars <= 0) return;

        bool flashRed = Mathf.Sin(Time.time * 12f) > 0f;
        float slowPulse = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.time * 3.5f));

        for (int i = 0; i < _wantedStarIcons.Length; i++)
        {
            if (_wantedStarIcons[i] == null) continue;
            bool earned = i < _wantedStars;
            if (!earned)
            {
                _wantedStarIcons[i].color = new Color(0.15f, 0.17f, 0.21f, 0.55f);
            }
            else
            {
                _wantedStarIcons[i].color = _isSpotted
                    ? (flashRed ? new Color(1f, 0.24f, 0.28f) : new Color(0.28f, 0.64f, 1f))
                    : new Color(1f, 1f, 1f, slowPulse);
            }
        }
    }

    private void AnimateContextualLayouts(float dt)
    {
        float step = 8.5f * dt;

        // Wanted cluster ONLY appears when Wanted Stars > 0
        LerpCanvasGroup(_wantedGroup, _wantedStars > 0, step, false);

        // Speedometer ONLY appears when Driving
        LerpCanvasGroup(_speedometerGroup, _isDriving, step, false);

        // Touch controls root
        LerpCanvasGroup(_touchControlsRoot, _isTouchMode, step, true);

        // Seamless On-Foot <-> Driving morph
        LerpCanvasGroup(_onFootControlsGroup, _isTouchMode && !_isDriving, step, true);
        LerpCanvasGroup(_drivingControlsGroup, _isTouchMode && _isDriving, step, true);

        // Emerald DRIVE button ONLY pops in when on-foot AND within 3.5m of a drivable vehicle
        if (_enterVehicleGroup != null)
        {
            bool showDrive = _isTouchMode && !_isDriving && _hasNearbyVehicle;
            LerpCanvasGroup(_enterVehicleGroup, showDrive, step * 1.4f, true);
            _enterVehicleGroup.transform.localScale = Vector3.one * Mathf.Lerp(0.76f, 1f, _enterVehicleGroup.alpha);
        }

        // Police Siren button ONLY appears when driving a Police/SWAT vehicle
        LerpCanvasGroup(_sirenBtnGroup, _isTouchMode && _isDriving && _isDrivingPolice, step * 1.2f, true);

        // Combat Stance pill ONLY appears briefly during on-foot combat
        if (_combatPillFadeTimer > 0f) _combatPillFadeTimer -= dt;
        LerpCanvasGroup(_combatPillGroup, !_isDriving && _combatPillFadeTimer > 0f, step * 0.7f, false);
    }

    private void LerpCanvasGroup(CanvasGroup cg, bool visible, float step, bool interactive)
    {
        if (cg == null) return;
        cg.alpha = Mathf.MoveTowards(cg.alpha, visible ? 1f : 0f, step);
        cg.interactable = interactive && visible;
        cg.blocksRaycasts = interactive && visible;
    }

    private void ApplyImmediateCanvasGroup(CanvasGroup cg, bool visible)
    {
        if (cg == null) return;
        cg.alpha = visible ? 1f : 0f;
        cg.interactable = visible;
        cg.blocksRaycasts = visible;
    }

    private void UpdateFloatingCashPopups(float dt)
    {
        for (int i = _activePopups.Count - 1; i >= 0; i--)
        {
            CashPopup p = _activePopups[i];
            p.Elapsed += dt;
            float t = p.Elapsed / 2.0f;
            if (t >= 1f)
            {
                Destroy(p.Label.gameObject);
                _activePopups.RemoveAt(i);
                continue;
            }
            p.Label.rectTransform.anchoredPosition = p.StartPos + Vector2.up * (t * 58f);
            Color c = p.Label.color;
            c.a = 1f - t;
            p.Label.color = c;
        }
    }

    // Multi-Touch Safe Floating Joystick Handlers
    private void OnJoystickPointerDown(BaseEventData data)
    {
        var ped = (PointerEventData)data;
        if (_joystickActive) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_leftJoystickZone, ped.position, GetEventCam(), out Vector2 localPt)) return;

        Rect r = _leftJoystickZone.rect;
        Vector2 anchored = localPt - r.min;
        anchored.x = Mathf.Clamp(anchored.x, 112f, Mathf.Max(112f, r.width - 112f));
        anchored.y = Mathf.Clamp(anchored.y, 112f, Mathf.Max(112f, r.height - 112f));

        _activeJoystickPointerId = ped.pointerId;
        _joystickOriginLocal = r.min + anchored;
        _joystickActive = true;
        _joystickBase.anchoredPosition = anchored;
        _joystickHandle.anchoredPosition = Vector2.zero;
    }

    private void OnJoystickDrag(BaseEventData data)
    {
        var ped = (PointerEventData)data;
        if (!_joystickActive || ped.pointerId != _activeJoystickPointerId) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_leftJoystickZone, ped.position, GetEventCam(), out Vector2 currentLocal)) return;

        Vector2 clamped = Vector2.ClampMagnitude(currentLocal - _joystickOriginLocal, _joystickMaxRadius);
        _joystickHandle.anchoredPosition = clamped;

        Vector2 norm = clamped / _joystickMaxRadius;
        if (norm.magnitude < _joystickDeadzone) InputRouter.Instance?.SetTouchMove(Vector2.zero, false);
        else InputRouter.Instance?.SetTouchMove(norm, norm.magnitude >= _sprintLockThreshold);
    }

    private void OnJoystickPointerUp(BaseEventData data)
    {
        var ped = (PointerEventData)data;
        if (ped.pointerId != _activeJoystickPointerId) return;
        _activeJoystickPointerId = -999;
        _joystickActive = false;
        _joystickBase.anchoredPosition = _joystickRestPos;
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

    // Event Bus Handlers
    private void HandleHealthChanged(float current, float max) => _targetHealthNorm = max > 0f ? current / max : 0f;
    private void HandleArmorStaminaChanged(float armorNorm, float staminaNorm) { _targetArmorNorm = armorNorm; _targetStaminaNorm = staminaNorm; }
    private void HandlePlayerCombatAction() => _combatPillFadeTimer = 3.5f;

    private void HandleCashChanged(int totalCash, int delta, string reason)
    {
        if (_cashText != null) _cashText.text = $"<color=#29D67A>$</color>{totalCash:N0}";
        if (delta > 0)
        {
            _rankXpNorm += delta / 1500f;
            while (_rankXpNorm >= 1f)
            {
                _rankXpNorm -= 1f;
                _playerRank++;
                if (_rankText != null) _rankText.text = $"RANK {_playerRank}";
            }
        }
        if ((delta != 0 || !string.IsNullOrEmpty(reason)) && _cashPopupContainer != null)
        {
            string txt = delta != 0
                ? $"<color=#29D67A>{(delta > 0 ? "+" : "-")}${Mathf.Abs(delta):N0}</color> {reason.ToUpperInvariant()}"
                : reason.ToUpperInvariant();
            Vector2 startPos = new Vector2(0f, -_activePopups.Count * 28f);
            Text label = CreateLabel(txt, _cashPopupContainer, startPos, 18, Color.white, TextAnchor.MiddleRight, new Vector2(310f, 28f));
            label.supportRichText = true;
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
        _isDrivingPolice = vehicle != null && vehicle.IsPoliceVehicle;
        _vehicleHealthNorm = 1f;
        if (vehicle != null) _trackedActor = vehicle.transform;
        _steerLeftHeld = false;
        _steerRightHeld = false;
        _joystickActive = false;
        _activeJoystickPointerId = -999;
        if (_joystickBase != null) _joystickBase.anchoredPosition = _joystickRestPos;
        if (_joystickHandle != null) _joystickHandle.anchoredPosition = Vector2.zero;
        InputRouter.Instance?.SetTouchMove(Vector2.zero, false);
    }

    private void HandleVehicleExited(ArcadeSimVehicleController vehicle)
    {
        _isDriving = false;
        _isDrivingPolice = false;
        var playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null) _trackedActor = playerObj.transform;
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
        _vehicleHealthNorm = t.HealthNormalized;
        if (_speedValueText != null) _speedValueText.text = $"{Mathf.RoundToInt(t.SpeedKmh)}";
        if (_gearText != null) _gearText.text = t.IsReversing ? "R" : $"G{t.Gear}";

        if (_rpmArcFill != null)
        {
            _rpmArcFill.fillAmount = Mathf.Clamp(t.RpmNormalized, 0.06f, 1f);
            _rpmArcFill.color = t.RpmNormalized > 0.84f
                ? new Color(1f, 0.34f, 0.24f)
                : Color.Lerp(Color.white, WarmAmber, Mathf.InverseLerp(0.55f, 0.88f, t.RpmNormalized));
        }

        if (_nosBarFill != null) _nosBarFill.fillAmount = t.NitroNormalized;
        if (_headlightIcon != null) _headlightIcon.color = t.HeadlightsOn ? EmeraldAccent : new Color(0.4f, 0.45f, 0.5f, 0.5f);

        if (_engineStatusIcon != null)
        {
            if (t.HealthNormalized <= 0.25f)
                _engineStatusIcon.color = Mathf.Sin(Time.time * 12f) > 0f ? new Color(1f, 0.2f, 0.2f) : WarmAmber;
            else if (t.HealthNormalized <= 0.55f)
                _engineStatusIcon.color = WarmAmber;
            else
                _engineStatusIcon.color = new Color(0.75f, 0.80f, 0.86f, 0.85f);
        }
    }

    private void HandleInputModeChanged(InputMode mode)
    {
        _isTouchMode = mode == InputMode.Touch;
        if (_inputModeLabel != null) _inputModeLabel.text = _isTouchMode ? "TOUCH" : "PC";
    }

    // Crisp Frosted-Glass UI Construction Helpers
    private GameObject CreateStretchPanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        go.GetComponent<Image>().color = color;
        return go;
    }

    private GameObject CreateCard(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        Image img = go.GetComponent<Image>();
        img.sprite = _roundedCard;
        img.type = Image.Type.Sliced;
        img.color = color;
        return go;
    }

    private GameObject CreateAnchoredImg(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color color, Sprite sprite)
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

    private Image CreateSleekBar(Transform parent, string name, Vector2 pos, Vector2 size, Color fillColor)
    {
        GameObject bg = CreateAnchoredImg(name + "_BG", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), pos, size, new Color(0.05f, 0.07f, 0.10f, 0.85f), _pillSprite);
        Image bgImg = bg.GetComponent<Image>();
        bgImg.type = Image.Type.Sliced;
        bgImg.raycastTarget = false;

        GameObject fill = CreateStretchPanel(name + "_Fill", bg.transform, Vector2.zero, Vector2.one, fillColor);
        Image img = fill.GetComponent<Image>();
        img.sprite = _pillSprite;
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

    private void CreateCenteredIcon(Transform parent, string iconId, Vector2 size, Color tint)
    {
        GameObject iconGo = CreateAnchoredImg("Icon_" + iconId, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, tint, NeonHudSpriteFactory.CreateVectorIcon(iconId));
        iconGo.GetComponent<Image>().raycastTarget = false;
    }

    private GameObject CreateMiniIconButton(string name, Transform parent, Vector2 pos, Vector2 size, string iconId, Color tint)
    {
        GameObject btn = CreateAnchoredImg(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size, new Color(0.18f, 0.20f, 0.24f, 0.85f), _glassBtnSprite);
        CreateCenteredIcon(btn.transform, iconId, size * 0.62f, tint);
        return btn;
    }

    private GameObject CreateIconCircleButton(string name, Transform parent, Vector2 anchoredPos, float diameter, Color bgTint, string iconId, Color iconTint, string subLabel = null)
    {
        GameObject btn = CreateAnchoredImg(name, parent, new Vector2(1f, 0f), new Vector2(1f, 0f), anchoredPos, new Vector2(diameter, diameter), bgTint, _glassBtnSprite);
        Vector2 iconOffset = string.IsNullOrEmpty(subLabel) ? Vector2.zero : new Vector2(0f, 10f);
        float iconSz = string.IsNullOrEmpty(subLabel) ? diameter * 0.54f : diameter * 0.44f;

        GameObject ico = CreateAnchoredImg("Icon_" + iconId, btn.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), iconOffset, new Vector2(iconSz, iconSz), iconTint, NeonHudSpriteFactory.CreateVectorIcon(iconId));
        ico.GetComponent<Image>().raycastTarget = false;

        if (!string.IsNullOrEmpty(subLabel))
        {
            CreateLabel(subLabel, btn.transform, new Vector2(0f, -diameter * 0.27f), 15, Color.white, TextAnchor.MiddleCenter, new Vector2(diameter, 22f));
        }
        return btn;
    }

    private void BindTap(GameObject target, System.Action cb) => BindEvent(target, EventTriggerType.PointerDown, _ => cb?.Invoke());

    private void BindHold(GameObject target, System.Action<bool> cb)
    {
        BindEvent(target, EventTriggerType.PointerDown, _ => cb?.Invoke(true));
        BindEvent(target, EventTriggerType.PointerUp, _ => cb?.Invoke(false));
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
