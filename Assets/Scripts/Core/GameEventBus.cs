using System;
using UnityEngine;

public enum InputMode
{
    Desktop,
    Touch
}

public enum CrimeType
{
    Speeding,
    VehicleTheft,
    PropertyDamage,
    RecklessCollision,
    CopAssault
}

public enum BlipType
{
    Police,
    Vehicle,
    Safehouse,
    Waypoint
}

public struct VehicleTelemetry
{
    public float SpeedKmh;
    public int Gear;
    public bool IsReversing;
    public float RpmNormalized;
    public float Throttle;
    public float DriftSlip;
    public float NitroNormalized;
    public bool HeadlightsOn;
    public bool IsPoliceVehicle;
    public bool SirenActive;
    public float HealthNormalized;
}

public static class GameEventBus
{
    public static event Action<float, float> OnPlayerHealthChanged;
    public static event Action<float, float> OnPlayerArmorStaminaChanged;
    public static event Action<int, int, string> OnCashChanged;
    public static event Action OnPlayerCombatAction;

    public static event Action<int, float, bool, float> OnWantedStateChanged;
    public static event Action<CrimeType, Vector3, float> OnCrimeCommitted;
    public static event Action<Vector3> OnSafehouseTriggered;

    public static event Action<ArcadeSimVehicleController> OnVehicleEntered;
    public static event Action<ArcadeSimVehicleController> OnVehicleExited;
    public static event Action<ArcadeSimVehicleController> OnNearbyVehicleChanged;
    public static event Action<VehicleTelemetry> OnVehicleTelemetryUpdated;

    public static event Action<InputMode> OnInputModeChanged;
    public static event Action<float> OnCameraTrauma;
    public static event Action OnCameraCycleRequested;
    public static event Action<float, bool> OnImpactAudio;
    public static event Action<Transform, BlipType> OnRegisterMinimapBlip;
    public static event Action<Transform> OnUnregisterMinimapBlip;
    public static event Action<float, bool> OnTimeOfDayChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticEvents()
    {
        OnPlayerHealthChanged = null;
        OnPlayerArmorStaminaChanged = null;
        OnCashChanged = null;
        OnPlayerCombatAction = null;
        OnWantedStateChanged = null;
        OnCrimeCommitted = null;
        OnSafehouseTriggered = null;
        OnVehicleEntered = null;
        OnVehicleExited = null;
        OnNearbyVehicleChanged = null;
        OnVehicleTelemetryUpdated = null;
        OnInputModeChanged = null;
        OnCameraTrauma = null;
        OnCameraCycleRequested = null;
        OnImpactAudio = null;
        OnRegisterMinimapBlip = null;
        OnUnregisterMinimapBlip = null;
        OnTimeOfDayChanged = null;
    }

    public static void RaisePlayerHealthChanged(float current, float max) =>
        OnPlayerHealthChanged?.Invoke(current, max);

    public static void RaisePlayerArmorStaminaChanged(float armorNorm, float staminaNorm) =>
        OnPlayerArmorStaminaChanged?.Invoke(Mathf.Clamp01(armorNorm), Mathf.Clamp01(staminaNorm));

    public static void RaiseCashChanged(int totalCash, int delta, string reason) =>
        OnCashChanged?.Invoke(totalCash, delta, reason);

    public static void RaisePlayerCombatAction() =>
        OnPlayerCombatAction?.Invoke();

    public static void RaiseWantedStateChanged(int stars, float heat, bool isSpotted, float evasionProgress) =>
        OnWantedStateChanged?.Invoke(stars, heat, isSpotted, Mathf.Clamp01(evasionProgress));

    public static void RaiseCrimeCommitted(CrimeType crime, Vector3 location, float heatAmount) =>
        OnCrimeCommitted?.Invoke(crime, location, heatAmount);

    public static void RaiseSafehouseTriggered(Vector3 location) =>
        OnSafehouseTriggered?.Invoke(location);

    public static void RaiseVehicleEntered(ArcadeSimVehicleController vehicle) =>
        OnVehicleEntered?.Invoke(vehicle);

    public static void RaiseVehicleExited(ArcadeSimVehicleController vehicle) =>
        OnVehicleExited?.Invoke(vehicle);

    public static void RaiseNearbyVehicleChanged(ArcadeSimVehicleController vehicle) =>
        OnNearbyVehicleChanged?.Invoke(vehicle);

    public static void RaiseVehicleTelemetryUpdated(in VehicleTelemetry telemetry) =>
        OnVehicleTelemetryUpdated?.Invoke(telemetry);

    public static void RaiseInputModeChanged(InputMode mode) =>
        OnInputModeChanged?.Invoke(mode);

    public static void RaiseCameraTrauma(float trauma) =>
        OnCameraTrauma?.Invoke(Mathf.Clamp01(trauma));

    public static void RaiseCameraCycleRequested() =>
        OnCameraCycleRequested?.Invoke();

    public static void RaiseImpactAudio(float intensity, bool isExplosion) =>
        OnImpactAudio?.Invoke(Mathf.Clamp01(intensity), isExplosion);

    public static void RaiseRegisterMinimapBlip(Transform target, BlipType type)
    {
        if (target != null) OnRegisterMinimapBlip?.Invoke(target, type);
    }

    public static void RaiseUnregisterMinimapBlip(Transform target)
    {
        if (target != null) OnUnregisterMinimapBlip?.Invoke(target);
    }

    public static void RaiseTimeOfDayChanged(float normalizedTime24h, bool isRaining) =>
        OnTimeOfDayChanged?.Invoke(normalizedTime24h, isRaining);
}
