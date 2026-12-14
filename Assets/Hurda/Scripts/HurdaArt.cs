using System.Collections.Generic;
using UnityEngine;

namespace Hurda
{
    /// <summary>Placeholder scenery: sky quad, three parallax hill silhouettes, ground material.
    /// Owner files in Assets/Hurda/Resources replace the generated art when present:
    /// bg_sky, bg_far, bg_mid, bg_near, ground_tex.</summary>
    internal sealed class HurdaArt
    {
        public const string SkyFile = "bg_sky", FarFile = "bg_far", MidFile = "bg_mid", NearFile = "bg_near", GroundFile = "ground_tex";
        const float SkyDistance = 150f;
        const float Tan15 = .2679492f; // tan(FOV / 2) for FOV 30
        static readonly float[] Parallax = { .1f, .3f, .6f };
        static readonly float[] LayerZ = { 70f, 40f, 20f };
        static readonly float[] BaseFrac = { -.05f, -.3f, -.55f };
        static readonly float[] AmpFrac = { .38f, .3f, .22f };
        static readonly string[] Files = { FarFile, MidFile, NearFile };
        static readonly Color[] LayerColor = {
            new Color(.43f, .40f, .53f), new Color(.29f, .35f, .43f), new Color(.17f, .25f, .30f)
        };
        const float Period = 120f, Width = 360f, ColumnStep = 2f, NominalDistance = 16.5f;

        readonly Shader shader;
        readonly Camera cam;
        readonly Transform root;
        readonly List<Object> owned = new List<Object>();
        Transform sky;
        readonly Transform[] layers = new Transform[3];
        readonly float[] period = new float[3];
        readonly bool[] textured = new bool[3];

        public Material GroundMaterial { get; private set; }
        public Mesh GroundMesh { get; private set; }
        public bool GroundTextured { get; private set; }

        public HurdaArt(Transform parent, Shader shader, Camera cam)
        {
            this.shader = shader;
            this.cam = cam;
            root = new GameObject("Hurda Art").transform;
            root.SetParent(parent, false);
            BuildSky();
            for (int i = 0; i < 3; i++) BuildLayer(i);
            BuildGround();
        }

        public Material Make(Color tint, int queue, bool zWrite, Texture2D tex)
        {
            var m = new Material(shader) { color = tint, renderQueue = queue };
            m.SetFloat("_ZWrite", zWrite ? 1f : 0f);
            m.SetFloat("_UseTex", tex ? 1f : 0f);
            if (tex) m.mainTexture = tex;
            owned.Add(m);
            return m;
        }

        GameObject Piece(string name, Mesh mesh, Material mat, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            owned.Add(mesh);
            return go;
        }

