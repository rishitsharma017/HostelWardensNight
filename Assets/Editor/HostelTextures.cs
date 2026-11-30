using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Draws simple textures with code (pixel by pixel) and saves them as PNG files:
///  - an old notebook page for the register
///  - a dark vignette for menus
///  - a "cookie" that gives the flashlight beam a realistic ring/smudge pattern
/// </summary>
public static class HostelTextures
{
    // Register page layout (in pixels - the UI page is the same size, so lines match the text rows)
    public const int PaperWidth = 760;
    public const int PaperHeight = 900;
    public const int FirstRowTop = 250;   // where the entries text starts (from the top)
    public const int RowHeight = 50;      // distance between ruled lines = text line height (10 rooms fit)
    public const int MarginX = 96;        // red margin line

    public static Sprite CreatePaperSprite(string path)
    {
        Texture2D tex = new Texture2D(PaperWidth, PaperHeight, TextureFormat.RGBA32, false);
        Color paper = new Color(0.80f, 0.76f, 0.64f);
        Color ruled = new Color(0.36f, 0.44f, 0.52f);
        Color margin = new Color(0.58f, 0.22f, 0.2f);
        System.Random rng = new System.Random(7);

        // A few stain blobs (coffee / damp)
        Vector2[] stains = { new Vector2(560, 180), new Vector2(170, 690), new Vector2(620, 760) };
        float[] stainSize = { 85f, 60f, 110f };

        for (int y = 0; y < PaperHeight; y++)
        {
            int yFromTop = PaperHeight - 1 - y;
            for (int x = 0; x < PaperWidth; x++)
            {
                // Base paper + fine grain + large blotchy ageing
                float grain = (float)rng.NextDouble() * 0.05f;
                float blotch = Mathf.PerlinNoise(x * 0.008f, y * 0.008f) * 0.12f + Mathf.PerlinNoise(x * 0.04f + 50f, y * 0.04f) * 0.04f;
                Color c = paper * (0.92f + grain - blotch);

                // Ruled lines across the page
                // (+30 puts each line just under the text's baseline, like writing on a ruled page)
                int rowOffset = (yFromTop - (FirstRowTop + 30)) % RowHeight;
                if (rowOffset < 0) rowOffset += RowHeight;
                if (yFromTop > 190 && yFromTop < PaperHeight - 40 && rowOffset < 2)
                {
                    c = Color.Lerp(c, ruled, 0.45f);
                }

                // Red margin line
                if (x >= MarginX && x <= MarginX + 1) c = Color.Lerp(c, margin, 0.55f);

                // Binder holes down the left edge
                for (int h = 0; h < 13; h++)
                {
                    float hy = 70 + h * 62;
                    float d = Vector2.Distance(new Vector2(x, yFromTop), new Vector2(28, hy));
                    if (d < 9f) c = new Color(0.05f, 0.04f, 0.04f);
                    else if (d < 11f) c *= 0.75f;
                }

                // Stains: darker ring at the edge, lighter middle
                for (int s = 0; s < stains.Length; s++)
                {
                    float d = Vector2.Distance(new Vector2(x, yFromTop), stains[s]) / stainSize[s];
                    if (d < 1f)
                    {
                        float ring = Mathf.SmoothStep(0.75f, 0.95f, d) * (1f - Mathf.SmoothStep(0.95f, 1f, d));
                        c = Color.Lerp(c, new Color(0.55f, 0.42f, 0.26f), 0.12f + ring * 0.25f);
                    }
                }

                // Darker, burnt-looking edges
                float ex = Mathf.Min(x, PaperWidth - 1 - x) / 60f;
                float ey = Mathf.Min(y, PaperHeight - 1 - y) / 60f;
                float edge = Mathf.Clamp01(Mathf.Min(ex, ey));
                c *= Mathf.Lerp(0.55f, 1f, edge);
                c.a = 1f;
                tex.SetPixel(x, y, c);
            }
        }
        return SaveSprite(tex, path);
    }

    public static Sprite CreateVignetteSprite(string path)
    {
        const int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x / (size - 1f) - 0.5f, y / (size - 1f) - 0.5f) * 2f;
                // Very gradual fade (no visible "peephole" edge): clear in the middle, darker towards the edges.
                float a = Mathf.Pow(Mathf.SmoothStep(0.15f, 1.6f, p.magnitude), 1.6f) * 0.92f;
                tex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
            }
        }
        return SaveSprite(tex, path);
    }

    /// <summary>Dark on the left, fading smoothly to clear on the right (behind the menu text).</summary>
    public static Sprite CreateSideFadeSprite(string path)
    {
        const int w = 256, h = 4;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int x = 0; x < w; x++)
        {
            float t = x / (w - 1f);
            float a = 0.75f * (1f - Mathf.SmoothStep(0f, 1f, t)); // 75% dark on the left -> 0% on the right
            for (int y = 0; y < h; y++) tex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
        }
        return SaveSprite(tex, path);
    }

    /// <summary>A tiny soft round dot (for the dust floating in the flashlight beam).</summary>
    public static Texture2D CreateDustTexture(string path)
    {
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                float a = Mathf.Clamp01(1f - d);
                a = a * a; // soft falloff
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    public static Texture2D CreateFlashlightCookie(string path)
    {
        const int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x / (size - 1f) - 0.5f, y / (size - 1f) - 0.5f) * 2f;
                float r = p.magnitude;
                // Bright hot-spot, a dimmer outer spill, a slight ring, then dark at the edge.
                float hotspot = 1f - Mathf.SmoothStep(0f, 0.45f, r);
                float spill = (1f - Mathf.SmoothStep(0.35f, 0.98f, r)) * 0.45f;
                float ring = Mathf.Exp(-Mathf.Pow((r - 0.48f) / 0.04f, 2f)) * 0.18f;
                float smudge = Mathf.PerlinNoise(x * 0.05f, y * 0.05f) * 0.12f; // dirty lens
                float v = Mathf.Clamp01(hotspot * 0.7f + spill + ring - smudge * (1f - hotspot));
                if (r > 0.98f) v = 0f;
                tex.SetPixel(x, y, new Color(v, v, v, v));
            }
        }
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.sRGBTexture = false;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>Saves a texture as PNG and re-imports it as a UI Sprite.</summary>
    static Sprite SaveSprite(Texture2D tex, string path)
    {
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
