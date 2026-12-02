using UnityEngine;

public class InputRouter : MonoBehaviour
{
    public static InputRouter Instance { get; private set; }

    [Header("Configuration")]
    [SerializeField] private bool autoDetectInputMode = true;
    [SerializeField] private float mouseLookSensitivity = 2.2f;
    [SerializeField] private float touchLookSensitivity = 0.24f;

    public InputMode CurrentMode { get; private set; } = InputMode.Desktop;

    public Vector2 MoveInput { get; private set; }
    public Vector2 LookInput { get; private set; }
    public bool IsSprinting { get; private set; }
    public bool JumpPressed { get; private set; }
    public bool AttackPressed { get; private set; }
    public bool IsAiming { get; private set; }
    public bool InteractPressed { get; private set; }

    public float SteerInput { get; private set; }
    public float ThrottleInput { get; private set; }
    public float BrakeInput { get; private set; }
    public bool HandbrakeHeld { get; private set; }
    public bool NitroHeld { get; private set; }
    public bool SirenTogglePressed { get; private set; }
    public bool HornHeld { get; private set; }

    private Vector2 _touchMove;
    private Vector2 _touchLookDelta;
    private bool _touchSprintHeld;
    private bool _touchSprintLocked;
    private bool _touchJumpQueued;
    private bool _touchAttackQueued;
    private bool _touchInteractQueued;
    private float _touchSteer;
    private float _touchThrottle;
    private float _touchBrake;
    private bool _touchHandbrake;
    private bool _touchNitro;
    private bool _touchSirenQueued;
    private bool _touchHorn;
    private bool _manualModeOverride;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        CurrentMode = Application.isMobilePlatform ? InputMode.Touch : InputMode.Desktop;
    }

    private void Start()
    {
        GameEventBus.RaiseInputModeChanged(CurrentMode);
    }

    private void Update()
    {
        DetectModeSwitches();
        SampleUnifiedInputs();
    }

    private void DetectModeSwitches()
    {
        if (!autoDetectInputMode || _manualModeOverride) return;

        if (Input.touchCount > 0 && CurrentMode != InputMode.Touch)
        {
            SetInputMode(InputMode.Touch, false);
        }
        else if (Input.touchCount == 0 && !Application.isMobilePlatform && CurrentMode != InputMode.Desktop)
        {
            bool kbUsed = Input.anyKeyDown ||
                          Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.1f ||
                          Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.1f;
            if (kbUsed)
            {
                SetInputMode(InputMode.Desktop, false);
            }
        }
    }

    private void SampleUnifiedInputs()
    {
        Vector2 kbMove = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        MoveInput = Vector2.ClampMagnitude(kbMove.sqrMagnitude >= _touchMove.sqrMagnitude ? kbMove : _touchMove, 1f);

        Vector2 mouseLook = Vector2.zero;
        if (CurrentMode == InputMode.Desktop && (Cursor.lockState == CursorLockMode.Locked || Input.GetMouseButton(1)))
        {
            mouseLook = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * mouseLookSensitivity;
        }
        LookInput = mouseLook + (_touchLookDelta * touchLookSensitivity);
        _touchLookDelta = Vector2.zero;

        IsSprinting = Input.GetKey(KeyCode.LeftShift) || _touchSprintHeld || _touchSprintLocked;
        JumpPressed = Input.GetKeyDown(KeyCode.Space) || _touchJumpQueued;
        AttackPressed = (CurrentMode == InputMode.Desktop && Input.GetMouseButtonDown(0)) || _touchAttackQueued;
        IsAiming = CurrentMode == InputMode.Desktop && Input.GetMouseButton(1);
        InteractPressed = Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.E) || _touchInteractQueued;

        float kbSteer = Input.GetAxisRaw("Horizontal");
        SteerInput = Mathf.Abs(kbSteer) >= Mathf.Abs(_touchSteer) ? kbSteer : _touchSteer;

        float kbVert = Input.GetAxisRaw("Vertical");
        ThrottleInput = Mathf.Max(Mathf.Clamp01(kbVert), _touchThrottle);
        BrakeInput = Mathf.Max(Mathf.Clamp01(-kbVert), _touchBrake);
        HandbrakeHeld = Input.GetKey(KeyCode.Space) || _touchHandbrake;
        NitroHeld = Input.GetKey(KeyCode.LeftShift) || _touchNitro;
        SirenTogglePressed = Input.GetKeyDown(KeyCode.Q) || _touchSirenQueued;
        HornHeld = Input.GetKey(KeyCode.H) || _touchHorn;

        _touchJumpQueued = false;
        _touchAttackQueued = false;
        _touchInteractQueued = false;
        _touchSirenQueued = false;
    }

    public void ToggleInputMode()
    {
        _manualModeOverride = true;
        SetInputMode(CurrentMode == InputMode.Desktop ? InputMode.Touch : InputMode.Desktop, true);
    }

    public void SetInputMode(InputMode mode, bool isManual)
    {
        if (CurrentMode == mode) return;
        CurrentMode = mode;
        _manualModeOverride = isManual;

        if (CurrentMode == InputMode.Touch)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        GameEventBus.RaiseInputModeChanged(CurrentMode);
    }

    public void SetTouchMove(Vector2 axis, bool sprintLocked)
    {
        _touchMove = Vector2.ClampMagnitude(axis, 1f);
        _touchSprintLocked = sprintLocked;
    }

    public void AddTouchLookDelta(Vector2 delta) => _touchLookDelta += delta;
    public void SetTouchSprint(bool held) => _touchSprintHeld = held;
    public void TriggerTouchJump() => _touchJumpQueued = true;
    public void TriggerTouchAttack() => _touchAttackQueued = true;
    public void TriggerTouchInteract() => _touchInteractQueued = true;
    public void SetTouchSteer(float steer) => _touchSteer = Mathf.Clamp(steer, -1f, 1f);
    public void SetTouchThrottle(float pressure) => _touchThrottle = Mathf.Clamp01(pressure);
    public void SetTouchBrake(float pressure) => _touchBrake = Mathf.Clamp01(pressure);
    public void SetTouchHandbrake(bool held) => _touchHandbrake = held;
    public void SetTouchNitro(bool held) => _touchNitro = held;
    public void TriggerTouchSiren() => _touchSirenQueued = true;
    public void SetTouchHorn(bool held) => _touchHorn = held;
}
