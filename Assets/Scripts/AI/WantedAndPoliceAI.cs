using System.Collections.Generic;
using UnityEngine;

public class WantedAndPoliceAI : MonoBehaviour
{
    private static WantedAndPoliceAI _instance;

    [Header("Core References")]
    [SerializeField] private ThirdPersonCharacterController player;
    [SerializeField] private LayerMask losObstacleMask = 1 << 0;
    [SerializeField] private float evasionDurationSeconds = 18f;
    [SerializeField] private float policeSightRange = 68f;
    [SerializeField] private float trafficCruiseSpeed = 14f;
    [SerializeField] private float pedWalkSpeed = 1.9f;

    [Header("Environment Cycle")]
    [SerializeField] private Light sunMoonLight;
    [SerializeField] private Material wetAsphaltMaterial;
    [SerializeField] private Light[] cityNeonLights;
    [SerializeField] private float startHour24 = 21.5f;
    [SerializeField] private float realSecondsPerGameHour = 48f;
    [SerializeField] private bool startWithRain = true;

    private Transform[] _roadWaypoints;
    private Transform[] _sidewalkWaypoints;
    private Transform[] _policeSpawnPoints;
    private Transform[] _safehouseLocations;

    private int _playerCash = 2500;
    private int _wantedStars;
    private float _heatPoints;
    private bool _isSpotted;
    private float _evasionTimer;
    private float _speedCrimeCooldown;
    private float _timeOfDay24;
    private bool _isRaining;
    private float _weatherSwitchTimer = 180f;

    private class PoliceUnit
    {
        public ArcadeSimVehicleController Vehicle;
        public bool IsSwat;
        public float FlankOffset;
        public float StuckTimer;
    }

    private class TrafficUnit
    {
        public Transform Root;
        public int WaypointIndex;
        public float Speed;
    }

    private class PedestrianUnit
    {
        public Transform Root;
        public int WaypointIndex;
        public bool IsFleeing;
        public float FleeTimer;
    }

    private readonly List<PoliceUnit> _policePool = new List<PoliceUnit>();
    private readonly List<TrafficUnit> _trafficPool = new List<TrafficUnit>();
    private readonly List<PedestrianUnit> _pedPool = new List<PedestrianUnit>();

    private static readonly float[] StarHeatThresholds = { 0f, 15f, 55f, 115f, 195f, 290f };
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

    private void Awake()
    {
        _instance = this;
        _timeOfDay24 = startHour24;
        _isRaining = startWithRain;
    }

    public void ConfigureRuntimeWorld(
        ThirdPersonCharacterController playerRef,
        Light sunLight,
        Material asphaltMat,
        Light[] neonLights,
        Transform[] roadWps,
        Transform[] sidewalkWps,
        Transform[] policeSpawns,
        Transform[] safehouses,
        List<ArcadeSimVehicleController> policeCars,
        List<Transform> trafficCars,
        List<Transform> pedestrians)
    {
        player = playerRef;
        sunMoonLight = sunLight;
        wetAsphaltMaterial = asphaltMat;
        cityNeonLights = neonLights;
        _roadWaypoints = roadWps;
        _sidewalkWaypoints = sidewalkWps;
        _policeSpawnPoints = policeSpawns;
        _safehouseLocations = safehouses;

        _policePool.Clear();
        for (int i = 0; i < policeCars.Count; i++)
        {
            policeCars[i].gameObject.SetActive(false);
            _policePool.Add(new PoliceUnit
            {
                Vehicle = policeCars[i],
                IsSwat = i >= 4,
                FlankOffset = (i % 2 == 0 ? 1f : -1f) * (2.6f + i * 0.45f)
            });
        }

        _trafficPool.Clear();
        if (_roadWaypoints != null && _roadWaypoints.Length > 1)
        {
            for (int i = 0; i < trafficCars.Count; i++)
            {
                int wpIdx = i % _roadWaypoints.Length;
                trafficCars[i].position = _roadWaypoints[wpIdx].position;
                _trafficPool.Add(new TrafficUnit
                {
                    Root = trafficCars[i],
                    WaypointIndex = (wpIdx + 1) % _roadWaypoints.Length,
                    Speed = trafficCruiseSpeed
                });
            }
        }

        _pedPool.Clear();
        if (_sidewalkWaypoints != null && _sidewalkWaypoints.Length > 1)
        {
            for (int i = 0; i < pedestrians.Count; i++)
            {
                int wpIdx = i % _sidewalkWaypoints.Length;
                pedestrians[i].position = _sidewalkWaypoints[wpIdx].position;
                _pedPool.Add(new PedestrianUnit
                {
                    Root = pedestrians[i],
                    WaypointIndex = (wpIdx + 1) % _sidewalkWaypoints.Length
                });
            }
        }

        if (_safehouseLocations != null)
        {
            for (int i = 0; i < _safehouseLocations.Length; i++)
            {
                if (_safehouseLocations[i] != null)
                    GameEventBus.RaiseRegisterMinimapBlip(_safehouseLocations[i], BlipType.Safehouse);
            }
        }

        GameEventBus.RaiseCashChanged(_playerCash, 0, string.Empty);
        GameEventBus.RaiseWantedStateChanged(0, 0f, false, 0f);
        GameEventBus.RaiseTimeOfDayChanged(_timeOfDay24, _isRaining);
    }

