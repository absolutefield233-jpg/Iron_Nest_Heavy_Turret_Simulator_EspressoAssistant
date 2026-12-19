using System;

namespace EspressoAssistant
{
    // The game integrates two rates. A dial requests a fraction of the maximum
    // input rate, not a temperature or a pressure. Work in physical units first.
    internal sealed class BrewControl
    {
        private sealed class Axis
        {
            private float _bias, _pending, _lastError, _slope, _lastDrive, _load;
            private bool _hasSample;

            public void ResetSlope()
            {
                _hasSample = false;
                _slope = 0;
            }

            public float Request(float error, float decay, float scale, float k, float dt)
            {
                // Derivative on a filtered measurement. Discard the old slope
                // after a hitch. Keep the learned load in units/sec across FPS changes.
                if (_hasSample)
                {
                    float change = error - _lastError;
                    _slope += (change - dt * _slope) / (0.040f + dt);
                    // Infer slow disturbances from the last command and the
                    // observed response; only use the gauges and knob positions.
                    float measured = _lastDrive * scale - decay + change / dt;
                    _load += dt / (0.020f + dt) * (Math.Clamp(measured, -0.35f * scale, 0.35f * scale) - _load);
                }
                _hasSample = true;
                _lastError = error;
                _pending = Math.Clamp(_bias + 0.32f * k * k * error * dt, -scale, scale);
                return (decay + _load + k * error + _pending + 0.045f * _slope) / scale;
            }

            public void Commit(float requested, float delivered)
            {
                _lastDrive = delivered;
                // Integrate at a stop only in the direction that can release it.
                if (Math.Abs(requested - delivered) < 0.00001f ||
                    (requested - delivered) * _lastError < 0)
                    _bias = _pending;
            }
        }

        private readonly Axis _heat = new Axis(), _pump = new Axis();
        private float _frame;

        public void Resume()
        {
            _heat.ResetSlope();
            _pump.ResetSlope();
            _frame = 0;
        }

        public (float heat, float pump) Step(float tempError, float pressureError,
            float tempLoss, float pressureLoss, float tempScale, float pressureScale,
            float pumpToHeat, float heatToPump, float dt)
        {
            if (dt > 0.12f && dt > 1.8f * _frame) Resume();
            // For an integrating plant k*dt is the fraction of error removed
            // per tick. Back off immediately on slow frames, ramp back gently.
            _frame = Math.Max(dt, _frame * 0.80f + dt * 0.20f);
            float k = Math.Min(45f, 0.88f / _frame);
            float heat = _heat.Request(tempError, tempLoss, tempScale, k, dt);
            float pump = _pump.Request(pressureError, pressureLoss, pressureScale, k, dt);

            // Solve h + a*p = heat, p + b*h = pump. If one dial saturates,
            // recalculate the other's share using the actual bounded command.
            float h = Math.Clamp((heat - pumpToHeat * pump) / (1f - pumpToHeat * heatToPump), 0f, 1f);
            float p = Math.Clamp(pump - heatToPump * h, 0f, 1f);
            h = Math.Clamp(heat - pumpToHeat * p, 0f, 1f);
            _heat.Commit(heat, h + pumpToHeat * p);
            _pump.Commit(pump, p + heatToPump * h);
            return (h, p);
        }
    }
}
