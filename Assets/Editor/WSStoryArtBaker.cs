using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Bakes the 5 story-intro panels into Assets/Resources/Story/story_1..5.png as Sprites, so WSTransition's
/// story slides have real backdrops. Each panel is generated in-engine from the game's own art DNA:
/// an atmospheric dark/foggy base with a red dread-glow, then one of the existing horror decals
/// (scratch marks, footprints, the eye, bloody handprints, a pentagram) melted into it, plus vignette + grain.
///
/// Wordless on purpose — the narrative text renders live on top in WSTransition. Re-run any time:
///   Tools ▸ Codex ▸ UI ▸ Bake Story Art (5 panels)
/// To use your own art instead, just drop story_1.png … into Assets/Resources/Story (1600x900+, Sprite).
/// </summary>
public static class WSStoryArtBaker
{
	const string OutDir = "Assets/Resources/Story";
	const string DecalDir = "Assets/Resources/Decals";
	const int W = 1600, H = 900;

	class Beat
	{
		public string decal;
		public Vector2 center, size;
		public Color tint; public float opacity;
		public Vector2 glowPos; public float glow;
		public float seed;
		public Beat(string d, Vector2 c, Vector2 s, Color t, float op, Vector2 g, float gl, float sd)
		{ decal = d; center = c; size = s; tint = t; opacity = op; glowPos = g; glow = gl; seed = sd; }
	}

	[MenuItem("Tools/Codex/UI/Bake Story Art (5 panels)")]
	public static void Bake()
	{
		Directory.CreateDirectory(OutDir);
		var beats = new[]
		{
			new Beat("scratch_marks",    new Vector2(0.5f, 0.55f), new Vector2(0.85f, 0.62f), new Color(0.50f, 0.50f, 0.55f), 0.40f, new Vector2(0.5f, 0.02f), 0.10f, 4.3f),
			new Beat("footprints_trail", new Vector2(0.5f, 0.26f), new Vector2(0.92f, 0.42f), new Color(0.46f, 0.43f, 0.40f), 0.45f, new Vector2(0.55f, 0.0f), 0.08f, 17.1f),
			new Beat("eye_symbol",       new Vector2(0.5f, 0.55f), new Vector2(0.42f, 0.42f), new Color(0.80f, 0.20f, 0.18f), 0.55f, new Vector2(0.5f, 0.55f), 0.18f, 31.7f),
			new Beat("handprints_multi", new Vector2(0.5f, 0.50f), new Vector2(0.82f, 0.72f), new Color(0.55f, 0.06f, 0.06f), 0.50f, new Vector2(0.5f, 0.18f), 0.12f, 8.9f),
			new Beat("pentagram",        new Vector2(0.5f, 0.52f), new Vector2(0.50f, 0.50f), new Color(0.60f, 0.08f, 0.08f), 0.50f, new Vector2(0.5f, 0.45f), 0.18f, 23.4f),
		};

		for (int i = 0; i < beats.Length; i++)
			BakeOne(beats[i], OutDir + $"/story_{i + 1}.png");

		AssetDatabase.Refresh();
		Debug.Log($"[WSStoryArtBaker] Baked {beats.Length} story panels to {OutDir} (imported as Sprites).");
	}

