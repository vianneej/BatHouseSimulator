using System.Collections.Generic;
using UnityEngine;

// Fake forest on the horizon. Builds a few rings of tree silhouettes around the player,
// each ring farther out, taller and hazier than the last, so it reads as depth.
// The tree texture is generated at runtime, so there's nothing to paint or import.
// The rings follow the camera sideways (like a skybox), so the player can never reach them.
[ExecuteAlways]
public class DistantTreeline : MonoBehaviour
{
    [System.Serializable]
    public class Layer
    {
        [Tooltip("Distance from the player to this ring, in meters. Keep below the camera's far clip plane.")]
        public float radius = 300f;
        [Tooltip("Height of the tallest trees in this ring, in meters.")]
        public float height = 45f;
        [Tooltip("Silhouette color. Farther rings should be lighter and closer to the sky color.")]
        public Color color = new Color(0.06f, 0.08f, 0.07f);
        [Tooltip("How many times the tree pattern repeats around the ring. More = smaller-looking trees.")]
        public int repeats = 6;
        public int seed = 1;
    }

    [Tooltip("Material using Universal Render Pipeline/Unlit with Alpha Clipping on (TreelineSilhouette).")]
    public Material material;

    [Tooltip("Keep the rings centered on the camera so they always look far away.")]
    public bool followCamera = true;
    [Tooltip("How far the bottom of each ring goes below this object's height, to hide the terrain edge.")]
    public float sinkBelowGround = 30f;
    [Range(16, 256)] public int segments = 128;

    [Header("Tree shapes")]
    [Range(0f, 1f)] public float pineAmount = 0.6f;
    [Tooltip("Trees per repeat of the pattern.")]
    [Range(8, 200)] public int treesPerTile = 60;
    [Range(256, 4096)] public int textureWidth = 2048;
    [Range(64, 1024)] public int textureHeight = 256;

    public List<Layer> layers = new List<Layer>
    {
        new Layer { radius = 260f, height = 38f, color = new Color(0.05f, 0.07f, 0.06f), repeats = 7, seed = 11 },
        new Layer { radius = 320f, height = 55f, color = new Color(0.11f, 0.11f, 0.13f), repeats = 6, seed = 23 },
        new Layer { radius = 390f, height = 75f, color = new Color(0.20f, 0.16f, 0.21f), repeats = 5, seed = 37 },
    };

    private readonly List<GameObject> spawned = new List<GameObject>();
    private readonly List<Texture2D> textures = new List<Texture2D>();
    private readonly List<Mesh> meshes = new List<Mesh>();
    private bool dirty = true;

    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private void OnEnable()
    {
        dirty = true;
    }

    private void OnValidate()
    {
        // Can't create objects inside OnValidate, so rebuild on the next Update.
        dirty = true;
    }

    private void OnDisable()
    {
        Clear();
    }

    private void Update()
    {
        if (dirty)
        {
            dirty = false;
            Rebuild();
        }
    }

    private void LateUpdate()
    {
        if (!followCamera || !Application.isPlaying)
        {
            return;
        }

        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }

