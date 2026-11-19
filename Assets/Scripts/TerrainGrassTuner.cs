using System.Collections.Generic;
using UnityEngine;

// Sets the terrain grass (Paint Details) to an exact height in meters, no matter what the
// detail settings on the terrain currently say. By default the tallest grass reaches the
// VR player's knee, taking the rig's Player Scale into account.
//
// While playing it only changes things temporarily (the terrain goes back when play stops).
// To make it permanent, so the Scene view matches too: right-click this component's header
// and choose "Apply grass height to terrains now".
public class TerrainGrassTuner : MonoBehaviour
{
    [Header("Height")]
    [Tooltip("Knee height of a real adult, in meters. Grass is never taller than this.")]
    public float kneeHeight = 0.5f;
    [Tooltip("Multiply the knee height by the VR rig's Player Scale, so 'knee high' matches what the player sees.")]
    public bool matchPlayerScale = true;
    [Tooltip("Shortest grass as a fraction of the tallest, for some natural variation.")]
    [Range(0.2f, 1f)] public float shortestFraction = 0.6f;
    [Tooltip("Width relative to height. 1 keeps the grass mesh's original proportions.")]
    [Range(0.5f, 2f)] public float widthRatio = 1.1f;

    [Header("Drawing")]
    [Tooltip("How far away grass is drawn, in meters. Fog hides where it stops. Higher costs frame rate in VR.")]
    [Range(20f, 250f)] public float drawDistance = 110f;
    [Tooltip("Grass density, 0..1.")]
    [Range(0f, 1f)] public float density = 1f;

    [Header("Wind")]
    [Tooltip("Also tells the Windy Grass material how tall the grass is, so the tips sway fully and the roots stay put.")]
    public Material windyGrassMaterial;

    private struct Saved
    {
        public Terrain terrain;
        public DetailPrototype[] prototypes;
        public float distance;
        public float density;
    }

    private readonly List<Saved> saved = new List<Saved>();
    private bool needsApply;

    // The tallest the grass should be, in world meters.
    public float TargetHeight
    {
        get
        {
            float scale = 1f;
            if (matchPlayerScale)
            {
                VRPlayerRig rig = FindFirstObjectByType<VRPlayerRig>();
                if (rig != null) scale = rig.playerScale;
            }
            return kneeHeight * scale;
        }
    }

    // Start (not OnEnable) so every terrain in the scene has registered itself first.
    private void Start()
    {
        needsApply = true;
    }

    private void OnEnable()
    {
        needsApply = true;
    }

    private void OnDisable()
    {
        Restore();
    }

    // Lets you tweak the values during play and see the change on the next frame.
    private void OnValidate()
    {
        needsApply = true;
    }

    private void Update()
    {
        if (needsApply && Application.isPlaying)
        {
            needsApply = false;
            Restore();
            foreach (Terrain terrain in Terrain.activeTerrains)
            {
                if (terrain.terrainData == null) continue;
                saved.Add(new Saved
                {
                    terrain = terrain,
                    prototypes = Copy(terrain.terrainData.detailPrototypes),
                    distance = terrain.detailObjectDistance,
                    density = terrain.detailObjectDensity,
                });
                ApplyTo(terrain);
            }
        }
    }

    private void ApplyTo(Terrain terrain)
    {
        float tallest = TargetHeight;
        TerrainData data = terrain.terrainData;
        DetailPrototype[] prototypes = Copy(data.detailPrototypes);

        foreach (DetailPrototype p in prototypes)
        {
            // Mesh grass: heights are multipliers of the mesh's own height.
            // Texture grass: heights are already in meters.
            float meshHeight = p.usePrototypeMesh ? MeshTopHeight(p.prototype) : 1f;
            if (meshHeight <= 0.0001f) continue;

            float maxMultiplier = tallest / meshHeight;
            p.maxHeight = maxMultiplier;
            p.minHeight = maxMultiplier * shortestFraction;
            p.maxWidth = p.maxHeight * widthRatio;
            p.minWidth = p.minHeight * widthRatio;
        }

        data.detailPrototypes = prototypes;
        terrain.detailObjectDistance = drawDistance;
        terrain.detailObjectDensity = density;

        if (windyGrassMaterial != null && windyGrassMaterial.HasProperty("_GrassHeight"))
        {
            windyGrassMaterial.SetFloat("_GrassHeight", tallest);
        }
    }

    // Height of the top of a grass prefab above its pivot (where it touches the ground), in meters.
    private static float MeshTopHeight(GameObject prefab)
    {
        if (prefab == null) return 0f;

        float top = 0f;
        foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null) continue;
            Bounds b = filter.sharedMesh.bounds;
            // Bring each corner into the prefab root's space to include child offsets/rotations/scale.
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z);
                Vector3 inRoot = prefab.transform.InverseTransformPoint(filter.transform.TransformPoint(corner));
                top = Mathf.Max(top, inRoot.y * prefab.transform.localScale.y);
            }
        }
        return top;
    }

    // TerrainData is an asset, so in the Editor changes made while playing would stick. Put them back.
    private void Restore()
    {
        foreach (Saved s in saved)
        {
            if (s.terrain == null || s.terrain.terrainData == null) continue;
            s.terrain.terrainData.detailPrototypes = s.prototypes;
            s.terrain.detailObjectDistance = s.distance;
            s.terrain.detailObjectDensity = s.density;
        }
        saved.Clear();
    }

    private static DetailPrototype[] Copy(DetailPrototype[] source)
    {
        var copy = new DetailPrototype[source.Length];
        for (int i = 0; i < source.Length; i++)
        {
            copy[i] = new DetailPrototype(source[i]);
        }
        return copy;
    }

#if UNITY_EDITOR
    // Permanently writes the knee-height settings into the terrain assets (undo-able with Ctrl+Z).
    [ContextMenu("Apply grass height to terrains now")]
    private void ApplyPermanently()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("TerrainGrassTuner: stop Play mode first, changes made while playing are undone on stop.", this);
            return;
        }

        foreach (Terrain terrain in FindObjectsByType<Terrain>(FindObjectsSortMode.None))
        {
            if (terrain.terrainData == null) continue;
            UnityEditor.Undo.RecordObject(terrain.terrainData, "Set grass to knee height");
            UnityEditor.Undo.RecordObject(terrain, "Set grass to knee height");
            if (windyGrassMaterial != null) UnityEditor.Undo.RecordObject(windyGrassMaterial, "Set grass to knee height");

            ApplyTo(terrain);

            UnityEditor.EditorUtility.SetDirty(terrain.terrainData);
            UnityEditor.EditorUtility.SetDirty(terrain);
            if (windyGrassMaterial != null) UnityEditor.EditorUtility.SetDirty(windyGrassMaterial);
        }
        Debug.Log($"TerrainGrassTuner: grass set to {TargetHeight:F2} m tall on all terrains. Save the project (Ctrl+S) to keep it.", this);
    }
#endif
}