        void BuildSky()
        {
            var tex = Resources.Load<Texture2D>(SkyFile);
            Color orange = new Color(.95f, .55f, .30f), mid = new Color(.62f, .38f, .45f), teal = new Color(.04f, .20f, .27f);
            if (tex) orange = mid = teal = Color.white;
            var mesh = new Mesh { name = "HurdaSky" };
            mesh.vertices = new[] {
                new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0),
                new Vector3(-.5f, .0f, 0), new Vector3(.5f, .0f, 0),
                new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0)
            };
            mesh.colors = new[] { orange, orange, mid, mid, teal, teal };
            mesh.uv = new[] {
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, .5f), new Vector2(1, .5f),
                new Vector2(0, 1), new Vector2(1, 1)
            };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5 };
            mesh.RecalculateBounds();
            var go = Piece("Sky", mesh, Make(Color.white, 1000, false, tex), cam.transform);
            go.transform.localPosition = new Vector3(0, 0, SkyDistance);
            sky = go.transform;
        }

        void BuildLayer(int i)
        {
            var tex = Resources.Load<Texture2D>(Files[i]);
            textured[i] = tex;
            Mesh mesh;
            if (tex)
            {
                tex.wrapMode = TextureWrapMode.Repeat;
                float frac = .9f - .1f * i;
                float tile = 4f * frac * Tan15 * (NominalDistance + LayerZ[i]);
                period[i] = tile;
                mesh = new Mesh { name = "HurdaLayerTex" + i };
                mesh.vertices = new[] {
                    new Vector3(-1.5f * tile, 0, 0), new Vector3(1.5f * tile, 0, 0),
                    new Vector3(-1.5f * tile, frac, 0), new Vector3(1.5f * tile, frac, 0)
                };
                mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                mesh.uv = new[] { new Vector2(0, 0), new Vector2(3, 0), new Vector2(0, 1), new Vector2(3, 1) };
                mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            }
            else
            {
                period[i] = Period;
                mesh = HillMesh(i);
            }
            mesh.RecalculateBounds();
            var go = Piece("Hills " + Files[i], mesh, Make(Color.white, 1010 + 10 * i, false, tex), root);
            layers[i] = go.transform;
        }

        // Heights are in "half screen height at this depth" units; the layer is scaled in Y at runtime.
        Mesh HillMesh(int i)
        {
            int n = Mathf.RoundToInt(Width / ColumnStep) + 1;
            var v = new Vector3[n * 2];
            var c = new Color[n * 2];
            var tri = new int[(n - 1) * 6];
            float k = 2f * Mathf.PI / Period;
            float shift = 1.7f * i;
            Color col = LayerColor[i];
            for (int j = 0; j < n; j++)
            {
                float u = -Width * .5f + j * ColumnStep;
                float h = .5f * Mathf.Sin(k * u + shift) + .3f * Mathf.Sin(3f * k * u + 1.3f + shift) + .2f * Mathf.Sin(7f * k * u + .4f * i);
                h = AmpFrac[i] * (h * .5f + .5f);
                v[j * 2] = new Vector3(u, -3f, 0);
                v[j * 2 + 1] = new Vector3(u, h, 0);
                c[j * 2] = col; c[j * 2 + 1] = col;
            }
            int t = 0;
            for (int j = 0; j < n - 1; j++)
            {
                int a = j * 2, b = a + 2;
                tri[t++] = a; tri[t++] = a + 1; tri[t++] = b;
                tri[t++] = b; tri[t++] = a + 1; tri[t++] = b + 1;
            }
            var mesh = new Mesh { name = "HurdaHills" + i };
            mesh.vertices = v; mesh.colors = c; mesh.triangles = tri;
            mesh.uv = new Vector2[v.Length];
            return mesh;
        }

        void BuildGround()
        {
            var tex = Resources.Load<Texture2D>(GroundFile);
            GroundTextured = tex;
            if (tex) tex.wrapMode = TextureWrapMode.Repeat;
            Color band = new Color(.86f, .66f, .40f), top = new Color(.42f, .31f, .25f), bottom = new Color(.16f, .13f, .17f);
            if (tex) { band = Color.white; top = Color.white; bottom = new Color(.45f, .45f, .5f); }
            GroundMesh = HurdaTerrain.BuildMesh(band, top, bottom, tex ? .25f : 0f);
            GroundMaterial = Make(Color.white, 2000, true, tex);
            var go = Piece("Ground", GroundMesh, GroundMaterial, root);
            go.transform.localPosition = Vector3.zero;
        }

        /// <summary>Call after the camera has moved this frame.</summary>
        public void Tick()
        {
            var c = cam.transform.position;
            float d = Mathf.Max(1f, -c.z);
            float halfH = Tan15 * SkyDistance * 1.08f;
            sky.localScale = new Vector3(2f * halfH * Mathf.Max(cam.aspect, 1f) * 1.08f, 2f * halfH, 1f);
            for (int i = 0; i < 3; i++)
            {
                float depth = d + LayerZ[i];
                float q = Parallax[i] * depth / d;
                float rel = -q * c.x;
                rel -= period[i] * Mathf.Floor(rel / period[i] + .5f);
                float half = Tan15 * depth;
                layers[i].position = new Vector3(c.x + rel, c.y + BaseFrac[i] * half, LayerZ[i]);
                layers[i].localScale = new Vector3(1f, half, 1f);
            }
        }

        public void Dispose()
        {
            foreach (var o in owned) if (o) Object.Destroy(o);
            owned.Clear();
            if (root) Object.Destroy(root.gameObject);
        }
    }
}
