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
    [SerializeField] private float startHour24 = 14.5f;
    [SerializeField] private float realSecondsPerGameHour = 240f;
    [SerializeField] private bool startWithRain = false;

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
        public ArcadeSimVehicleController Controller;
        public int WaypointIndex;
        public float Speed;
        public bool ReleasedByHijack;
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
        if (_roadWaypoints != null && _roadWaypoints.Length > 1 && trafficCars.Count > 0)
        {
            for (int i = 0; i < trafficCars.Count; i++)
            {
                float progress = ((float)i / trafficCars.Count) * _roadWaypoints.Length;
                int seg = Mathf.FloorToInt(progress) % _roadWaypoints.Length;
                int nextSeg = (seg + 1) % _roadWaypoints.Length;
                float frac = progress - Mathf.Floor(progress);

                Vector3 startPos = Vector3.Lerp(_roadWaypoints[seg].position, _roadWaypoints[nextSeg].position, frac);
                startPos.y = 0.04f;
                Vector3 dir = Vector3.ProjectOnPlane(_roadWaypoints[nextSeg].position - _roadWaypoints[seg].position, Vector3.up).normalized;

                trafficCars[i].position = startPos;
                if (dir.sqrMagnitude > 0.01f) trafficCars[i].rotation = Quaternion.LookRotation(dir, Vector3.up);

                _trafficPool.Add(new TrafficUnit
                {
                    Root = trafficCars[i],
                    Controller = trafficCars[i].GetComponent<ArcadeSimVehicleController>(),
                    WaypointIndex = nextSeg,
                    Speed = trafficCruiseSpeed
                });
            }
        }

        _pedPool.Clear();
        if (_sidewalkWaypoints != null && _sidewalkWaypoints.Length > 1 && pedestrians.Count > 0)
        {
            for (int i = 0; i < pedestrians.Count; i++)
            {
                float progress = ((float)i / pedestrians.Count) * _sidewalkWaypoints.Length;
                int seg = Mathf.FloorToInt(progress) % _sidewalkWaypoints.Length;
                int nextSeg = (seg + 1) % _sidewalkWaypoints.Length;
                float frac = progress - Mathf.Floor(progress);

                Vector3 startPos = Vector3.Lerp(_sidewalkWaypoints[seg].position, _sidewalkWaypoints[nextSeg].position, frac);
                startPos.y = 0.0f;
                pedestrians[i].position = startPos;

                _pedPool.Add(new PedestrianUnit
                {
                    Root = pedestrians[i],
                    WaypointIndex = nextSeg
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
            spawnPos.y = 0.65f;
            unit.Vehicle.transform.SetPositionAndRotation(spawnPos, spawnRot);
            unit.Vehicle.ResetPhysicsState();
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
            if (car.Root == null || !car.Root.gameObject.activeSelf || car.ReleasedByHijack) continue;

            if (car.Controller != null && (car.Controller.IsOccupied || car.Controller.IsDestroyed))
            {
                car.ReleasedByHijack = true;
                continue;
            }

            Transform targetWp = _roadWaypoints[car.WaypointIndex];
            Vector3 toWp = targetWp.position - car.Root.position;
            toWp.y = 0f;

            if (toWp.sqrMagnitude < 18f)
            {
                car.WaypointIndex = (car.WaypointIndex + 1) % _roadWaypoints.Length;
                continue;
            }

            Vector3 sensorStart = car.Root.position + car.Root.forward * 2.5f + Vector3.up * 0.9f;
            bool blocked = Physics.Raycast(sensorStart, car.Root.forward, 8.5f, (1 << 6) | (1 << 7));
            car.Speed = Mathf.MoveTowards(car.Speed, blocked ? 0f : trafficCruiseSpeed, 14f * Time.deltaTime);

            car.Root.rotation = Quaternion.Slerp(car.Root.rotation, Quaternion.LookRotation(toWp.normalized, Vector3.up), 4.5f * Time.deltaTime);
            Vector3 nextPos = car.Root.position + car.Root.forward * (car.Speed * Time.deltaTime);
            nextPos.y = 0.04f;
            car.Root.position = nextPos;
            car.Controller?.SpinKinematicWheels(car.Speed, Time.deltaTime);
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
                // Avoid walking straight into buildings
                if (Physics.Raycast(ped.Root.position + Vector3.up * 0.9f, moveDir, 1.5f, losObstacleMask, QueryTriggerInteraction.Ignore))
                {
                    moveDir = Quaternion.Euler(0f, 90f, 0f) * moveDir;
                }
                ped.Root.rotation = Quaternion.Slerp(ped.Root.rotation, Quaternion.LookRotation(moveDir, Vector3.up), 6f * Time.deltaTime);
                Vector3 nextPos = ped.Root.position + moveDir * (speed * Time.deltaTime);
                nextPos.x = Mathf.Clamp(nextPos.x, -160f, 160f);
                nextPos.z = Mathf.Clamp(nextPos.z, -160f, 160f);
                nextPos.y = 0f;
                ped.Root.position = nextPos;
            }
        }
    }

    private void UpdateEnvironmentCycle()
    {
        _timeOfDay24 = (_timeOfDay24 + (Time.deltaTime / Mathf.Max(1f, realSecondsPerGameHour))) % 24f;
        _weatherSwitchTimer -= Time.deltaTime;
        if (_weatherSwitchTimer <= 0f)
        {
            _isRaining = false;
            _weatherSwitchTimer = 300f;
        }

        bool isDay = _timeOfDay24 >= 6.0f && _timeOfDay24 <= 19.0f;
        if (sunMoonLight != null)
        {
            if (isDay)
            {
                // Sun smoothly arcs 18 -> 64 -> 18 degrees ABOVE horizon (never underground!)
                float dayT = Mathf.InverseLerp(6.0f, 19.0f, _timeOfDay24);
                float elevation = 18f + Mathf.Sin(dayT * Mathf.PI) * 46f;
                float azimuth = Mathf.Lerp(75f, 255f, dayT);
                sunMoonLight.transform.rotation = Quaternion.Euler(elevation, azimuth, 0f);
                sunMoonLight.intensity = Mathf.Lerp(1.45f, 2.15f, Mathf.Sin(dayT * Mathf.PI));
                sunMoonLight.color = Color.Lerp(new Color(1f, 0.82f, 0.62f), new Color(1f, 0.97f, 0.90f), Mathf.Sin(dayT * Mathf.PI));
            }
            else
            {
                // Crisp GTA moonlight always shining downward from 34 degrees above horizon
                sunMoonLight.transform.rotation = Quaternion.Euler(34f, 145f, 0f);
                sunMoonLight.intensity = 1.05f;
                sunMoonLight.color = new Color(0.72f, 0.82f, 1f);
            }
        }

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = isDay ? 0.0014f : 0.0024f;
        RenderSettings.fogColor = isDay ? new Color(0.74f, 0.85f, 0.96f) : new Color(0.14f, 0.18f, 0.28f);

        if (wetAsphaltMaterial != null && wetAsphaltMaterial.HasProperty(SmoothnessId))
        {
            wetAsphaltMaterial.SetFloat(SmoothnessId, 0.34f);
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

    public static float CurrentHour24 => _instance != null ? _instance._timeOfDay24 : 14.5f;
    public static bool IsPursuitActive => _instance != null && _instance._wantedStars > 0;

    public static float GetNearestSafehouseDistanceMeters(Vector3 fromPos)
    {
        if (_instance == null || _instance._safehouseLocations == null || _instance._safehouseLocations.Length == 0)
            return -1f;

        float best = float.MaxValue;
        for (int i = 0; i < _instance._safehouseLocations.Length; i++)
        {
            Transform sh = _instance._safehouseLocations[i];
            if (sh == null) continue;
            float d = Vector3.Distance(fromPos, sh.position);
            if (d < best) best = d;
        }
        return best < float.MaxValue ? best : -1f;
    }

    public static void AwardPlayerCash(int delta, string reason)
    {
        if (_instance == null) return;
        _instance._playerCash = Mathf.Max(0, _instance._playerCash + delta);
        GameEventBus.RaiseCashChanged(_instance._playerCash, delta, reason);
    }
}
