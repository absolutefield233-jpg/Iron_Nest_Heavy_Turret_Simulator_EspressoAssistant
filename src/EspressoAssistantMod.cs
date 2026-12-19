using System;
using Il2Cpp;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;
using State = Il2Cpp.EspressoBrewingController.BrewState;

[assembly: MelonInfo(typeof(EspressoAssistant.EspressoAssistantMod), "Espresso Assistant", "1.2.0", "4Dfish")]
[assembly: MelonGame("Iron Nest", "Iron Nest Heavy Turret Simulator")]

namespace EspressoAssistant
{
    public sealed class EspressoAssistantMod : MelonMod
    {
        private const float TempBand = 0.060f, PressureBand = 0.009f;
        private const float HoldSeconds = 0.25f, Timeout = 25f;

        // Everything below belongs to just one machine and one press of F10.
        private sealed class Shot
        {
            public EspressoBrewingController Machine;
            public DialInteractable Heat, Pump;
            public float HeatCentre, PumpCentre;
            public string Coffee;
            public float Ceiling;
            public readonly BrewControl Control = new BrewControl();
            public bool Brewing, BeforeMachine, Paused;
            public float WarmTime, Stable, Idle, LastSimTime, Elapsed, Frame;
            public float TempSum, PressureSum, TempMax, PressureMax;
            public int Samples;
        }

        private Shot _shot;
        private string _notice, _lastCup;
        private float _noticeSeconds;
        private int _cups;

        public override void OnInitializeMelon()
        {
            LoggerInstance.Msg("Espresso Assistant v1.2.0 loaded. Load a cup and grounds, then press F10.");
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            Release();
            _noticeSeconds = 0;
        }

        public override void OnDeinitializeMelon() => Release();

        public override void OnUpdate()
        {
            try
            {
                Shot s = _shot;
                if (s == null)
                {
                    if (_noticeSeconds > 0) _noticeSeconds -= Time.unscaledDeltaTime;
                    var keyboard = Keyboard.current;
                    if (keyboard != null && keyboard[Key.F10].wasPressedThisFrame &&
                        Application.isFocused && Time.deltaTime > 0)
                        Begin();
                    return;
                }

                // If MelonLoader runs before the machine, deltaTime is the exact
                // upcoming step. Use the closer of the two legal click times.
                if (!s.Brewing || s.Machine == null) return;
                var m = s.Machine;
                float dt = Time.deltaTime;
                if (!(dt > 0) || !float.IsFinite(dt) || m.CurrentState != State.Brewing) return;
                float elapsed = m.BrewElapsedSeconds;
                s.BeforeMachine = elapsed == s.Elapsed && m._simRunningTime == s.LastSimTime;
                if (s.BeforeMachine && elapsed + 0.5f * dt >= m.idealBrewSeconds &&
                    m.idealBrewSeconds > 0 && m.isActiveAndEnabled && Supplied(m))
                    Stop(s);
            }
            catch (Exception e) { Fail("咖啡机操作中断", e); }
        }

        private void Begin()
        {
            EspressoBrewingController m = null;
            foreach (var candidate in Resources.FindObjectsOfTypeAll<EspressoBrewingController>())
            {
                if (candidate == null || !candidate.isActiveAndEnabled || candidate.gameObject == null) continue;
                var obj = candidate.gameObject;
                if (!obj.activeInHierarchy || !obj.scene.IsValid() || !obj.scene.isLoaded) continue;
                m = candidate;
                if (m.CurrentState == State.Ready && Supplied(m)) break;
            }
            if (m == null) { Fail("当前场景没有可用的咖啡机"); return; }
            if (!Supplied(m)) { Fail("请先放好空杯和咖啡粉罐"); return; }
            if (m.CurrentState != State.Ready) { Fail("等咖啡机就绪后再按 F10"); return; }
            var heat = m.temperatureDial;
            var pump = m.pressureDial;
            if (!ValidDial(heat) || !ValidDial(pump) || m.brewButton == null || !ValidSettings(m))
            {
                Fail("请检查咖啡机旋钮、把手和目标值");
                return;
            }

            var can = m._loadedCan;
            if (can == null || m._loadedCup == null || !m._loadedCup.IsEmpty)
            {
                Fail("请检查咖啡粉罐，并放入空杯");
                return;
            }
            _noticeSeconds = 0;
            _shot = new Shot {
                Coffee = can.coffeeLabel,
                Ceiling = 100f * can.baseQuality,
                Machine = m, Heat = heat, Pump = pump,
                HeatCentre = heat.clampCenterValue, PumpCentre = pump.clampCenterValue,
                LastSimTime = m._simRunningTime
            };
        }

