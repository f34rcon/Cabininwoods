using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

namespace RiverValley.EditorTools
{
    /// <summary>
    /// Builds the River Valley scene for HDRP with photoreal CC0 assets (Poly Haven / ambientCG):
    /// eroded, snow-capped mountains with rock strata, a meandering river (HDRP water), spruce and golden aspen
    /// forest, tessellated river rocks, a log cabin with dock and kayak (player start), physical sky, volumetric
    /// clouds and fog. Menu: Tools > River Valley. Batch: -force-vulkan -executeMethod ...BuildAndRender
    /// </summary>
    public static class RiverValleyBuilder
    {
        const string Root = "Assets/RiverValley";
        const string Gen = Root + "/Generated";
        public const string ScenePath = Root + "/Scenes/RiverValley.unity";

        const float Size = RiverLayout.Size, MaxH = RiverLayout.MaxHeight, Water = RiverLayout.Water;

        [MenuItem("Tools/River Valley/Rebuild Scene")]
        public static void BuildMenu() => Build();

        [MenuItem("Tools/River Valley/Render Screenshots")]
        public static void RenderMenu() => RenderShots();

        public static void BuildAndRender() { Build(); RenderShots(); }

        public static void RenderOnly()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            RenderShots();
        }

        static void Log(string s) => Debug.Log("[RiverValley] " + s);

        static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        static T SaveAsset<T>(T obj, string path) where T : Object
        {
            AssetDatabase.CreateAsset(obj, path);
            return obj;
        }

        // material slots used by the procedural cabin / dock / kayak meshes (palette band -> submesh)
        const int S_Wood = 0, S_Glass = 1, S_EndGrain = 2, S_Roof = 3, S_Stone = 4, S_Dock = 5, S_Dark = 6,
            S_Green = 7, S_Cream = 8, S_Hull = 9, S_Yellow = 10, S_Rope = 11, S_Bark = 12, S_Count = 13;

        static int BandToSlot(int band)
        {
            switch (band)
            {
                case Pal.Log: return S_Wood;
                case Pal.LogEnd: return S_EndGrain;
                case Pal.Shingle: return S_Roof;
                case Pal.Stone: case Pal.Rock: return S_Stone;
                case Pal.DockWood: return S_Dock;
                case Pal.DarkTrim: case Pal.Metal: return S_Dark;
                case Pal.DoorGreen: return S_Green;
                case Pal.Cream: return S_Cream;
                case Pal.KayakHull: return S_Hull;
                case Pal.PaddleYellow: return S_Yellow;
                case Pal.Rope: return S_Rope;
                case Pal.Bark: case Pal.BirchBark: return S_Bark;
                default: return S_Wood;
            }
        }

