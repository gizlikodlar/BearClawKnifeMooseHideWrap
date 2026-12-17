using System;
using System.Collections;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;

namespace BearClawKnifeMooseHideWrap
{
    internal static class RuntimeArt
    {
        internal static IEnumerator TintClaw(Texture source, bool knife, bool atlas, Action<Texture2D> complete)
        {
            bool diagnostics = BearClawMod.DebugEnabled;
            var clock = diagnostics ? Stopwatch.StartNew() : null;
            var texture = BearClawMod.TrackStartupAsset(Read(source, atlas, diagnostics, out double readback));
            texture.name = (knife ? "BearClawKnife_ClawMask_" : "BearClaw_GrayBrown_") + source.name;
            double readMs = clock?.Elapsed.TotalMilliseconds ?? 0;
            var pixels = texture.GetPixels32().AsSpan().ToArray();
            double copyMs = (clock?.Elapsed.TotalMilliseconds ?? 0) - readMs;
            int width = texture.width, height = texture.height;
            clock?.Restart();
            var work = Task.Run(() => TintPixels(pixels, width, height, knife, atlas, diagnostics));
            while (!work.IsCompleted) yield return null;
            int affected = work.GetAwaiter().GetResult();
            double processMs = clock?.Elapsed.TotalMilliseconds ?? 0;
            clock?.Restart();
            texture.SetPixels32(pixels);
            double copyBackMs = clock?.Elapsed.TotalMilliseconds ?? 0;
            clock?.Restart();
            texture.Apply(atlas, false);
            if (diagnostics)
            {
                LogProfile(texture.name, readMs, readback, copyMs, processMs,
                    copyBackMs, clock.Elapsed.TotalMilliseconds);
                BearClawMod.DiagnosticLogger.Msg($"{texture.name}: {affected} pixels recolored with original alpha.");
            }
            texture.filterMode = source.filterMode;
            texture.wrapMode = source.wrapMode;
            complete(texture);
        }

        private static int TintPixels(Color32[] pixels, int width, int height, bool knife, bool atlas, bool diagnostics)
        {
            var counts = diagnostics ? new int[height] : null;
            Parallel.For(0, height, PixelMath.Workers, y =>
            {
                int affected = 0;
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x;
                    Color32 pixel = pixels[index];
                    if (pixel.a == 0) continue;
                    float amount = knife ? KnifeClawMask(pixel, x / (float)width, y / (float)height, atlas) : 1f;
                    if (amount <= 0) continue;
                    float light = (54 * pixel.r + 183 * pixel.g + 19 * pixel.b) / 256f;
                    float scale = light / 185f;
                    pixels[index] = new Color32(
                        Blend(pixel.r, 113 * scale, amount),
                        Blend(pixel.g, 98 * scale, amount),
                        Blend(pixel.b, 82 * scale, amount),
                        pixel.a);
                    if (diagnostics) affected++;
                }
                if (diagnostics) counts[y] = affected;
            });
            int total = 0;
            if (diagnostics)
                foreach (int count in counts) total += count;
            return total;
        }

        internal static Texture2D Read(Texture source, bool mipmaps, bool diagnostics, out double readback)
        {
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Texture2D texture = null;
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, mipmaps);
                var clock = diagnostics ? Stopwatch.StartNew() : null;
                texture.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                readback = clock?.Elapsed.TotalMilliseconds ?? 0;
                return texture;
            }
            catch
            {
                if (texture) UnityEngine.Object.Destroy(texture);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        internal static void LogProfile(string name, double read, double readback, double copy, double cpu, double write, double upload) =>
            BearClawMod.DiagnosticLogger.Msg($"Texture startup {name}: read setup={read - readback:F1} ms, ReadPixels={readback:F1} ms, pixel copy={copy:F1} ms, CPU={cpu:F1} ms, write={write:F1} ms, Apply={upload:F1} ms.");

        private static float KnifeClawMask(Color32 pixel, float u, float v, bool atlas)
        {
            // The claw is the pale pommel on the right of the icon, with three islands in the native atlas.
            bool region = atlas
                ? (u > 0.64f && v > 0.68f) || (v > 0.09f && v < 0.42f)
                : u > 0.83f && v > 0.65f && v < 0.82f;
            if (!region) return 0f;
            float ivory = PixelMath.Ramp(6f, 18f, pixel.g - pixel.b);
            float light = PixelMath.Ramp(100f, 155f, pixel.g);
            return ivory * light;
        }

        private static byte Blend(byte original, float target, float amount) =>
            (byte)MathF.Round(PixelMath.Lerp(original, Math.Clamp(target, 0f, 255f), amount));
    }
}
