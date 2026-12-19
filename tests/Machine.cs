using System;
using UnityEngine;

namespace Il2Cpp
{
    // Emulates the installed scene with a repeatable low-frequency disturbance.
    // Only the actual mod drives the dials. Score samples use the post-step readings.
    public sealed class EspressoBrewingController
    {
        public enum BrewState { Idle, Ready, Brewing, Complete }
        public BrewState CurrentState = BrewState.Ready;
        public GameObject gameObject = new();
        public bool isActiveAndEnabled = true;
        public ItemSlot cupSlot = new(), groundsSlot = new();
        public EspressoCup _loadedCup = new();
        public CoffeeGroundsCan _loadedCan = new();
        public LookAtTarget brewButton = new();
        public DialInteractable temperatureDial = new(110), pressureDial = new(15);
        public float tempInputScale = 20, pressureInputScale = 18, tempMax = 120, pressureMax = 15;
        public float tempDecayRateCold = 12, tempDecayRateWarmed = 9, thermalWarmupDuration = 10;
        public float pressureDecayRate = 2, tempToPressureCoupling = .05f, pressureToTempCoupling = .02f;
        public float tempDialMaxOutput = 110, pressureDialMaxOutput = 15;
        public float idealPressure = 9, idealTemperature = 93, idealBrewSeconds = 12.5f, timingWindowSeconds = 4;
        public float tempNoiseMagnitude = 5f, pressureNoiseMagnitude = .7f, noiseScrollSpeed = .07f;
        public float simTemperature, simPressure, _simRunningTime, BrewElapsedSeconds;
        public int Samples;
        public double AbsT, AbsP;
        public float PeakT, PeakP, Preheat;
        public float NoiseScale = 1;
        private readonly float[] phases = new float[6];
        private double sumT, sumP;

        public EspressoBrewingController(int seed, bool hot)
        {
            var random = new Random(seed);
            for (int i = 0; i < phases.Length; i++) phases[i] = random.NextSingle() * (2 * MathF.PI);
            if (hot) { _simRunningTime = 25; simTemperature = 78; simPressure = 5; }
            brewButton.Click = ToggleBrew;
        }

        private void ToggleBrew()
        {
            if (CurrentState == BrewState.Ready && cupSlot.HasItem && groundsSlot.HasItem)
            {
                CurrentState = BrewState.Brewing;
                Preheat = Time.time;
                return;
            }
            if (CurrentState != BrewState.Brewing) return;
            CurrentState = BrewState.Complete;
            if (Samples == 0 || !cupSlot.HasItem || !groundsSlot.HasItem) return;
            var cup = _loadedCup;
            cup.TemperatureScore = (float)(sumT / Samples);
            cup.PressureScore = (float)(sumP / Samples);
            cup.TimingScore = 100 * (1 - Math.Clamp(MathF.Abs(BrewElapsedSeconds - idealBrewSeconds) / timingWindowSeconds, 0f, 1f));
            float raw = .375f * (cup.TemperatureScore + cup.PressureScore) + .25f * cup.TimingScore;
            cup.Quality = MathF.Round(raw * _loadedCan.baseQuality * 100f, MidpointRounding.ToEven) / 100f;
            cup.IsInitialised = true;
        }

        private float Noise(int i)
        {
            float phase = _simRunningTime * noiseScrollSpeed * 2 * MathF.PI;
            return NoiseScale * (.5f * MathF.Sin(phase + phases[i]) + .3f * MathF.Sin(phase * .53f + phases[i+1])
                + .2f * MathF.Sin(phase * 1.7f + phases[i+2]));
        }

        public void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0 || (CurrentState != BrewState.Ready && CurrentState != BrewState.Brewing)) return;
            _simRunningTime += dt;
            float u = Math.Clamp(temperatureDial.accumulatedValue / tempDialMaxOutput, 0, 1);
            float v = Math.Clamp(pressureDial.accumulatedValue / pressureDialMaxOutput, 0, 1);
            float decay = tempDecayRateCold + (tempDecayRateWarmed - tempDecayRateCold) * Math.Min(_simRunningTime / thermalWarmupDuration, 1f);
            simTemperature = Math.Clamp(simTemperature + dt * ((u + pressureToTempCoupling * v) * tempInputScale
                               - (simTemperature > 0 ? decay : 0) + tempNoiseMagnitude * Noise(0)), 0, tempMax);
            simPressure = Math.Clamp(simPressure + dt * ((v + tempToPressureCoupling * u) * pressureInputScale
                            - (simPressure > 0 ? pressureDecayRate : 0) + pressureNoiseMagnitude * Noise(3)), 0, pressureMax);
            if (!float.IsFinite(simTemperature) || !float.IsFinite(simPressure)) throw new Exception("non-finite machine state");
            if (CurrentState != BrewState.Brewing) return;
            BrewElapsedSeconds += dt;
            Samples++;
            float t = MathF.Abs(simTemperature - idealTemperature), p = MathF.Abs(simPressure - idealPressure);
            AbsT += t; AbsP += p;
            PeakT = MathF.Max(PeakT, t); PeakP = MathF.Max(PeakP, p);
            sumT += 100 * Math.Max(0f, 1f - t / idealTemperature);
            sumP += 100 * Math.Max(0f, 1f - p / idealPressure);
        }
    }
}