        // Take exactly one observation after the machine has integrated each frame.
        public override void OnLateUpdate()
        {
            if (_shot == null) return;
            try { Tick(_shot); }
            catch (Exception e) { Fail("咖啡机读数异常，已停止辅助", e); }
        }

        private void Tick(Shot s)
        {
            var m = s.Machine;
            if (m == null || !m.isActiveAndEnabled || s.Heat == null || s.Pump == null)
            {
                Fail("咖啡机已停用");
                return;
            }
            float dt = Time.deltaTime;
            if (dt <= 0)
            {
                s.Paused = true;
                return;
            }
            State state = m.CurrentState;
            if (s.Brewing && state != State.Brewing)
            {
                if (state == State.Complete) Finish(s);
                else Fail("冲煮已中断，请重新放好杯子和咖啡粉罐");
                return;
            }
            if (state == State.Brewing) s.Brewing = true;
            if (!Supplied(m) || (state != State.Ready && state != State.Brewing))
            {
                if (s.Brewing) Click(m, State.Brewing);
                Fail("杯子或咖啡粉罐已移走，已停止辅助");
                return;
            }

            float simTime = m._simRunningTime;
            float t = m.simTemperature, p = m.simPressure;
            float te = m.idealTemperature - t, pe = m.idealPressure - p;
            if (!float.IsFinite(te) || !float.IsFinite(pe) || !float.IsFinite(simTime) ||
                !float.IsFinite(dt) || !float.IsFinite(m.BrewElapsedSeconds))
            {
                Fail("咖啡机读数无效，已停止辅助");
                return;
            }
            if (simTime == s.LastSimTime)
            {
                if (Application.isFocused && (s.Idle += dt) > 3f) Fail("咖啡机连续三秒没有响应");
                return;
            }
            s.Idle = 0;
            s.LastSimTime = simTime;
            if (s.Paused)
            {
                s.Control.Resume();
                s.Paused = false;
                s.Stable = 0;
            }

            float warm = Math.Clamp(simTime / Math.Max(m.thermalWarmupDuration, 0.001f), 0f, 1f);
            float loss = m.tempDecayRateCold + (m.tempDecayRateWarmed - m.tempDecayRateCold) * warm;
            var cmd = s.Control.Step(te, pe, loss, m.pressureDecayRate, m.tempInputScale,
                m.pressureInputScale, m.pressureToTempCoupling, m.tempToPressureCoupling, dt);
            SetDial(s.Heat, cmd.heat * m.tempDialMaxOutput);
            SetDial(s.Pump, cmd.pump * m.pressureDialMaxOutput);

            float at = Math.Abs(te), ap = Math.Abs(pe);
            if (!s.Brewing)
            {
                // Keep tracking if an unfocused game is still simulating, but
                // never begin a new extraction in the background.
                if (!Application.isFocused) { s.Stable = 0; return; }
                s.WarmTime += dt;
                if (s.WarmTime >= Timeout)
                {
                    Fail($"预热超时，温度 {t:F2}°C，压力 {p:F3} bar");
                    return;
                }
                s.Stable = at <= TempBand && ap <= PressureBand ? s.Stable + Math.Min(dt, 0.08f) : 0;
                if (s.Stable < HoldSeconds) return;
                if (!Click(m, State.Ready) || m.CurrentState != State.Brewing)
                {
                    Fail("冲煮把手没有响应，请检查后再按 F10");
                    return;
                }
                // The same plant runs through the handle click. Carry across
                // the bias already learned from the warm machine.
                s.Brewing = true;
                s.Elapsed = m.BrewElapsedSeconds;
                return;
            }

            s.TempSum += at;
            s.PressureSum += ap;
            s.TempMax = Math.Max(s.TempMax, at);
            s.PressureMax = Math.Max(s.PressureMax, ap);
            s.Samples++;

            // If Update ran after the machine, estimate the next tick instead.
            // A single long frame must not bias the stop for the next few ticks.
            float elapsed = m.BrewElapsedSeconds;
            float step = elapsed - s.Elapsed;
            if (step > 0 && step <= 0.5f)
                s.Frame = s.Frame == 0 ? step : 0.8f * s.Frame + 0.2f * Math.Min(step, 1.5f * s.Frame);
            s.Elapsed = elapsed;
            float lead = s.BeforeMachine ? 0 : 0.5f * s.Frame;
            if (elapsed + lead >= m.idealBrewSeconds) Stop(s);
        }