    private void OnEnable()
    {
        GameEventBus.OnCrimeCommitted += HandleCrimeCommitted;
        GameEventBus.OnSafehouseTriggered += HandleSafehouseTriggered;
    }

    private void OnDisable()
    {
        GameEventBus.OnCrimeCommitted -= HandleCrimeCommitted;
        GameEventBus.OnSafehouseTriggered -= HandleSafehouseTriggered;
    }

    private void Update()
    {
        UpdateEnvironmentCycle();
        if (player == null) return;

        EvaluateSpeedingPastPolice();
        UpdateWantedAndEvasion();
        UpdatePolicePursuitAI();
        UpdateAmbientTraffic();
        UpdateAmbientPedestrians();
    }

    private void HandleCrimeCommitted(CrimeType crime, Vector3 location, float heatAmount)
    {
        _heatPoints = Mathf.Min(350f, _heatPoints + heatAmount);
        int newStars = CalculateStarsFromHeat(_heatPoints);
        if (newStars > _wantedStars) _wantedStars = newStars;

        _isSpotted = true;
        _evasionTimer = 0f;
        EnsurePolicePresenceForStars();
        GameEventBus.RaiseWantedStateChanged(_wantedStars, _heatPoints, _isSpotted, 0f);
    }

    private void HandleSafehouseTriggered(Vector3 location)
    {
        if (_wantedStars > 0)
        {
            ClearWantedLevel(false);
            AwardPlayerCash(0, "Safehouse Heat Cleared");
        }
    }

    private void EvaluateSpeedingPastPolice()
    {
        if (_speedCrimeCooldown > 0f)
        {
            _speedCrimeCooldown -= Time.deltaTime;
            return;
        }
        if (!player.IsDriving || player.CurrentVehicle == null || player.CurrentVehicle.SpeedKmh < 125f) return;

        Vector3 playerPos = player.CurrentVehicle.transform.position;
        for (int i = 0; i < _policePool.Count; i++)
        {
            var unit = _policePool[i];
            if (!unit.Vehicle.gameObject.activeSelf) continue;
            if ((unit.Vehicle.transform.position - playerPos).sqrMagnitude < 28f * 28f)
            {
                _speedCrimeCooldown = 8f;
                GameEventBus.RaiseCrimeCommitted(CrimeType.Speeding, playerPos, 18f);
                break;
            }
        }
    }

