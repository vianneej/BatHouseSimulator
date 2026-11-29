using UnityEngine;

// Switches every terrain to the "Natural Paths" terrain shader when the game starts, so dirt paths look
// less like a repeating tile and their edges are ragged instead of a clean line.
//
// You don't have to add this to the scene: it creates itself on Play. The look is tuned on the shader's
// settings (see Assets/Materials/NaturalTerrain.mat). While playing, select a terrain's material to see
// the sliders, or edit NaturalTerrain.mat and add this component to a GameObject to use it instead.
//
// It only changes things while playing; the terrains in the scene file are not modified.
public class NaturalTerrainSetup : MonoBehaviour
{
    [Tooltip("Optional. Leave empty to build the material from the shader's default settings. " +
             "Assign Assets/Materials/NaturalTerrain.mat to use your own settings.")]
    public Material settings;

    private const string ShaderName = "BatHouse/Terrain Lit (Natural Paths)";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (FindFirstObjectByType<NaturalTerrainSetup>() != null) return;
        new GameObject("Natural Terrain Setup").AddComponent<NaturalTerrainSetup>();
    }

    private void Start()
    {
        Shader shader = settings != null ? settings.shader : Shader.Find(ShaderName);
        if (shader == null)
        {
            Debug.LogWarning("NaturalTerrainSetup: shader '" + ShaderName + "' not found, terrains left as they are.");
            return;
        }

        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            if (terrain.terrainData == null) continue;

            Material material = settings != null ? new Material(settings) : new Material(shader);
            // The shader works in metres; the terrain tells it how big it is.
            material.SetFloat("_TerrainSize", terrain.terrainData.size.x);
            terrain.materialTemplate = material;
        }
    }
}
