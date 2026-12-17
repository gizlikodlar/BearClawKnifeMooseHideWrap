using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;

namespace BearClawKnifeMooseHideWrap
{
    internal sealed class MooseFurArt
    {
        private Color32[] fur;
        private int furWidth;
        private int furHeight;
        private readonly Dictionary<(int, bool), Texture2D> layers = new();
        private float furMean;

        internal IEnumerator PrepareDonor(Texture donor)
        {
            bool diagnostics = BearClawMod.DebugEnabled;
            var clock = diagnostics ? Stopwatch.StartNew() : null;
            var readable = RuntimeArt.Read(donor, true, diagnostics, out double readback);
            double readMs = clock?.Elapsed.TotalMilliseconds ?? 0;
            try
            {
                furWidth = readable.width;
                furHeight = readable.height;
                fur = readable.GetPixels32().AsSpan().ToArray();
            }
            finally { UnityEngine.Object.Destroy(readable); }
            double copyMs = (clock?.Elapsed.TotalMilliseconds ?? 0) - readMs;
            clock?.Restart();
            var work = Task.Run(CalculateDonorMean);
            while (!work.IsCompleted) yield return null;
            furMean = work.GetAwaiter().GetResult();
            if (diagnostics)
                RuntimeArt.LogProfile(donor.name + " donor", readMs, readback, copyMs, clock.Elapsed.TotalMilliseconds, 0, 0);
        }

        private float CalculateDonorMean()
        {
            double total = 0;
            int samples = 0;
            for (int i = 0; i < fur.Length; i++)
            {
                int x = i % furWidth, y = i / furWidth;
                if (x < furWidth * 0.22f || x > furWidth * 0.78f ||
                    y < furHeight * 0.18f || y > furHeight * 0.82f || fur[i].a < 128) continue;
                total += Luma(fur[i]);
                samples++;
            }
            return samples == 0 ? 0.35f : (float)(total / samples);
        }

        internal IEnumerator Apply(Texture source, bool atlas, Action<Texture2D> complete)
        {
            var key = (source.GetInstanceID(), atlas);
            if (layers.TryGetValue(key, out var result))
            {
                complete(result);
                yield break;
            }

            bool diagnostics = BearClawMod.DebugEnabled;
            var clock = diagnostics ? Stopwatch.StartNew() : null;
            result = BearClawMod.TrackStartupAsset(RuntimeArt.Read(source, true, diagnostics, out double readback));
            double readMs = clock?.Elapsed.TotalMilliseconds ?? 0;
            result.name = "MooseHideWrap_" + source.name;
            var pixels = result.GetPixels32().AsSpan().ToArray();
            double copyMs = (clock?.Elapsed.TotalMilliseconds ?? 0) - readMs;
            int width = result.width, height = result.height;
            clock?.Restart();
            var prepare = Task.Run(() => PreparePixels(pixels, width, height));
            while (!prepare.IsCompleted) yield return null;
            var data = prepare.GetAwaiter().GetResult();

            // Retain Unity's native Perlin samples for the visible fringe. Atlas pixels
            // have no fringe, so their output is independent of the noise.
            var noise = atlas ? null : SampleFringeNoise(pixels, width, height, data);
            var work = Task.Run(() => TintPixels(pixels, width, height, data, noise, atlas, diagnostics));
            while (!work.IsCompleted) yield return null;
            var (changed, protectedCount) = work.GetAwaiter().GetResult();
            double processMs = clock?.Elapsed.TotalMilliseconds ?? 0;
            if (diagnostics)
                BearClawMod.DiagnosticLogger.Msg($"Moose fur mask {source.name}: {changed} fur pixels, {protectedCount} lining/detail pixels; original alpha retained.");
            clock?.Restart();
            result.SetPixels32(pixels);
            double writeMs = clock?.Elapsed.TotalMilliseconds ?? 0;
            clock?.Restart();
            result.Apply(true, false);
            if (diagnostics)
                RuntimeArt.LogProfile(result.name, readMs, readback, copyMs, processMs, writeMs, clock.Elapsed.TotalMilliseconds);
            result.wrapMode = source.wrapMode;
            result.filterMode = source.filterMode;
            layers.Add(key, result);
            layers.Add((result.GetInstanceID(), atlas), result);
            complete(result);
        }

        private readonly record struct SourcePixels(long[] Integral, int[] Weight, int MinX, int MinY, int RangeX, int RangeY);

        private static SourcePixels PreparePixels(Color32[] pixels, int width, int height)
        {
            var integral = new long[(width + 1) * (height + 1)];
            var weight = new int[integral.Length];
            int pitch = width + 1;
            int minX = width, maxX = 0, minY = height, maxY = 0;
            for (int y = 0; y < height; y++)
            {
                long row = 0;
                int opacity = 0;
                for (int x = 0; x < width; x++)
                {
                    Color32 pixel = pixels[y * width + x];
                    int alpha = pixel.a;
                    if (alpha >= 128)
                    {
                        minX = Math.Min(minX, x);
                        maxX = Math.Max(maxX, x);
                        minY = Math.Min(minY, y);
                        maxY = Math.Max(maxY, y);
                    }
                    row += (54 * pixel.r + 183 * pixel.g + 19 * pixel.b) * (long)alpha;
                    opacity += alpha;
                    int cell = (y + 1) * pitch + x + 1;
                    integral[cell] = row + integral[cell - pitch];
                    weight[cell] = opacity + weight[cell - pitch];
                }
            }
            return new SourcePixels(integral, weight, minX, minY, Math.Max(1, maxX - minX), Math.Max(1, maxY - minY));
        }

