using System;
using System.Collections.Generic;
using UnityEngine;

namespace BearClawKnifeMooseHideWrap
{
    internal sealed class MooseFurArt
    {
        private readonly Color32[] fur;
        private readonly int furWidth;
        private readonly int furHeight;
        private readonly Dictionary<(int, bool), Texture2D> layers = new();
        private readonly float furMean;

        internal MooseFurArt(Texture donor)
        {
            var readable = Read(donor);
            furWidth = readable.width;
            furHeight = readable.height;
            var pixels = readable.GetPixels32();
            fur = new Color32[pixels.Length];
            double total = 0;
            int samples = 0;
            for (int i = 0; i < fur.Length; i++)
            {
                fur[i] = pixels[i];
                int x = i % furWidth, y = i / furWidth;
                if (x < furWidth * 0.22f || x > furWidth * 0.78f ||
                    y < furHeight * 0.18f || y > furHeight * 0.82f || fur[i].a < 128) continue;
                total += Luma(fur[i]);
                samples++;
            }
            furMean = samples == 0 ? 0.35f : (float)(total / samples);
            UnityEngine.Object.Destroy(readable);
        }

        internal Texture2D Apply(Texture source, bool atlas = false)
        {
            var key = (source.GetInstanceID(), atlas);
            if (layers.TryGetValue(key, out var result)) return result;

            result = Read(source);
            result.name = "MooseHideWrap_" + source.name;
            var pixels = result.GetPixels32();
            int width = result.width;
            int height = result.height;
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

            int radius = Math.Max(2, Math.Min(width, height) / 110);
            int changed = 0;
            int protectedCount = 0;
            for (int y = 0; y < height; y++)
            {
                int top = Math.Max(0, y - radius) * pitch;
                int bottom = Math.Min(height, y + radius + 1) * pitch;
                float v = (y - minY) / (float)Math.Max(1, maxY - minY);
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x;
                    Color32 reference = pixels[index];
                    if (reference.a == 0) continue;
                    float u = (x - minX) / (float)Math.Max(1, maxX - minX);
                    float light = Luma(reference);
                    float warmth = (reference.r - reference.b) / 255f;
                    float darkLining = 1 - Ramp(0.16f, 0.32f, light);
                    float colorMask = Ramp(0.025f, 0.12f, warmth) * Ramp(0.12f, 0.27f, light);
                    float faceX = (u - 0.51f) / 0.30f;
                    float faceY = (v - 0.29f) / 0.40f;
                    float openingDistance = Mathf.Sqrt(faceX * faceX + faceY * faceY);
                    float liningMask = atlas ? darkLining : Mathf.Max(darkLining,
                        (1 - Ramp(0.78f, 1.05f, openingDistance)) * (1 - Ramp(0.31f, 0.57f, light)));
                    float mask = colorMask * (1 - liningMask);
                    if (mask < 0.06f)
                    {
                        protectedCount++;
                        continue;
                    }

                    int left = Math.Max(0, x - radius);
                    int right = Math.Min(width, x + radius + 1);
                    int count = weight[bottom + right] - weight[top + right] - weight[bottom + left] + weight[top + left];
                    long total = integral[bottom + right] - integral[top + right] - integral[bottom + left] + integral[top + left];
                    float localLight = total / (Math.Max(1, count) * 65280f);
                    float sourceDetail = light - localLight;
                    // Let sharp seams and folds retain more of the original RGB.
                    float detailGuard = 1 - 0.8f * Ramp(0.045f, 0.15f, Mathf.Abs(sourceDetail));
                    float fringe = atlas ? 0 : Mathf.Max(
                        Ramp(0.89f, 1.04f, openingDistance) * (1 - Ramp(1.06f, 1.30f, openingDistance)),
                        (1 - Ramp(0.04f, 0.30f, v)) * Ramp(0.17f, 0.33f, Mathf.Abs(u - 0.5f)));
                    float noise = Mathf.PerlinNoise(u * 76f + 13f, v * 30f);
                    Color32 donor = Sample(x / (float)width + fringe * (noise - 0.5f) * 0.035f, y / (float)height);
                    float peltLight = Luma(donor);
                    float furLight = light + Mathf.Clamp(peltLight - furMean, -0.20f, 0.20f) * 0.44f;
                    float rimLight = fringe * (0.045f + 0.085f * noise);
                    float strength = mask * detailGuard * 0.86f;
                    pixels[index] = new Color32(
                        Mix(reference.r, furLight + (donor.r / 255f - peltLight) * 0.82f + rimLight, strength),
                        Mix(reference.g, furLight + (donor.g / 255f - peltLight) * 0.82f + rimLight * 0.75f, strength),
                        Mix(reference.b, furLight + (donor.b / 255f - peltLight) * 0.82f + rimLight * 0.44f, strength),
                        reference.a);
                    changed++;
                }
            }
            MelonLoader.MelonLogger.Msg($"Moose fur mask {source.name}: {changed} fur pixels, {protectedCount} lining/detail pixels; original alpha retained.");
            result.SetPixels32(pixels);
            result.Apply(true, false);
            result.wrapMode = source.wrapMode;
            result.filterMode = source.filterMode;
            layers.Add(key, result);
            layers.Add((result.GetInstanceID(), atlas), result);
            return result;
        }

        private static float Luma(Color32 pixel) => (54 * pixel.r + 183 * pixel.g + 19 * pixel.b) / 65280f;

        private static float Ramp(float begin, float end, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(begin, end, value));

        private static byte Mix(byte original, float value, float strength) =>
            (byte)Mathf.RoundToInt(Mathf.Lerp(original, Mathf.Clamp01(value) * 255f, strength));

        private Color32 Sample(float u, float v)
        {
            // Mirror a central section of the pelt to avoid placing its transparent atlas edges on the wrap.
            int x = Mathf.Clamp(Mathf.RoundToInt((0.22f + Mathf.PingPong(u * 2.4f, 1) * 0.56f) * (furWidth - 1)), 0, furWidth - 1);
            int y = Mathf.Clamp(Mathf.RoundToInt((0.18f + Mathf.PingPong(v * 1.8f, 1) * 0.64f) * (furHeight - 1)), 0, furHeight - 1);
            return fur[y * furWidth + x];
        }

        private static Texture2D Read(Texture source)
        {
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, true);
                texture.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                return texture;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}




