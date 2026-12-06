using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(-350)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Terrain), typeof(TerrainCollider))]
public sealed class LakeTerrainSurface : MonoBehaviour
{
    [SerializeField] private TerrainLayer grassLayer;

    private TerrainData runtimeCopy;
    private TerrainLayer fallbackLayer;
    private Texture2D fallbackTexture;

    private bool HasGrassTexture => grassLayer != null && grassLayer.diffuseTexture != null;

    private void Awake()
    {
        Terrain terrain = GetComponent<Terrain>();
        if (terrain.terrainData == null)
            return;

        if (terrain.materialTemplate == null && GraphicsSettings.currentRenderPipeline != null)
            terrain.materialTemplate = GraphicsSettings.currentRenderPipeline.defaultTerrainMaterial;

        TerrainLayer layer = HasGrassTexture ? grassLayer : CreateFallbackLayer();
        if (!NeedsGrass(terrain.terrainData, layer))
            return;

        // Apply the grass in Play Mode and builds without modifying the source TerrainData.
        runtimeCopy = Instantiate(terrain.terrainData);
        PaintGrass(runtimeCopy, layer);
        terrain.terrainData = runtimeCopy;
        GetComponent<TerrainCollider>().terrainData = runtimeCopy;
        terrain.Flush();
    }

    private static bool NeedsGrass(TerrainData data, TerrainLayer layer)
    {
        TerrainLayer[] layers = data.terrainLayers;
        return layers.Length != 1 || layers[0] != layer || data.alphamapTextureCount == 0;
    }

    private TerrainLayer CreateFallbackLayer()
    {
        const int size = 4;
        var pixels = new Color32[size * size];
        var grassGreen = new Color32(68, 128, 58, 255);
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = grassGreen;

        fallbackTexture = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            name = "Lake Grass Color",
            wrapMode = TextureWrapMode.Repeat
        };
        fallbackTexture.SetPixels32(pixels);
        fallbackTexture.Apply();

        fallbackLayer = new TerrainLayer
        {
            name = "Lake Grass Fallback",
            diffuseTexture = fallbackTexture,
            diffuseRemapMax = Vector4.one,
            tileSize = new Vector2(8f, 8f),
            smoothness = 0f
        };
        return fallbackLayer;
    }

#if UNITY_EDITOR
    public TerrainData BakeGrass()
    {
        Terrain terrain = GetComponent<Terrain>();
        TerrainData data = terrain.terrainData;
        if (data == null || !HasGrassTexture || !NeedsGrass(data, grassLayer))
            return null;

        PaintGrass(data, grassLayer);
        terrain.Flush();
        return data;
    }
#endif

    private static void PaintGrass(TerrainData data, TerrainLayer layer)
    {
        const int resolution = 32;
        var weights = new float[resolution, resolution, 1];
        for (int z = 0; z < resolution; z++)
            for (int x = 0; x < resolution; x++)
                weights[z, x, 0] = 1f;

        data.terrainLayers = new[] { layer };
        data.alphamapResolution = resolution;
        data.SetAlphamaps(0, 0, weights);
    }

    private void OnDestroy()
    {
        if (runtimeCopy != null)
            Destroy(runtimeCopy);
        if (fallbackLayer != null)
            Destroy(fallbackLayer);
        if (fallbackTexture != null)
            Destroy(fallbackTexture);
    }
}