    private void UpdateWantedAndEvasion()
    {
        if (_wantedStars <= 0) return;

        Vector3 targetPos = GetPlayerWorldPosition() + Vector3.up * 1.2f;
        bool anyLOS = false;

        for (int i = 0; i < _policePool.Count; i++)
        {
            var unit = _policePool[i];
            if (!unit.Vehicle.gameObject.activeSelf || unit.Vehicle.IsDestroyed) continue;

            Vector3 eyePos = unit.Vehicle.transform.position + Vector3.up * 1.5f;
            Vector3 toPlayer = targetPos - eyePos;
            float dist = toPlayer.magnitude;
            if (dist <= policeSightRange)
            {
                if (!Physics.Raycast(eyePos, toPlayer.normalized, dist - 1.5f, losObstacleMask, QueryTriggerInteraction.Ignore))
                {
                    anyLOS = true;
                    break;
                }
            }
        }

        _isSpotted = anyLOS;
        if (_isSpotted)
        {
            _evasionTimer = 0f;
        }
        else
        {
            _evasionTimer += Time.deltaTime;
            if (_evasionTimer >= evasionDurationSeconds)
            {
                ClearWantedLevel(true);
                return;
            }
        }

        GameEventBus.RaiseWantedStateChanged(_wantedStars, _heatPoints, _isSpotted, _evasionTimer / evasionDurationSeconds);
    }

    private void ClearWantedLevel(bool grantEvasionBonus)
    {
        int clearedStars = _wantedStars;
        _wantedStars = 0;
        _heatPoints = 0f;
        _isSpotted = false;
        _evasionTimer = 0f;

        for (int i = 0; i < _policePool.Count; i++)
        {
            if (_policePool[i].Vehicle.gameObject.activeSelf)
            {
                _policePool[i].Vehicle.SetAIControl(0f, 0f, 0.8f, true, false);
                _policePool[i].Vehicle.gameObject.SetActive(false);
            }
        }

        if (grantEvasionBonus && clearedStars > 0)
        {
            AwardPlayerCash(1000 * clearedStars, "Pursuit Evaded");
        }
        GameEventBus.RaiseWantedStateChanged(0, 0f, false, 0f);
    }