        private static bool Supplied(EspressoBrewingController m) =>
            m.cupSlot != null && m.cupSlot.HasItem && m.groundsSlot != null && m.groundsSlot.HasItem;

        private static bool Positive(float x) => float.IsFinite(x) && x > 0;

        private static bool ValidSettings(EspressoBrewingController m) =>
            Positive(m.idealTemperature) && m.idealTemperature <= m.tempMax &&
            Positive(m.idealPressure) && m.idealPressure <= m.pressureMax && Positive(m.idealBrewSeconds) &&
            Positive(m.tempInputScale) && Positive(m.pressureInputScale) &&
            Positive(m.tempDialMaxOutput) && Positive(m.pressureDialMaxOutput) &&
            float.IsFinite(m.thermalWarmupDuration) && float.IsFinite(m.tempDecayRateCold) &&
            float.IsFinite(m.tempDecayRateWarmed) && float.IsFinite(m.pressureDecayRate) &&
            Math.Abs(m.pressureToTempCoupling * m.tempToPressureCoupling) < 0.999f;

        private static bool ValidDial(DialInteractable d) => d != null &&
            Positive(d.maxOutputValue - d.minOutputValue) && float.IsFinite(d.clampCenterValue) &&
            float.IsFinite(d.maxRotationAngle - d.minRotationAngle);

        private static void SetDial(DialInteractable d, float output)
        {
            float min = d.minOutputValue, max = d.maxOutputValue;
            if (!float.IsFinite(output)) throw new InvalidOperationException("Invalid dial input.");
            output = Math.Clamp(output, min, max);
            float rotation = d.minRotationAngle + (output - min) / (max - min) *
                (d.maxRotationAngle - d.minRotationAngle);
            if (!float.IsFinite(output) || !float.IsFinite(rotation))
                throw new InvalidOperationException("Invalid dial command.");
            d.accumulatedValue = output;
            d.currentRotationAngle = rotation;
            d.clampCenterValue = output;
        }

        // The switch can be out of sync with the lever animation. Only retry
        // while the same machine state is still asking for the same action.
        private static bool Click(EspressoBrewingController m, State from)
        {
            var handle = m.brewButton;
            if (handle == null || !handle.isActive || m.CurrentState != from) return false;
            bool hovered = handle._isHovered;
            try
            {
                var target = handle.interactable;
                if (target == null) return false;
                if (!hovered) handle.UpdateHover(true, true);
                for (int i = 0; i < 3 && handle.isActive; i++)
                {
                    if (from == State.Ready && !Supplied(m)) return false;
                    handle.HandleClickDownFromManager(target);
                    handle.HandleClickUpFromManager(target);
                    if (m.CurrentState != from) return true;
                }
                return false;
            }
            finally
            {
                if (!hovered && handle != null && handle._isHovered) handle.UpdateHover(false, false);
            }
        }

        private void Stop(Shot s)
        {
            if (!Click(s.Machine, State.Brewing))
            {
                Fail("停冲失败");
                return;
            }
            Finish(s);
        }

