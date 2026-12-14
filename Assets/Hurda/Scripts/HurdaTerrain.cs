using System.Collections.Generic;
using UnityEngine;

namespace Hurda
{
    /// <summary>Deterministic hill: summed sines + Perlin, seed 1977, one edge collider + one strip mesh.</summary>
    internal static class HurdaTerrain
    {
        static readonly float phaseA, phaseB, noiseOffset;

        static HurdaTerrain()
        {
            var rng = new System.Random(HurdaTuning.TerrainSeed);
            phaseA = (float)rng.NextDouble() * 6.283f;
            phaseB = (float)rng.NextDouble() * 6.283f;
            noiseOffset = (float)rng.NextDouble() * 100f;
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        public static float Height(float x)
        {
            float bump = 0f;
            float d = x - HurdaTuning.BumpCenter;
            if (Mathf.Abs(d) < HurdaTuning.BumpHalfWidth)
                bump = HurdaTuning.BumpHeight * .5f * (1f + Mathf.Cos(Mathf.PI * d / HurdaTuning.BumpHalfWidth));

            float t = Mathf.Clamp01(x / HurdaTuning.TerrainLength);
            float amp = Mathf.Lerp(HurdaTuning.AmpStart, HurdaTuning.AmpEnd, t);
            float wave = Mathf.Sin(x * .11f + phaseA) * .9f + Mathf.Sin(x * .047f + phaseB) * 1.6f +
                (Mathf.PerlinNoise(x * .06f + noiseOffset, 17.3f) - .5f) * 3.2f;
            float fadeIn = Smooth(HurdaTuning.TerrainFlat, HurdaTuning.TerrainFlat + HurdaTuning.TerrainRamp, x);
            float fadeOut = 1f - Smooth(HurdaTuning.TerrainLength - HurdaTuning.TerrainEndFlat, HurdaTuning.TerrainLength, x);
            return bump + wave * amp * fadeIn * fadeOut;
        }

        public static int Columns()
        {
            return Mathf.RoundToInt((HurdaTuning.TerrainLength + HurdaTuning.TerrainBack) / HurdaTuning.TerrainStep) + 1;
        }

        public static float ColumnX(int i)
        {
            return -HurdaTuning.TerrainBack + i * HurdaTuning.TerrainStep;
        }

        public static EdgeCollider2D BuildCollider(GameObject go, PhysicsMaterial2D material)
        {
            int n = Columns();
            var pts = new List<Vector2>(n + 2);
            for (int i = 0; i < n; i++) pts.Add(new Vector2(ColumnX(i), Height(ColumnX(i))));
            var last = pts[pts.Count - 1];
            pts.Add(new Vector2(last.x, last.y + HurdaTuning.TerrainWallHeight));
            var edge = go.AddComponent<EdgeCollider2D>();
            edge.SetPoints(pts);
            edge.sharedMaterial = material;
            return edge;
        }

        /// <summary>Strip: light top band (0.15 m) then ground gradient to 12 m below the surface.</summary>
        public static Mesh BuildMesh(Color band, Color top, Color bottom, float uvScale)
        {
            int n = Columns();
            var v = new Vector3[n * 4];
            var c = new Color[n * 4];
            var uv = new Vector2[n * 4];
            var tri = new int[(n - 1) * 12];
            for (int i = 0; i < n; i++)
            {
                float x = ColumnX(i), y = Height(x);
                int k = i * 4;
                v[k] = new Vector3(x, y, 0);
                v[k + 1] = new Vector3(x, y - HurdaTuning.TerrainTopBand, 0);
                v[k + 2] = new Vector3(x, y - HurdaTuning.TerrainTopBand, 0);
                v[k + 3] = new Vector3(x, y - HurdaTuning.TerrainDepth, 0);
                c[k] = band; c[k + 1] = band; c[k + 2] = top; c[k + 3] = bottom;
                for (int j = 0; j < 4; j++) uv[k + j] = new Vector2(x * uvScale, v[k + j].y * uvScale);
            }
            int t = 0;
            for (int i = 0; i < n - 1; i++)
            {
                int a = i * 4, b = (i + 1) * 4;
                // band quad (rows 0-1) and body quad (rows 2-3)
                tri[t++] = a; tri[t++] = b; tri[t++] = a + 1;
                tri[t++] = a + 1; tri[t++] = b; tri[t++] = b + 1;
                tri[t++] = a + 2; tri[t++] = b + 2; tri[t++] = a + 3;
                tri[t++] = a + 3; tri[t++] = b + 2; tri[t++] = b + 3;
            }
            var mesh = new Mesh { name = "HurdaGround" };
            mesh.vertices = v;
            mesh.colors = c;
            mesh.uv = uv;
            mesh.triangles = tri;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