        private static float[] SampleFringeNoise(Color32[] pixels, int width, int height, SourcePixels data)
        {
            var noise = new float[pixels.Length];
            for (int y = 0; y < height; y++)
            {
                float v = (y - data.MinY) / (float)data.RangeY;
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x;
                    if (pixels[index].a == 0) continue;
                    float u = (x - data.MinX) / (float)data.RangeX;
                    if (Fringe(u, v, OpeningDistance(u, v)) > 0f)
                        noise[index] = Mathf.PerlinNoise(u * 76f + 13f, v * 30f);
                }
            }
            return noise;
        }

        private (int Changed, int Protected) TintPixels(Color32[] pixels, int width, int height, SourcePixels data,
            float[] noise, bool atlas, bool diagnostics)
        {
            int pitch = width + 1;
            int radius = Math.Max(2, Math.Min(width, height) / 110);
            var changedByRow = diagnostics ? new int[height] : null;
            var protectedByRow = diagnostics ? new int[height] : null;
            Parallel.For(0, height, PixelMath.Workers, y =>
            {
                int changed = 0;
                int protectedCount = 0;
                int top = Math.Max(0, y - radius) * pitch;
                int bottom = Math.Min(height, y + radius + 1) * pitch;
                float v = (y - data.MinY) / (float)data.RangeY;
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x;
                    Color32 reference = pixels[index];
                    if (reference.a == 0) continue;
                    float u = (x - data.MinX) / (float)data.RangeX;
                    float light = Luma(reference);
                    float warmth = (reference.r - reference.b) / 255f;
                    float darkLining = 1 - PixelMath.Ramp(0.16f, 0.32f, light);
                    float colorMask = PixelMath.Ramp(0.025f, 0.12f, warmth) * PixelMath.Ramp(0.12f, 0.27f, light);
                    float openingDistance = atlas ? 0f : OpeningDistance(u, v);
                    float liningMask = atlas ? darkLining : MathF.Max(darkLining,
                        (1 - PixelMath.Ramp(0.78f, 1.05f, openingDistance)) * (1 - PixelMath.Ramp(0.31f, 0.57f, light)));
                    float mask = colorMask * (1 - liningMask);
                    if (mask < 0.06f)
                    {
                        if (diagnostics) protectedCount++;
                        continue;
                    }

                    int left = Math.Max(0, x - radius);
                    int right = Math.Min(width, x + radius + 1);
                    int count = data.Weight[bottom + right] - data.Weight[top + right] - data.Weight[bottom + left] + data.Weight[top + left];
                    long total = data.Integral[bottom + right] - data.Integral[top + right] - data.Integral[bottom + left] + data.Integral[top + left];
                    float localLight = total / (Math.Max(1, count) * 65280f);
                    float sourceDetail = light - localLight;
                    // Let sharp seams and folds retain more of the original RGB.
                    float detailGuard = 1 - 0.8f * PixelMath.Ramp(0.045f, 0.15f, MathF.Abs(sourceDetail));
                    float fringe = atlas ? 0f : Fringe(u, v, openingDistance);
                    float grain = noise == null ? 0f : noise[index];
                    Color32 donor = Sample(x / (float)width + fringe * (grain - 0.5f) * 0.035f, y / (float)height);
                    float peltLight = Luma(donor);
                    float furLight = light + Math.Clamp(peltLight - furMean, -0.20f, 0.20f) * 0.44f;
                    float rimLight = fringe * (0.045f + 0.085f * grain);
                    float strength = mask * detailGuard * 0.86f;
                    pixels[index] = new Color32(
                        Mix(reference.r, furLight + (donor.r / 255f - peltLight) * 0.82f + rimLight, strength),
                        Mix(reference.g, furLight + (donor.g / 255f - peltLight) * 0.82f + rimLight * 0.75f, strength),
                        Mix(reference.b, furLight + (donor.b / 255f - peltLight) * 0.82f + rimLight * 0.44f, strength),
                        reference.a);
                    if (diagnostics) changed++;
                }
                if (diagnostics)
                {
                    changedByRow[y] = changed;
                    protectedByRow[y] = protectedCount;
                }
            });
            int changedTotal = 0, protectedTotal = 0;
            if (diagnostics)
                for (int y = 0; y < height; y++)
                {
                    changedTotal += changedByRow[y];
                    protectedTotal += protectedByRow[y];
                }
            return (changedTotal, protectedTotal);
        }

        private static float OpeningDistance(float u, float v)
        {
            float x = (u - 0.51f) / 0.30f;
            float y = (v - 0.29f) / 0.40f;
            return MathF.Sqrt(x * x + y * y);
        }

        private static float Fringe(float u, float v, float openingDistance) =>
            MathF.Max(PixelMath.Ramp(0.89f, 1.04f, openingDistance) * (1 - PixelMath.Ramp(1.06f, 1.30f, openingDistance)),
                (1 - PixelMath.Ramp(0.04f, 0.30f, v)) * PixelMath.Ramp(0.17f, 0.33f, MathF.Abs(u - 0.5f)));

        private static float Luma(Color32 pixel) => (54 * pixel.r + 183 * pixel.g + 19 * pixel.b) / 65280f;

        private static byte Mix(byte original, float value, float strength) =>
            (byte)MathF.Round(PixelMath.Lerp(original, Math.Clamp(value, 0f, 1f) * 255f, strength));

        private Color32 Sample(float u, float v)
        {
            // Mirror a central section of the pelt to avoid placing its transparent atlas edges on the wrap.
            int x = Math.Clamp((int)MathF.Round((0.22f + PixelMath.PingPong(u * 2.4f) * 0.56f) * (furWidth - 1)), 0, furWidth - 1);
            int y = Math.Clamp((int)MathF.Round((0.18f + PixelMath.PingPong(v * 1.8f) * 0.64f) * (furHeight - 1)), 0, furHeight - 1);
            return fur[y * furWidth + x];
        }
    }
}