        private void Finish(Shot s)
        {
            var m = s.Machine;
            var cup = m._loadedCup;
            if (cup == null || !cup.IsInitialised)
            {
                Fail("冲煮结束，未读到杯子评分");
                return;
            }
            float quality = cup.Quality, temp = cup.TemperatureScore;
            float pressure = cup.PressureScore, timing = cup.TimingScore;
            _cups++;
            _lastCup = $"{quality:F2} / {s.Ceiling:0.##}    温 {temp:F2}   压 {pressure:F2}   时 {timing:F2}";
            _notice = _lastCup;
            _noticeSeconds = 6f;
            int n = Math.Max(1, s.Samples);
            LoggerInstance.Msg($"[ESPRESSO] Cup read: quality {quality:F2}  (temperature {temp:F2}, " +
                $"pressure {pressure:F2}, timing {timing:F2})  target={m.idealTemperature:F2}C/{m.idealPressure:F3}bar/" +
                $"{m.idealBrewSeconds:F3}s warm={s.WarmTime:F2}s elapsed={s.Elapsed:F4}s samples={s.Samples} " +
                $"MAE={s.TempSum/n:F5}C/{s.PressureSum/n:F6}bar max={s.TempMax:F4}C/{s.PressureMax:F5}bar " +
                $"coffee={s.Coffee} ceiling={s.Ceiling:F2}");
            Release();
        }

        private void Fail(string message, Exception error = null)
        {
            if (_shot?.Brewing == true && _shot.Machine != null)
            {
                try
                {
                    if (_shot.Machine.CurrentState == State.Brewing) message += "，请手动抬起把手";
                }
                catch (Exception) { message += "，请检查把手"; }
            }
            Release();
            _notice = message;
            _noticeSeconds = 5f;
            LoggerInstance.Warning("[ESPRESSO] " + message + (error == null ? "" : " " + error));
        }

        private void Release()
        {
            Shot s = _shot;
            _shot = null;
            if (s == null) return;
            Park(s.Heat, s.HeatCentre);
            Park(s.Pump, s.PumpCentre);
        }

        private void Park(DialInteractable d, float centre)
        {
            if (d == null) return;
            try
            {
                try { SetDial(d, d.minOutputValue); }
                finally { d.clampCenterValue = centre; }
            }
            catch (Exception e) { LoggerInstance.Warning("[ESPRESSO] Dial reset: " + e.Message); }
        }

        public override void OnGUI()
        {
            var s = _shot;
            if (s == null && _noticeSeconds <= 0) return;
            if (Event.current.type != EventType.Repaint) return;
            float width = Math.Min(400f, Screen.width - 32f);
            float x = Screen.width - width - 16f;
            if (s == null)
            {
                GUI.Box(new Rect(x, 18f, width, 59f), "咖啡机助手  1.2.0");
                GUI.Label(new Rect(x + 12f, 44f, width - 24f, 22f), _notice);
                return;
            }
            var m = s.Machine;
            if (m == null || s.Heat == null || s.Pump == null) return;
            string phase = s.Paused ? "已暂停" : s.Brewing ? "冲煮中" : "预热中";
            GUI.Box(new Rect(x, 18f, width, _lastCup == null ? 161f : 185f),
                $"咖啡机助手  1.2.0     {phase}     已完成 {_cups} 杯");
            float y = 46;
            void Row(string text, bool good = false)
            {
                var previous = GUI.color;
                if (good) GUI.color = new Color(0.62f, 1f, 0.72f);
                try { GUI.Label(new Rect(x + 12, y, width - 24, 22), text); }
                finally { GUI.color = previous; }
                y += 24;
            }
            float t = m.simTemperature, p = m.simPressure;
            Row($"{s.Coffee}     本杯上限 {s.Ceiling:0.##} 分");
            Row($"温度   {t:F2} / {m.idealTemperature:F2} °C     偏差 {t-m.idealTemperature:+0.00;-0.00;0.00}",
                Math.Abs(t - m.idealTemperature) <= TempBand);
            Row($"压力   {p:F3} / {m.idealPressure:F3} bar     偏差 {p-m.idealPressure:+0.000;-0.000;0.000}",
                Math.Abs(p - m.idealPressure) <= PressureBand);
            Row(s.Brewing ? $"冲煮   {s.Elapsed:F2} / {m.idealBrewSeconds:F2} 秒" :
                $"预热   {s.WarmTime:F1} 秒      温压稳定 {Math.Min(s.Stable,HoldSeconds):F2} / {HoldSeconds:F2} 秒");
            Row($"旋钮   温度 {s.Heat.accumulatedValue:F2}      压力 {s.Pump.accumulatedValue:F2}");
            if (_lastCup != null) Row("上杯   " + _lastCup, true);
        }
    }
}
