using UnityEngine;

public class TerrainHeightmapBaker : MonoBehaviour
{
    public Terrain targetTerrain;
    public Texture2D heightmap;

    public float terrainWidth = 500f;
    public float terrainLength = 500f;
    public float maxHeight = 100f;

    [Range(0f, 5f)]
    public float heightMultiplier = 1f;

    public AnimationCurve heightCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    [ContextMenu("Terrain Sculpting")]
    public void BakeTerrain()
    {
        if (targetTerrain == null || heightmap == null)
        {
            return;
        }

        TerrainData tData = targetTerrain.terrainData;
        int resolution = tData.heightmapResolution;

        float[,] heights = new float[resolution, resolution];

        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float u = (float)x / (resolution - 1);
                float v = (float)y / (resolution - 1);

                float rawHeight = heightmap.GetPixelBilinear(u, v).r;

                float curvedHeight = heightCurve.Evaluate(rawHeight);

                float finalHeight = curvedHeight * heightMultiplier;
                heights[y, x] = Mathf.Clamp01(finalHeight);
            }
        }

        tData.SetHeights(0, 0, heights);
        tData.size = new Vector3(terrainWidth, maxHeight, terrainLength);
    }

    public TerrainLayer grassLayer;
    public TerrainLayer rockLayer;
    public TerrainLayer snowLayer;

    [ContextMenu("TerrainPainting")]
    public void AutoPaintTerrain()
    {
        if (targetTerrain == null || grassLayer == null || rockLayer == null || snowLayer == null)
        {
            return;
        }

        TerrainData tData = targetTerrain.terrainData;

        tData.terrainLayers = new TerrainLayer[] { grassLayer, rockLayer, snowLayer };

        int alphaRes = tData.alphamapResolution;
        float[,,] splatmapData = new float[alphaRes, alphaRes, 3];

        for (int y = 0; y < alphaRes; y++)
        {
            for (int x = 0; x < alphaRes; x++)
            {
                float normX = (float)x / (alphaRes - 1);
                float normY = (float)y / (alphaRes - 1);

                float steepness = tData.GetSteepness(normX, normY);
                float height = tData.GetInterpolatedHeight(normX, normY);
                float grassWeight = 1f;
                float rockWeight = 0f;
                float snowWeight = 0f;

                if (steepness > 30f)
                {
                    rockWeight = steepness / 90f;
                    grassWeight = 1f - rockWeight;
                }

                if (height > maxHeight * 0.8f)
                {
                    snowWeight = (height - (maxHeight * 0.8f)) / (maxHeight * 0.2f);
                    rockWeight *= 1f - snowWeight;
                    grassWeight *= 1f - snowWeight;
                }

                float total = grassWeight + rockWeight + snowWeight;

                splatmapData[y, x, 0] = grassWeight / total;
                splatmapData[y, x, 1] = rockWeight / total;
                splatmapData[y, x, 2] = snowWeight / total;
            }
        }

        tData.SetAlphamaps(0, 0, splatmapData);
    }
}