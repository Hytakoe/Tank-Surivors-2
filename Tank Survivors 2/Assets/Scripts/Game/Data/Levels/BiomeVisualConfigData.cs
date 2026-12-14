using UnityEngine;

namespace Game.Data
{
    [CreateAssetMenu(menuName = "TS2/Levels/Biome Visual Config", fileName = "BiomeConfig")]
    public sealed class BiomeVisualConfigData : ScriptableObject
    {
        public string biomeId;
        public LocalizedText biomeName;

        [Header("Environment Prefabs (10x10m Tiles & Props)")]
        public GameObject floorTilePrefab;
        public GameObject[] obstaclePrefabs;
        public GameObject[] explosiveObstaclePrefabs;
        public GameObject[] decorPrefabs;

        [Header("Atmosphere (URP WebGL)")]
        public Color fogColor = new Color(0.12f, 0.14f, 0.18f);
        public float fogDensity = 0.012f;
        public Color directionalLightColor = new Color(1f, 0.96f, 0.90f);
        public float directionalLightIntensity = 1.15f;
        public float obstacleDensityPerChunk = 0.7f;
        public float decorDensityPerChunk = 1.8f;
    }
}
