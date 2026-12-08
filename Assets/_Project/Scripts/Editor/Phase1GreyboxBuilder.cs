using System.IO;
using DeathNoteBR.AI;
using DeathNoteBR.Combat;
using DeathNoteBR.Core;
using DeathNoteBR.Networking;
using DeathNoteBR.NoteUser;
using DeathNoteBR.Player;
using DeathNoteBR.UI;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace DeathNoteBR.Editor
{
    public static class Phase1GreyboxBuilder
    {
        private const string ConfigPath = "Assets/_Project/MatchConfig.asset";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Network/Player.prefab";
        private const string NameplatePrefabPath = "Assets/_Project/Prefabs/UI/NameplateText.prefab";
        private const string ScenePath = "Assets/_Project/Scenes/CityMap_BR.unity";

        [MenuItem("DeathNoteBR/Build Phase 1 Greybox Scene & Prefabs")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.playModeStateChanged -= OnPlayModeExitedForBuild;
                EditorApplication.playModeStateChanged += OnPlayModeExitedForBuild;
                EditorApplication.isPlaying = false;
                Debug.Log("[DeathNoteBR] Stopping Play Mode before rebuilding scene & prefabs...");
                return;
            }

            EnsureFolder("Assets/_Project/Prefabs/Network");
            EnsureFolder("Assets/_Project/Prefabs/UI");
            EnsureFolder("Assets/_Project/Scenes");
            EnsureFolder("Assets/_Project/Art/Materials");
            EnsureFolder("Assets/_Project/Settings");

            EnsureURPPipelineAsset();
            MatchConfig config = CreateOrLoadMatchConfig();
            GameObject nameplatePrefab = CreateNameplatePrefab();
            GameObject playerPrefab = CreatePlayerPrefab();
            BuildCityMapScene(config, playerPrefab, nameplatePrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[DeathNoteBR] Phase 1 Greybox Scene & Prefabs (with URP + Bots) built successfully!");
        }

        private static void OnPlayModeExitedForBuild(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode) return;
            EditorApplication.playModeStateChanged -= OnPlayModeExitedForBuild;
            EditorApplication.delayCall += BuildAll;
        }

        private static void EnsureURPPipelineAsset()
        {
            const string urpAssetPath = "Assets/_Project/Settings/DeathNoteURPAsset.asset";
            const string rendererDataPath = "Assets/_Project/Settings/DeathNoteURPRenderer.asset";

            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererDataPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, rendererDataPath);
            }

            var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpAssetPath);
            if (urpAsset == null)
            {
                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(urpAsset, urpAssetPath);
            }

            GraphicsSettings.defaultRenderPipeline = urpAsset;
            for (int i = 0; i < QualitySettings.count; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urpAsset;
            }
            EditorUtility.SetDirty(urpAsset);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            string folderName = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent))
            {
                EnsureFolder(parent);
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }

        private static Material CreateLitMaterial(string name, Color color, Texture2D baseMap = null, Vector2? tiling = null, bool transparent = false)
        {
            string matPath = $"Assets/_Project/Art/Materials/{name}.mat";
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
                mat.SetFloat("_Surface", 1f); // Transparent
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = (int)RenderQueue.Transparent;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D CreateGridTexture(string name, Color baseCol, Color lineCol)
        {
            string texPath = $"Assets/_Project/Art/Materials/{name}.png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (existing != null) return existing;

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isBorder = x < 3 || y < 3 || x >= size - 2 || y >= size - 2;
                    bool isSubGrid = !isBorder && (x == size / 2 || y == size / 2);
                    Color c = isBorder ? lineCol : (isSubGrid ? Color.Lerp(baseCol, lineCol, 0.45f) : baseCol);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }

        private static MatchConfig CreateOrLoadMatchConfig()
        {
            MatchConfig config = AssetDatabase.LoadAssetAtPath<MatchConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<MatchConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }
            config.minPlayersToStart = 1;
            config.targetMatchPlayers = 10;
            config.fillEmptySlotsWithBots = true;
            config.noteUserCount = 5;
            EditorUtility.SetDirty(config);
            return config;
        }

        private static GameObject CreateNameplatePrefab()
        {
            var go = new GameObject("NameplateText", typeof(RectTransform));
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = "ALIAS";
            tmp.fontSize = 26f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(1f, 0.22f, 0.22f, 1f);
            tmp.raycastTarget = false;
            tmp.rectTransform.sizeDelta = new Vector2(220f, 44f);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, NameplatePrefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject CreatePlayerPrefab()
        {
            var root = new GameObject("Player");

            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();

            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.center = new Vector3(0f, 0f, 0f);
            cc.radius = 0.4f;

            var anchor = new GameObject("NameplateAnchor");
            anchor.transform.SetParent(root.transform, false);
            anchor.transform.localPosition = new Vector3(0f, 1.42f, 0f);

            var cameraPivot = new GameObject("CameraPivot");
            cameraPivot.transform.SetParent(root.transform, false);
            cameraPivot.transform.localPosition = new Vector3(0f, 0.65f, 0f);

            var camGo = new GameObject("PlayerCamera");
            camGo.transform.SetParent(cameraPivot.transform, false);
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camGo.AddComponent<AudioListener>();

            GameObject viewmodel = BuildFirstPersonPistolViewmodel(camGo.transform);
            camGo.SetActive(false);

            var muzzle = new GameObject("MuzzleOrigin");
            muzzle.transform.SetParent(cameraPivot.transform, false);
            muzzle.transform.localPosition = new Vector3(0.2f, -0.15f, 0.6f);

            var audioSource = root.AddComponent<AudioSource>();
            audioSource.spatialBlend = 1f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;

            var state = root.AddComponent<PlayerNetworkState>();
            SetSerializedObjectRef(state, "nameplateAnchor", anchor.transform);
            SetSerializedObjectRef(state, "eyePoint", cameraPivot.transform);

            var movement = root.AddComponent<PlayerMovementController>();
            SetSerializedObjectRef(movement, "cameraPivot", cameraPivot.transform);

            var validator = root.AddComponent<KillValidator>();
            SetSerializedObjectRef(validator, "spatialAudioSource", audioSource);
            SetSerializedObjectRef(validator, "penScratchClip", DeathNoteMapArtBuilder.CreatePenScratchClip());

            var firearm = root.AddComponent<BasicFirearm>();
            SetSerializedObjectRef(firearm, "muzzleOrigin", muzzle.transform);
            SetSerializedObjectRef(firearm, "audioSource", audioSource);
            SetSerializedObjectRef(firearm, "gunshotClip", DeathNoteMapArtBuilder.CreateGunshotClip());
            SetSerializedObjectRef(firearm, "viewmodelTransform", viewmodel.transform);

            root.AddComponent<BotPlayerController>();
            var visuals = BuildBlockyCharacterRig(root);
            SetSerializedObjectRef(visuals, "pistolViewmodelRoot", viewmodel);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static PlayerCharacterVisuals BuildBlockyCharacterRig(GameObject root)
        {
            DeathNoteMapArtBuilder.CharacterPalette pal = DeathNoteMapArtBuilder.CreateCharacterPalette();

            var rig = new GameObject("CharacterRig");
            rig.transform.SetParent(root.transform, false);

            // Torso (with suit/tie or white shirt front)
            var torso = CreateRigPart(rig.transform, "Torso", new Vector3(0f, 0.05f, 0f), new Vector3(0.52f, 0.66f, 0.28f), pal.KiraSuit);

            // Head + Front Face Plate + Spiky Hair Cap
            var head = CreateRigPart(rig.transform, "Head", new Vector3(0f, 0.62f, 0f), new Vector3(0.42f, 0.42f, 0.42f), pal.Skin);
            CreateRigPart(head.transform, "FacePlate", new Vector3(0f, 0f, 0.48f), new Vector3(0.98f, 0.98f, 0.06f), pal.Face);

            var hairTop = CreateRigPart(rig.transform, "Hair_Top", new Vector3(0f, 0.84f, -0.02f), new Vector3(0.46f, 0.14f, 0.46f), pal.HairBrown);
            var hairBack = CreateRigPart(rig.transform, "Hair_Back", new Vector3(0f, 0.65f, -0.20f), new Vector3(0.45f, 0.36f, 0.10f), pal.HairBrown);
            var hairBangL = CreateRigPart(rig.transform, "Hair_BangL", new Vector3(-0.12f, 0.78f, 0.21f), new Vector3(0.18f, 0.14f, 0.08f), pal.HairBrown, Quaternion.Euler(15f, 0f, -12f));
            var hairBangR = CreateRigPart(rig.transform, "Hair_BangR", new Vector3(0.12f, 0.78f, 0.21f), new Vector3(0.18f, 0.14f, 0.08f), pal.HairBrown, Quaternion.Euler(15f, 0f, 12f));

            // Arms (pivoted at shoulder)
            var leftArmPivot = new GameObject("LeftArmPivot");
            leftArmPivot.transform.SetParent(rig.transform, false);
            leftArmPivot.transform.localPosition = new Vector3(-0.36f, 0.32f, 0f);
            var leftArmMesh = CreateRigPart(leftArmPivot.transform, "LeftArm", new Vector3(0f, -0.26f, 0f), new Vector3(0.18f, 0.58f, 0.20f), pal.KiraSuit);
            CreateRigPart(leftArmPivot.transform, "LeftHand", new Vector3(0f, -0.57f, 0f), new Vector3(0.16f, 0.12f, 0.16f), pal.Skin);

            var rightArmPivot = new GameObject("RightArmPivot");
            rightArmPivot.transform.SetParent(rig.transform, false);
            rightArmPivot.transform.localPosition = new Vector3(0.36f, 0.32f, 0f);
            var rightArmMesh = CreateRigPart(rightArmPivot.transform, "RightArm", new Vector3(0f, -0.26f, 0f), new Vector3(0.18f, 0.58f, 0.20f), pal.KiraSuit);
            CreateRigPart(rightArmPivot.transform, "RightHand", new Vector3(0f, -0.57f, 0f), new Vector3(0.16f, 0.12f, 0.16f), pal.Skin);

            // Held Death Note prop (appears when writing in Notebook)
            var noteBook = CreateRigPart(leftArmPivot.transform, "HeldDeathNote", new Vector3(0.10f, -0.45f, 0.22f), new Vector3(0.24f, 0.30f, 0.05f), pal.DeathNoteBook, Quaternion.Euler(-25f, 15f, 0f));
            noteBook.SetActive(false);

            // Legs (pivoted at hip)
            var leftLegPivot = new GameObject("LeftLegPivot");
            leftLegPivot.transform.SetParent(rig.transform, false);
            leftLegPivot.transform.localPosition = new Vector3(-0.13f, -0.28f, 0f);
            var leftLegMesh = CreateRigPart(leftLegPivot.transform, "LeftLeg", new Vector3(0f, -0.30f, 0f), new Vector3(0.22f, 0.62f, 0.24f), pal.KiraSuit);

            var rightLegPivot = new GameObject("RightLegPivot");
            rightLegPivot.transform.SetParent(rig.transform, false);
            rightLegPivot.transform.localPosition = new Vector3(0.13f, -0.28f, 0f);
            var rightLegMesh = CreateRigPart(rightLegPivot.transform, "RightLeg", new Vector3(0f, -0.30f, 0f), new Vector3(0.22f, 0.62f, 0.24f), pal.KiraSuit);

            var visuals = root.AddComponent<PlayerCharacterVisuals>();
            SetSerializedObjectRef(visuals, "characterRigRoot", rig);
            SetSerializedObjectRef(visuals, "heldDeathNoteProp", noteBook);
            SetSerializedObjectRef(visuals, "leftArm", leftArmPivot.transform);
            SetSerializedObjectRef(visuals, "rightArm", rightArmPivot.transform);
            SetSerializedObjectRef(visuals, "leftLeg", leftLegPivot.transform);
            SetSerializedObjectRef(visuals, "rightLeg", rightLegPivot.transform);
            SetSerializedObjectRef(visuals, "torsoRenderer", torso.GetComponent<Renderer>());
            SetSerializedObjectRef(visuals, "leftArmRenderer", leftArmMesh.GetComponent<Renderer>());
            SetSerializedObjectRef(visuals, "rightArmRenderer", rightArmMesh.GetComponent<Renderer>());
            SetSerializedObjectRef(visuals, "leftLegRenderer", leftLegMesh.GetComponent<Renderer>());
            SetSerializedObjectRef(visuals, "rightLegRenderer", rightLegMesh.GetComponent<Renderer>());

            SetSerializedObjectArray(visuals, "hairRenderers", new Object[]
            {
                hairTop.GetComponent<Renderer>(),
                hairBack.GetComponent<Renderer>(),
                hairBangL.GetComponent<Renderer>(),
                hairBangR.GetComponent<Renderer>(),
            });
            SetSerializedObjectArray(visuals, "outfitMaterials", new Object[] { pal.KiraSuit, pal.NearWhite, pal.LInvestigator });
            SetSerializedObjectArray(visuals, "hairMaterials", new Object[] { pal.HairBrown, pal.HairWhite, pal.HairBlack });
            return visuals;
        }

        private static GameObject CreateRigPart(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = pos;
            part.transform.localScale = scale;
            if (rot.HasValue) part.transform.localRotation = rot.Value;
            part.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(part.GetComponent<BoxCollider>());
            return part;
        }

        private static GameObject BuildFirstPersonPistolViewmodel(Transform cameraTransform)
        {
            Material gunMetal = CreateLitMaterial("ViewmodelGunMat", new Color(0.14f, 0.15f, 0.17f));
            Material gunDark = CreateLitMaterial("ViewmodelGunDarkMat", new Color(0.07f, 0.07f, 0.08f));
            Material skinMat = CreateLitMaterial("ViewmodelSkinMat", new Color(0.84f, 0.67f, 0.54f));
            Material sleeveMat = CreateLitMaterial("ViewmodelSleeveMat", new Color(0.12f, 0.13f, 0.16f));

            var vmRoot = new GameObject("PistolViewmodel");
            vmRoot.transform.SetParent(cameraTransform, false);
            vmRoot.transform.localPosition = new Vector3(0.27f, -0.22f, 0.44f);
            vmRoot.transform.localRotation = Quaternion.Euler(2f, -4f, 0f);

            CreateViewmodelPart(vmRoot.transform, "Sleeve", new Vector3(0.02f, -0.14f, -0.22f), new Vector3(0.09f, 0.09f, 0.28f), sleeveMat);
            CreateViewmodelPart(vmRoot.transform, "Hand", new Vector3(0f, -0.07f, -0.05f), new Vector3(0.075f, 0.075f, 0.12f), skinMat);
            CreateViewmodelPart(vmRoot.transform, "PistolGrip", new Vector3(0f, -0.05f, -0.02f), new Vector3(0.045f, 0.11f, 0.06f), gunDark, Quaternion.Euler(14f, 0f, 0f));
            CreateViewmodelPart(vmRoot.transform, "PistolSlide", new Vector3(0f, 0.025f, 0.08f), new Vector3(0.05f, 0.055f, 0.24f), gunMetal);
            CreateViewmodelPart(vmRoot.transform, "PistolFrame", new Vector3(0f, -0.008f, 0.07f), new Vector3(0.044f, 0.028f, 0.21f), gunDark);
            CreateViewmodelPart(vmRoot.transform, "RearSight", new Vector3(0f, 0.058f, -0.02f), new Vector3(0.036f, 0.015f, 0.02f), gunDark);
            CreateViewmodelPart(vmRoot.transform, "FrontSight", new Vector3(0f, 0.058f, 0.18f), new Vector3(0.012f, 0.015f, 0.015f), gunDark);
            return vmRoot;
        }

        private static void CreateViewmodelPart(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = pos;
            part.transform.localScale = scale;
            if (rot.HasValue) part.transform.localRotation = rot.Value;
            part.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(part.GetComponent<BoxCollider>());
        }

        private static void BuildCityMapScene(MatchConfig config, GameObject playerPrefab, GameObject nameplatePrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            DeathNoteMapArtBuilder.ArenaPalette pal = DeathNoteMapArtBuilder.CreateArenaPalette();
            DeathNoteMapArtBuilder.BuildStylizedArena(pal);

            // CoverZones (Foliage/Smoke near mid & alleys)
            CreateCoverZone("CoverZone_Center", new Vector3(0f, 1f, 0f), pal.CoverZone);
            CreateCoverZone("CoverZone_North", new Vector3(-16f, 1f, 10f), pal.CoverZone);

            // Spawn Points (10 open courtyard & alley positions for 5v5, clear of walls/crates)
            var spawnRoot = new GameObject("SpawnPoints");
            Vector3[] spawnCoords =
            {
                new(0f, 1.2f, -19f),
                new(-8f, 1.2f, -19f),
                new(8f, 1.2f, -19f),
                new(-18f, 1.2f, -10f),
                new(18f, 1.2f, -10f),
                new(0f, 1.2f, 20f),
                new(-9f, 1.2f, 20f),
                new(9f, 1.2f, 20f),
                new(-20f, 1.2f, 0f),
                new(20f, 1.2f, 2f),
            };
            Transform[] spawnPoints = new Transform[spawnCoords.Length];
            for (int i = 0; i < spawnCoords.Length; i++)
            {
                var sp = new GameObject($"Spawn_{i + 1}");
                sp.transform.SetParent(spawnRoot.transform, false);
                sp.transform.position = spawnCoords[i];
                spawnPoints[i] = sp.transform;
            }

            // NetworkManager + UnityTransport
            var netGo = new GameObject("NetworkManager");
            var netMgr = netGo.AddComponent<NetworkManager>();
            var transport = netGo.AddComponent<UnityTransport>();
            netMgr.NetworkConfig ??= new NetworkConfig();
            netMgr.NetworkConfig.NetworkTransport = transport;
            netMgr.NetworkConfig.PlayerPrefab = playerPrefab;

            // Scene NetworkObject for MatchManager + NameplateVisibilitySystem
            var systemsGo = new GameObject("GameSystems");
            systemsGo.AddComponent<NetworkObject>();
            var matchMgr = systemsGo.AddComponent<MatchManager>();
            SetSerializedObjectRef(matchMgr, "config", config);
            SetSerializedObjectRef(matchMgr, "botPrefab", playerPrefab);
            SetSerializedObjectArray(matchMgr, "spawnPoints", spawnPoints);
            systemsGo.AddComponent<NameplateVisibilitySystem>();

            // MobileTouchInput
            var inputGo = new GameObject("MobileTouchInput");
            inputGo.AddComponent<MobileTouchInput>();

            // EventSystem (New Input System)
            var eventSys = new GameObject("EventSystem");
            eventSys.AddComponent<EventSystem>();
            eventSys.AddComponent<InputSystemUIInputModule>();

            // NameplateRenderer
            var plateRendererGo = new GameObject("NameplateRenderer");
            var plateRenderer = plateRendererGo.AddComponent<NameplateRenderer>();
            SetSerializedObjectRef(plateRenderer, "nameplatePrefab", nameplatePrefab.GetComponent<TMP_Text>());

            // HUD Canvas
            BuildHUDCanvas();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static void CreateWall(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = name;
            wall.transform.SetParent(parent, false);
            wall.transform.position = pos;
            wall.transform.localScale = scale;
            wall.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void CreateCoverZone(string name, Vector3 pos, Material mat)
        {
            var cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cover.name = name;
            cover.transform.position = pos;
            cover.transform.localScale = new Vector3(4f, 2f, 4f);
            cover.GetComponent<Renderer>().sharedMaterial = mat;
            cover.GetComponent<BoxCollider>().isTrigger = true;
            cover.AddComponent<CoverZone>();
        }

        private static void BuildHUDCanvas()
        {
            var canvasGo = new GameObject("HUDCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();

            var hud = canvasGo.AddComponent<GameHUDController>();

            // Tactical dark translucent HUD bars
            CreateHudPanel(canvasGo.transform, "TopTimerPanel", new Vector2(0f, -14f), new Vector2(0.5f, 1f), new Vector2(260f, 54f), new Color(0.08f, 0.10f, 0.14f, 0.72f));
            CreateHudPanel(canvasGo.transform, "BottomHealthPanel", new Vector2(20f, 20f), new Vector2(0f, 0f), new Vector2(210f, 56f), new Color(0.08f, 0.10f, 0.14f, 0.72f));
            CreateHudPanel(canvasGo.transform, "TopLeftRolePanel", new Vector2(20f, -14f), new Vector2(0f, 1f), new Vector2(460f, 88f), new Color(0.08f, 0.10f, 0.14f, 0.65f));

            TMP_Text roleText = CreateTMP(canvasGo.transform, "RoleText", new Vector2(34f, -22f), new Vector2(0f, 1f), "ROLE: UNASSIGNED", 26);
            TMP_Text aliveText = CreateTMP(canvasGo.transform, "AliveCountsText", new Vector2(34f, -60f), new Vector2(0f, 1f), "Humans: 0  |  Note Users: 0", 22);
            TMP_Text healthText = CreateTMP(canvasGo.transform, "HealthText", new Vector2(36f, 20f), new Vector2(0f, 0f), "HP: 100", 30);
            healthText.alignment = TextAlignmentOptions.MidlineLeft;
            healthText.rectTransform.sizeDelta = new Vector2(190f, 56f);
            TMP_Text timerText = CreateTMP(canvasGo.transform, "TimerText", new Vector2(0f, -20f), new Vector2(0.5f, 1f), "05:00", 34);
            timerText.alignment = TextAlignmentOptions.Center;
            TMP_Text bannerText = CreateTMP(canvasGo.transform, "MatchBannerText", new Vector2(0f, -82f), new Vector2(0.5f, 1f), "LOBBY", 30);
            bannerText.alignment = TextAlignmentOptions.Center;
            TMP_Text killFeedText = CreateTMP(canvasGo.transform, "KillFeedText", new Vector2(-20f, -170f), new Vector2(1f, 1f), "", 22);
            killFeedText.alignment = TextAlignmentOptions.TopRight;
            killFeedText.rectTransform.sizeDelta = new Vector2(520f, 180f);

            SetSerializedObjectRef(hud, "roleText", roleText);
            SetSerializedObjectRef(hud, "healthText", healthText);
            SetSerializedObjectRef(hud, "aliveCountsText", aliveText);
            SetSerializedObjectRef(hud, "timerText", timerText);
            SetSerializedObjectRef(hud, "matchBannerText", bannerText);
            SetSerializedObjectRef(hud, "killFeedText", killFeedText);

            // Lobby Buttons (Top Right)
            var lobbyRoot = new GameObject("LobbyButtons", typeof(RectTransform));
            lobbyRoot.transform.SetParent(canvasGo.transform, false);
            var lobbyRect = lobbyRoot.GetComponent<RectTransform>();
            lobbyRect.anchorMin = Vector2.zero;
            lobbyRect.anchorMax = Vector2.one;
            lobbyRect.sizeDelta = Vector2.zero;

            Button hostBtn = CreateButton(lobbyRoot.transform, "HostButton", new Vector2(-280f, -40f), new Vector2(1f, 1f), new Vector2(140f, 50f), "Host");
            Button clientBtn = CreateButton(lobbyRoot.transform, "ClientButton", new Vector2(-130f, -40f), new Vector2(1f, 1f), new Vector2(140f, 50f), "Client");
            Button startBtn = CreateButton(lobbyRoot.transform, "StartMatchButton", new Vector2(-205f, -100f), new Vector2(1f, 1f), new Vector2(290f, 50f), "Start Match (vs Bots)");
            Button botModeBtn = CreateButton(lobbyRoot.transform, "BotModeButton", new Vector2(-205f, -158f), new Vector2(1f, 1f), new Vector2(290f, 44f), "Bots: Normal (B)");

            UnityEventTools.AddPersistentListener(hostBtn.onClick, hud.OnStartHostClicked);
            UnityEventTools.AddPersistentListener(clientBtn.onClick, hud.OnStartClientClicked);
            UnityEventTools.AddPersistentListener(startBtn.onClick, hud.OnStartMatchClicked);
            UnityEventTools.AddPersistentListener(botModeBtn.onClick, hud.OnCycleBotModeClicked);
            SetSerializedObjectRef(hud, "botModeButtonText", botModeBtn.GetComponentInChildren<TMP_Text>());

            // Green CS:GO-style Crosshair
            var crosshair = new GameObject("Crosshair", typeof(RectTransform));
            crosshair.transform.SetParent(canvasGo.transform, false);
            var crossTmp = CreateTMP(crosshair.transform, "Plus", Vector2.zero, new Vector2(0.5f, 0.5f), "+", 38);
            crossTmp.alignment = TextAlignmentOptions.Center;
            crossTmp.color = new Color(0.25f, 1f, 0.25f, 0.95f);
            crossTmp.rectTransform.sizeDelta = new Vector2(60f, 60f);
            crosshair.SetActive(false);

            // Role-specific action roots (stretched full-screen so corner anchors work)
            var mobileRoot = CreateFullScreenRect(canvasGo.transform, "MobileControls");
            BuildMobileControls(mobileRoot.transform, hud);
            mobileRoot.SetActive(false);

            var humanRoot = CreateFullScreenRect(canvasGo.transform, "HumanControls");
            Button shootBtn = CreateButton(humanRoot.transform, "ShootButton", new Vector2(-130f, 130f), new Vector2(1f, 0f), new Vector2(160f, 160f), "SHOOT");
            shootBtn.GetComponent<Image>().color = new Color(0.85f, 0.22f, 0.22f, 0.78f);
            shootBtn.gameObject.AddComponent<MobileFireButton>();

            Button aimBtn = CreateButton(humanRoot.transform, "AimButton", new Vector2(-130f, 270f), new Vector2(1f, 0f), new Vector2(130f, 80f), "SCOPE");
            aimBtn.GetComponent<Image>().color = new Color(0.18f, 0.42f, 0.75f, 0.82f);
            aimBtn.GetComponentInChildren<TMP_Text>().color = Color.white;
            UnityEventTools.AddPersistentListener(aimBtn.onClick, hud.OnAimButtonClicked);
            humanRoot.SetActive(false);

            var noteUserRoot = CreateFullScreenRect(canvasGo.transform, "NoteUserControls");
            Button openNotebookBtn = CreateButton(noteUserRoot.transform, "OpenNotebookButton", new Vector2(-150f, 130f), new Vector2(1f, 0f), new Vector2(210f, 90f), "NOTEBOOK (N)");
            openNotebookBtn.GetComponent<Image>().color = new Color(0.18f, 0.18f, 0.22f, 0.85f);
            openNotebookBtn.GetComponentInChildren<TMP_Text>().color = Color.white;
            UnityEventTools.AddPersistentListener(openNotebookBtn.onClick, hud.OnNotebookButtonClicked);
            noteUserRoot.SetActive(false);

            // Heartbeat Warning Overlay
            var heartbeatGo = new GameObject("HeartbeatWarning", typeof(RectTransform), typeof(Image));
            heartbeatGo.transform.SetParent(canvasGo.transform, false);
            var hbRect = heartbeatGo.GetComponent<RectTransform>();
            hbRect.anchorMin = Vector2.zero;
            hbRect.anchorMax = Vector2.one;
            hbRect.sizeDelta = Vector2.zero;
            heartbeatGo.GetComponent<Image>().color = new Color(0.8f, 0f, 0f, 0.28f);
            heartbeatGo.SetActive(false);

            // Notebook Parchment Keyboard Panel
            NotebookUI notebookUI = BuildNotebookPanel(canvasGo.transform);

            SetSerializedObjectRef(hud, "humanControlsRoot", humanRoot);
            SetSerializedObjectRef(hud, "noteUserControlsRoot", noteUserRoot);
            SetSerializedObjectRef(hud, "mobileControlsRoot", mobileRoot);
            SetSerializedObjectRef(hud, "crosshairRoot", crosshair);
            SetSerializedObjectRef(hud, "heartbeatWarningRoot", heartbeatGo);
            SetSerializedObjectRef(hud, "lobbyButtonsRoot", lobbyRoot);
            SetSerializedObjectRef(hud, "notebookUI", notebookUI);
        }

        private static GameObject CreateFullScreenRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            return go;
        }

        private static void BuildMobileControls(Transform parent, GameHUDController hud)
        {
            // Right-half invisible touch look pad (placed first so buttons sit on top)
            var lookPad = new GameObject("LookPad", typeof(RectTransform), typeof(Image), typeof(MobileLookPad));
            lookPad.transform.SetParent(parent, false);
            var lpRect = lookPad.GetComponent<RectTransform>();
            lpRect.anchorMin = new Vector2(0.45f, 0f);
            lpRect.anchorMax = new Vector2(1f, 0.85f);
            lpRect.sizeDelta = Vector2.zero;
            lookPad.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.001f);

            // Bottom-left Virtual Joystick
            var joyBg = new GameObject("JoystickBG", typeof(RectTransform), typeof(Image));
            joyBg.transform.SetParent(parent, false);
            var bgRect = joyBg.GetComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0f, 0f);
            bgRect.anchorMax = new Vector2(0f, 0f);
            bgRect.anchoredPosition = new Vector2(160f, 190f);
            bgRect.sizeDelta = new Vector2(180f, 180f);
            joyBg.GetComponent<Image>().color = new Color(0.1f, 0.12f, 0.16f, 0.45f);

            var knob = new GameObject("JoystickKnob", typeof(RectTransform), typeof(Image));
            knob.transform.SetParent(joyBg.transform, false);
            var knobRect = knob.GetComponent<RectTransform>();
            knobRect.anchorMin = new Vector2(0.5f, 0.5f);
            knobRect.anchorMax = new Vector2(0.5f, 0.5f);
            knobRect.sizeDelta = new Vector2(76f, 76f);
            knob.GetComponent<Image>().color = new Color(0.92f, 0.94f, 0.98f, 0.72f);

            var joystick = joyBg.AddComponent<MobileJoystick>();
            SetSerializedObjectRef(joystick, "knob", knobRect);

            // Crouch Button (bottom-right, left of Shoot/Notebook)
            Button crouchBtn = CreateButton(parent, "CrouchButton", new Vector2(-310f, 110f), new Vector2(1f, 0f), new Vector2(130f, 80f), "CROUCH");
            crouchBtn.GetComponent<Image>().color = new Color(0.16f, 0.20f, 0.26f, 0.78f);
            crouchBtn.GetComponentInChildren<TMP_Text>().color = Color.white;
            UnityEventTools.AddPersistentListener(crouchBtn.onClick, hud.OnCrouchButtonClicked);
        }

        private static NotebookUI BuildNotebookPanel(Transform parent)
        {
            var panel = new GameObject("NotebookPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(900f, 520f);
            panel.GetComponent<Image>().color = new Color(0.86f, 0.80f, 0.66f, 0.96f);

            var notebookUI = panel.AddComponent<NotebookUI>();

            TMP_Text entryText = CreateTMP(panel.transform, "EnteredNameText", new Vector2(0f, 190f), new Vector2(0.5f, 0.5f), "", 44);
            entryText.color = Color.black;
            entryText.alignment = TextAlignmentOptions.Center;

            TMP_Text feedbackText = CreateTMP(panel.transform, "FeedbackText", new Vector2(0f, 140f), new Vector2(0.5f, 0.5f), "", 24);
            feedbackText.color = new Color(0.5f, 0.1f, 0.1f);
            feedbackText.alignment = TextAlignmentOptions.Center;

            SetSerializedObjectRef(notebookUI, "panelRoot", panel);
            SetSerializedObjectRef(notebookUI, "enteredNameText", entryText);
            SetSerializedObjectRef(notebookUI, "feedbackText", feedbackText);

            string[] rows = { "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
            for (int r = 0; r < rows.Length; r++)
            {
                string row = rows[r];
                float startX = -(row.Length - 1) * 40f;
                float y = 60f - r * 75f;
                for (int c = 0; c < row.Length; c++)
                {
                    string letter = row[c].ToString();
                    Button key = CreateButton(panel.transform, $"Key_{letter}", new Vector2(startX + c * 80f, y), new Vector2(0.5f, 0.5f), new Vector2(68f, 60f), letter);
                    UnityEventTools.AddStringPersistentListener(key.onClick, notebookUI.PressLetter, letter);
                }
            }

            Button backBtn = CreateButton(panel.transform, "BackspaceButton", new Vector2(-240f, -180f), new Vector2(0.5f, 0.5f), new Vector2(140f, 60f), "Back");
            Button clearBtn = CreateButton(panel.transform, "ClearButton", new Vector2(-80f, -180f), new Vector2(0.5f, 0.5f), new Vector2(140f, 60f), "Clear");
            Button submitBtn = CreateButton(panel.transform, "SubmitButton", new Vector2(100f, -180f), new Vector2(0.5f, 0.5f), new Vector2(180f, 60f), "WRITE");
            Button closeBtn = CreateButton(panel.transform, "CloseButton", new Vector2(280f, -180f), new Vector2(0.5f, 0.5f), new Vector2(140f, 60f), "Close");

            UnityEventTools.AddPersistentListener(backBtn.onClick, notebookUI.PressBackspace);
            UnityEventTools.AddPersistentListener(clearBtn.onClick, notebookUI.PressClear);
            UnityEventTools.AddPersistentListener(submitBtn.onClick, notebookUI.PressSubmit);
            UnityEventTools.AddPersistentListener(closeBtn.onClick, notebookUI.CloseNotebook);

            panel.SetActive(false);
            return notebookUI;
        }

        private static void CreateHudPanel(Transform parent, string name, Vector2 pos, Vector2 anchor, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        private static TMP_Text CreateTMP(Transform parent, string name, Vector2 pos, Vector2 anchor, string text, float size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = pos;
            rect.sizeDelta = new Vector2(640f, 60f);

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = Color.white;
            return tmp;
        }

        private static Button CreateButton(Transform parent, string name, Vector2 pos, Vector2 anchor, Vector2 size, string label)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var tmp = CreateTMP(go.transform, "Label", Vector2.zero, new Vector2(0.5f, 0.5f), label, 24);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.black;
            tmp.rectTransform.sizeDelta = size;

            return go.GetComponent<Button>();
        }

        private static void SetSerializedObjectRef(Object target, string propertyName, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetSerializedObjectArray(Object target, string propertyName, Object[] values)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null && prop.isArray)
            {
                prop.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++)
                {
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
