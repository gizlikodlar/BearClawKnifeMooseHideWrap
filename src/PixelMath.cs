using System;
using System.Threading.Tasks;

namespace BearClawKnifeMooseHideWrap
{
    internal static class PixelMath
    {
        internal static readonly ParallelOptions Workers = new()
        {
            MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount - 1, 1, 8)
        };

        internal static float Lerp(float start, float end, float amount) =>
            start + (end - start) * Math.Clamp(amount, 0f, 1f);

        internal static float Ramp(float start, float end, float value)
        {
            float t = Math.Clamp((value - start) / (end - start), 0f, 1f);
            // Keep the operation order of Unity's SmoothStep to preserve byte rounding.
            return -2f * t * t * t + 3f * t * t;
        }

        internal static float PingPong(float value)
        {
            float phase = Math.Clamp(value - MathF.Floor(value / 2f) * 2f, 0f, 2f);
            return 1f - MathF.Abs(phase - 1f);
        }
    }
}
