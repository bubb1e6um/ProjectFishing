using UnityEngine;

namespace Lochness.Fishing
{
    /// <summary>
    /// Damped spring for a single value. Frequency in Hz, damping ratio: 1 = no overshoot,
    /// &lt; 1 = springy overshoot. Step with small dt (≤ 1/120 s) for stability at high frequencies.
    /// </summary>
    public struct SpringFloat
    {
        public float Value;
        public float Velocity;

        public void Step(float target, float frequency, float dampingRatio, float dt)
        {
            float w = 2f * Mathf.PI * frequency;
            Velocity += (w * w * (target - Value) - 2f * dampingRatio * w * Velocity) * dt;
            Value += Velocity * dt;
        }

        public void Reset(float value)
        {
            Value = value;
            Velocity = 0f;
        }
    }
}