	static void BakeOne(Beat b, string outPath)
	{
		var px = new Color[W * H];
		Vector2 c = new Vector2(W * 0.5f, H * 0.5f);
		float maxD = Mathf.Sqrt(c.x * c.x + c.y * c.y);
		Vector2 glowPx = new Vector2(b.glowPos.x * W, b.glowPos.y * H);

		// 1) Atmospheric base: dark blue-grey gradient + Perlin fog + a red dread-glow.
		for (int y = 0; y < H; y++)
		for (int x = 0; x < W; x++)
		{
			float vY = (float)y / H;
			Color col = Color.Lerp(new Color(0.075f, 0.075f, 0.10f), new Color(0.012f, 0.012f, 0.025f), vY);
			float n = Mathf.PerlinNoise(x * 0.006f + b.seed, y * 0.006f) * 0.6f
			        + Mathf.PerlinNoise(x * 0.02f, y * 0.02f + b.seed) * 0.4f;
			float fog = (n - 0.5f) * 0.08f; col.r += fog; col.g += fog; col.b += fog;
			float gd = Vector2.Distance(new Vector2(x, y), glowPx) / (maxD * 0.9f);
			float glow = Mathf.Clamp01(1f - gd) * b.glow;
			col.r += glow; col.g += glow * 0.10f; col.b += glow * 0.06f;
			px[y * W + x] = col;
		}

		// 2) Decal overlay, masked + edge-faded so it melts into the fog.
		var decal = LoadReadable(DecalDir + "/" + b.decal + ".png");
		if (decal != null)
		{
			var dp = decal.GetPixels(); int dw = decal.width, dh = decal.height;
			bool hasA = HasAlpha(dp);
			int x0 = Mathf.RoundToInt((b.center.x - b.size.x * 0.5f) * W);
			int x1 = Mathf.RoundToInt((b.center.x + b.size.x * 0.5f) * W);
			int y0 = Mathf.RoundToInt((b.center.y - b.size.y * 0.5f) * H);
			int y1 = Mathf.RoundToInt((b.center.y + b.size.y * 0.5f) * H);
			for (int y = Mathf.Max(0, y0); y < Mathf.Min(H, y1); y++)
			for (int x = Mathf.Max(0, x0); x < Mathf.Min(W, x1); x++)
			{
				float u = Mathf.InverseLerp(x0, x1, x);
				float v = Mathf.InverseLerp(y0, y1, y);
				Color d = SampleBilinear(dp, dw, dh, u, v);
				float mask = hasA ? d.a : 1f - Luminance(d);
				float ex = Mathf.Min(u, 1f - u), ey = Mathf.Min(v, 1f - v);
				float edge = Mathf.Clamp01(Mathf.Min(ex, ey) * 6f);
				mask = Mathf.Clamp01(mask) * b.opacity * edge;
				px[y * W + x] = Color.Lerp(px[y * W + x], b.tint, mask);
			}
			Object.DestroyImmediate(decal);
		}

		// 3) Vignette + film grain.
		var rnd = new System.Random(Mathf.RoundToInt(b.seed * 1000f));
		for (int y = 0; y < H; y++)
		for (int x = 0; x < W; x++)
		{
			int idx = y * W + x; Color col = px[idx];
			float d = Vector2.Distance(new Vector2(x, y), c) / maxD;
			float vig = Mathf.Clamp01(1f - Mathf.Pow(d, 1.7f) * 1.25f);
			col.r *= vig; col.g *= vig; col.b *= vig;
			float g = ((float)rnd.NextDouble() - 0.5f) * 0.035f;
			col.r = Mathf.Clamp01(col.r + g); col.g = Mathf.Clamp01(col.g + g); col.b = Mathf.Clamp01(col.b + g); col.a = 1f;
			px[idx] = col;
		}

		var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
		tex.SetPixels(px); tex.Apply();
		File.WriteAllBytes(outPath, tex.EncodeToPNG());
		Object.DestroyImmediate(tex);

		AssetDatabase.ImportAsset(outPath);
		var ti = AssetImporter.GetAtPath(outPath) as TextureImporter;
		if (ti != null) { ti.textureType = TextureImporterType.Sprite; ti.mipmapEnabled = false; ti.SaveAndReimport(); }
	}

	static Texture2D LoadReadable(string path)
	{
		if (!File.Exists(path)) { Debug.LogWarning($"[WSStoryArtBaker] decal not found (skipping): {path}"); return null; }
		var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
		if (!tex.LoadImage(File.ReadAllBytes(path))) { Object.DestroyImmediate(tex); return null; }
		return tex;
	}

	static bool HasAlpha(Color[] p) { for (int i = 0; i < p.Length; i += 7) if (p[i].a < 0.95f) return true; return false; }
	static float Luminance(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;

	static Color SampleBilinear(Color[] p, int w, int h, float u, float v)
	{
		float fx = Mathf.Clamp01(u) * (w - 1), fy = Mathf.Clamp01(v) * (h - 1);
		int x0 = (int)fx, y0 = (int)fy, x1 = Mathf.Min(x0 + 1, w - 1), y1 = Mathf.Min(y0 + 1, h - 1);
		float tx = fx - x0, ty = fy - y0;
		Color a = Color.Lerp(p[y0 * w + x0], p[y0 * w + x1], tx);
		Color bb = Color.Lerp(p[y1 * w + x0], p[y1 * w + x1], tx);
		return Color.Lerp(a, bb, ty);
	}
}
