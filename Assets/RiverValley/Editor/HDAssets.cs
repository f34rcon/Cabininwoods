using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace RiverValley.EditorTools
{
    /// <summary>Imports the downloaded CC0 assets (Poly Haven / ambientCG) for HDRP: texture import settings,
    /// packed HDRP mask maps, HDRP Lit / LitTessellation materials, and metre-scale baked model meshes.</summary>
    public static class HDAssets
    {
        public const string Ext = "Assets/RiverValley/External";
        public const string Der = Ext + "/Derived";
        public const string PHTex = Ext + "/PolyHaven/Textures";
        public const string PHMod = Ext + "/PolyHaven/Models";

        static string Abs(string p) => Path.Combine(Directory.GetCurrentDirectory(), p);

        public static Texture2D Tex(string path, bool linear = false, bool normal = false, bool alpha = false, bool readable = false, bool keepAlpha = false)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) throw new System.Exception("Missing texture: " + path);
            bool dirty = false;
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != type) { ti.textureType = type; dirty = true; }
            bool srgb = !linear && !normal;
            if (ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; dirty = true; }
            if (ti.isReadable != readable) { ti.isReadable = readable; dirty = true; }
            var asrc = alpha || keepAlpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            if (ti.alphaSource != asrc) { ti.alphaSource = asrc; dirty = true; }
            if (ti.alphaIsTransparency != alpha) { ti.alphaIsTransparency = alpha; dirty = true; }
            if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; dirty = true; }
            if (ti.anisoLevel != 8) { ti.anisoLevel = 8; dirty = true; }
            if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
            if (dirty) ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Color[] Read(string path, int size, bool linear)
        {
            var t = Tex(path, linear: linear, readable: true);
            Color[] px;
            if (t.width == size && t.height == size) px = t.GetPixels();
            else
            {
                px = new Color[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = t.GetPixelBilinear((x + 0.5f) / size, (y + 0.5f) / size);
            }
            Tex(path, linear: linear, readable: false);
            return px;
        }

        static void WritePng(string path, int size, Color32[] px)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            t.SetPixels32(px); t.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(Abs(path)));
            File.WriteAllBytes(Abs(path), t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        /// <summary>HDRP mask map: R metallic (0), G ambient occlusion, B height/detail mask, A smoothness (1 - roughness).</summary>
        public static Texture2D Mask(string name, string roughPath, string aoPath = null, string heightPath = null, int size = 2048)
        {
            string outPath = $"{Der}/{name}_Mask.png";
            if (!File.Exists(Abs(outPath)))
            {
                var rough = Read(roughPath, size, true);
                var ao = aoPath != null ? Read(aoPath, size, true) : null;
                var hgt = heightPath != null ? Read(heightPath, size, true) : null;
                var outPx = new Color32[size * size];
                for (int i = 0; i < outPx.Length; i++)
                {
                    float s = 1f - rough[i].r;
                    float a = ao != null ? ao[i].r : 1f;
                    float h = hgt != null ? hgt[i].r : 0.5f;
                    outPx[i] = new Color32(0, (byte)(a * 255), (byte)(Mathf.Clamp01(h) * 255), (byte)(Mathf.Clamp01(s) * 255));
                }
                WritePng(outPath, size, outPx);
            }
            return Tex(outPath, linear: true, keepAlpha: true);
        }

        /// <summary>Combines a colour map with a separate opacity map into one RGBA base map (for alpha-clipped foliage).</summary>
        public static Texture2D BaseWithAlpha(string name, string colorPath, string alphaPath, int size = 2048)
        {
            string outPath = $"{Der}/{name}_BaseAlpha.png";
            if (!File.Exists(Abs(outPath)))
            {
                var c = Read(colorPath, size, false);
                var a = Read(alphaPath, size, true);
                var outPx = new Color32[size * size];
                for (int i = 0; i < outPx.Length; i++)
                {
                    var col = c[i];
                    outPx[i] = new Color32((byte)(col.r * 255), (byte)(col.g * 255), (byte)(col.b * 255), (byte)(a[i].r * 255));
                }
                WritePng(outPath, size, outPx);
                var ti = (TextureImporter)AssetImporter.GetAtPath(outPath);
                ti.sRGBTexture = true; ti.SaveAndReimport();
            }
            return Tex(outPath, alpha: true);
        }

        /// <summary>A Poly Haven texture set (diff / nor_gl / rough / ao / disp at 2k) prepared for HDRP.</summary>
        public class PBRSet
        {
            public Texture2D albedo, normal, mask, height;
        }

        public static PBRSet PolyHavenSet(string id)
        {
            string dir = $"{PHTex}/{id}";
            string F(string kind)
            {
                foreach (var ext in new[] { "jpg", "png", "exr" })
                {
                    string p = $"{dir}/{id}_{kind}_2k.{ext}";
                    if (File.Exists(Abs(p))) return p;
                }
                return null;
            }
            var set = new PBRSet
            {
                albedo = Tex(F("diff")),
                normal = Tex(F("nor_gl"), normal: true),
                mask = Mask(id, F("rough"), F("ao"), F("disp")),
            };
            string disp = F("disp");
            if (disp != null) set.height = Tex(disp, linear: true);
            return set;
        }

        // ---------------------------------------------------------------- materials

        public class LitOptions
        {
            public Color tint = Color.white;
            public float smoothMin = 0f, smoothMax = 1f, smoothness = 0.5f, normalScale = 1f;
            public bool cutout, doubleSided;
            public float cutoff = 0.4f;
            public float triplanarTile;          // > 0 = world-space triplanar mapping with this tile size (metres)
            public bool tessellate;              // HDRP/LitTessellation with displacement from the height map
            public float tessAmplitudeCm = 6f, tessFactor = 16f, tessMaxDistance = 40f;
            public bool translucent;             // foliage transmission via HDRP's Foliage diffusion profile
            public float thickness = 0.25f;
        }

        public const string FoliageProfilePath = "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipelineResources/FoliageDiffusionProfile.asset";
        public static DiffusionProfileSettings FoliageProfile => AssetDatabase.LoadAssetAtPath<DiffusionProfileSettings>(FoliageProfilePath);

        public static Material Lit(string assetPath, Texture2D albedo, Texture2D normal, Texture2D mask, Texture2D height, LitOptions o)
        {
            var m = new Material(Shader.Find(o.tessellate ? "HDRP/LitTessellation" : "HDRP/Lit"));
            if (albedo != null) m.SetTexture("_BaseColorMap", albedo);
            m.SetColor("_BaseColor", o.tint);
            if (normal != null) { m.SetTexture("_NormalMap", normal); m.SetFloat("_NormalScale", o.normalScale); }
            if (mask != null)
            {
                m.SetTexture("_MaskMap", mask);
                m.SetFloat("_SmoothnessRemapMin", o.smoothMin);
                m.SetFloat("_SmoothnessRemapMax", o.smoothMax);
                m.SetFloat("_AORemapMin", 0f); m.SetFloat("_AORemapMax", 1f);
            }
            else m.SetFloat("_Smoothness", o.smoothness);
            m.SetFloat("_Metallic", 0f);
            if (o.cutout)
            {
                m.SetFloat("_AlphaCutoffEnable", 1f);
                m.SetFloat("_AlphaCutoff", o.cutoff);
                m.SetFloat("_AlphaCutoffShadow", o.cutoff);
                m.SetFloat("_UseShadowThreshold", 1f);
            }
            if (o.doubleSided)
            {
                m.SetFloat("_DoubleSidedEnable", 1f);
                m.SetFloat("_DoubleSidedNormalMode", 1f); // mirror
                m.SetFloat("_CullMode", 0f);
            }
            if (o.triplanarTile > 0f)
            {
                m.SetFloat("_UVBase", 5f); // triplanar
                m.SetFloat("_TexWorldScale", 1f / o.triplanarTile);
                m.SetFloat("_ObjectSpaceUVMapping", 0f);
            }
            if (o.tessellate && height != null)
            {
                m.SetTexture("_HeightMap", height);
                m.SetFloat("_DisplacementMode", 3f); // tessellation displacement
                m.SetFloat("_HeightMapParametrization", 1f); // amplitude
                m.SetFloat("_HeightTessAmplitude", o.tessAmplitudeCm);
                m.SetFloat("_HeightTessCenter", 0.5f);
                m.SetFloat("_HeightAmplitude", o.tessAmplitudeCm * 0.01f);
                m.SetFloat("_HeightCenter", 0.5f);
                m.SetFloat("_TessellationMode", 1f); // phong smoothing
                m.SetFloat("_TessellationFactor", o.tessFactor);
                m.SetFloat("_TessellationFactorMaxDistance", o.tessMaxDistance);
                m.SetFloat("_TessellationFactorMinDistance", 5f);
                m.SetFloat("_DisplacementLockObjectScale", 1f);
            }
            AssetDatabase.CreateAsset(m, assetPath); // must be an asset before a diffusion profile can be attached
            if (o.translucent)
            {
                m.SetFloat("_MaterialID", 5f); // translucent
                m.SetFloat("_TransmissionEnable", 1f);
                m.SetFloat("_Thickness", o.thickness);
                var profile = FoliageProfile;
                if (profile != null) HDMaterial.SetDiffusionProfile(m, profile);
            }
            HDMaterial.ValidateMaterial(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material Plain(string assetPath, Color color, float smoothness)
        {
            return Lit(assetPath, null, null, null, null, new LitOptions { tint = color, smoothness = smoothness });
        }

        // ---------------------------------------------------------------- models

        public static GameObject Model(string id) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{PHMod}/{id}/{id}_2k.fbx");

        /// <summary>Ensures the FBX meshes are CPU-readable (needed for baking and mesh colliders).</summary>
        public static void MakeReadable(string id)
        {
            var mi = AssetImporter.GetAtPath($"{PHMod}/{id}/{id}_2k.fbx") as ModelImporter;
            if (mi != null && (!mi.isReadable || mi.materialImportMode != ModelImporterMaterialImportMode.None))
            {
                mi.isReadable = true;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.SaveAndReimport();
            }
        }

        /// <summary>Bakes a child mesh of an imported model into model-root space (metres, Y up) and recentres it so
        /// the pivot sits at the bottom centre. Saves the result as an asset.</summary>
        public static Mesh Bake(GameObject modelRoot, MeshFilter mf, string assetPath, bool pivotBottom = true, float bendNormalsUp = 0f)
        {
            var src = mf.sharedMesh;
            var m = new Mesh { name = mf.name, indexFormat = src.indexFormat };
            var M = modelRoot.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            var v = src.vertices; var n = src.normals; var t = src.tangents;
            for (int i = 0; i < v.Length; i++) v[i] = M.MultiplyPoint3x4(v[i]);
            for (int i = 0; i < n.Length; i++) n[i] = Vector3.Lerp(M.MultiplyVector(n[i]).normalized, Vector3.up, bendNormalsUp).normalized;
            for (int i = 0; i < t.Length; i++)
            {
                var d = M.MultiplyVector(new Vector3(t[i].x, t[i].y, t[i].z)).normalized;
                t[i] = new Vector4(d.x, d.y, d.z, t[i].w);
            }
            var b = GeometryUtility.CalculateBounds(v, Matrix4x4.identity);
            var shift = pivotBottom ? new Vector3(-b.center.x, -b.min.y, -b.center.z) : -b.center;
            for (int i = 0; i < v.Length; i++) v[i] += shift;
            m.vertices = v; m.normals = n; if (t.Length == v.Length) m.tangents = t;
            m.uv = src.uv;
            m.subMeshCount = src.subMeshCount;
            for (int s = 0; s < src.subMeshCount; s++) m.SetTriangles(src.GetTriangles(s), s);
            m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, assetPath);
            return m;
        }

        public static List<MeshFilter> Parts(GameObject model, string nameContains = null)
        {
            var list = new List<MeshFilter>();
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                if (nameContains == null || mf.name.Contains(nameContains)) list.Add(mf);
            return list;
        }

        /// <summary>Material for a Poly Haven model using its own diff / nor_gl / rough (+ optional alpha) maps.</summary>
        public static Material ModelMaterial(string id, string assetPath, LitOptions o, bool hasAlpha = false)
        {
            string dir = $"{PHMod}/{id}/textures";
            string F(string kind)
            {
                foreach (var ext in new[] { "jpg", "png", "exr" })
                {
                    string p = $"{dir}/{id}_{kind}_2k.{ext}";
                    if (File.Exists(Abs(p))) return p;
                }
                return null;
            }
            Texture2D albedo = hasAlpha ? BaseWithAlpha(id, F("diff"), F("alpha")) : Tex(F("diff"));
            var normal = Tex(F("nor_gl"), normal: true);
            var mask = Mask(id, F("rough"), F("ao"), null);
            return Lit(assetPath, albedo, normal, mask, null, o);
        }
    }
}
