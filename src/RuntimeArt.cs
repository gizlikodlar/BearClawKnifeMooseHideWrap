using UnityEngine;

namespace BearClawKnifeMooseHideWrap
{
    internal static class RuntimeArt
    {
        internal static Texture2D TintClaw(Texture source, bool knife = false, bool atlas = false)
        {
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, atlas);
                texture.name = (knife ? "BearClawKnife_ClawMask_" : "BearClaw_GrayBrown_") + source.name;
                texture.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                var pixels = texture.GetPixels32();
                int affected = 0;
                for (int y = 0; y < texture.height; y++)
                    for (int x = 0; x < texture.width; x++)
                    {
                        int index = y * texture.width + x;
                        Color32 pixel = pixels[index];
                        if (pixel.a == 0) continue;
                        float amount = knife ? KnifeClawMask(pixel, x / (float)texture.width, y / (float)texture.height, atlas) : 1f;
                        if (amount <= 0) continue;
                        float light = (54 * pixel.r + 183 * pixel.g + 19 * pixel.b) / 256f;
                        float scale = light / 185f;
                        pixels[index] = new Color32(
                            Blend(pixel.r, 113 * scale, amount),
                            Blend(pixel.g, 98 * scale, amount),
                            Blend(pixel.b, 82 * scale, amount),
                            pixel.a);
                        affected++;
                    }
                texture.SetPixels32(pixels);
                texture.Apply(atlas, false);
                texture.filterMode = source.filterMode;
                texture.wrapMode = source.wrapMode;
                MelonLoader.MelonLogger.Msg($"{texture.name}: {affected} pixels recolored with original alpha.");
                return texture;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        private static float KnifeClawMask(Color32 pixel, float u, float v, bool atlas)
        {
            // The claw is the pale pommel on the right of the icon, with three islands in the native atlas.
            bool region = atlas
                ? (u > 0.64f && v > 0.68f) || (v > 0.09f && v < 0.42f)
                : u > 0.83f && v > 0.65f && v < 0.82f;
            if (!region) return 0f;
            float ivory = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 18f, pixel.g - pixel.b));
            float light = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(100f, 155f, pixel.g));
            return ivory * light;
        }

        private static byte Blend(byte original, float target, float amount) =>
            (byte)Mathf.RoundToInt(Mathf.Lerp(original, Mathf.Clamp(target, 0f, 255f), amount));
    }
}
