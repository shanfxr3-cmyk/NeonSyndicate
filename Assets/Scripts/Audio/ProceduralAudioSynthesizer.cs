using System;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class ProceduralAudioSynthesizer : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float engineVolume = 0.24f;
    [SerializeField, Range(0f, 1f)] private float tireScreechVolume = 0.20f;
    [SerializeField, Range(0f, 1f)] private float sirenVolume = 0.14f;
    [SerializeField, Range(0f, 1f)] private float hornVolume = 0.18f;
    [SerializeField, Range(0f, 1f)] private float impactSfxVolume = 0.72f;

    private AudioSource _streamSource;
    private AudioSource _oneShotSource;
    private AudioClip _impactClip;
    private AudioClip _explosionClip;

    private int _sampleRate = 48000;
    private bool _engineRunning;
    private float _targetRpmNorm;
    private float _targetThrottle;
    private float _targetSlip;
    private bool _sirenActive;
    private bool _pursuitSirenActive;
    private bool _hornActive;

    private double _enginePhase;
    private double _harmonicPhase;
    private double _sirenPhase;
    private double _sirenLfoPhase;
    private double _hornPhaseA;
    private double _hornPhaseB;
    private double _screechPhase;
    private float _smoothedRpm;
    private float _smoothedSlip;
    private float _lpNoiseState;
    private uint _rngState = 0x9E3779B9u;

    private void Awake()
    {
        _sampleRate = AudioSettings.outputSampleRate;
        if (_sampleRate <= 0) _sampleRate = 48000;

        AudioSource[] sources = GetComponents<AudioSource>();
        _streamSource = sources[0];
        _oneShotSource = sources.Length > 1 ? sources[1] : gameObject.AddComponent<AudioSource>();

        _streamSource.loop = true;
        _streamSource.playOnAwake = false;
        _streamSource.spatialBlend = 0f;
        _oneShotSource.spatialBlend = 0f;

        AudioClip carrier = AudioClip.Create("ProceduralCarrier", _sampleRate, 1, _sampleRate, false);
        _streamSource.clip = carrier;
        _streamSource.Play();

        _impactClip = SynthesizeImpactClip(0.32f, false);
        _explosionClip = SynthesizeImpactClip(1.25f, true);
    }

    private void Update()
    {
        _pursuitSirenActive = WantedAndPoliceAI.IsPursuitActive;
        _hornActive = _engineRunning && InputRouter.Instance != null && InputRouter.Instance.HornHeld;
    }

    private void OnEnable()
    {
        GameEventBus.OnVehicleEntered += HandleVehicleEntered;
        GameEventBus.OnVehicleExited += HandleVehicleExited;
        GameEventBus.OnVehicleTelemetryUpdated += HandleTelemetry;
        GameEventBus.OnImpactAudio += HandleImpactAudio;
    }

    private void OnDisable()
    {
        GameEventBus.OnVehicleEntered -= HandleVehicleEntered;
        GameEventBus.OnVehicleExited -= HandleVehicleExited;
        GameEventBus.OnVehicleTelemetryUpdated -= HandleTelemetry;
        GameEventBus.OnImpactAudio -= HandleImpactAudio;
    }

    private void HandleVehicleEntered(ArcadeSimVehicleController vehicle) => _engineRunning = true;

    private void HandleVehicleExited(ArcadeSimVehicleController vehicle)
    {
        _engineRunning = false;
        _targetSlip = 0f;
        _sirenActive = false;
        _hornActive = false;
    }

    private void HandleTelemetry(VehicleTelemetry telemetry)
    {
        _targetRpmNorm = telemetry.RpmNormalized;
        _targetThrottle = telemetry.Throttle;
        _targetSlip = telemetry.DriftSlip;
        _sirenActive = telemetry.SirenActive;
    }

    private void HandleImpactAudio(float intensity, bool isExplosion)
    {
        if (_oneShotSource == null) return;
        AudioClip clip = isExplosion ? _explosionClip : _impactClip;
        if (clip == null) return;
        _oneShotSource.pitch = isExplosion ? 0.85f : UnityEngine.Random.Range(0.88f, 1.15f);
        _oneShotSource.PlayOneShot(clip, Mathf.Clamp01(intensity) * impactSfxVolume);
    }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        int sr = _sampleRate > 0 ? _sampleRate : 48000;
        double invSr = 1.0 / sr;
        double twoPi = 2.0 * Math.PI;

        for (int i = 0; i < data.Length; i += channels)
        {
            _smoothedRpm += (_targetRpmNorm - _smoothedRpm) * 0.0008f;
            _smoothedSlip += (_targetSlip - _smoothedSlip) * 0.0015f;
            float sample = 0f;

            if (_engineRunning)
            {
                double baseFreq = 52.0 + (_smoothedRpm * 168.0);
                _enginePhase += baseFreq * invSr;
                if (_enginePhase >= 1.0) _enginePhase -= 1.0;

                _harmonicPhase += (baseFreq * 2.02) * invSr;
                if (_harmonicPhase >= 1.0) _harmonicPhase -= 1.0;

                double rawEngine = Math.Sin(_enginePhase * twoPi)
                                 + Math.Sin(_harmonicPhase * twoPi) * 0.55
                                 + (2.0 * _enginePhase - 1.0) * (0.25 + 0.35 * _targetThrottle);
                float rawF = (float)rawEngine;
                float softClipped = rawF / (1f + Math.Abs(rawF));
                sample += softClipped * engineVolume * (0.65f + 0.35f * _targetThrottle);
            }

            if (_smoothedSlip > 0.32f)
            {
                float slipGain = Math.Min(1f, (_smoothedSlip - 0.32f) * 1.6f);
                float white = NextWhiteNoise();
                _lpNoiseState += 0.22f * (white - _lpNoiseState);

                _screechPhase += (780.0 + _smoothedSlip * 340.0) * invSr;
                if (_screechPhase >= 1.0) _screechPhase -= 1.0;

                float squeal = (float)Math.Sin(_screechPhase * twoPi) * 0.55f + (white - _lpNoiseState) * 0.45f;
                sample += squeal * slipGain * tireScreechVolume;
            }

            if (_sirenActive || _pursuitSirenActive)
            {
                _sirenLfoPhase += 0.72 * invSr;
                if (_sirenLfoPhase >= 1.0) _sirenLfoPhase -= 1.0;

                double sweep = 0.5 + 0.5 * Math.Sin(_sirenLfoPhase * twoPi);
                _sirenPhase += (640.0 + sweep * 520.0) * invSr;
                if (_sirenPhase >= 1.0) _sirenPhase -= 1.0;

                float gain = _sirenActive ? sirenVolume : (sirenVolume * 0.55f);
                sample += (float)(Math.Sin(_sirenPhase * twoPi) * 0.75 + Math.Sin(_sirenPhase * twoPi * 3.0) * 0.25) * gain;
            }

            if (_hornActive)
            {
                _hornPhaseA += 420.0 * invSr;
                if (_hornPhaseA >= 1.0) _hornPhaseA -= 1.0;
                _hornPhaseB += 525.0 * invSr;
                if (_hornPhaseB >= 1.0) _hornPhaseB -= 1.0;
                sample += (float)(Math.Sin(_hornPhaseA * twoPi) * 0.5 + Math.Sin(_hornPhaseB * twoPi) * 0.5) * hornVolume;
            }

            if (sample > 0.95f) sample = 0.95f;
            else if (sample < -0.95f) sample = -0.95f;

            for (int ch = 0; ch < channels; ch++) data[i + ch] = sample;
        }
    }

    private float NextWhiteNoise()
    {
        _rngState ^= _rngState << 13;
        _rngState ^= _rngState >> 17;
        _rngState ^= _rngState << 5;
        return ((_rngState & 0xFFFFu) / 32768f) - 1f;
    }

    private AudioClip SynthesizeImpactClip(float durationSeconds, bool isExplosion)
    {
        int sampleCount = Mathf.Max(256, Mathf.RoundToInt(durationSeconds * _sampleRate));
        float[] buffer = new float[sampleCount];
        System.Random rng = new System.Random(isExplosion ? 9001 : 404);

        float lp = 0f;
        double phase = 0.0;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleCount;
            float env = Mathf.Pow(1f - t, isExplosion ? 2.1f : 3.4f);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);

            lp += (isExplosion ? Mathf.Lerp(0.16f, 0.02f, t) : Mathf.Lerp(0.45f, 0.08f, t)) * (noise - lp);
            phase += (isExplosion ? (95.0 * (1.0 - t * 0.75)) : (180.0 * (1.0 - t * 0.65))) / _sampleRate;
            float subThump = Mathf.Sin((float)(phase * 2.0 * Math.PI)) * (isExplosion ? 0.7f : 0.45f);
            buffer[i] = Mathf.Clamp((lp * 1.4f + subThump) * env, -0.98f, 0.98f);
        }

        AudioClip clip = AudioClip.Create(isExplosion ? "ProcExplosion" : "ProcImpact", sampleCount, 1, _sampleRate, false);
        clip.SetData(buffer, 0);
        return clip;
    }
}