        Vector3 p = cam.transform.position;
        foreach (GameObject ring in spawned)
        {
            if (ring != null)
            {
                ring.transform.position = new Vector3(p.x, transform.position.y, p.z);
            }
        }
    }

    public void Rebuild()
    {
        Clear();

        if (material == null)
        {
            Debug.LogWarning("DistantTreeline: assign the TreelineSilhouette material.", this);
            return;
        }

        for (int i = 0; i < layers.Count; i++)
        {
            Layer layer = layers[i];

            Texture2D texture = MakeSilhouetteTexture(layer);
            Mesh mesh = MakeRingMesh(layer.radius, layer.height + sinkBelowGround, -sinkBelowGround, Mathf.Max(1, layer.repeats));
            textures.Add(texture);
            meshes.Add(mesh);

            var go = new GameObject("Treeline Ring " + (i + 1));
            go.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
            go.transform.SetParent(transform, false);

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = go.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            var block = new MaterialPropertyBlock();
            block.SetTexture(BaseMapId, texture);
            block.SetColor(BaseColorId, layer.color);
            meshRenderer.SetPropertyBlock(block);

            spawned.Add(go);
        }
    }

    private void Clear()
    {
        foreach (GameObject go in spawned) DestroySafe(go);
        foreach (Texture2D t in textures) DestroySafe(t);
        foreach (Mesh m in meshes) DestroySafe(m);
        spawned.Clear();
        textures.Clear();
        meshes.Clear();
    }

    private static void DestroySafe(Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }

    // Open cylinder facing inward. U wraps around `repeats` times, V goes bottom (0) to top (1).
    private Mesh MakeRingMesh(float radius, float totalHeight, float bottomY, int repeats)
    {
        int n = segments;
        var vertices = new Vector3[(n + 1) * 2];
        var uvs = new Vector2[vertices.Length];
        var normals = new Vector3[vertices.Length];
        var triangles = new int[n * 6];

        for (int i = 0; i <= n; i++)
        {
            float t = (float)i / n;
            float angle = t * Mathf.PI * 2f;
            var dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));

            vertices[i * 2] = dir * radius + Vector3.up * bottomY;
            vertices[i * 2 + 1] = dir * radius + Vector3.up * (bottomY + totalHeight);
            uvs[i * 2] = new Vector2(t * repeats, 0f);
            uvs[i * 2 + 1] = new Vector2(t * repeats, 1f);
            normals[i * 2] = -dir;
            normals[i * 2 + 1] = -dir;
        }

        for (int i = 0; i < n; i++)
        {
            int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
            int k = i * 6;
            // Wound so the inside faces the player (the material is double-sided anyway).
            triangles[k] = a; triangles[k + 1] = c; triangles[k + 2] = b;
            triangles[k + 3] = b; triangles[k + 4] = c; triangles[k + 5] = d;
        }

        var mesh = new Mesh { name = "Treeline Ring", hideFlags = HideFlags.DontSave };
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.normals = normals;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    // White silhouette of pines and round-topped trees on a transparent background.
    // Tiles left-to-right. The ring's color comes from the layer, not the texture.
    private Texture2D MakeSilhouetteTexture(Layer layer)
    {
        int w = textureWidth, h = textureHeight;
        int seed = layer.seed;

        // The ring's bottom part is sunk below the ground, so the trees start this far up the texture.
        float groundV = sinkBelowGround / (sinkBelowGround + Mathf.Max(1f, layer.height));
        float maxHeight = 1f - groundV;

        var top = new float[w]; // tree-top height per column, 0..1 of the texture
        var random = new System.Random(seed);
        for (int x = 0; x < w; x++)
        {
            // Low uneven canopy everywhere so there are no gaps of open sky at the base.
            float u = (float)x / w;
            top[x] = groundV + maxHeight * (0.18f + 0.06f * Mathf.Sin(u * Mathf.PI * 2f * 3f + seed));
        }

        for (int i = 0; i < treesPerTile; i++)
        {
            float cx = (float)random.NextDouble() * w;
            float treeHeight = maxHeight * Mathf.Lerp(0.35f, 1f, (float)random.NextDouble());
            bool pine = random.NextDouble() < pineAmount;
            float halfWidth = pine ? treeHeight * h * 0.22f : treeHeight * h * 0.35f;

            int x0 = Mathf.FloorToInt(cx - halfWidth);
            int x1 = Mathf.CeilToInt(cx + halfWidth);
            for (int px = x0; px <= x1; px++)
            {
                float dx = Mathf.Abs(px - cx) / halfWidth; // 0 at trunk, 1 at edge
                if (dx > 1f) continue;

                float shape = pine
                    ? 1f - dx                               // pointed cone
                    : Mathf.Sqrt(1f - dx * dx) * 0.45f + 0.55f; // rounded crown
                float y = groundV + treeHeight * shape;

                int wrapped = ((px % w) + w) % w; // wrap so the texture tiles
                if (y > top[wrapped]) top[wrapped] = y;
            }
        }

        var pixels = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (float)y / (h - 1);
            // Slightly darker toward the ground for a bit of depth.
            byte shade = (byte)Mathf.Lerp(150f, 255f, Mathf.Clamp01((v - groundV) / Mathf.Max(0.001f, maxHeight)));
            for (int x = 0; x < w; x++)
            {
                byte alpha = v <= top[x] ? (byte)255 : (byte)0;
                pixels[y * w + x] = new Color32(shade, shade, shade, alpha);
            }
        }

        var texture = new Texture2D(w, h, TextureFormat.RGBA32, true)
        {
            name = "Treeline Silhouette",
            wrapModeU = TextureWrapMode.Repeat,
            wrapModeV = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            anisoLevel = 4,
            hideFlags = HideFlags.DontSave,
        };
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return texture;
    }
}
