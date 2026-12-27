using System;
using System.Collections.Generic;
using MotorBrawl.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MotorBrawl.Scrap
{
    /// <summary>One flat-shaded, palette-mapped mesh per kind. Local forward is +Z, pivot is the box centre.</summary>
    public sealed class ScrapEnemyMeshFactory : IDisposable
    {
        private const int Ink = 0, Steel = 1, Silver = 2, Glass = 3, White = 4, Gold = 5, Yellow = 6,
            Rust = 7, Purple = 8, Red = 9, Olive = 10, Green = 11, Crimson = 12, Cyan = 13,
            Pink = 14, Blue = 15, Orange = 16, Mint = 17;

        private readonly ScrapAssets _assets = new ScrapAssets();
        private readonly Mesh[] _meshes = new Mesh[(int)ScrapEnemyKind.EscortTruck + 1];

        public Material SharedMaterial { get; }
        public Material HitFlashMaterial { get; }

        public ScrapEnemyMeshFactory()
        {
            var palette = _assets.Own(new Texture2D(8, 8, TextureFormat.RGBA32, false)
            {
                name = "Scrap '98 Palette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            });
            int[] swatches =
            {
                0x100b23, 0x374364, 0xacc4d8, 0x17305c, 0xfff8de, 0xffb509, 0xfff20b, 0xda511c,
                0xaf38ff, 0xff241e, 0x889731, 0x29f547, 0xd60644, 0x0adbff, 0xff2887, 0x236fff,
                0xff670b, 0x6fffdf
            };
            for (int i = 0; i < swatches.Length; i++)
            {
                int rgb = swatches[i];
                palette.SetPixel(i % 8, i / 8, new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255));
            }
            palette.Apply(false, true);

            SharedMaterial = _assets.Paint("Scrap Fleet", Color.white);
            SharedMaterial.SetTexture(SharedMaterial.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex", palette);
            HitFlashMaterial = _assets.Paint("Scrap Hit", Color.white, true);

            var shape = new ScrapGeometry();
            for (int i = 0; i < _meshes.Length; i++)
            {
                var kind = (ScrapEnemyKind)i;
                Build(shape, kind);
                _meshes[i] = _assets.Own(shape.Finish("Scrap " + kind, true));
            }
        }

        public Mesh GetMesh(ScrapEnemyKind kind) => _meshes[(int)kind];
        public Vector3 GetColliderSize(ScrapEnemyKind kind) => GetMesh(kind).bounds.size;
        public void Dispose() => _assets.Dispose();

        private static void Build(ScrapGeometry g, ScrapEnemyKind kind)
        {
            switch (kind)
            {
                case ScrapEnemyKind.Rookie:
                    Axles(g, 1.8f, .34f, -.77f, .77f);
                    g.Box(Rust, 0, .58f, 0, 1.56f, .65f, 2.45f);
                    Cab(g, Rust, 0, .87f, -.25f, 1.46f, .7f, 1.68f);
                    g.Box(White, -.45f, .68f, 1.23f, .53f, .29f, .28f, Quaternion.Euler(0, 0, 19));
                    g.Box(Steel, .48f, .56f, 1.23f, .38f, .28f, .28f);
                    break;

                case ScrapEnemyKind.Sprinter:
                case ScrapEnemyKind.Fugitive:
                    bool getaway = kind == ScrapEnemyKind.Fugitive;
                    int paint = getaway ? Gold : Yellow;
                    float width = getaway ? 2f : 1.64f;
                    Axles(g, width, .33f, -1.02f, .95f);
                    g.Box(paint, 0, .55f, 0, width - .22f, .51f, 3.32f, Quaternion.Euler(6, 0, 0));
                    g.Box(Glass, 0, .86f, -.24f, width * .73f, .54f, 1.56f, Quaternion.identity, .64f);
                    if (getaway)
                    {
                        for (int s = -1; s <= 1; s += 2)
                        {
                            g.Box(Yellow, s * .72f, .93f, -.99f, .32f, .55f, 1.5f, Quaternion.Euler(16, 0, 0));
                            g.Box(Mint, s * .47f, .56f, 1.58f, .52f, .27f, .28f);
                        }
                        g.Box(Gold, 0, 1.16f, -.27f, .43f, .27f, 1.15f);
                    }
                    else
                    {
                        g.Box(Ink, 0, 1.14f, -1.36f, .65f, .64f, .36f);
                        g.Box(Yellow, 0, 1.54f, -1.36f, 2.25f, .29f, .61f);
                        g.Box(Ink, 0, .68f, 1.12f, .34f, .26f, .92f, Quaternion.Euler(6, 0, 0));
                    }
                    break;

                case ScrapEnemyKind.Hunter:
                    Axles(g, 2f, .4f, -.96f, .85f);
                    g.Box(Purple, 0, .67f, 0, 1.75f, .7f, 2.85f);
                    Cab(g, Purple, 0, .98f, .25f, 1.61f, .78f, 1.22f);
                    g.Box(Ink, 0, 1.04f, -.91f, 1.33f, .26f, .86f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        g.Box(Purple, s * .74f, 1.15f, -.9f, .27f, .42f, 1.08f);
                        g.Drum(White, s * .65f, .98f, 1.65f, .33f, .13f, 1.27f, 5, Quaternion.Euler(68, s * 12, 0));
                    }
                    break;

                case ScrapEnemyKind.Kamikaze:
                    Axles(g, 1.62f, .32f, -.68f, .68f);
                    g.Box(Red, 0, .55f, 0, 1.43f, .59f, 2.24f);
                    g.Box(Glass, 0, .92f, .71f, 1.13f, .46f, .62f, Quaternion.identity, .7f);
                    g.Drum(Ink, 0, 1.06f, -.26f, .43f, .86f, .64f, 10);
                    g.Drum(Red, 0, 1.48f, -.26f, .87f, .87f, .29f, 10);
                    g.Drum(Ink, 0, 1.91f, -.26f, .86f, .43f, .64f, 10);
                    g.Box(Gold, .12f, 2.4f, -.26f, .28f, .62f, .28f, Quaternion.Euler(0, 0, -32));
                    g.Box(Orange, .32f, 2.7f, -.26f, .42f, .4f, .42f, Quaternion.Euler(0, 45, 28));
                    break;

                case ScrapEnemyKind.Tank:
                    for (int s = -1; s <= 1; s += 2)
                    {
                        g.Box(Ink, s * 1.21f, .53f, -.08f, .73f, 1.06f, 3.7f);
                        for (int j = -2; j <= 2; j++)
                            g.Box(Steel, s * 1.21f, 1.06f, j * .72f, .76f, .28f, .42f);
                    }
                    g.Box(Olive, 0, 1, 0, 2.42f, 1.32f, 3.4f, Quaternion.identity, .76f);
                    g.Drum(Olive, 0, 1.88f, -.38f, .93f, .77f, .57f, 8);
                    g.Box(Glass, 0, 1.92f, .41f, 1.24f, .3f, .39f);
                    g.Box(Silver, 0, .71f, 1.99f, 3.52f, 1.23f, .47f, Quaternion.Euler(-19, 0, 0));
                    g.Box(Gold, 0, 1.29f, 1.79f, 3.57f, .29f, .51f);
                    break;

                case ScrapEnemyKind.Mechanic:
                    Axles(g, 2, .37f, -.95f, .95f);
                    g.Box(Green, 0, .63f, 0, 1.77f, .69f, 3.04f);
                    Cab(g, White, 0, .98f, .64f, 1.73f, 1.06f, 1.55f);
                    g.Box(Green, 0, 2.1f, .63f, 1.02f, .29f, .34f);
                    g.Box(Green, 0, 2.11f, .63f, .34f, .3f, 1.03f);
                    g.Box(White, 0, 1.43f, -.62f, .72f, 1.22f, .68f);
                    g.Box(Green, 0, 2.18f, -1.03f, .42f, .43f, 1.89f, Quaternion.Euler(28, 0, 0));
                    g.Box(Gold, 0, 2.3f, -1.82f, .35f, .78f, .36f);
                    break;

                case ScrapEnemyKind.Rammer:
                    Axles(g, 2.4f, .45f, -1.03f, .57f);
                    g.Box(Crimson, 0, .76f, -.26f, 2.24f, 2.78f, .92f, Quaternion.Euler(90, 0, 0), .56f);
                    Cab(g, Crimson, 0, 1.1f, -.64f, 1.52f, .73f, 1.41f);
                    for (int s = -1; s <= 1; s += 2)
                        g.Box(Red, s * .74f, 1.03f, .03f, .51f, .57f, 2.62f, Quaternion.Euler(0, -s * 24, 0));
                    g.Drum(Silver, 0, .84f, 1.56f, .77f, .14f, 1.95f, 4, Quaternion.Euler(90, 0, 0));
                    break;

                case ScrapEnemyKind.Guardian:
                    g.Drum(Ink, 0, .37f, 0, 1, 1.31f, .74f, 10);
                    g.Drum(Cyan, 0, .87f, 0, 1.46f, 1.19f, .44f, 10);
                    g.Drum(Steel, 0, 1.29f, 0, .42f, .42f, .58f, 6);
                    g.Drum(Cyan, 0, 1.72f, 0, .48f, 1.14f, .64f, 10, Quaternion.Euler(24, 0, 0));
                    g.Drum(White, 0, 2.05f, .15f, .63f, .33f, .34f, 8, Quaternion.Euler(24, 0, 0));
                    break;

                case ScrapEnemyKind.Splitter:
                    g.Box(Silver, 0, .64f, 0, .83f, .6f, 1.75f);
                    Mini(g, -.66f, Pink);
                    Mini(g, .66f, Green);
                    break;
                case ScrapEnemyKind.Mini:
                    Mini(g, 0, Pink);
                    break;

                case ScrapEnemyKind.Titan:
                    Axles(g, 4.8f, .84f, -1.97f, 1.86f);
                    Axles(g, 4.8f, .84f, -.22f);
                    g.Box(Steel, 0, 1.39f, 0, 3.98f, 1.42f, 5.94f);
                    Cab(g, Gold, 0, 2, 1.84f, 3.24f, 1.64f, 2.18f);
                    g.Box(Ink, 0, 2.24f, -1.11f, 4.38f, .54f, 3.83f);
                    g.Box(Steel, 0, 2.94f, -2.91f, 4.46f, 1.46f, .43f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        g.Box(Steel, s * 2f, 2.96f, -1.17f, .52f, 1.53f, 3.84f, Quaternion.Euler(0, 0, -s * 10));
                        g.Drum(Ink, s * 1.57f, 3.36f, .59f, .35f, .35f, 2.71f, 8);
                        g.Drum(Gold, s * 1.57f, 4.44f, .59f, .4f, .4f, .32f, 8);
                    }
                    g.Box(Ink, 0, 1.53f, 3, 4.45f, .92f, .51f);
                    for (int j = -2; j <= 2; j++)
                    {
                        g.Box(Yellow, j * .82f, 1.53f, 3.1f, .41f, .99f, .59f, Quaternion.Euler(0, 0, -28));
                        g.Box(Yellow, j * .82f, 3.7f, -2.91f, .44f, .28f, .55f, Quaternion.Euler(0, -25, 0));
                    }
                    break;

                case ScrapEnemyKind.Convoy:
                case ScrapEnemyKind.EscortTruck:
                    bool ally = kind == ScrapEnemyKind.EscortTruck;
                    int hull = ally ? Blue : Steel;
                    int trim = ally ? Gold : Red;
                    Axles(g, 3.6f, .63f, -2.08f, -.65f, 1.91f);
                    g.Box(hull, 0, 1.06f, 0, 3.06f, 1.08f, 5.74f);
                    Cab(g, hull, 0, 1.53f, 1.9f, 2.87f, 1.51f, 1.78f);
                    g.Box(hull, 0, 2.19f, -.99f, 3.22f, 1.84f, 3.68f, Quaternion.identity, .88f);
                    for (int j = -1; j <= 1; j++)
                        g.Box(trim, 0, 2.39f, -.99f + j * 1.35f, 3.31f, 1.73f, .36f, Quaternion.identity, .91f);
                    g.Box(trim, 0, 1.01f, 2.86f, 3.24f, .53f, .48f);
                    if (ally) g.Box(Gold, 0, 3.28f, -.99f, .53f, .31f, 2.12f);
                    break;

                case ScrapEnemyKind.Boss:
                    Axles(g, 5, .96f, -2.48f, -.43f, 1.56f);
                    g.Box(Ink, 0, 1.66f, -.82f, 4.27f, 1.62f, 5.34f);
                    Cab(g, Crimson, 0, 2.35f, -.58f, 3.78f, 1.94f, 2.82f);
                    g.Box(Orange, 0, 3.31f, .62f, 2.95f, .45f, .62f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        g.Drum(Steel, s * 1.5f, 3.51f, -2.61f, .66f, .66f, 2.98f, 8);
                        g.Drum(Orange, s * 1.5f, 4.93f, -2.61f, .42f, .42f, .26f, 8);
                        g.Box(Crimson, s * 1.82f, 1.77f, 2.07f, 1.13f, 2.55f, 2.85f, Quaternion.Euler(0, s * 4, 0));
                        for (int j = 0; j < 3; j++)
                            g.Drum(White, s * .95f, 2, 1.47f + j * .79f, .55f, .15f, 1.37f, 4,
                                Quaternion.Euler(0, 0, s * 90));
                    }
                    break;
            }
        }

        private static void Mini(ScrapGeometry g, float x, int paint)
        {
            g.Box(Ink, x, .27f, 0, 1.15f, .54f, 1.37f);
            g.Box(paint, x, .58f, 0, 1.04f, .62f, 1.93f);
            Cab(g, paint, x, .82f, -.21f, .97f, .52f, 1.06f);
            g.Box(White, x, .64f, .93f, .56f, .28f, .29f);
        }

        private static void Cab(ScrapGeometry g, int paint, float x, float y, float z, float w, float h, float d)
        {
            g.Box(Glass, x, y + h * .43f, z, w, h * .86f, d, Quaternion.identity, .76f);
            g.Box(paint, x, y + h - .14f, z, w * .85f, .28f, d * .85f);
        }

        private static void Axles(ScrapGeometry g, float width, float radius, params float[] centres)
        {
            float thickness = Mathf.Max(.32f, radius * .9f);
            foreach (float z in centres)
                for (int s = -1; s <= 1; s += 2)
                    g.Drum(Ink, s * (width - thickness) * .5f, radius, z, radius, radius, thickness, 8,
                        Quaternion.Euler(0, 0, 90));
        }
    }

    // Only assets we create go here. Theme sprites and particle cache entries belong to their providers.
    internal sealed class ScrapAssets : IDisposable
    {
        private readonly List<Object> _ownedAssets = new List<Object>();

        internal T Own<T>(T asset) where T : Object
        {
            _ownedAssets.Add(asset);
            return asset;
        }

        internal Material Paint(string name, Color color, bool unlit = false)
        {
            Shader shader = unlit ? Shader.Find("Universal Render Pipeline/Unlit")
                : Shader.Find("MotorBrawl/URP/CarToonOutline") ?? Shader.Find("MotorBrawl/URP/WorldToonCel")
                    ?? Shader.Find("Universal Render Pipeline/Lit");
            var paint = Own(new Material(shader ?? Shader.Find("Standard")) { name = name });
            paint.SetColor(paint.HasProperty("_BaseColor") ? "_BaseColor" : "_Color", color);
            return paint;
        }

        public void Dispose()
        {
            for (int i = _ownedAssets.Count - 1; i >= 0; i--)
            {
                if (Application.isPlaying) Object.Destroy(_ownedAssets[i]);
                else Object.DestroyImmediate(_ownedAssets[i]);
            }
            _ownedAssets.Clear();
        }
    }

    // Build-time only. Each face has a hard normal and samples the centre of one palette texel.
    internal sealed class ScrapGeometry
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<int> _indices = new List<int>();
        private readonly List<Vector2> _uv = new List<Vector2>();

        private void Face(int color, Vector3 a, Vector3 b, Vector3 c, Vector3? d = null)
        {
            int start = _vertices.Count;
            _vertices.Add(a);
            _vertices.Add(b);
            _vertices.Add(c);
            _indices.Add(start);
            _indices.Add(start + 1);
            _indices.Add(start + 2);
            if (d.HasValue)
            {
                _vertices.Add(d.Value);
                _indices.Add(start);
                _indices.Add(start + 2);
                _indices.Add(start + 3);
            }
            var uv = new Vector2((color % 8 + .5f) / 8f, (color / 8 + .5f) / 8f);
            while (_uv.Count < _vertices.Count) _uv.Add(uv);
        }

        internal void Box(int color, float x, float y, float z, float w, float h, float d,
            Quaternion? orientation = null, float roof = 1f)
        {
            Vector3 centre = new Vector3(x, y, z);
            Quaternion rotation = orientation ?? Quaternion.identity;
            Vector3 right = rotation * Vector3.right * (w * .5f);
            Vector3 up = rotation * Vector3.up * (h * .5f);
            Vector3 front = rotation * Vector3.forward * (d * .5f);
            Vector3 a = centre - up - right - front, b = centre - up + right - front;
            Vector3 c = centre - up + right + front, e = centre - up - right + front;
            Vector3 f = centre + up - (right + front) * roof, g = centre + up + (right - front) * roof;
            Vector3 j = centre + up + (right + front) * roof, k = centre + up + (front - right) * roof;
            Face(color, a, b, c, e);
            Face(color, f, k, j, g);
            Face(color, a, f, g, b);
            Face(color, b, g, j, c);
            Face(color, c, j, k, e);
            Face(color, e, k, f, a);
        }

        internal void Drum(int color, float x, float y, float z, float bottom, float top, float height,
            int sides, Quaternion? orientation = null, float bore = 0)
        {
            Quaternion rotation = orientation ?? Quaternion.identity;
            Vector3 half = rotation * Vector3.up * (height * .5f);
            Vector3 low = new Vector3(x, y, z) - half, high = low + 2 * half;
            Vector3 u = rotation * Vector3.right;
            for (int i = 1; i <= sides; i++)
            {
                float angle = 2f * Mathf.PI * i / sides;
                Vector3 v = rotation * new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 a = low + bottom * u, b = low + bottom * v, c = high + top * v, d = high + top * u;
                Face(color, a, d, c, b);
                if (bore > 0)
                {
                    Vector3 p = low + bore * u, q = low + bore * v, r = high + bore * v, s = high + bore * u;
                    Face(color, p, q, r, s);
                    Face(color, p, a, b, q);
                    Face(color, s, r, c, d);
                }
                else
                {
                    Face(color, low, a, b);
                    Face(color, high, c, d);
                }
                u = v;
            }
        }

        internal Mesh Finish(string name, bool centre = false)
        {
            if (centre)
            {
                var bounds = new Bounds(_vertices[0], Vector3.zero);
                foreach (Vector3 v in _vertices) bounds.Encapsulate(v);
                for (int i = 0; i < _vertices.Count; i++) _vertices[i] -= bounds.center;
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uv);
            mesh.SetTriangles(_indices, 0);
            mesh.RecalculateNormals();
            _vertices.Clear();
            _indices.Clear();
            _uv.Clear();
            return mesh;
        }
    }
}