    private void EnsurePolicePresenceForStars()
    {
        int desiredUnits = _wantedStars switch
        {
            1 => 1,
            2 => 2,
            3 => 3,
            4 => 5,
            5 => 6,
            _ => 0
        };

        int activeCount = 0;
        for (int i = 0; i < _policePool.Count; i++)
        {
            if (_policePool[i].Vehicle.gameObject.activeSelf && !_policePool[i].Vehicle.IsDestroyed) activeCount++;
        }
        if (activeCount >= desiredUnits) return;

        Vector3 playerPos = GetPlayerWorldPosition();
        for (int i = 0; i < _policePool.Count && activeCount < desiredUnits; i++)
        {
            PoliceUnit unit = _policePool[i];
            if (unit.Vehicle.gameObject.activeSelf) continue;
            if (unit.IsSwat && _wantedStars < 4) continue;

            Vector3 spawnPos = FindOptimalSpawnPosition(playerPos);
            Quaternion spawnRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(playerPos - spawnPos, Vector3.up).normalized, Vector3.up);
            unit.Vehicle.transform.SetPositionAndRotation(spawnPos, spawnRot);
            unit.Vehicle.RepairFull();
            unit.Vehicle.gameObject.SetActive(true);
            activeCount++;
        }
    }

    private void UpdatePolicePursuitAI()
    {
        if (_wantedStars <= 0) return;

        Vector3 targetPos = GetPlayerWorldPosition();
        Vector3 targetFwd = player.IsDriving && player.CurrentVehicle != null ? player.CurrentVehicle.transform.forward : player.transform.forward;
        Vector3 targetRight = Vector3.Cross(Vector3.up, targetFwd).normalized;

        for (int i = 0; i < _policePool.Count; i++)
        {
            PoliceUnit unit = _policePool[i];
            if (!unit.Vehicle.gameObject.activeSelf || unit.Vehicle.IsDestroyed) continue;

            Vector3 aimPoint = targetPos;
            if (_wantedStars >= 4 && unit.IsSwat) aimPoint = targetPos + targetFwd * 4.5f;
            else if (_wantedStars >= 2) aimPoint = targetPos - targetFwd * 2.2f + targetRight * unit.FlankOffset;

            Vector3 localTarget = unit.Vehicle.transform.InverseTransformPoint(aimPoint);
            float dist = localTarget.magnitude;
            float steer = Mathf.Clamp(localTarget.x / Mathf.Max(4f, dist * 0.55f), -1f, 1f);

            Vector3 sensorOrigin = unit.Vehicle.transform.position + Vector3.up * 0.8f;
            if (Physics.Raycast(sensorOrigin, unit.Vehicle.transform.forward + unit.Vehicle.transform.right * 0.35f, 8f, losObstacleMask))
                steer = -0.85f;
            else if (Physics.Raycast(sensorOrigin, unit.Vehicle.transform.forward - unit.Vehicle.transform.right * 0.35f, 8f, losObstacleMask))
                steer = 0.85f;

            if (unit.Vehicle.SpeedKmh < 3f && dist > 10f)
            {
                unit.StuckTimer += Time.deltaTime;
                if (unit.StuckTimer > 2.2f)
                {
                    unit.Vehicle.SetAIControl(-steer, 0f, 0.8f, false, true);
                    if (unit.StuckTimer > 3.6f) unit.StuckTimer = 0f;
                    continue;
                }
            }
            else
            {
                unit.StuckTimer = 0f;
            }

            float throttle = dist > 5f ? (_wantedStars >= 4 ? 1f : 0.88f) : 0.35f;
            float brake = (localTarget.z < 0f && dist > 7f) ? 0.6f : 0f;
            bool handbrake = Mathf.Abs(steer) > 0.82f && unit.Vehicle.SpeedKmh > 65f;
            unit.Vehicle.SetAIControl(steer, throttle, brake, handbrake, true);
        }
    }

    private void UpdateAmbientTraffic()
    {
        if (_roadWaypoints == null || _roadWaypoints.Length < 2) return;

        for (int i = 0; i < _trafficPool.Count; i++)
        {
            TrafficUnit car = _trafficPool[i];
            if (car.Root == null || !car.Root.gameObject.activeSelf) continue;

            Transform targetWp = _roadWaypoints[car.WaypointIndex];
            Vector3 toWp = targetWp.position - car.Root.position;
            toWp.y = 0f;

            if (toWp.sqrMagnitude < 18f)
            {
                car.WaypointIndex = (car.WaypointIndex + 1) % _roadWaypoints.Length;
                continue;
            }

            bool blocked = Physics.Raycast(car.Root.position + Vector3.up * 0.9f, car.Root.forward, 8.5f, (1 << 6) | (1 << 7));
            car.Speed = Mathf.MoveTowards(car.Speed, blocked ? 0f : trafficCruiseSpeed, 14f * Time.deltaTime);

            car.Root.rotation = Quaternion.Slerp(car.Root.rotation, Quaternion.LookRotation(toWp.normalized, Vector3.up), 4.5f * Time.deltaTime);
            car.Root.position += car.Root.forward * (car.Speed * Time.deltaTime);
        }
    }

    private void UpdateAmbientPedestrians()
    {
        if (_sidewalkWaypoints == null || _sidewalkWaypoints.Length < 2) return;
        Vector3 threatPos = GetPlayerWorldPosition();
        bool highPanic = _wantedStars > 0 || (player.IsDriving && player.CurrentVehicle != null && player.CurrentVehicle.SpeedKmh > 90f);

        for (int i = 0; i < _pedPool.Count; i++)
        {
            PedestrianUnit ped = _pedPool[i];
            if (ped.Root == null || !ped.Root.gameObject.activeSelf) continue;

            if (highPanic && (ped.Root.position - threatPos).sqrMagnitude < 18f * 18f)
            {
                ped.IsFleeing = true;
                ped.FleeTimer = 5f;
            }

            Vector3 moveDir;
            float speed;
            if (ped.IsFleeing)
            {
                ped.FleeTimer -= Time.deltaTime;
                if (ped.FleeTimer <= 0f) ped.IsFleeing = false;
                moveDir = Vector3.ProjectOnPlane(ped.Root.position - threatPos, Vector3.up).normalized;
                speed = pedWalkSpeed * 2.4f;
            }
            else
            {
                Transform wp = _sidewalkWaypoints[ped.WaypointIndex];
                Vector3 toWp = wp.position - ped.Root.position;
                toWp.y = 0f;
                if (toWp.sqrMagnitude < 2.25f) ped.WaypointIndex = (ped.WaypointIndex + 1) % _sidewalkWaypoints.Length;
                moveDir = toWp.normalized;
                speed = pedWalkSpeed;
            }

            if (moveDir.sqrMagnitude > 0.01f)
            {
                ped.Root.rotation = Quaternion.Slerp(ped.Root.rotation, Quaternion.LookRotation(moveDir, Vector3.up), 6f * Time.deltaTime);
                ped.Root.position += moveDir * (speed * Time.deltaTime);
            }
        }
    }

    private void UpdateEnvironmentCycle()
    {
        _timeOfDay24 = (_timeOfDay24 + (Time.deltaTime / Mathf.Max(1f, realSecondsPerGameHour))) % 24f;
        _weatherSwitchTimer -= Time.deltaTime;
        if (_weatherSwitchTimer <= 0f)
        {
            _isRaining = !_isRaining;
            _weatherSwitchTimer = 150f;
            GameEventBus.RaiseTimeOfDayChanged(_timeOfDay24, _isRaining);
        }

        bool isNight = _timeOfDay24 < 6.2f || _timeOfDay24 > 18.8f;
        if (sunMoonLight != null)
        {
            float sunAngle = ((_timeOfDay24 / 24f) * 360f) - 90f;
            sunMoonLight.transform.rotation = Quaternion.Euler(sunAngle, 145f, 0f);
            sunMoonLight.intensity = isNight ? 0.95f : 1.35f;
            sunMoonLight.color = isNight ? new Color(0.56f, 0.70f, 1.0f) : new Color(1f, 0.94f, 0.86f);
        }

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = _isRaining ? 0.0042f : (isNight ? 0.0032f : 0.0016f);
        RenderSettings.fogColor = isNight ? new Color(0.06f, 0.08f, 0.18f) : new Color(0.55f, 0.62f, 0.72f);

        if (wetAsphaltMaterial != null && wetAsphaltMaterial.HasProperty(SmoothnessId))
        {
            float targetGloss = _isRaining ? 0.92f : 0.35f;
            wetAsphaltMaterial.SetFloat(SmoothnessId, Mathf.MoveTowards(wetAsphaltMaterial.GetFloat(SmoothnessId), targetGloss, 0.2f * Time.deltaTime));
        }

        if (cityNeonLights != null)
        {
            for (int i = 0; i < cityNeonLights.Length; i++)
            {
                if (cityNeonLights[i] != null) cityNeonLights[i].enabled = isNight || _isRaining;
            }
        }
    }

    private Vector3 FindOptimalSpawnPosition(Vector3 playerPos)
    {
        if (_policeSpawnPoints != null && _policeSpawnPoints.Length > 0)
        {
            Transform best = _policeSpawnPoints[0];
            float bestScore = float.MaxValue;
            for (int i = 0; i < _policeSpawnPoints.Length; i++)
            {
                if (_policeSpawnPoints[i] == null) continue;
                float d = Vector3.Distance(playerPos, _policeSpawnPoints[i].position);
                if (d > 42f && d < bestScore)
                {
                    bestScore = d;
                    best = _policeSpawnPoints[i];
                }
            }
            if (best != null) return best.position;
        }
        Vector2 dir = Random.insideUnitCircle.normalized;
        return playerPos + new Vector3(dir.x, 0f, dir.y) * 58f;
    }

    private Vector3 GetPlayerWorldPosition()
    {
        return (player.IsDriving && player.CurrentVehicle != null)
            ? player.CurrentVehicle.transform.position
            : player.transform.position;
    }

    private int CalculateStarsFromHeat(float heat)
    {
        for (int s = 5; s >= 1; s--)
        {
            if (heat >= StarHeatThresholds[s]) return s;
        }
        return 0;
    }

    public static void AwardPlayerCash(int delta, string reason)
    {
        if (_instance == null) return;
        _instance._playerCash = Mathf.Max(0, _instance._playerCash + delta);
        GameEventBus.RaiseCashChanged(_instance._playerCash, delta, reason);
    }
}
