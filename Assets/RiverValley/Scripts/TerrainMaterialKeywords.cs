using UnityEngine;

namespace RiverValley
{
    /// <summary>
    /// HDRP's TerrainLit material only gets its layer keywords (8 layers, mask maps, normal maps) from the
    /// terrain inspector UI, and material re-validation on import strips them again. This re-applies them
    /// whenever the terrain is enabled, in edit mode and play mode.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(Terrain))]
    public class TerrainMaterialKeywords : MonoBehaviour
    {
        public string[] keywords = { "_NORMALMAP", "_MASKMAP", "_TERRAIN_8_LAYERS" };

        void OnEnable() => Apply();
        void OnValidate() => Apply();

        public void Apply()
        {
            var terrain = GetComponent<Terrain>();
            var mat = terrain != null ? terrain.materialTemplate : null;
            if (mat == null) return;
            foreach (var k in keywords) mat.EnableKeyword(k);
        }
    }
}
