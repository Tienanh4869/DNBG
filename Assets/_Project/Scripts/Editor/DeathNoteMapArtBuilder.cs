using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeathNoteBR.Editor
{
    /// <summary>
    /// Generates stylized procedural textures, URP Lit materials, and CS:GO/Dust2-inspired
    /// Death Note arena props (KIRA shop, L banner, DEATH NOTE wall, Ryuk billboard, crates, palms).
    /// </summary>
    public static class DeathNoteMapArtBuilder
    {
        private const string MatFolder = "Assets/_Project/Art/Materials";

        public struct ArenaPalette
        {
            public Material FloorCobble;
            public Material StuccoYellow;
            public Material StuccoCream;
            public Material BuildingConcrete;
            public Material WoodCrate;
            public Material MetalBarrel;
            public Material DarkTrim;
            public Material AwningGreenA;
            public Material AwningGreenB;
            public Material PalmTrunk;
            public Material PalmLeaf;
            public Material CoverZone;
            public Material KiraSign;
            public Material LBanner;
            public Material DeathNoteSign;
            public Material RyukBillboard;
            public Material DeathNoteBook;
        }

        public static ArenaPalette CreateArenaPalette()
        {
            var p = new ArenaPalette
            {
                FloorCobble = CreateLitMat("CobbleFloorMat", Color.white, CreateCobbleTexture("CobbleTex"), new Vector2(18f, 18f), 0.15f),
                StuccoYellow = CreateLitMat("StuccoYellowMat", Color.white, CreateNoiseTexture("StuccoYellowTex", new Color(0.84f, 0.72f, 0.36f), 0.06f), new Vector2(2f, 2f), 0.1f),
                StuccoCream = CreateLitMat("StuccoCreamMat", Color.white, CreateNoiseTexture("StuccoCreamTex", new Color(0.85f, 0.83f, 0.76f), 0.05f), new Vector2(2f, 2f), 0.1f),
                BuildingConcrete = CreateLitMat("BuildingConcreteMat", Color.white, CreateBuildingTexture("BuildingTex"), new Vector2(2f, 2f), 0.12f),
                WoodCrate = CreateLitMat("WoodCrateMat", Color.white, CreateCrateTexture("WoodCrateTex"), Vector2.one, 0.2f),
                MetalBarrel = CreateLitMat("MetalBarrelMat", Color.white, CreateBarrelTexture("MetalBarrelTex"), Vector2.one, 0.45f),
                DarkTrim = CreateLitMat("DarkTrimMat", new Color(0.14f, 0.15f, 0.17f), null, null, 0.3f),
                AwningGreenA = CreateLitMat("AwningGreenA", new Color(0.30f, 0.46f, 0.24f), null, null, 0.15f),
                AwningGreenB = CreateLitMat("AwningGreenB", new Color(0.20f, 0.34f, 0.18f), null, null, 0.15f),
                PalmTrunk = CreateLitMat("PalmTrunkMat", new Color(0.45f, 0.33f, 0.22f), null, null, 0.1f),
                PalmLeaf = CreateLitMat("PalmLeafMat", new Color(0.26f, 0.45f, 0.20f), null, null, 0.15f),
                CoverZone = CreateLitMat("CoverZoneMat", new Color(0.22f, 0.65f, 0.36f, 0.32f), null, null, 0.1f, transparent: true),
                KiraSign = CreateLitMat("KiraSignMat", Color.white, CreateKiraSignTexture("KiraSignTex"), Vector2.one, 0.1f),
                LBanner = CreateLitMat("LBannerMat", Color.white, CreateLBannerTexture("LBannerTex"), Vector2.one, 0.1f),
                DeathNoteSign = CreateLitMat("DeathNoteSignMat", Color.white, CreateDeathNoteSignTexture("DeathNoteSignTex", new Color(0.16f, 0.17f, 0.19f), new Color(0.90f, 0.90f, 0.88f)), Vector2.one, 0.1f),
                RyukBillboard = CreateLitMat("RyukBillboardMat", Color.white, CreateRyukBillboardTexture("RyukBillboardTex"), Vector2.one, 0.15f),
                DeathNoteBook = CreateLitMat("DeathNoteBookMat", Color.white, CreateDeathNoteSignTexture("DeathNoteBookTex", new Color(0.08f, 0.08f, 0.09f), new Color(0.92f, 0.92f, 0.92f)), Vector2.one, 0.2f),
            };
            return p;
        }

        public static Material CreateLitMat(string name, Color color, Texture2D baseMap = null, Vector2? tiling = null, float smoothness = 0.2f, bool transparent = false)
        {
            string matPath = $"{MatFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", color);
            mat.color = color;
            mat.SetFloat("_Smoothness", smoothness);

            if (baseMap != null)
            {
                mat.SetTexture("_BaseMap", baseMap);
                mat.mainTexture = baseMap;
                Vector2 t = tiling ?? Vector2.one;
                mat.SetTextureScale("_BaseMap", t);
                mat.mainTextureScale = t;
            }

            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = (int)RenderQueue.Transparent;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static void BuildStylizedArena(ArenaPalette pal)
        {
            UpgradeIndustrialMaterialsToURP();

            // Configure bright sunny sky + directional sun
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.76f, 0.85f, 0.94f);
            RenderSettings.fogStartDistance = 35f;
            RenderSettings.fogEndDistance = 110f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.74f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.75f, 0.73f, 0.68f);
            RenderSettings.ambientGroundColor = new Color(0.45f, 0.42f, 0.38f);

            Light sun = Object.FindFirstObjectByType<Light>();
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(46f, -35f, 0f);
                sun.color = new Color(1f, 0.95f, 0.84f);
                sun.intensity = 1.35f;
                sun.shadows = LightShadows.Soft;
            }

            // Cobblestone Courtyard Floor (140m x 140m)
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "ArenaFloor";
            floor.transform.localScale = new Vector3(14f, 1f, 14f);
            floor.GetComponent<Renderer>().sharedMaterial = pal.FloorCobble;

            var arenaRoot = new GameObject("DeathNoteArena");

            // Perimeter walls (120m x 120m playable FPS arena)
            CreateBox(arenaRoot.transform, "Perimeter_N", new Vector3(0f, 4f, 60f), new Vector3(122f, 8f, 1.5f), pal.StuccoCream);
            CreateBox(arenaRoot.transform, "Perimeter_S", new Vector3(0f, 4f, -60f), new Vector3(122f, 8f, 1.5f), pal.StuccoCream);
            CreateBox(arenaRoot.transform, "Perimeter_E", new Vector3(60f, 4f, 0f), new Vector3(1.5f, 8f, 122f), pal.StuccoYellow);
            CreateBox(arenaRoot.transform, "Perimeter_W", new Vector3(-60f, 4f, 0f), new Vector3(1.5f, 8f, 122f), pal.StuccoYellow);

            // Left Market Stall ("KIRA" shop)
            BuildKiraMarketStall(arenaRoot.transform, new Vector3(-28f, 0f, -6f), pal);

            // Right Courtyard Wall ("DEATH NOTE" wall + side alley)
            BuildDeathNoteWall(arenaRoot.transform, new Vector3(28f, 0f, -4f), pal);

            // Center Mid-Lane Archway + Overhead L Banner & Ryuk Billboard
            BuildMidArchway(arenaRoot.transform, new Vector3(0f, 0f, 22f), pal);

            // Tactical Crates & Barrels for Dust2-style cover across 120m arena
            BuildCrateStack(arenaRoot.transform, "MidCrates_Left", new Vector3(-11f, 0f, 6f), pal.WoodCrate, pal.MetalBarrel);
            BuildCrateStack(arenaRoot.transform, "MidCrates_Right", new Vector3(12f, 0f, 10f), pal.WoodCrate, pal.MetalBarrel);
            BuildCrateStack(arenaRoot.transform, "SouthCrates_W", new Vector3(-14f, 0f, -26f), pal.WoodCrate, pal.MetalBarrel);
            BuildCrateStack(arenaRoot.transform, "SouthCrates_E", new Vector3(16f, 0f, -24f), pal.WoodCrate, pal.MetalBarrel);
            BuildCrateStack(arenaRoot.transform, "NorthCrates_W", new Vector3(-16f, 0f, 38f), pal.WoodCrate, pal.MetalBarrel);
            BuildCrateStack(arenaRoot.transform, "NorthCrates_E", new Vector3(16f, 0f, 38f), pal.WoodCrate, pal.MetalBarrel);

            // Interior LoS blockers (lanes & bombsite-style corridors)
            CreateBox(arenaRoot.transform, "AlleyBlock_SW", new Vector3(-26f, 2.5f, -32f), new Vector3(12f, 5f, 3f), pal.StuccoYellow);
            CreateBox(arenaRoot.transform, "AlleyBlock_SE", new Vector3(26f, 2.5f, -32f), new Vector3(12f, 5f, 3f), pal.StuccoCream);
            CreateBox(arenaRoot.transform, "AlleyBlock_NW", new Vector3(-28f, 2.5f, 32f), new Vector3(10f, 5f, 4f), pal.StuccoCream);
            CreateBox(arenaRoot.transform, "AlleyBlock_NE", new Vector3(28f, 2.5f, 32f), new Vector3(10f, 5f, 4f), pal.StuccoYellow);
            CreateBox(arenaRoot.transform, "MidDivider_S", new Vector3(0f, 2f, -18f), new Vector3(10f, 4f, 2.5f), pal.StuccoCream);

            // Background Skyline Buildings + Industrial Hangars
            CreateBox(arenaRoot.transform, "Skyline_NE", new Vector3(48f, 9f, 54f), new Vector3(18f, 18f, 14f), pal.BuildingConcrete);
            CreateBox(arenaRoot.transform, "Skyline_NW", new Vector3(-48f, 8f, 56f), new Vector3(18f, 16f, 14f), pal.BuildingConcrete);
            CreateBox(arenaRoot.transform, "Skyline_E", new Vector3(68f, 8f, 8f), new Vector3(14f, 16f, 24f), pal.BuildingConcrete);
            CreateBox(arenaRoot.transform, "Skyline_W", new Vector3(-68f, 7f, -10f), new Vector3(14f, 14f, 24f), pal.BuildingConcrete);
            CreateBox(arenaRoot.transform, "Skyline_S", new Vector3(0f, 8f, -68f), new Vector3(28f, 16f, 14f), pal.BuildingConcrete);

            PlaceIndustrialPrefab(arenaRoot.transform, "Assets/RPG_FPS_game_assets_industrial/Buildings/Industrial/Hangars/Hangar_v1/Hangar_v1_half.prefab", "IndustrialHangar_N", new Vector3(0f, 0f, 48f), Quaternion.Euler(0f, 180f, 0f), Vector3.one);
            PlaceIndustrialPrefab(arenaRoot.transform, "Assets/RPG_FPS_game_assets_industrial/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_basic.prefab", "IndustrialHangar_E", new Vector3(46f, 0f, -10f), Quaternion.Euler(0f, -90f, 0f), Vector3.one);
            PlaceIndustrialPrefab(arenaRoot.transform, "Assets/RPG_FPS_game_assets_industrial/Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_basic.prefab", "IndustrialHangar_W", new Vector3(-46f, 0f, 18f), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            PlaceIndustrialPrefab(arenaRoot.transform, "Assets/RPG_FPS_game_assets_industrial/Buildings/Industrial/Hangars/Hangar_v1/Hangar_v1_half.prefab", "IndustrialHangar_S", new Vector3(0f, 0f, -48f), Quaternion.identity, Vector3.one);

            // Palm Trees
            BuildPalmTree(arenaRoot.transform, "Palm_NW", new Vector3(-38f, 0f, 16f), pal);
            BuildPalmTree(arenaRoot.transform, "Palm_NE", new Vector3(38f, 0f, 26f), pal);
            BuildPalmTree(arenaRoot.transform, "Palm_SE", new Vector3(40f, 0f, -38f), pal);
            BuildPalmTree(arenaRoot.transform, "Palm_SW", new Vector3(-40f, 0f, -38f), pal);

            CreatePostProcessVolume(arenaRoot.transform);
        }

        private static void CreatePostProcessVolume(Transform parent)
        {
            const string profilePath = "Assets/_Project/Settings/DeathNotePostProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }

            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.35f);

            if (!profile.TryGet(out Tonemapping tone)) tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out ColorAdjustments colorAdj)) colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.contrast.Override(10f);
            colorAdj.saturation.Override(12f);

            EditorUtility.SetDirty(profile);

            var volGo = new GameObject("GlobalPostVolume");
            volGo.transform.SetParent(parent, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        private static void BuildKiraMarketStall(Transform parent, Vector3 pos, ArenaPalette pal)
        {
            var shop = new GameObject("KiraMarketStall");
            shop.transform.SetParent(parent, false);
            shop.transform.position = pos;

            // Back & side walls
            CreateBox(shop.transform, "BackWall", new Vector3(-2.5f, 2.2f, 0f), new Vector3(0.6f, 4.4f, 9f), pal.StuccoCream);
            CreateBox(shop.transform, "SideWall_N", new Vector3(-0.5f, 1.8f, 4.2f), new Vector3(4.2f, 3.6f, 0.6f), pal.StuccoYellow);
            CreateBox(shop.transform, "SideWall_S", new Vector3(-0.5f, 1.8f, -4.2f), new Vector3(4.2f, 3.6f, 0.6f), pal.StuccoYellow);

            // KIRA Sign Header above awning
            CreateBox(shop.transform, "HeaderBeam", new Vector3(1.4f, 3.9f, 0f), new Vector3(0.5f, 1.5f, 8.8f), pal.StuccoCream);
            var sign = CreateBox(shop.transform, "KiraSign", new Vector3(1.7f, 3.9f, 0f), new Vector3(0.08f, 1.35f, 7.6f), pal.KiraSign);
            sign.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            sign.transform.localScale = new Vector3(7.6f, 1.35f, 0.08f);

            // Green striped awning
            for (int i = 0; i < 6; i++)
            {
                float z = -3.5f + i * 1.4f;
                var strip = CreateBox(shop.transform, $"Awning_{i}", new Vector3(2.2f, 2.85f, z), new Vector3(2.2f, 0.12f, 1.38f), i % 2 == 0 ? pal.AwningGreenA : pal.AwningGreenB);
                strip.transform.localRotation = Quaternion.Euler(0f, 0f, -18f);
            }

            // Counter & goods inside + crate/barrel outside
            CreateBox(shop.transform, "Counter", new Vector3(-0.8f, 0.55f, 0f), new Vector3(1.2f, 1.1f, 6.5f), pal.DarkTrim);
            CreateBox(shop.transform, "CrateFront", new Vector3(2.5f, 0.7f, -2.2f), new Vector3(1.4f, 1.4f, 1.4f), pal.WoodCrate);
            BuildBarrel(shop.transform, "BarrelFront", new Vector3(2.8f, 0f, 2.5f), pal.MetalBarrel);
        }

        private static void BuildDeathNoteWall(Transform parent, Vector3 pos, ArenaPalette pal)
        {
            var wallGroup = new GameObject("DeathNoteWall");
            wallGroup.transform.SetParent(parent, false);
            wallGroup.transform.position = pos;

            // Ochre stucco wall + white inset panel
            CreateBox(wallGroup.transform, "MainWall", new Vector3(0f, 2f, 0f), new Vector3(0.8f, 4f, 11f), pal.StuccoYellow);
            CreateBox(wallGroup.transform, "InsetPanel", new Vector3(-0.42f, 1.8f, 0f), new Vector3(0.08f, 2.6f, 8.2f), pal.StuccoCream);

            // DEATH NOTE Chalkboard Sign on top
            var sign = CreateBox(wallGroup.transform, "DeathNoteSign", new Vector3(-0.45f, 4.4f, 0f), new Vector3(8.5f, 1.6f, 0.25f), pal.DeathNoteSign);
            sign.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);

            // Tilted Death Note Book prop on wall
            var book = CreateBox(wallGroup.transform, "DeathNoteBookProp", new Vector3(-0.52f, 1.9f, -1.2f), new Vector3(1.1f, 1.45f, 0.14f), pal.DeathNoteBook);
            book.transform.localRotation = Quaternion.Euler(0f, -90f, 10f);

            // Crates in front
            CreateBox(wallGroup.transform, "CrateA", new Vector3(-1.8f, 0.75f, -3.5f), new Vector3(1.5f, 1.5f, 1.5f), pal.WoodCrate);
            CreateBox(wallGroup.transform, "CrateB", new Vector3(-1.8f, 0.6f, 3.6f), new Vector3(1.2f, 1.2f, 1.2f), pal.WoodCrate);
        }

        private static void BuildMidArchway(Transform parent, Vector3 pos, ArenaPalette pal)
        {
            var arch = new GameObject("MidArchway");
            arch.transform.SetParent(parent, false);
            arch.transform.position = pos;

            // Left & right pillars + upper bridge
            CreateBox(arch.transform, "Pillar_L", new Vector3(-7f, 2.5f, 0f), new Vector3(5f, 5f, 2.2f), pal.StuccoCream);
            CreateBox(arch.transform, "Pillar_R", new Vector3(7f, 2.5f, 0f), new Vector3(5f, 5f, 2.2f), pal.StuccoCream);
            CreateBox(arch.transform, "BridgeTop", new Vector3(0f, 4.6f, 0f), new Vector3(19f, 2.6f, 2.2f), pal.BuildingConcrete);
            CreateBox(arch.transform, "TrimBand", new Vector3(0f, 3.4f, 0f), new Vector3(19.2f, 0.28f, 2.3f), pal.StuccoYellow);

            // Hanging "L" Banner
            var lBanner = CreateBox(arch.transform, "L_Banner", new Vector3(-4.2f, 4.2f, -2.5f), new Vector3(2.2f, 3.2f, 0.1f), pal.LBanner);
            lBanner.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            // Hanging Ryuk Billboard
            var ryuk = CreateBox(arch.transform, "RyukBillboard", new Vector3(3.2f, 5.2f, -2.0f), new Vector3(4.2f, 2.6f, 0.18f), pal.RyukBillboard);
            ryuk.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            // Overhead power cables
            CreateBox(arch.transform, "Cable_1", new Vector3(0f, 6.6f, -2.2f), new Vector3(24f, 0.05f, 0.05f), pal.DarkTrim);
            CreateBox(arch.transform, "Cable_2", new Vector3(0f, 6.2f, -2.4f), new Vector3(24f, 0.04f, 0.04f), pal.DarkTrim);
        }

        private static void BuildCrateStack(Transform parent, string name, Vector3 pos, Material crateMat, Material barrelMat)
        {
            var stack = new GameObject(name);
            stack.transform.SetParent(parent, false);
            stack.transform.position = pos;

            GameObject box = PlaceIndustrialPrefab(stack.transform, "Assets/RPG_FPS_game_assets_industrial/Boxes/Wooden_box_v1/Wooden_box_v1_LD1.prefab", "Crate_Base", Vector3.zero, Quaternion.identity, Vector3.one);
            if (box == null)
            {
                CreateBox(stack.transform, "Crate_Base", new Vector3(0f, 0.7f, 0f), new Vector3(1.4f, 1.4f, 1.4f), crateMat);
                var topCrate = CreateBox(stack.transform, "Crate_Top", new Vector3(0.1f, 1.9f, -0.05f), new Vector3(1.0f, 1.0f, 1.0f), crateMat);
                topCrate.transform.localRotation = Quaternion.Euler(0f, 18f, 0f);
            }
            BuildBarrel(stack.transform, "Barrel", new Vector3(1.5f, 0f, 0.4f), barrelMat);
        }

        private static void BuildBarrel(Transform parent, string name, Vector3 localPos, Material barrelMat)
        {
            GameObject b = PlaceIndustrialPrefab(parent, "Assets/RPG_FPS_game_assets_industrial/Barrels/Barrel_v1/Barrel_v1_LD1.prefab", name, localPos, Quaternion.identity, Vector3.one);
            if (b != null) return;

            var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.name = name;
            barrel.transform.SetParent(parent, false);
            barrel.transform.localPosition = localPos + new Vector3(0f, 0.65f, 0f);
            barrel.transform.localScale = new Vector3(0.85f, 0.65f, 0.85f);
            barrel.GetComponent<Renderer>().sharedMaterial = barrelMat;
        }

        private static GameObject PlaceIndustrialPrefab(Transform parent, string assetPath, string name, Vector3 localPos, Quaternion localRot, Vector3 scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return null;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            instance.transform.localPosition = localPos;
            instance.transform.localRotation = localRot;
            instance.transform.localScale = scale;

            // Snap prefab's lowest renderer bound flush to y = 0 so it never sinks into the floor
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                instance.transform.position += new Vector3(0f, localPos.y - b.min.y, 0f);
            }

            // Ensure hangars/buildings are hollow & walkable inside (non-convex MeshColliders, no blocking doors)
            if (assetPath.Contains("Hangars"))
            {
                foreach (MeshCollider mc in instance.GetComponentsInChildren<MeshCollider>(true))
                {
                    mc.convex = false;
                }
                foreach (BoxCollider bc in instance.GetComponentsInChildren<BoxCollider>(true))
                {
                    Object.DestroyImmediate(bc);
                }
                foreach (Transform t in instance.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.ToLowerInvariant().Contains("door") || t.name.ToLowerInvariant().Contains("gate"))
                    {
                        t.gameObject.SetActive(false);
                    }
                }
            }
            return instance;
        }

        private static void UpgradeIndustrialMaterialsToURP()
        {
            const string folder = "Assets/RPG_FPS_game_assets_industrial";
            if (!AssetDatabase.IsValidFolder(folder)) return;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == urpLit) continue;

                Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                Color col = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                Texture bump = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;

                mat.shader = urpLit;
                mat.SetColor("_BaseColor", col);
                if (mainTex != null) mat.SetTexture("_BaseMap", mainTex);
                if (bump != null) mat.SetTexture("_BumpMap", bump);
                EditorUtility.SetDirty(mat);
            }
        }

        private static void BuildPalmTree(Transform parent, string name, Vector3 pos, ArenaPalette pal)
        {
            var palm = new GameObject(name);
            palm.transform.SetParent(parent, false);
            palm.transform.position = pos;

            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(palm.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 3.2f, 0f);
            trunk.transform.localScale = new Vector3(0.45f, 3.2f, 0.45f);
            trunk.GetComponent<Renderer>().sharedMaterial = pal.PalmTrunk;

            for (int i = 0; i < 6; i++)
            {
                float angle = i * 60f;
                var leaf = CreateBox(palm.transform, $"Frond_{i}", new Vector3(0f, 6.2f, 0f), new Vector3(0.9f, 0.1f, 3.2f), pal.PalmLeaf);
                leaf.transform.localRotation = Quaternion.Euler(22f, angle, 0f);
                leaf.transform.localPosition += leaf.transform.forward * 1.4f;
                Object.DestroyImmediate(leaf.GetComponent<BoxCollider>());
            }
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPos;
            box.transform.localScale = scale;
            box.GetComponent<Renderer>().sharedMaterial = mat;
            return box;
        }

        // ---------------- Procedural Stylized Textures ----------------

        private static Texture2D SaveTex(string name, Texture2D tex)
        {
            string texPath = $"{MatFolder}/{name}.png";
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }

        private static Texture2D CreateCobbleTexture(string name)
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
            for (int y = 0; y < s; y++)
            {
                int row = y / 32;
                int yIn = y % 32;
                for (int x = 0; x < s; x++)
                {
                    int xOff = (row % 2 == 1) ? 16 : 0;
                    int col = ((x + xOff) % s) / 32;
                    int xIn = (x + xOff) % 32;
                    bool mortar = yIn < 2 || xIn < 2;
                    float shade = ((row * 7 + col * 13) % 5) * 0.025f;
                    Color c = mortar
                        ? new Color(0.36f, 0.38f, 0.41f)
                        : new Color(0.56f - shade, 0.58f - shade, 0.61f - shade);
                    tex.SetPixel(x, y, c);
                }
            }
            return SaveTex(name, tex);
        }

        private static Texture2D CreateNoiseTexture(string name, Color baseCol, float variance)
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float n = Mathf.Sin(x * 0.45f) * Mathf.Cos(y * 0.37f) * variance;
                    tex.SetPixel(x, y, new Color(
                        Mathf.Clamp01(baseCol.r + n),
                        Mathf.Clamp01(baseCol.g + n),
                        Mathf.Clamp01(baseCol.b + n)));
                }
            }
            return SaveTex(name, tex);
        }

        private static Texture2D CreateBuildingTexture(string name)
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
            Color wall = new Color(0.75f, 0.72f, 0.66f);
            Color win = new Color(0.22f, 0.27f, 0.34f);
            Color frame = new Color(0.45f, 0.43f, 0.40f);
            for (int y = 0; y < s; y++)
            {
                int ym = y % 32;
                for (int x = 0; x < s; x++)
                {
                    int xm = x % 32;
                    bool isWindow = xm >= 8 && xm <= 23 && ym >= 8 && ym <= 24;
                    bool isFrame = xm >= 6 && xm <= 25 && ym >= 6 && ym <= 26 && !isWindow;
                    tex.SetPixel(x, y, isWindow ? win : (isFrame ? frame : wall));
                }
            }
            return SaveTex(name, tex);
        }

        private static Texture2D CreateCrateTexture(string name)
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
            Color wood = new Color(0.68f, 0.48f, 0.25f);
            Color plank = new Color(0.55f, 0.37f, 0.18f);
            Color seam = new Color(0.32f, 0.20f, 0.09f);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool border = x < 12 || y < 12 || x >= s - 12 || y >= s - 12;
                    bool diag = Mathf.Abs(x - y) < 8 && !border;
                    bool line = (y % 24 == 0) && !border;
                    tex.SetPixel(x, y, border ? plank : (diag ? plank : (line ? seam : wood)));
                }
            }
            return SaveTex(name, tex);
        }

        private static Texture2D CreateBarrelTexture(string name)
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
            Color blue = new Color(0.18f, 0.34f, 0.56f);
            Color rib = new Color(0.10f, 0.20f, 0.35f);
            for (int y = 0; y < s; y++)
            {
                bool isRib = (y >= 18 && y <= 22) || (y >= 42 && y <= 46) || y < 3 || y >= s - 3;
                for (int x = 0; x < s; x++)
                    tex.SetPixel(x, y, isRib ? rib : blue);
            }
            return SaveTex(name, tex);
        }

        private static Texture2D CreateKiraSignTexture(string name)
        {
            const int w = 256, h = 64;
            var tex = FillTexture(w, h, new Color(0.84f, 0.80f, 0.71f));
            DrawWord(tex, "KIRA", 18, 14, 6, new Color(0.66f, 0.11f, 0.11f));
            // Stylized red apple on the right
            DrawFilledCircle(tex, 208, 30, 16, new Color(0.72f, 0.12f, 0.12f));
            DrawRect(tex, 206, 46, 4, 8, new Color(0.28f, 0.18f, 0.10f));
            return SaveTex(name, tex);
        }

        private static Texture2D CreateLBannerTexture(string name)
        {
            const int w = 128, h = 192;
            var tex = FillTexture(w, h, new Color(0.45f, 0.11f, 0.11f));
            DrawRect(tex, 8, 8, w - 16, 4, new Color(0.22f, 0.05f, 0.05f));
            DrawRect(tex, 8, h - 12, w - 16, 4, new Color(0.22f, 0.05f, 0.05f));
            DrawWord(tex, "L", 34, 46, 14, new Color(0.92f, 0.90f, 0.86f));
            return SaveTex(name, tex);
        }

        private static Texture2D CreateDeathNoteSignTexture(string name, Color bg, Color fg)
        {
            const int w = 256, h = 64;
            var tex = FillTexture(w, h, bg);
            DrawWord(tex, "DEATH NOTE", 14, 18, 4, fg);
            return SaveTex(name, tex);
        }

        private static Texture2D CreateRyukBillboardTexture(string name)
        {
            const int w = 256, h = 128;
            var tex = FillTexture(w, h, new Color(0.23f, 0.25f, 0.29f));
            // Spiky Ryuk-style silhouette + glowing apple
            DrawFilledCircle(tex, 138, 64, 24, new Color(0.08f, 0.08f, 0.10f));
            DrawRect(tex, 120, 12, 36, 52, new Color(0.08f, 0.08f, 0.10f));
            DrawFilledCircle(tex, 96, 48, 10, new Color(0.95f, 0.85f, 0.55f));
            return SaveTex(name, tex);
        }

        // ---------------- Tiny Pixel Font & Shape Helpers ----------------

        private static Texture2D FillTexture(int w, int h, Color c)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            var cols = new Color[w * h];
            for (int i = 0; i < cols.Length; i++) cols[i] = c;
            tex.SetPixels(cols);
            return tex;
        }

        private static void DrawRect(Texture2D tex, int x0, int y0, int rw, int rh, Color c)
        {
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(tex.height, y0 + rh); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(tex.width, x0 + rw); x++)
                    tex.SetPixel(x, y, c);
        }

        private static void DrawFilledCircle(Texture2D tex, int cx, int cy, int r, Color c)
        {
            int r2 = r * r;
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                    if (x >= 0 && x < tex.width && y >= 0 && y < tex.height && (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r2)
                        tex.SetPixel(x, y, c);
        }

        private static readonly Dictionary<char, string[]> Font5x7 = new()
        {
            ['A'] = new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" },
            ['D'] = new[] { "11110", "10001", "10001", "10001", "10001", "10001", "11110" },
            ['E'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" },
            ['H'] = new[] { "10001", "10001", "10001", "11111", "10001", "10001", "10001" },
            ['I'] = new[] { "11111", "00100", "00100", "00100", "00100", "00100", "11111" },
            ['K'] = new[] { "10001", "10010", "10100", "11000", "10100", "10010", "10001" },
            ['L'] = new[] { "10000", "10000", "10000", "10000", "10000", "10000", "11111" },
            ['N'] = new[] { "10001", "11001", "10101", "10011", "10001", "10001", "10001" },
            ['O'] = new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" },
            ['R'] = new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" },
            ['T'] = new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" },
            [' '] = new[] { "00000", "00000", "00000", "00000", "00000", "00000", "00000" },
        };

        private static void DrawWord(Texture2D tex, string word, int startX, int startY, int scale, Color c)
        {
            int cursorX = startX;
            foreach (char ch in word)
            {
                if (Font5x7.TryGetValue(ch, out string[] rows))
                {
                    for (int r = 0; r < 7; r++)
                    {
                        for (int col = 0; col < 5; col++)
                        {
                            if (rows[6 - r][col] == '1')
                                DrawRect(tex, cursorX + col * scale, startY + r * scale, scale, scale, c);
                        }
                    }
                }
                cursorX += 6 * scale;
            }
        }

        // ---------------- Blocky Death Note Character Textures ----------------

        public struct CharacterPalette
        {
            public Material Face;
            public Material Skin;
            public Material KiraSuit;
            public Material NearWhite;
            public Material LInvestigator;
            public Material MisaGothic;
            public Material TacticalGhost;
            public Material CrimsonCyber;
            public Material HairBrown;
            public Material HairWhite;
            public Material HairBlack;
            public Material HairBlonde;
            public Material HairSilver;
            public Material DeathNoteBook;
        }

        public static CharacterPalette CreateCharacterPalette()
        {
            return new CharacterPalette
            {
                Face = CreateLitMat("CharFaceMat", Color.white, CreateFaceTexture("CharFaceTex"), Vector2.one, 0.1f),
                Skin = CreateLitMat("CharSkinMat", new Color(0.84f, 0.68f, 0.54f), null, null, 0.1f),
                KiraSuit = CreateLitMat("CharKiraSuitMat", Color.white, CreateSuitTexture("CharKiraSuitTex", new Color(0.11f, 0.12f, 0.14f), true), Vector2.one, 0.15f),
                NearWhite = CreateLitMat("CharNearWhiteMat", Color.white, CreateSuitTexture("CharNearWhiteTex", new Color(0.88f, 0.89f, 0.91f), false), Vector2.one, 0.1f),
                LInvestigator = CreateLitMat("CharLMat", Color.white, CreateSuitTexture("CharLTex", new Color(0.22f, 0.27f, 0.36f), false), Vector2.one, 0.1f),
                MisaGothic = CreateLitMat("CharMisaMat", Color.white, CreateSuitTexture("CharMisaTex", new Color(0.14f, 0.08f, 0.16f), false), Vector2.one, 0.18f),
                TacticalGhost = CreateLitMat("CharGhostMat", Color.white, CreateSuitTexture("CharGhostTex", new Color(0.24f, 0.27f, 0.30f), false), Vector2.one, 0.2f),
                CrimsonCyber = CreateLitMat("CharCrimsonMat", Color.white, CreateSuitTexture("CharCrimsonTex", new Color(0.58f, 0.12f, 0.14f), true), Vector2.one, 0.22f),
                HairBrown = CreateLitMat("CharHairBrownMat", new Color(0.42f, 0.25f, 0.13f), null, null, 0.15f),
                HairWhite = CreateLitMat("CharHairWhiteMat", new Color(0.88f, 0.89f, 0.92f), null, null, 0.15f),
                HairBlack = CreateLitMat("CharHairBlackMat", new Color(0.09f, 0.09f, 0.11f), null, null, 0.15f),
                HairBlonde = CreateLitMat("CharHairBlondeMat", new Color(0.92f, 0.78f, 0.32f), null, null, 0.15f),
                HairSilver = CreateLitMat("CharHairSilverMat", new Color(0.70f, 0.74f, 0.80f), null, null, 0.2f),
                DeathNoteBook = CreateLitMat("DeathNoteBookMat", Color.white, CreateDeathNoteSignTexture("DeathNoteBookTex", new Color(0.08f, 0.08f, 0.09f), new Color(0.92f, 0.92f, 0.92f)), Vector2.one, 0.2f),
            };
        }

        private static Texture2D CreateFaceTexture(string name)
        {
            const int s = 64;
            var tex = FillTexture(s, s, new Color(0.85f, 0.69f, 0.55f));
            Color brow = new Color(0.24f, 0.16f, 0.10f);
            Color sclera = new Color(0.95f, 0.95f, 0.95f);
            Color iris = new Color(0.16f, 0.12f, 0.10f);
            Color nose = new Color(0.72f, 0.54f, 0.41f);
            Color mouth = new Color(0.58f, 0.35f, 0.30f);

            // Eyebrows
            DrawRect(tex, 12, 42, 14, 3, brow);
            DrawRect(tex, 38, 42, 14, 3, brow);
            // Eyes
            DrawRect(tex, 14, 34, 11, 6, sclera);
            DrawRect(tex, 39, 34, 11, 6, sclera);
            DrawRect(tex, 17, 34, 5, 6, iris);
            DrawRect(tex, 42, 34, 5, 6, iris);
            // Nose & Mouth
            DrawRect(tex, 30, 24, 4, 8, nose);
            DrawRect(tex, 24, 14, 16, 3, mouth);
            return SaveTex(name, tex);
        }

        private static Texture2D CreateSuitTexture(string name, Color baseCol, bool withTie)
        {
            const int s = 64;
            var tex = FillTexture(s, s, baseCol);
            if (withTie)
            {
                // White dress shirt V-collar + dark tie
                Color shirt = new Color(0.90f, 0.90f, 0.90f);
                Color tie = new Color(0.22f, 0.12f, 0.10f);
                DrawRect(tex, 24, 40, 16, 24, shirt);
                DrawRect(tex, 29, 26, 6, 34, tie);
            }
            return SaveTex(name, tex);
        }

        // ---------------- Procedural Audio Clips (.wav) ----------------

        public static AudioClip CreateGunshotClip()
        {
            const string path = "Assets/_Project/Audio/Gunshot.wav";
            var existing = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (existing != null) return existing;

            const int sampleRate = 22050;
            int samples = (int)(sampleRate * 0.18f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * 28f);
                float thump = Mathf.Sin(2f * Mathf.PI * 130f * t * Mathf.Exp(-t * 10f)) * Mathf.Exp(-t * 18f);
                float noise = (Random.value * 2f - 1f) * env;
                data[i] = Mathf.Clamp(noise * 0.7f + thump * 0.6f, -1f, 1f);
            }
            return SaveWavClip(path, data, sampleRate);
        }

        public static AudioClip CreatePenScratchClip()
        {
            const string path = "Assets/_Project/Audio/PenScratch.wav";
            var existing = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (existing != null) return existing;

            const int sampleRate = 22050;
            int samples = (int)(sampleRate * 0.55f);
            float[] data = new float[samples];
            float prev = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float stroke = Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * t * 6.5f)), 1.5f);
                float white = Random.value * 2f - 1f;
                // High-pass emphasis for paper scratch texture
                float scratch = (white - prev) * 0.5f;
                prev = white;
                data[i] = Mathf.Clamp(scratch * stroke * 0.65f, -1f, 1f);
            }
            return SaveWavClip(path, data, sampleRate);
        }

        private static AudioClip SaveWavClip(string assetPath, float[] samples, int sampleRate)
        {
            string dir = Path.GetDirectoryName(assetPath)?.Replace("\\", "/");
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            using (var fs = new FileStream(assetPath, FileMode.Create))
            using (var bw = new BinaryWriter(fs))
            {
                int byteRate = sampleRate * 2;
                int dataSize = samples.Length * 2;
                bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + dataSize);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                bw.Write(16);
                bw.Write((short)1); // PCM
                bw.Write((short)1); // Mono
                bw.Write(sampleRate);
                bw.Write(byteRate);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                bw.Write(dataSize);
                foreach (float s in samples)
                {
                    bw.Write((short)(Mathf.Clamp(s, -1f, 1f) * short.MaxValue));
                }
            }

            AssetDatabase.ImportAsset(assetPath);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        }
    }
}