        // =====================================================================================

        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("River Valley", "Exit Play mode before rebuilding the scene.", "OK");
                return;
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            RiverValleyHDRPSetup.Setup();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.IsValidFolder(Gen)) AssetDatabase.DeleteAsset(Gen);
            foreach (var f in new[] { "Materials", "Meshes", "Prefabs", "Terrain" }) EnsureFolder(Gen + "/" + f);
            EnsureFolder(Root + "/Scenes");
            EnsureFolder(HDAssets.Der);
            string M = Gen + "/Materials", MS = Gen + "/Meshes", PF = Gen + "/Prefabs";
            Mesh SaveMesh(Mesh m, string name) => SaveAsset(m, $"{MS}/{name}.asset");

            // ---------- PBR texture sets (Poly Haven, CC0) ----------
            var tGrass = HDAssets.PolyHavenSet("leafy_grass");
            var tForest = HDAssets.PolyHavenSet("forrest_ground_01");
            var tRock = HDAssets.PolyHavenSet("rock_face_03");
            var tPebbles = HDAssets.PolyHavenSet("ganges_river_pebbles");
            var tMud = HDAssets.PolyHavenSet("brown_mud_leaves_01");
            var tSnow = HDAssets.PolyHavenSet("snow_02");
            var tScree = HDAssets.PolyHavenSet("rocks_ground_02");
            var tWood = HDAssets.PolyHavenSet("rough_wood");
            var tPlanks = HDAssets.PolyHavenSet("weathered_brown_planks");
            var tBark = HDAssets.PolyHavenSet("pine_bark");
            Log($"texture sets ready {sw.Elapsed.TotalSeconds:F1}s");

            // ---------- materials ----------
            HDAssets.LitOptions O() => new HDAssets.LitOptions();
            var slot = new Material[S_Count];
            slot[S_Wood] = HDAssets.Lit($"{M}/CabinLogs.mat", tWood.albedo, tWood.normal, tWood.mask, null,
                new HDAssets.LitOptions { tint = new Color(0.78f, 0.58f, 0.42f), triplanarTile = 1.6f, smoothMax = 0.6f });
            slot[S_EndGrain] = HDAssets.Lit($"{M}/LogEndGrain.mat", tWood.albedo, tWood.normal, tWood.mask, null,
                new HDAssets.LitOptions { tint = new Color(1.0f, 0.86f, 0.68f), triplanarTile = 0.6f, smoothMax = 0.5f });
            slot[S_Roof] = HDAssets.Lit($"{M}/RoofShingles.mat", tPlanks.albedo, tPlanks.normal, tPlanks.mask, null,
                new HDAssets.LitOptions { tint = new Color(0.42f, 0.4f, 0.38f), triplanarTile = 1.8f, smoothMax = 0.35f });
            slot[S_Stone] = HDAssets.Lit($"{M}/ChimneyStone.mat", tRock.albedo, tRock.normal, tRock.mask, null,
                new HDAssets.LitOptions { triplanarTile = 1.3f });
            slot[S_Dock] = HDAssets.Lit($"{M}/DockPlanks.mat", tPlanks.albedo, tPlanks.normal, tPlanks.mask, null,
                new HDAssets.LitOptions { tint = new Color(0.85f, 0.82f, 0.78f), triplanarTile = 2.2f, smoothMax = 0.35f });
            slot[S_Bark] = HDAssets.Lit($"{M}/PineBark.mat", tBark.albedo, tBark.normal, tBark.mask, null,
                new HDAssets.LitOptions { triplanarTile = 0.9f });
            slot[S_Glass] = HDAssets.Plain($"{M}/Glass.mat", new Color(0.02f, 0.025f, 0.03f), 0.95f);
            slot[S_Dark] = HDAssets.Plain($"{M}/DarkTrim.mat", new Color(0.03f, 0.03f, 0.032f), 0.35f);
            slot[S_Green] = HDAssets.Plain($"{M}/DoorPaint.mat", new Color(0.09f, 0.2f, 0.14f), 0.4f);
            slot[S_Cream] = HDAssets.Plain($"{M}/TrimPaint.mat", new Color(0.72f, 0.69f, 0.61f), 0.35f);
            slot[S_Hull] = HDAssets.Plain($"{M}/KayakPlastic.mat", new Color(0.9f, 0.16f, 0.02f), 0.5f);
            slot[S_Yellow] = HDAssets.Plain($"{M}/PaddleBlade.mat", new Color(0.9f, 0.68f, 0.08f), 0.6f);
            slot[S_Rope] = HDAssets.Plain($"{M}/Rope.mat", new Color(0.55f, 0.46f, 0.32f), 0.15f);
            Material[] Slots(Mesh mesh)
            {
                var arr = new Material[mesh.subMeshCount];
                for (int i = 0; i < arr.Length; i++) arr[i] = slot[Mathf.Min(i, S_Count - 1)];
                return arr;
            }

            // foliage + bark for the trees
            var firTwig = HDAssets.Tex($"{HDAssets.Der}/FirTwig_RGBA.png", alpha: true);
            var firTwigN = HDAssets.Tex($"{HDAssets.Ext}/PolyHaven/FirTextures/fir_tree_01_twig_nor_gl_2k.png", normal: true);
            var firTwigM = HDAssets.Mask("FirTwig", $"{HDAssets.Ext}/PolyHaven/FirTextures/fir_tree_01_twig_rough_2k.png");
            var firBarkA = HDAssets.Tex($"{HDAssets.Ext}/PolyHaven/FirTextures/fir_tree_01_bark_diff_2k.png");
            var firBarkN = HDAssets.Tex($"{HDAssets.Ext}/PolyHaven/FirTextures/fir_tree_01_bark_nor_gl_2k.png", normal: true);
            var firBarkM = HDAssets.Mask("FirBark", $"{HDAssets.Ext}/PolyHaven/FirTextures/fir_tree_01_bark_rough_2k.png", null,
                $"{HDAssets.Ext}/PolyHaven/FirTextures/fir_tree_01_bark_disp_2k.png");
            var matSpruceBark = HDAssets.Lit($"{M}/SpruceBark.mat", firBarkA, firBarkN, firBarkM, null, O());
            var matNeedles = HDAssets.Lit($"{M}/SpruceNeedles.mat", firTwig, firTwigN, firTwigM, null,
                new HDAssets.LitOptions { cutout = true, cutoff = 0.42f, doubleSided = true, tint = new Color(0.6f, 0.74f, 0.58f), smoothMax = 0.22f, translucent = true, thickness = 0.35f });
            var aspenBarkTex = HDAssets.Tex($"{HDAssets.Der}/AspenBark.png");
            var matAspenBark = HDAssets.Lit($"{M}/AspenBark.mat", aspenBarkTex, tBark.normal, null, null,
                new HDAssets.LitOptions { normalScale = 0.35f, smoothness = 0.25f });
            var matAspenGold = HDAssets.Lit($"{M}/AspenLeavesGold.mat", HDAssets.Tex($"{HDAssets.Der}/AspenCluster_Gold.png", alpha: true), null, null, null,
                new HDAssets.LitOptions { cutout = true, cutoff = 0.4f, doubleSided = true, smoothness = 0.35f, translucent = true, thickness = 0.2f });
            var matAspenMixed = HDAssets.Lit($"{M}/AspenLeavesMixed.mat", HDAssets.Tex($"{HDAssets.Der}/AspenCluster_Mixed.png", alpha: true), null, null, null,
                new HDAssets.LitOptions { cutout = true, cutoff = 0.4f, doubleSided = true, smoothness = 0.35f, translucent = true, thickness = 0.2f });

            // ground cover + scanned props
            foreach (var id in new[] { "grass_medium_01", "fern_02", "rock_moss_set_01", "rock_moss_set_02", "boulder_01", "tree_stump_01", "dead_tree_trunk", "stone_fire_pit" })
                HDAssets.MakeReadable(id);
            var matGrass = HDAssets.ModelMaterial("grass_medium_01", $"{M}/Grass.mat",
                new HDAssets.LitOptions { cutout = true, cutoff = 0.35f, doubleSided = true, tint = new Color(1.0f, 0.97f, 0.82f), translucent = true, thickness = 0.15f }, hasAlpha: true);
            var matFern = HDAssets.ModelMaterial("fern_02", $"{M}/Fern.mat",
                new HDAssets.LitOptions { cutout = true, cutoff = 0.4f, doubleSided = true, tint = new Color(1.0f, 0.92f, 0.7f), translucent = true, thickness = 0.2f }, hasAlpha: true);
            var matMoss1 = HDAssets.ModelMaterial("rock_moss_set_01", $"{M}/MossRocks1.mat", O());
            var matMoss2 = HDAssets.ModelMaterial("rock_moss_set_02", $"{M}/MossRocks2.mat", O());
            var matBoulder = HDAssets.ModelMaterial("boulder_01", $"{M}/Boulder.mat", O());
            var matStump = HDAssets.ModelMaterial("tree_stump_01", $"{M}/Stump.mat", O());
            var matDeadTrunk = HDAssets.ModelMaterial("dead_tree_trunk", $"{M}/DeadTrunk.mat", O());
            var matFirePit = HDAssets.ModelMaterial("stone_fire_pit", $"{M}/FirePit.mat", O());

            // tessellated river-rock material (triplanar so displacement never cracks at UV seams)
            var matRiverRock = HDAssets.Lit($"{M}/RiverRock_Tessellated.mat", tRock.albedo, tRock.normal, tRock.mask, tRock.height,
                new HDAssets.LitOptions { triplanarTile = 2.2f, tessellate = true, tessAmplitudeCm = 9f, tessFactor = 20f, tessMaxDistance = 45f,
                    tint = new Color(0.82f, 0.8f, 0.78f), smoothMin = 0.1f, smoothMax = 0.75f });
            Log($"materials done {sw.Elapsed.TotalSeconds:F1}s");

            // ---------- baked scanned meshes ----------
            Mesh BakePart(string id, MeshFilter mf, string name, bool bottom = true, float bendUp = 0f) =>
                HDAssets.Bake(HDAssets.Model(id), mf, $"{MS}/{name}.asset", bottom, bendUp);
            var grassMeshes = new List<Mesh>();
            string[] grassKeys = { "tiny_a", "tiny_b", "tiny_c", "tiny_d", "small_a", "small_b", "mid_b" };
            foreach (var key in grassKeys)
            {
                var gm = BakePart("grass_medium_01", HDAssets.Parts(HDAssets.Model("grass_medium_01"), key)[0], "Grass_" + key, true, 0.65f);
                grassMeshes.Add(gm);
                Log($"grass {key}: size {gm.bounds.size} tris {gm.triangles.Length / 3}");
            }
            var fernMeshes = new List<Mesh>();
            foreach (var mf in HDAssets.Parts(HDAssets.Model("fern_02"))) fernMeshes.Add(BakePart("fern_02", mf, mf.name));
            var mossRocks = new List<(Mesh, Material)>();
            foreach (var mf in HDAssets.Parts(HDAssets.Model("rock_moss_set_01"))) mossRocks.Add((BakePart("rock_moss_set_01", mf, mf.name), matMoss1));
            foreach (var mf in HDAssets.Parts(HDAssets.Model("rock_moss_set_02"))) mossRocks.Add((BakePart("rock_moss_set_02", mf, mf.name), matMoss2));
            var boulderLods = new List<Mesh>();
            foreach (var mf in HDAssets.Parts(HDAssets.Model("boulder_01"), "LOD")) boulderLods.Add(BakePart("boulder_01", mf, mf.name));
            var stumpMesh = BakePart("tree_stump_01", HDAssets.Parts(HDAssets.Model("tree_stump_01"))[0], "Stump");
            var deadTrunkMesh = BakePart("dead_tree_trunk", HDAssets.Parts(HDAssets.Model("dead_tree_trunk"))[0], "DeadTrunk");
            var firePitMesh = BakePart("stone_fire_pit", HDAssets.Parts(HDAssets.Model("stone_fire_pit"))[0], "FirePit");

            GameObject DetailPrefab(string name, Mesh mesh, Material mat)
            {
                var go = new GameObject(name);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                var p = PrefabUtility.SaveAsPrefabAsset(go, $"{PF}/{name}.prefab");
                Object.DestroyImmediate(go);
                return p;
            }

            // ---------- trees ----------
            GameObject TreePrefab(string name, Mesh l0, Mesh l1, Material bark, Material leaves, float colR, float colH)
            {
                SaveMesh(l0, name + "_LOD0"); SaveMesh(l1, name + "_LOD1");
                var root = new GameObject(name);
                var g0 = new GameObject("LOD0"); g0.transform.SetParent(root.transform, false);
                g0.AddComponent<MeshFilter>().sharedMesh = l0;
                var r0 = g0.AddComponent<MeshRenderer>(); r0.sharedMaterials = new[] { bark, leaves };
                var g1 = new GameObject("LOD1"); g1.transform.SetParent(root.transform, false);
                g1.AddComponent<MeshFilter>().sharedMesh = l1;
                var r1 = g1.AddComponent<MeshRenderer>(); r1.sharedMaterials = new[] { bark, leaves };
                var lg = root.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(0.12f, new Renderer[] { r0 }), new LOD(0.0015f, new Renderer[] { r1 }) });
                lg.RecalculateBounds();
                var cc = root.AddComponent<CapsuleCollider>();
                cc.radius = colR; cc.height = colH; cc.center = new Vector3(0, colH / 2f, 0);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PF}/{name}.prefab");
                Object.DestroyImmediate(root);
                return prefab;
            }
            var protos = new List<GameObject>
            {
                TreePrefab("SpruceTall", ProcTrees.Spruce(11, 22f, false), ProcTrees.Spruce(11, 22f, true), matSpruceBark, matNeedles, 0.4f, 5f),
                TreePrefab("SpruceMid", ProcTrees.Spruce(23, 16f, false), ProcTrees.Spruce(23, 16f, true), matSpruceBark, matNeedles, 0.35f, 5f),
                TreePrefab("FirYoung", ProcTrees.Spruce(37, 9f, false), ProcTrees.Spruce(37, 9f, true), matSpruceBark, matNeedles, 0.25f, 4f),
                TreePrefab("AspenGoldA", ProcTrees.Aspen(53, 15f, false), ProcTrees.Aspen(53, 15f, true), matAspenBark, matAspenGold, 0.22f, 5f),
                TreePrefab("AspenGoldB", ProcTrees.Aspen(67, 12f, false), ProcTrees.Aspen(67, 12f, true), matAspenBark, matAspenGold, 0.2f, 5f),
                TreePrefab("AspenMixed", ProcTrees.Aspen(71, 13f, false), ProcTrees.Aspen(71, 13f, true), matAspenBark, matAspenMixed, 0.2f, 5f),
                TreePrefab("AspenYoung", ProcTrees.Aspen(83, 7f, false), ProcTrees.Aspen(83, 7f, true), matAspenBark, matAspenGold, 0.15f, 4f),
            };
            const int P_SpruceTall = 0, P_SpruceMid = 1, P_FirYoung = 2, P_AspenA = 3, P_AspenB = 4, P_AspenMixed = 5, P_AspenYoung = 6;

            // ---------- procedural cabin / dock / kayak with PBR slots ----------
            MeshBuilder.BandSub = BandToSlot;
            var cabinMesh = SaveMesh(ProcModels.Cabin(), "LogCabin");
            var dockMesh = SaveMesh(ProcModels.Dock(), "Dock");
            var paddleMesh = SaveMesh(ProcModels.Paddle(), "Paddle");
            MeshBuilder.BandSub = b => b == Pal.KayakHull ? 0 : BandToSlot(b);
            var kayakMesh = SaveMesh(ProcModels.Kayak(), "Kayak");
            MeshBuilder.BandSub = BandToSlot;
            Mesh logSeats;
            {
                var mb = new MeshBuilder();
                for (int sgn = -1; sgn <= 1; sgn += 2)
                    mb.Cylinder(new Vector3(-1.1f, 0.22f, sgn * 2.3f), new Vector3(1.1f, 0.22f, sgn * 2.3f + 0.2f), 0.24f, 0.22f, 14, Pal.Bark, 0.6f, true, Pal.LogEnd, 0.7f);
                mb.Cylinder(new Vector3(2.3f, -0.05f, 0.2f), new Vector3(2.3f, 0.42f, 0.2f), 0.26f, 0.25f, 14, Pal.Bark, 0.55f, true, Pal.LogEnd, 0.75f);
                logSeats = SaveMesh(mb.Build("LogSeats"), "LogSeats");
            }
            MeshBuilder.BandSub = null;
            var riverRockMeshes = new List<Mesh>();
            for (int i = 0; i < 6; i++) riverRockMeshes.Add(SaveMesh(ProcModels.Rock(101 + i * 17, 3), "RiverRock" + i));
            Log($"meshes done {sw.Elapsed.TotalSeconds:F1}s");

            // ---------- terrain heights (eroded) ----------
            var td = new TerrainData();
            SaveAsset(td, $"{Gen}/Terrain/RiverValleyTerrain.asset");
            td.heightmapResolution = 2049;
            td.size = new Vector3(Size, MaxH, Size);
            int HR = td.heightmapResolution;

            const int CN = 1025;
            float ccell = Size / (CN - 1f);
            const float EScale = 100f;
            var coarse = new float[CN * CN];
            var deposit = new float[CN * CN];
            Parallel.For(0, CN, z =>
            {
                for (int x = 0; x < CN; x++) coarse[z * CN + x] = RiverLayout.BaseHeight(x * ccell, z * ccell) / EScale;
            });
            Erosion.Hydraulic(coarse, CN, deposit, Erosion.Settings.Default);
            Erosion.Thermal(coarse, CN, Mathf.Tan(38f * Mathf.Deg2Rad) * ccell / EScale, 12);
            Erosion.Hydraulic(coarse, CN, deposit, new Erosion.Settings
            {
                droplets = 300_000, maxLifetime = 30, radius = 2, seed = 99, inertia = 0.05f, capacity = 3f,
                minCapacity = 0.005f, erodeSpeed = 0.25f, depositSpeed = 0.3f, evaporate = 0.02f, gravity = 4f
            });
            Log($"erosion done {sw.Elapsed.TotalSeconds:F1}s");

            float Coarse(float[] arr, float x, float z)
            {
                float fx = Mathf.Clamp(x / ccell, 0, CN - 1.001f), fz = Mathf.Clamp(z / ccell, 0, CN - 1.001f);
                int ix = (int)fx, iz = (int)fz; float tx = fx - ix, tz = fz - iz;
                int i = iz * CN + ix;
                return Mathf.Lerp(Mathf.Lerp(arr[i], arr[i + 1], tx), Mathf.Lerp(arr[i + CN], arr[i + CN + 1], tx), tz);
            }

            var hMeters = new float[HR, HR];
            var hNorm = new float[HR, HR];
            Parallel.For(0, HR, zi =>
            {
                float z = zi / (HR - 1f) * Size;
                for (int xi = 0; xi < HR; xi++)
                {
                    float x = xi / (HR - 1f) * Size;
                    float b = RiverLayout.BankDist(x, z);
                    float analytic = RiverLayout.BaseHeight(x, z);
                    float w = Noise.Smooth(12f, 55f, b);
                    float h = analytic;
                    if (w > 0f)
                    {
                        float e = Coarse(coarse, x, z) * EScale;
                        // sedimentary strata: flat ledges + steep risers that hold bands of snow (Maroon Bells look)
                        float step = 20f + 12f * Mathf.PerlinNoise(x * 0.004f + 3f, z * 0.004f + 8f);
                        float tt = (e + 9f * Mathf.PerlinNoise(x * 0.015f, z * 0.015f)) / step;
                        float fl = Mathf.Floor(tt), fr = tt - fl;
                        float terr = (fl + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((fr - 0.55f) / 0.45f))) * step;
                        e = Mathf.Lerp(e, terr, 0.28f * Noise.Smooth(Water + 160f, Water + 300f, e));
                        float detail = (Noise.Ridged(x + 77f, z - 31f, 1f / 45f) - 0.35f) * 6f + (Noise.Fbm(x, z, 1f / 9f, 2, 5f, 1f) - 0.5f) * 1.5f;
                        h = Mathf.Lerp(analytic, e + detail * Noise.Smooth(40f, 160f, b), w);
                    }
                    h = RiverLayout.ApplyPads(h, x, z);
                    hMeters[zi, xi] = h;
                    hNorm[zi, xi] = Mathf.Clamp01(h / MaxH);
                }
            });
            {
                var samples = new List<float>();
                for (int zi = 0; zi < HR; zi += 8)
                for (int xi = 0; xi < HR; xi += 8)
                    if (RiverLayout.BankDist(xi / (HR - 1f) * Size, zi / (HR - 1f) * Size) > 120f) samples.Add(hMeters[zi, xi]);
                samples.Sort();
                float pSnow = samples[(int)(samples.Count * 0.66f)], pMax = samples[samples.Count - 1];
                RiverLayout.SnowLine = Mathf.Max(pSnow, Water + 230f);
                RiverLayout.TreeLine = Mathf.Max(Water + 190f, RiverLayout.SnowLine - 70f);
                Log($"heights: peak {pMax:F0} m, snow line {RiverLayout.SnowLine:F0} m, tree line {RiverLayout.TreeLine:F0} m");
            }
            td.SetHeights(0, 0, hNorm);
            Log($"heights done {sw.Elapsed.TotalSeconds:F1}s");

            float cell = Size / (HR - 1f);
            float HeightAt(float x, float z)
            {
                float fx = Mathf.Clamp(x / cell, 0, HR - 1.001f), fz = Mathf.Clamp(z / cell, 0, HR - 1.001f);
                int ix = (int)fx, iz = (int)fz; float tx = fx - ix, tz = fz - iz;
                return Mathf.Lerp(Mathf.Lerp(hMeters[iz, ix], hMeters[iz, ix + 1], tx), Mathf.Lerp(hMeters[iz + 1, ix], hMeters[iz + 1, ix + 1], tx), tz);
            }
            Vector3 GradAt(float x, float z)
            {
                int ix = Mathf.Clamp(Mathf.RoundToInt(x / cell), 1, HR - 2), iz = Mathf.Clamp(Mathf.RoundToInt(z / cell), 1, HR - 2);
                return new Vector3((hMeters[iz, ix + 1] - hMeters[iz, ix - 1]) / (2 * cell), 0, (hMeters[iz + 1, ix] - hMeters[iz - 1, ix]) / (2 * cell));
            }
            float SlopeAt(float x, float z) { var g = GradAt(x, z); return Mathf.Atan(Mathf.Sqrt(g.x * g.x + g.z * g.z)) * Mathf.Rad2Deg; }
            float NorthAt(float x, float z) { var g = GradAt(x, z); return Mathf.Clamp(new Vector3(-g.x, 1f, -g.z).normalized.z * 2.5f, -1f, 1f); }
            float SL = RiverLayout.SnowLine;

            // ---------- terrain layers / splat / details ----------
            TerrainLayer Layer(string name, HDAssets.PBRSet ts, float tile, Color tint)
            {
                var l = new TerrainLayer
                {
                    diffuseTexture = ts.albedo, normalMapTexture = ts.normal, maskMapTexture = ts.mask,
                    tileSize = new Vector2(tile, tile), normalScale = 1f, diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f),
                    maskMapRemapMin = Vector4.zero, maskMapRemapMax = Vector4.one,
                    smoothnessSource = TerrainLayerSmoothnessSource.ConstantOnly, smoothness = 0.2f
                };
                return SaveAsset(l, $"{Gen}/Terrain/{name}.terrainlayer");
            }
            const int A = 2048;
            td.terrainLayers = new[]
            {
                Layer("Grass", tGrass, 5f, new Color(1.0f, 0.95f, 0.8f)),
                Layer("ForestFloor", tForest, 5f, Color.white),
                Layer("Rock", tRock, 24f, new Color(0.95f, 0.9f, 0.88f)),
                Layer("RiverPebbles", tPebbles, 3f, Color.white),
                Layer("Mud", tMud, 4f, Color.white),
                Layer("Snow", tSnow, 9f, Color.white),
                Layer("Scree", tScree, 6f, new Color(0.95f, 0.9f, 0.88f)),
            };
            td.alphamapResolution = A;
            td.baseMapResolution = 2048;
            td.SetDetailResolution(A, 32);
            td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            var detailProtos = new List<DetailPrototype>();
            for (int i = 0; i < grassMeshes.Count; i++)
                detailProtos.Add(new DetailPrototype
                {
                    prototype = DetailPrefab("GrassTuft" + i, grassMeshes[i], matGrass), usePrototypeMesh = true, useInstancing = true,
                    // the scanned tufts are only 5-20 cm tall; scale to a 30-60 cm mountain meadow
                    renderMode = DetailRenderMode.VertexLit, minWidth = i < 4 ? 3.5f : 2.2f, maxWidth = i < 4 ? 5.5f : 3.2f,
                    minHeight = i < 4 ? 4.0f : 2.5f, maxHeight = i < 4 ? 7.0f : 4.0f, noiseSpread = 0.4f,
                    healthyColor = Color.white, dryColor = Color.white
                });
            int fernIndex = detailProtos.Count;
            detailProtos.Add(new DetailPrototype
            {
                prototype = DetailPrefab("Fern", fernMeshes[0], matFern), usePrototypeMesh = true, useInstancing = true,
                renderMode = DetailRenderMode.VertexLit, minWidth = 0.7f, maxWidth = 1.2f, minHeight = 0.7f, maxHeight = 1.2f, noiseSpread = 0.5f,
                healthyColor = Color.white, dryColor = Color.white
            });
            td.detailPrototypes = detailProtos.ToArray();

            var maps = new float[A, A, 7];
            var grassLayers = new int[grassMeshes.Count][,];
            for (int i = 0; i < grassLayers.Length; i++) grassLayers[i] = new int[A, A];
            var fernLayer = new int[A, A];
            Vector3 pathA = RiverLayout.PathStart, pathB = RiverLayout.DockRoot;
            Vector2 cabin2 = new Vector2(RiverLayout.CabinPos.x, RiverLayout.CabinPos.z);
            Vector2 fire2 = new Vector2(RiverLayout.CampfirePos.x, RiverLayout.CampfirePos.z);
            Parallel.For(0, A, az =>
            {
                float z = (az + 0.5f) / A * Size;
                for (int ax = 0; ax < A; ax++)
                {
                    float x = (ax + 0.5f) / A * Size;
                    float h = HeightAt(x, z), slope = SlopeAt(x, z);
                    float b = RiverLayout.BankDist(x, z);
                    float nA = Mathf.PerlinNoise(x * 0.012f + 3f, z * 0.012f + 7f);
                    float nB = Mathf.PerlinNoise(x * 0.06f + 1f, z * 0.06f + 2f);
                    var p = new Vector2(x, z);
                    float dc = Vector2.Distance(p, cabin2), df = Vector2.Distance(p, fire2);
                    float dp = RiverLayout.DistToSegmentXZ(x, z, pathA, pathB);

                    float pebbles = 1f - Noise.Smooth(0.3f, 2.4f + 1.4f * nB, b);
                    float mud = (1f - Noise.Smooth(1.5f, 5f + 3f * nB, b)) * (1f - pebbles);
                    mud = Mathf.Max(mud, 1f - Noise.Smooth(0.5f, 1.4f + 0.6f * nB, dp));
                    mud = Mathf.Max(mud, (1f - Noise.Smooth(5f, 9f + 2f * nB, dc)) * 0.7f);
                    mud = Mathf.Max(mud, 1f - Noise.Smooth(1.5f, 3.2f, df));
                    float rock = Noise.Smooth(34f, 46f, slope + 12f * (nB - 0.5f));
                    rock = Mathf.Max(rock, Noise.Smooth(SL - 210f, SL - 110f, h + 60f * (nA - 0.5f)) * Noise.Smooth(10f, 20f, slope));
                    float snowLine = SL + 70f * (nA - 0.5f) - 45f * NorthAt(x, z);
                    float alt = Noise.Smooth(snowLine, snowLine + 200f, h);
                    float snow = Noise.Smooth(snowLine - 30f, snowLine + 15f, h) * (1f - Noise.Smooth(48f + 8f * nB + 8f * alt, 62f + 6f * alt, slope));
                    float scree = Noise.Smooth(0.004f, 0.03f, Coarse(deposit, x, z)) * Noise.Smooth(60f, 120f, b) * (1f - Noise.Smooth(34f, 44f, slope));
                    float forest = Noise.Smooth(0.3f, 0.6f, RiverLayout.ForestDensity(x, z, h, slope) + 0.15f * (nB - 0.5f));

                    float wG = 1f - forest, wF = forest;
                    wG *= 1f - mud; wF *= 1f - mud; float wM = mud;
                    float keep = 1f - scree; wG *= keep; wF *= keep; wM *= keep; float wSc = scree;
                    keep = 1f - pebbles; wG *= keep; wF *= keep; wM *= keep; wSc *= keep; float wP = pebbles;
                    keep = 1f - rock; wG *= keep; wF *= keep; wM *= keep; wSc *= keep; wP *= keep; float wR = rock;
                    keep = 1f - snow; wG *= keep; wF *= keep; wM *= keep; wSc *= keep; wP *= keep; wR *= keep; float wS = snow;
                    maps[az, ax, 0] = wG; maps[az, ax, 1] = wF; maps[az, ax, 2] = wR; maps[az, ax, 3] = wP;
                    maps[az, ax, 4] = wM; maps[az, ax, 5] = wS; maps[az, ax, 6] = wSc;

                    float clear = Noise.Smooth(6.5f, 8f, dc);
                    if (h > Water + 0.15f && clear > 0f)
                    {
                        float lush = Mathf.PerlinNoise(x * 0.05f, z * 0.05f);
                        float carpet = (wG * (3f + 5f * lush) + wF * 0.6f + wM * 0.5f) * clear;   // tiny tufts per m2
                        int tiny = Mathf.RoundToInt(carpet);
                        if (tiny > 0) grassLayers[(int)(Noise.Hash01(ax, az, 3) * 4f) % 4][az, ax] = tiny;
                        float clumps = (wG * (0.4f + 1.2f * lush) + wF * 0.15f) * clear;
                        if (Noise.Hash01(ax, az, 4) < clumps - Mathf.Floor(clumps) || clumps >= 1f)
                            grassLayers[4 + (int)(Noise.Hash01(ax, az, 5) * 3f) % 3][az, ax] = Mathf.Max(1, Mathf.FloorToInt(clumps));
                        if (wF > 0.5f && Noise.Hash01(ax, az, 9) < 0.08f * wF * clear) fernLayer[az, ax] = 1;
                    }
                }
            });
            td.SetAlphamaps(0, 0, maps);
            {
                // Verify the weights landed; in some editor sessions SetAlphamaps fails its pixel write.
                // Fall back to writing the splat textures directly (RGBA = 4 layers per texture).
                var probe = td.GetAlphamaps(A / 3, A / 3, 1, 1);
                bool ok = Mathf.Abs(probe[0, 0, 2] - maps[A / 3, A / 3, 2]) < 0.02f && Mathf.Abs(probe[0, 0, 0] - maps[A / 3, A / 3, 0]) < 0.02f;
                if (!ok)
                {
                    Log("SetAlphamaps did not stick; writing splat textures directly");
                    var splats = td.alphamapTextures;
                    for (int ti = 0; ti < splats.Length; ti++)
                    {
                        var px = new Color32[A * A];
                        for (int y = 0; y < A; y++)
                        for (int x = 0; x < A; x++)
                        {
                            float W(int k) => k < 7 ? maps[y, x, k] : 0f;
                            int b0 = ti * 4;
                            px[y * A + x] = new Color32((byte)(W(b0) * 255), (byte)(W(b0 + 1) * 255), (byte)(W(b0 + 2) * 255), (byte)(W(b0 + 3) * 255));
                        }
                        splats[ti].SetPixels32(px);
                    }
                }
                foreach (var splat in td.alphamapTextures) { splat.Apply(false); EditorUtility.SetDirty(splat); }
                td.SetBaseMapDirty();
                var check = td.GetAlphamaps(A / 3, A / 3, 1, 1);
                Log($"splat check: rock {check[0, 0, 2]:F2} (expected {maps[A / 3, A / 3, 2]:F2})");
            }
            for (int i = 0; i < grassLayers.Length; i++) td.SetDetailLayer(0, 0, i, grassLayers[i]);
            td.SetDetailLayer(0, 0, fernIndex, fernLayer);
            Log($"splat/details done {sw.Elapsed.TotalSeconds:F1}s");

            // ---------- trees: spruce, golden aspen groves ----------
            td.treePrototypes = protos.ConvertAll(p => new TreePrototype { prefab = p }).ToArray();
            var trees = new List<TreeInstance>();
            var rng = new System.Random(1234);
            float Rnd() => (float)rng.NextDouble();
            for (float gz = 60f; gz < Size - 60f; gz += 4.5f)
            for (float gx = 60f; gx < Size - 60f; gx += 4.5f)
            {
                float x = gx + Rnd() * 4.2f, z = gz + Rnd() * 4.2f;
                if (new Vector2(x - 1000f, z - 1000f).magnitude > 920f) continue;
                float h = HeightAt(x, z), slope = SlopeAt(x, z);
                float dens = RiverLayout.ForestDensity(x, z, h, slope);
                if (Rnd() > dens * 0.85f) continue;
                float grove = Mathf.PerlinNoise(x * 0.0065f + 7f, z * 0.0065f + 3f) * 0.7f + Mathf.PerlinNoise(x * 0.02f, z * 0.02f) * 0.3f;
                float aspenP = Noise.Smooth(0.42f, 0.58f, grove) * (1f - Noise.Smooth(RiverLayout.TreeLine - 120f, RiverLayout.TreeLine - 40f, h));
                int proto;
                float r = Rnd();
                if (Rnd() < aspenP) proto = r < 0.38f ? P_AspenA : r < 0.7f ? P_AspenB : r < 0.85f ? P_AspenMixed : P_AspenYoung;
                else proto = r < 0.45f ? P_SpruceTall : r < 0.85f ? P_SpruceMid : P_FirYoung;
                float scale = Mathf.Lerp(0.8f, 1.25f, Rnd()) * Mathf.Lerp(1f, 0.65f, Noise.Smooth(RiverLayout.TreeLine - 150f, RiverLayout.TreeLine, h));
                trees.Add(new TreeInstance
                {
                    position = new Vector3(x / Size, h / MaxH, z / Size), prototypeIndex = proto,
                    heightScale = scale, widthScale = scale * Mathf.Lerp(0.85f, 1.15f, Rnd()), rotation = Rnd() * Mathf.PI * 2f,
                    color = Color.white, lightmapColor = Color.white
                });
            }
            td.SetTreeInstances(trees.ToArray(), true);
            Log($"trees: {trees.Count} ({sw.Elapsed.TotalSeconds:F1}s)");

            var terrainMat = new Material(Shader.Find("HDRP/TerrainLit"));
            terrainMat.SetFloat("_EnableHeightBlend", 1f);
            terrainMat.SetFloat("_HeightTransition", 0.25f);
            HDMaterial.ValidateMaterial(terrainMat);
            foreach (var kw in new[] { "_NORMALMAP", "_MASKMAP", "_TERRAIN_8_LAYERS", "_TERRAIN_BLEND_HEIGHT", "_TERRAIN_INSTANCED_PERPIXEL_NORMAL" })
                terrainMat.EnableKeyword(kw);
            SaveAsset(terrainMat, $"{M}/Terrain.mat");
            EditorUtility.SetDirty(td);
            var terrainGO = Terrain.CreateTerrainGameObject(td);
            terrainGO.name = "Terrain";
            terrainGO.isStatic = true;
            var terrain = terrainGO.GetComponent<Terrain>();
            terrain.materialTemplate = terrainMat;
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = 2f;
            terrain.basemapDistance = 1200f;
            terrain.treeDistance = 3000f;
            terrain.treeBillboardDistance = 3000f;
            terrain.treeMaximumFullLODCount = 50;
            terrain.detailObjectDistance = 120f;
            terrain.detailObjectDensity = 1f;
            terrainGO.AddComponent<RiverValley.TerrainMaterialKeywords>().Apply();

            // ---------- river: HDRP water surface ----------
            WaterSurface river;
            {
                var go = new GameObject("River");
                go.transform.position = new Vector3(Size * 0.5f, Water, Size * 0.5f);
                go.transform.localScale = new Vector3(Size, 1f, Size);
                var ws = go.AddComponent<WaterSurface>();
                ws.surfaceType = WaterSurfaceType.River;
                ws.geometryType = WaterGeometryType.Quad;
                float flowDeg = Mathf.Atan2(RiverLayout.SiteTangent.z, RiverLayout.SiteTangent.x) * Mathf.Rad2Deg;
                // fast, rough mountain river: strong agitation, max ripples, ~9 km/h current, heavy foam
                ws.largeWindSpeed = 28f;
                ws.largeChaos = 1f;
                ws.largeBand0Multiplier = 0.35f;   // damp long swells (they expose the shallow bed)
                ws.largeBand1Multiplier = 1f;
                ws.largeOrientationValue = flowDeg;
                ws.ripplesWindSpeed = 15f;
                ws.ripplesChaos = 1f;
                ws.ripplesOrientationValue = flowDeg;
                ws.largeCurrentSpeedValue = 9f;
                ws.ripplesCurrentSpeedValue = 9f;
                ws.foam = true;
                ws.simulationFoamAmount = 0.85f;
                ws.foamPersistenceMultiplier = 0.7f;
                ws.foamCurrentInfluence = 1f;
                ws.foamTextureTiling = 0.35f;
                ws.simulationFoamWindCurve = AnimationCurve.Linear(0f, 0.75f, 1f, 1f); // foam regardless of wind scale
                ws.timeMultiplier = 1.2f;
                ws.scriptInteractions = true;      // CPU simulation (low resolution) for buoyancy queries
                ws.cpuEvaluateRipples = false;
                river = ws;
                ws.refractionColor = new Color(0.18f, 0.36f, 0.30f);
                ws.scatteringColor = new Color(0.02f, 0.10f, 0.09f);
                ws.absorptionDistance = 2.2f;
                ws.maxRefractionDistance = 1.5f;
            }

            // ---------- props ----------
            GameObject Prop(string name, Mesh mesh, Material[] mats, Vector3 pos, Quaternion rot, bool collider, Transform parent = null)
            {
                var go = new GameObject(name);
                go.transform.SetPositionAndRotation(pos, rot);
                if (parent != null) go.transform.SetParent(parent, true);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
                go.isStatic = true;
                return go;
            }

            Vector3 n = RiverLayout.SiteNormal, t = RiverLayout.SiteTangent;
            var site = new GameObject("Homestead").transform;
            Prop("LogCabin", cabinMesh, Slots(cabinMesh), RiverLayout.CabinPos, Quaternion.LookRotation(n), true, site);
            var campPos = RiverLayout.CampfirePos; campPos.y = HeightAt(campPos.x, campPos.z);
            Prop("FirePit", firePitMesh, new[] { matFirePit }, campPos + Vector3.down * 0.05f, Quaternion.LookRotation(t), true, site);
            Prop("LogSeats", logSeats, Slots(logSeats), campPos, Quaternion.LookRotation(t), true, site);

            var dockRot = Quaternion.LookRotation(-n);
            var dock = Prop("Dock", dockMesh, Slots(dockMesh), RiverLayout.DockRoot, dockRot, true, site);
            var kayakLocal = new Vector3(1.78f, Water - RiverLayout.DockDeckY + 0.02f, 9.5f);
            var kayakRot = dockRot * Quaternion.Euler(0, 4f, 1.5f);
            var kayakMats = Slots(kayakMesh); kayakMats[0] = slot[S_Hull];
            var kayak = Prop("Kayak", kayakMesh, kayakMats, dock.transform.TransformPoint(kayakLocal), kayakRot, false, site);
            kayak.isStatic = false;
            {
                // a capsule matches a kayak hull closely and avoids the 255-triangle convex mesh limit
                var cap = kayak.AddComponent<CapsuleCollider>();
                cap.direction = 2; cap.radius = 0.3f; cap.height = 3.9f; cap.center = new Vector3(0f, 0.0f, 0f);
                var rb = kayak.AddComponent<Rigidbody>();
                rb.mass = 22f;
                rb.centerOfMass = new Vector3(0f, -0.07f, 0f);
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.linearDamping = 0.05f; rb.angularDamping = 0.2f;
                kayak.AddComponent<RiverValley.Buoyancy>().water = river;
            }
            Prop("Paddle", paddleMesh, Slots(paddleMesh), dock.transform.TransformPoint(new Vector3(-0.25f, 0.06f, 10.6f)), dockRot * Quaternion.Euler(0, 35f, 0), false, site);
            {
                var ropeMat = new Material(Shader.Find("HDRP/Unlit"));
                ropeMat.SetColor("_UnlitColor", new Color(0.32f, 0.26f, 0.17f));
                HDMaterial.ValidateMaterial(ropeMat);
                SaveAsset(ropeMat, $"{M}/RopeLine.mat");
                void Line(string name, Vector3 cleatLocal, Vector3 bodyAnchor)
                {
                    var cleatT = new GameObject(name + "Cleat").transform;
                    cleatT.SetParent(dock.transform, false);
                    cleatT.localPosition = cleatLocal;
                    Vector3 anchorWorld = kayak.transform.TransformPoint(bodyAnchor);
                    float len = Vector3.Distance(cleatT.position, anchorWorld);
                    var j = kayak.AddComponent<SpringJoint>();
                    j.autoConfigureConnectedAnchor = false;
                    j.anchor = bodyAnchor;
                    j.connectedAnchor = cleatT.position;
                    j.spring = 350f; j.damper = 25f; j.minDistance = 0f; j.maxDistance = len + 0.2f; j.tolerance = 0.02f;
                    var lineGO = new GameObject(name);
                    lineGO.transform.SetParent(site, false);
                    var lr = lineGO.AddComponent<LineRenderer>();
                    lr.sharedMaterial = ropeMat; lr.widthMultiplier = 0.018f; lr.numCapVertices = 2;
                    lr.shadowCastingMode = ShadowCastingMode.On;
                    var ml = lineGO.AddComponent<RiverValley.MooringLine>();
                    ml.fixedPoint = cleatT; ml.body = kayak.transform; ml.bodyAnchor = bodyAnchor; ml.ropeLength = len + 0.35f;
                }
                Line("BowLine", new Vector3(2.2f / 2 - 0.18f, 0.08f, RiverLayout.DockLength - 1.6f), new Vector3(0f, 0.13f, 1.9f));
                Line("SternLine", new Vector3(2.2f / 2 - 0.18f, 0.08f, RiverLayout.DockLength - 6.4f), new Vector3(0f, 0.13f, -1.85f));
            }

            // ---------- reflection probes (realtime, captured on enable) ----------
            void Probe(string name, Vector3 pos, Vector3 size, float blend)
            {
                var go = new GameObject(name);
                go.transform.position = pos;
                go.AddComponent<ReflectionProbe>();
                var hd = go.GetComponent<HDAdditionalReflectionData>();
                if (hd == null) hd = go.AddComponent<HDAdditionalReflectionData>();
                hd.mode = ProbeSettings.Mode.Realtime;
                hd.realtimeMode = ProbeSettings.RealtimeMode.OnEnable;
                var iv = hd.influenceVolume;
                iv.shape = InfluenceShape.Box;
                iv.boxSize = size;
                iv.boxBlendDistancePositive = Vector3.one * blend;
                iv.boxBlendDistanceNegative = Vector3.one * blend;
            }
            Probe("ReflectionProbe_Cabin", RiverLayout.CabinPos + Vector3.up * 4f, new Vector3(70f, 24f, 70f), 10f);
            Probe("ReflectionProbe_Dock", new Vector3(RiverLayout.SiteRiver.x, Water + 3f, RiverLayout.SiteRiver.z), new Vector3(90f, 20f, 90f), 15f);
            Probe("ReflectionProbe_Valley", new Vector3(RiverLayout.SiteRiver.x, Water + 40f, RiverLayout.SiteRiver.z), new Vector3(900f, 300f, 900f), 60f);

            // ---------- rocks, boulders, deadwood ----------
            var rocksRoot = new GameObject("Rocks").transform;
            var rrng = new System.Random(99);
            float RR() => (float)rrng.NextDouble();
            bool NearSite(float x, float z, float clearance)
            {
                var p = new Vector2(x, z);
                return Vector2.Distance(p, cabin2) < 12f + clearance
                       || RiverLayout.DistToSegmentXZ(x, z, pathA, pathB) < 2.5f + clearance
                       || RiverLayout.DistToSegmentXZ(x, z, RiverLayout.DockRoot, RiverLayout.DockEnd) < 3.5f + clearance
                       || Vector2.Distance(p, fire2) < 4f + clearance;
            }
            void Place(string name, Mesh mesh, Material mat, float x, float z, float scale, float sink, bool collider = true, float tilt = 6f)
            {
                float h = HeightAt(x, z);
                var go = Prop(name, mesh, new[] { mat }, new Vector3(x, h - scale * sink, z),
                    Quaternion.Euler(RR() * tilt * 2 - tilt, RR() * 360f, RR() * tilt * 2 - tilt), collider, rocksRoot);
                go.transform.localScale = Vector3.one * scale;
            }
            int placed = 0;
            for (int i = 0; i < 700 && placed < 140; i++) // mid-stream boulders breaking the surface (rapids)
            {
                float z = Mathf.Lerp(350f, 1650f, RR());
                float hwz = RiverLayout.HalfWidth(z);
                Vector3 pt = new Vector3(RiverLayout.RiverX(z), 0, z) + RiverLayout.Normal(z) * Mathf.Lerp(-hwz + 1.5f, hwz - 1.5f, RR());
                float sc = Mathf.Lerp(0.7f, 1.9f, RR());
                if (NearSite(pt.x, pt.z, sc + 3f)) continue;
                var go = Prop("RiverRock", riverRockMeshes[rrng.Next(riverRockMeshes.Count)], new[] { matRiverRock },
                    new Vector3(pt.x, HeightAt(pt.x, pt.z) - sc * 0.15f, pt.z), Quaternion.Euler(RR() * 14f - 7f, RR() * 360f, RR() * 14f - 7f), true, rocksRoot);
                go.transform.localScale = new Vector3(sc * Mathf.Lerp(0.9f, 1.3f, RR()), sc * Mathf.Lerp(0.8f, 1.1f, RR()), sc * Mathf.Lerp(0.9f, 1.3f, RR()));
                placed++;
            }
            placed = 0;
            for (int i = 0; i < 500 && placed < 190; i++) // tessellated river rocks along the water's edge
            {
                float z = Mathf.Lerp(350f, 1650f, RR());
                int side = RR() < 0.5f ? -1 : 1;
                float bb = Mathf.Lerp(-4f, 2.5f, RR());
                Vector3 pt = new Vector3(RiverLayout.RiverX(z), 0, z) + RiverLayout.Normal(z) * side * (RiverLayout.HalfWidth(z) + bb);
                float sc = Mathf.Lerp(0.35f, 1.6f, RR() * RR());
                if (NearSite(pt.x, pt.z, sc)) continue;
                var go = Prop("RiverRock", riverRockMeshes[rrng.Next(riverRockMeshes.Count)], new[] { matRiverRock },
                    new Vector3(pt.x, HeightAt(pt.x, pt.z) - sc * 0.25f, pt.z), Quaternion.Euler(RR() * 10f - 5f, RR() * 360f, RR() * 10f - 5f), true, rocksRoot);
                go.transform.localScale = new Vector3(sc * Mathf.Lerp(0.85f, 1.2f, RR()), sc * Mathf.Lerp(0.8f, 1.1f, RR()), sc * Mathf.Lerp(0.85f, 1.2f, RR()));
                placed++;
            }
            placed = 0;
            for (int i = 0; i < 900 && placed < 220; i++) // mossy rocks in the woods and meadows
            {
                float x = 1000f + (RR() - 0.5f) * 1000f, z = 1000f + (RR() - 0.5f) * 1000f;
                if (RiverLayout.BankDist(x, z) < 5f || NearSite(x, z, 3f) || SlopeAt(x, z) > 35f) continue;
                var (mesh, mat) = mossRocks[rrng.Next(mossRocks.Count)];
                Place("MossRock", mesh, mat, x, z, Mathf.Lerp(0.5f, 1.6f, RR() * RR()), 0.08f);
                placed++;
            }
            {
                var lodRoot = new GameObject("Boulder");
                var rends = new List<Renderer>();
                for (int i = 0; i < boulderLods.Count; i++)
                {
                    var g = new GameObject("LOD" + i); g.transform.SetParent(lodRoot.transform, false);
                    g.AddComponent<MeshFilter>().sharedMesh = boulderLods[i];
                    var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = matBoulder; rends.Add(mr);
                }
                var lods = new LOD[rends.Count];
                for (int i = 0; i < lods.Length; i++) lods[i] = new LOD(i == lods.Length - 1 ? 0.004f : 0.25f / (1 << i), new[] { rends[i] });
                lodRoot.AddComponent<LODGroup>().SetLODs(lods);
                lodRoot.AddComponent<MeshCollider>().sharedMesh = boulderLods[boulderLods.Count - 1];
                var boulderPrefab = PrefabUtility.SaveAsPrefabAsset(lodRoot, $"{PF}/Boulder.prefab");
                Object.DestroyImmediate(lodRoot);
                placed = 0;
                for (int i = 0; i < 2500 && placed < 120; i++) // big boulders on the mountainsides
                {
                    float x = 1000f + (RR() - 0.5f) * 1700f, z = 1000f + (RR() - 0.5f) * 1700f;
                    float s = SlopeAt(x, z), h = HeightAt(x, z);
                    if (s < 12f || s > 38f || h < Water + 40f || NearSite(x, z, 10f)) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(boulderPrefab, rocksRoot);
                    float sc = Mathf.Lerp(1.5f, 5f, RR());
                    go.transform.SetPositionAndRotation(new Vector3(x, h - sc * 0.3f, z), Quaternion.Euler(RR() * 20f - 10f, RR() * 360f, RR() * 20f - 10f));
                    go.transform.localScale = Vector3.one * sc;
                    go.isStatic = true;
                    placed++;
                }
            }
            placed = 0;
            for (int i = 0; i < 1500 && placed < 70; i++) // stumps and fallen trunks in the forest
            {
                float x = 1000f + (RR() - 0.5f) * 900f, z = 1000f + (RR() - 0.5f) * 900f;
                float h = HeightAt(x, z), s = SlopeAt(x, z);
                if (RiverLayout.ForestDensity(x, z, h, s) < 0.5f || NearSite(x, z, 4f) || s > 30f) continue;
                if ((placed & 1) == 0) Place("Stump", stumpMesh, matStump, x, z, Mathf.Lerp(0.7f, 1.1f, RR()), 0.05f, true, 4f);
                else Place("FallenTrunk", deadTrunkMesh, matDeadTrunk, x, z, Mathf.Lerp(0.9f, 1.3f, RR()), 0.15f, true, 3f);
                placed++;
            }

            // ---------- player ----------
            {
                var player = new GameObject("Player");
                player.tag = "Player";
                Vector3 start = RiverLayout.DockRoot - n * 1.2f;
                start.y = RiverLayout.DockDeckY + 0.05f;
                player.transform.SetPositionAndRotation(start, Quaternion.LookRotation(-n) * Quaternion.Euler(0, 8f, 0));
                var cc = player.AddComponent<CharacterController>();
                cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.92f, 0); cc.stepOffset = 0.35f; cc.slopeLimit = 50f;
                var pivot = new GameObject("CameraPivot").transform;
                pivot.SetParent(player.transform, false);
                pivot.localPosition = new Vector3(0, 1.65f, 0);
                pivot.localRotation = Quaternion.Euler(2f, 0, 0);
                var camGO = new GameObject("PlayerCamera");
                camGO.tag = "MainCamera";
                camGO.transform.SetParent(pivot, false);
                var cam = camGO.AddComponent<Camera>();
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 4000f;
                camGO.AddComponent<AudioListener>();
                var hdc = camGO.AddComponent<HDAdditionalCameraData>();
                hdc.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
                player.AddComponent<RiverValley.FirstPersonController>().cameraPivot = pivot;
            }

            // ---------- sun, sky, clouds, fog, exposure ----------
            {
                var go = new GameObject("Sun");
                go.transform.rotation = Quaternion.Euler(13f, 252f, 0f); // low golden-hour sun from the east, lighting the western peaks
                var light = go.AddComponent<Light>();
                light.type = LightType.Directional;
                var hdl = go.AddComponent<HDAdditionalLightData>();
                hdl.shadowResolution.useOverride = true;
                hdl.shadowResolution.@override = 4096;
                light.lightUnit = LightUnit.Lux;
                light.intensity = 100000f;
                light.useColorTemperature = true;
                light.colorTemperature = 5400f;
                light.color = Color.white;
                light.shadows = LightShadows.Soft;
                RenderSettings.sun = light;
            }
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            SaveAsset(profile, $"{Gen}/SkyAndPost.asset");
            var vis = profile.Add<VisualEnvironment>(true);
            vis.skyType.Override((int)SkyType.PhysicallyBased);
            vis.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            profile.Add<PhysicallyBasedSky>(true);
            var clouds = profile.Add<VolumetricClouds>(true);
            clouds.enable.Override(true);
            clouds.cloudPreset = VolumetricClouds.CloudPresets.Sparse;
            var fog = profile.Add<Fog>(true);
            fog.enabled.Override(true);
            fog.meanFreePath.Override(1600f);
            fog.baseHeight.Override(Water);
            fog.maximumHeight.Override(Water + 450f);
            fog.enableVolumetricFog.Override(true);
            fog.albedo.Override(new Color(0.85f, 0.9f, 1f));
            fog.anisotropy.Override(0.5f);
            var exposure = profile.Add<Exposure>(true);
            exposure.mode.Override(ExposureMode.Automatic);
            exposure.limitMin.Override(8f);
            exposure.limitMax.Override(15f);
            exposure.compensation.Override(0.4f);
            exposure.adaptationMode.Override(AdaptationMode.Fixed);
            var tone = profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
            var waterR = profile.Add<WaterRendering>(true); waterR.enable.Override(true);
            var shadows = profile.Add<HDShadowSettings>(true); shadows.maxShadowDistance.Override(700f); shadows.cascadeShadowSplitCount.Override(4);
            var contact = profile.Add<ContactShadows>(true); contact.enable.Override(true); contact.length.Override(0.35f);
            var ssao = profile.Add<ScreenSpaceAmbientOcclusion>(true); ssao.intensity.Override(0.9f); ssao.radius.Override(1.5f);
            var ssgi = profile.Add<GlobalIllumination>(true); ssgi.enable.Override(true); ssgi.fullResolutionSS.Override(false);
            var micro = profile.Add<MicroShadowing>(true); micro.enable.Override(true);
            var diffusion = profile.Add<DiffusionProfileList>(true); diffusion.diffusionProfiles.Override(new[] { HDAssets.FoliageProfile });
            var ssr = profile.Add<ScreenSpaceReflection>(true); ssr.enabled.Override(true);
            var bloom = profile.Add<Bloom>(true); bloom.intensity.Override(0.08f);
            var grade = profile.Add<ColorAdjustments>(true); grade.saturation.Override(8f); grade.contrast.Override(6f);
            foreach (var comp in profile.components) AssetDatabase.AddObjectToAsset(comp, profile);
            EditorUtility.SetDirty(profile);
            {
                var go = new GameObject("Sky and Post Volume");
                var vol = go.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
            }

            // ---------- save ----------
            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (var s in EditorBuildSettings.scenes) if (s.path != ScenePath) list.Add(s);
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            // release the large temporary arrays/textures from generation before rendering
            EditorUtility.UnloadUnusedAssetsImmediate();
            System.GC.Collect();
            Log($"scene saved: {ScenePath} ({sw.Elapsed.TotalSeconds:F1}s)");
        }

        // =====================================================================================

        /// <summary>Headless check that the kayak floats and bobs: renders frames (advancing the water simulation)
        /// while stepping buoyancy + physics manually, then logs the motion range.</summary>
        public static void TestBuoyancy()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ShaderUtil.allowAsyncCompilation = false;
            var kayak = GameObject.Find("Kayak");
            var buoy = kayak.GetComponent<RiverValley.Buoyancy>();
            var camGO = new GameObject("TestCam");
            var cam = camGO.AddComponent<Camera>();
            camGO.AddComponent<HDAdditionalCameraData>();
            camGO.transform.position = kayak.transform.position + new Vector3(0f, 4f, -8f);
            camGO.transform.LookAt(kayak.transform);
            cam.targetTexture = new RenderTexture(320, 180, 24);
            var prevMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            const float dt = 0.02f;
            float minY = float.MaxValue, maxY = float.MinValue, maxRoll = 0f, maxPitch = 0f;
            Vector3 start = kayak.transform.position;
            var sb = new System.Text.StringBuilder();
            // Gentle on the machine: small render target, render (which advances the water simulation) only every
            // 5th physics step, and sleep between frames so the GPU queue drains. No busy-waiting.
            for (int i = 0; i < 300; i++)
            {
                if (i % 5 == 0)
                {
                    cam.Render();
                    System.Threading.Thread.Sleep(30);
                }
                buoy.Step();
                Physics.Simulate(dt);
                if (i < 100) continue; // let it settle
                var p = kayak.transform.position;
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                var e = kayak.transform.localEulerAngles;
                float roll = Mathf.DeltaAngle(0f, e.z), pitch = Mathf.DeltaAngle(0f, e.x);
                maxRoll = Mathf.Max(maxRoll, Mathf.Abs(roll)); maxPitch = Mathf.Max(maxPitch, Mathf.Abs(pitch));
                if (i % 50 == 0) sb.Append($" t={i * dt:F1}s y={p.y - Water:F3} roll={roll:F1} pitch={pitch:F1};");
            }
            Physics.simulationMode = prevMode;
            Log($"buoyancy: water queries hit {buoy.queryHits} / missed {buoy.queryMisses}; waterline offset {minY - Water:F3}..{maxY - Water:F3} m " +
                $"(bob {maxY - minY:F3} m), max roll {maxRoll:F1} deg, max pitch {maxPitch:F1} deg, drift {Vector3.Distance(start, kayak.transform.position):F2} m");
            Log("samples:" + sb);
        }

        public static void RenderShots()
        {
            ShaderUtil.allowAsyncCompilation = false;
            foreach (var k in Object.FindObjectsByType<RiverValley.TerrainMaterialKeywords>(FindObjectsSortMode.None)) k.Apply();
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Screenshots");
            Directory.CreateDirectory(dir);

            Vector3 n = RiverLayout.SiteNormal, t = RiverLayout.SiteTangent, c = RiverLayout.SiteRiver;
            Vector3 cabin = RiverLayout.CabinPos, dockEnd = RiverLayout.DockEnd, root = RiverLayout.DockRoot;
            float hw = RiverLayout.SiteHalfWidth;
            Vector3 Y(Vector3 v, float y) => new Vector3(v.x, y, v.z);

            var shots = new List<(string name, Vector3 pos, Vector3 look)>();
            var playerCam = GameObject.Find("PlayerCamera");
            if (playerCam != null)
                shots.Add(("01_player_start", playerCam.transform.position, playerCam.transform.position + playerCam.transform.forward * 20f));
            Vector3 mid = (cabin + dockEnd) * 0.5f;
            shots.Add(("02_cabin_and_dock", Y(c - n * (hw * 0.6f) - t * 38f, Water + 8f), Y(mid, Water + 2.5f)));
            shots.Add(("03_valley_aerial", Y(c - t * 330f + n * 50f, Water + 120f), Y(c + t * 220f, Water + 20f)));
            var kayak = GameObject.Find("Kayak");
            Vector3 kp = kayak != null ? kayak.transform.position : dockEnd;
            shots.Add(("04_kayak_closeup", Y(root - n * 7f - t * 4.5f, RiverLayout.DockDeckY + 1.7f), kp));
            shots.Add(("05_cabin_front", Y(RiverLayout.PathStart - n * 5f + t * 7f, RiverLayout.CabinPadH + 1.7f), Y(cabin, RiverLayout.CabinPadH + 2.2f)));
            shots.Add(("06_porch_view", Y(cabin - n * (RiverLayout.CabinD / 2 + 1.2f) + t * 1.5f, RiverLayout.CabinPadH + 2.3f), Y(c - n * 40f - t * 30f, Water + 14f)));
            shots.Add(("07_peaks_from_river", Y(c - t * 60f, Water + 3f), Y(c + t * 400f - n * 150f, Water + 260f)));
            var rock = GameObject.Find("RiverRock");
            if (rock != null)
            {
                var rp = rock.transform.position;
                shots.Add(("08_river_rock_closeup", rp + new Vector3(1.6f, 1.1f, -1.4f) * Mathf.Max(1f, rock.transform.localScale.x), rp));
            }

            var go = new GameObject("ShotCam");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 60f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 4000f;
            var hdc = go.AddComponent<HDAdditionalCameraData>();
            hdc.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            const int W = 1920, H = 1080;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            foreach (var s in shots)
            {
                go.transform.position = s.pos;
                go.transform.LookAt(s.look);
                for (int i = 0; i < 24; i++)  // converge TAA, auto exposure and volumetrics, paced so the GPU queue drains
                {
                    cam.Render();
                    System.Threading.Thread.Sleep(15);
                }
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, s.name + ".png"), tex.EncodeToPNG());
                Log("rendered " + s.name);
            }
            cam.targetTexture = null;
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
