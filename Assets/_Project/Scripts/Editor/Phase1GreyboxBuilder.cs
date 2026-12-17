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
            SetSerializedObjectArray(visuals, "outfitMaterials", new Object[] { pal.KiraSuit, pal.NearWhite, pal.LInvestigator, pal.MisaGothic, pal.TacticalGhost, pal.CrimsonCyber });
            SetSerializedObjectArray(visuals, "hairMaterials", new Object[] { pal.HairBrown, pal.HairWhite, pal.HairBlack, pal.HairBlonde, pal.HairSilver, pal.HairBlack });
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
            const string industrialMapPath = "Assets/RPG_FPS_game_assets_industrial/Map_v1.unity";
            UnityEngine.SceneManagement.Scene scene;
            if (File.Exists(industrialMapPath))
            {
                DeathNoteMapArtBuilder.UpgradeIndustrialMaterialsToURP();
                scene = EditorSceneManager.OpenScene(industrialMapPath, OpenSceneMode.Single);
                DeathNoteMapArtBuilder.CreatePostProcessVolume(null);
            }
            else
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                DeathNoteMapArtBuilder.ArenaPalette palFallback = DeathNoteMapArtBuilder.CreateArenaPalette();
                DeathNoteMapArtBuilder.BuildStylizedArena(palFallback);
            }

            if (Camera.main == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                camGo.transform.position = new Vector3(0f, 6f, -18f);
            }

            Material coverMat = CreateLitMaterial("CoverZoneMat", new Color(0.22f, 0.65f, 0.36f, 0.32f), null, transparent: true);

            // CoverZones (Foliage/Smoke near mid & alleys)
            CreateCoverZone("CoverZone_Center", new Vector3(0f, 1f, 0f), coverMat);
            CreateCoverZone("CoverZone_North", new Vector3(-14f, 1f, 14f), coverMat);
            CreateCoverZone("CoverZone_South", new Vector3(14f, 1f, -14f), coverMat);

            // Compute actual world bounds of the loaded map so SpawnPoints always land inside it
            Bounds mapBounds = new Bounds(Vector3.zero, new Vector3(40f, 10f, 40f));
            Renderer[] allRenderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            if (allRenderers.Length > 0)
            {
                mapBounds = allRenderers[0].bounds;
                for (int i = 1; i < allRenderers.Length; i++) mapBounds.Encapsulate(allRenderers[i].bounds);
            }

            Vector3 mapCenter = mapBounds.center;
            float rx = Mathf.Clamp(mapBounds.extents.x * 0.45f, 8f, 24f);
            float rz = Mathf.Clamp(mapBounds.extents.z * 0.45f, 8f, 24f);
            float rayStartY = mapBounds.max.y + 15f;

            // Spawn Points (10 positions distributed around the actual map center)
            var spawnRoot = new GameObject("SpawnPoints");
            Vector3[] spawnOffsets =
            {
                new(0f, 0f, -rz),
                new(-rx * 0.5f, 0f, -rz),
                new(rx * 0.5f, 0f, -rz),
                new(-rx, 0f, -rz * 0.5f),
                new(rx, 0f, -rz * 0.5f),
                new(0f, 0f, rz),
                new(-rx * 0.5f, 0f, rz),
                new(rx * 0.5f, 0f, rz),
                new(-rx, 0f, 0f),
                new(rx, 0f, 0f),
            };
            Transform[] spawnPoints = new Transform[spawnOffsets.Length];
            for (int i = 0; i < spawnOffsets.Length; i++)
            {
                var sp = new GameObject($"Spawn_{i + 1}");
                sp.transform.SetParent(spawnRoot.transform, false);
                Vector3 candidate = new Vector3(mapCenter.x + spawnOffsets[i].x, rayStartY, mapCenter.z + spawnOffsets[i].z);
                if (Physics.Raycast(candidate, Vector3.down, out RaycastHit hit, mapBounds.size.y + 40f, ~0, QueryTriggerInteraction.Ignore))
                {
                    candidate.y = hit.point.y + 1.4f;
                }
                else
                {
                    candidate.y = mapBounds.min.y + 2.0f;
                }
                sp.transform.position = candidate;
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

            // Clean watermark-free Modern Dark Glass HUD cards + Kenney CC0 UI Icons
            Sprite roundedSprite = GetOrCreateUISprite("RoundedPanel", 64, 14, isCircle: false);
            Sprite circleSprite = GetOrCreateUISprite("CircleUI", 128, 0, isCircle: true);
            Sprite kenneyTarget = LoadKenneySprite("IconTarget");
            Sprite kenneyCrouch = LoadKenneySprite("IconCrouch");
            Sprite kenneyBook = LoadKenneySprite("IconBook");

            GameObject roleCard = CreateHudPanel(canvasGo.transform, "TopLeftRolePanel", new Vector2(24f, -18f), new Vector2(0f, 1f), new Vector2(540f, 94f), new Color(0.06f, 0.08f, 0.12f, 0.84f), roundedSprite);
            CreateAccentBar(roleCard.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(5f, 0f), new Color(0.90f, 0.22f, 0.26f, 1f));

            GameObject timerCard = CreateHudPanel(canvasGo.transform, "TopTimerPanel", new Vector2(0f, -16f), new Vector2(0.5f, 1f), new Vector2(220f, 60f), new Color(0.06f, 0.08f, 0.12f, 0.88f), roundedSprite);
            CreateAccentBar(timerCard.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 3f), new Color(0.25f, 0.72f, 0.98f, 1f), isTopBar: true);

            GameObject healthCard = CreateHudPanel(canvasGo.transform, "BottomHealthPanel", new Vector2(24f, 22f), new Vector2(0f, 0f), new Vector2(220f, 64f), new Color(0.06f, 0.08f, 0.12f, 0.86f), roundedSprite);
            CreateAccentBar(healthCard.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(5f, 0f), new Color(0.18f, 0.80f, 0.44f, 1f));

            TMP_Text roleText = CreateTMP(canvasGo.transform, "RoleText", new Vector2(42f, -26f), new Vector2(0f, 1f), "ROLE: UNASSIGNED", 24);
            roleText.fontStyle = FontStyles.Bold;
            TMP_Text aliveText = CreateTMP(canvasGo.transform, "AliveCountsText", new Vector2(42f, -66f), new Vector2(0f, 1f), "Humans: 0  |  Note Users: 0", 19);
            aliveText.color = new Color(0.75f, 0.80f, 0.88f, 1f);
            TMP_Text healthText = CreateTMP(canvasGo.transform, "HealthText", new Vector2(44f, 22f), new Vector2(0f, 0f), "HP: 100", 30);
            healthText.fontStyle = FontStyles.Bold;
            healthText.alignment = TextAlignmentOptions.MidlineLeft;
            healthText.rectTransform.sizeDelta = new Vector2(190f, 64f);
            TMP_Text timerText = CreateTMP(canvasGo.transform, "TimerText", new Vector2(0f, -23f), new Vector2(0.5f, 1f), "05:00", 34);
            timerText.fontStyle = FontStyles.Bold;
            timerText.alignment = TextAlignmentOptions.Center;
            TMP_Text bannerText = CreateTMP(canvasGo.transform, "MatchBannerText", new Vector2(0f, -92f), new Vector2(0.5f, 1f), "LOBBY", 28);
            bannerText.fontStyle = FontStyles.Bold;
            bannerText.alignment = TextAlignmentOptions.Center;
            GameObject killFeedCard = CreateHudPanel(canvasGo.transform, "KillFeedPanel", new Vector2(-20f, -220f), new Vector2(1f, 1f), new Vector2(460f, 140f), new Color(0.06f, 0.08f, 0.12f, 0.65f), roundedSprite);
            TMP_Text killFeedText = CreateTMP(canvasGo.transform, "KillFeedText", new Vector2(-34f, -230f), new Vector2(1f, 1f), "", 18);
            killFeedText.alignment = TextAlignmentOptions.TopRight;
            killFeedText.color = new Color(0.96f, 0.90f, 0.90f, 1f);
            killFeedText.rectTransform.sizeDelta = new Vector2(432f, 124f);

            SetSerializedObjectRef(hud, "roleText", roleText);
            SetSerializedObjectRef(hud, "healthText", healthText);
            SetSerializedObjectRef(hud, "aliveCountsText", aliveText);
            SetSerializedObjectRef(hud, "timerText", timerText);
            SetSerializedObjectRef(hud, "matchBannerText", bannerText);
            SetSerializedObjectRef(hud, "killFeedText", killFeedText);

            // Modern Lobby / Match Controls (Top Right)
            var lobbyRoot = CreateFullScreenRect(canvasGo.transform, "LobbyButtons");
            Button hostBtn = CreateModernButton(lobbyRoot.transform, "HostButton", new Vector2(-276f, -44f), new Vector2(1f, 1f), new Vector2(138f, 48f), "HOST", new Color(0.14f, 0.18f, 0.25f, 0.92f), Color.white, roundedSprite);
            Button clientBtn = CreateModernButton(lobbyRoot.transform, "ClientButton", new Vector2(-128f, -44f), new Vector2(1f, 1f), new Vector2(138f, 48f), "CLIENT", new Color(0.14f, 0.18f, 0.25f, 0.92f), Color.white, roundedSprite);
            Button startBtn = CreateModernButton(lobbyRoot.transform, "StartMatchButton", new Vector2(-202f, -104f), new Vector2(1f, 1f), new Vector2(286f, 52f), "START MATCH (5v5)", new Color(0.16f, 0.68f, 0.40f, 0.95f), Color.white, roundedSprite);
            Button botModeBtn = CreateModernButton(lobbyRoot.transform, "BotModeButton", new Vector2(-202f, -164f), new Vector2(1f, 1f), new Vector2(286f, 44f), "Bots: Normal (B)", new Color(0.12f, 0.15f, 0.20f, 0.88f), new Color(0.84f, 0.88f, 0.95f, 1f), roundedSprite);
            Button skinBtn = CreateModernButton(lobbyRoot.transform, "SkinButton", new Vector2(-202f, -214f), new Vector2(1f, 1f), new Vector2(286f, 44f), "Skin: Light (K)", new Color(0.16f, 0.14f, 0.24f, 0.90f), new Color(0.95f, 0.86f, 1f, 1f), roundedSprite);

            UnityEventTools.AddPersistentListener(hostBtn.onClick, hud.OnStartHostClicked);
            UnityEventTools.AddPersistentListener(clientBtn.onClick, hud.OnStartClientClicked);
            UnityEventTools.AddPersistentListener(startBtn.onClick, hud.OnStartMatchClicked);
            UnityEventTools.AddPersistentListener(botModeBtn.onClick, hud.OnCycleBotModeClicked);
            UnityEventTools.AddPersistentListener(skinBtn.onClick, hud.OnCycleSkinClicked);
            SetSerializedObjectRef(hud, "botModeButtonText", botModeBtn.GetComponentInChildren<TMP_Text>());
            SetSerializedObjectRef(hud, "skinButtonText", skinBtn.GetComponentInChildren<TMP_Text>());

            // Green CS:GO-style Crosshair
            var crosshair = new GameObject("Crosshair", typeof(RectTransform));
            crosshair.transform.SetParent(canvasGo.transform, false);
            var crossTmp = CreateTMP(crosshair.transform, "Plus", Vector2.zero, new Vector2(0.5f, 0.5f), "+", 36);
            crossTmp.alignment = TextAlignmentOptions.Center;
            crossTmp.color = new Color(0.25f, 1f, 0.35f, 0.95f);
            crossTmp.rectTransform.sizeDelta = new Vector2(60f, 60f);
            crosshair.SetActive(false);

            // Role-specific action roots (stretched full-screen so corner anchors work)
            var mobileRoot = CreateFullScreenRect(canvasGo.transform, "MobileControls");
            BuildMobileControls(mobileRoot.transform, hud, roundedSprite, circleSprite, kenneyCrouch);
            mobileRoot.SetActive(false);

            var humanRoot = CreateFullScreenRect(canvasGo.transform, "HumanControls");
            Button shootBtn = CreateModernButton(humanRoot.transform, "ShootButton", new Vector2(-120f, 130f), new Vector2(1f, 0f), new Vector2(150f, 150f), "SHOOT", new Color(0.88f, 0.22f, 0.24f, 0.88f), Color.white, circleSprite, isCircle: true);
            AddButtonIcon(shootBtn.transform, kenneyTarget, new Vector2(0f, 22f), new Vector2(46f, 46f));
            shootBtn.gameObject.AddComponent<MobileFireButton>();

            Button aimBtn = CreateModernButton(humanRoot.transform, "AimButton", new Vector2(-120f, 260f), new Vector2(1f, 0f), new Vector2(132f, 64f), "SCOPE", new Color(0.14f, 0.45f, 0.82f, 0.88f), Color.white, roundedSprite);
            UnityEventTools.AddPersistentListener(aimBtn.onClick, hud.OnAimButtonClicked);
            humanRoot.SetActive(false);

            var noteUserRoot = CreateFullScreenRect(canvasGo.transform, "NoteUserControls");
            Button openNotebookBtn = CreateModernButton(noteUserRoot.transform, "OpenNotebookButton", new Vector2(-145f, 130f), new Vector2(1f, 0f), new Vector2(216f, 84f), "NOTEBOOK (N)", new Color(0.10f, 0.11f, 0.14f, 0.92f), new Color(0.98f, 0.35f, 0.35f, 1f), roundedSprite);
            AddButtonIcon(openNotebookBtn.transform, kenneyBook, new Vector2(-72f, 0f), new Vector2(36f, 36f));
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

            // Modern Dark Death Note Keyboard Panel
            NotebookUI notebookUI = BuildNotebookPanel(canvasGo.transform, roundedSprite);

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

        private static void BuildMobileControls(Transform parent, GameHUDController hud, Sprite roundedSprite, Sprite circleSprite, Sprite crouchIcon)
        {
            // Right-half invisible touch look pad (placed first so buttons sit on top)
            var lookPad = new GameObject("LookPad", typeof(RectTransform), typeof(Image), typeof(MobileLookPad));
            lookPad.transform.SetParent(parent, false);
            var lpRect = lookPad.GetComponent<RectTransform>();
            lpRect.anchorMin = new Vector2(0.45f, 0f);
            lpRect.anchorMax = new Vector2(1f, 0.85f);
            lpRect.sizeDelta = Vector2.zero;
            lookPad.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.001f);

            // Bottom-left Circular Virtual Joystick
            var joyBg = new GameObject("JoystickBG", typeof(RectTransform), typeof(Image));
            joyBg.transform.SetParent(parent, false);
            var bgRect = joyBg.GetComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0f, 0f);
            bgRect.anchorMax = new Vector2(0f, 0f);
            bgRect.anchoredPosition = new Vector2(150f, 195f);
            bgRect.sizeDelta = new Vector2(172f, 172f);
            var bgImg = joyBg.GetComponent<Image>();
            bgImg.sprite = circleSprite;
            bgImg.color = new Color(0.08f, 0.11f, 0.16f, 0.55f);

            var knob = new GameObject("JoystickKnob", typeof(RectTransform), typeof(Image));
            knob.transform.SetParent(joyBg.transform, false);
            var knobRect = knob.GetComponent<RectTransform>();
            knobRect.anchorMin = new Vector2(0.5f, 0.5f);
            knobRect.anchorMax = new Vector2(0.5f, 0.5f);
            knobRect.sizeDelta = new Vector2(68f, 68f);
            var knobImg = knob.GetComponent<Image>();
            knobImg.sprite = circleSprite;
            knobImg.color = new Color(0.92f, 0.96f, 1f, 0.82f);

            var joystick = joyBg.AddComponent<MobileJoystick>();
            SetSerializedObjectRef(joystick, "knob", knobRect);

            // Crouch Button (bottom-right, left of Shoot/Notebook)
            Button crouchBtn = CreateModernButton(parent, "CrouchButton", new Vector2(-290f, 110f), new Vector2(1f, 0f), new Vector2(126f, 64f), "CROUCH", new Color(0.14f, 0.18f, 0.25f, 0.85f), Color.white, roundedSprite);
            AddButtonIcon(crouchBtn.transform, crouchIcon, new Vector2(-42f, 0f), new Vector2(26f, 26f));
            UnityEventTools.AddPersistentListener(crouchBtn.onClick, hud.OnCrouchButtonClicked);
        }

        private static NotebookUI BuildNotebookPanel(Transform parent, Sprite roundedSprite)
        {
            var panel = new GameObject("NotebookPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 150f);
            rect.sizeDelta = new Vector2(860f, 275f);
            var panelImg = panel.GetComponent<Image>();
            panelImg.sprite = roundedSprite;
            panelImg.type = Image.Type.Sliced;
            panelImg.color = new Color(0.08f, 0.08f, 0.10f, 0.96f);

            CreateAccentBar(panel.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 5f), new Color(0.85f, 0.16f, 0.20f, 1f), isTopBar: true);

            var notebookUI = panel.AddComponent<NotebookUI>();

            TMP_Text headerText = CreateTMP(panel.transform, "HeaderText", new Vector2(0f, 146f), new Vector2(0.5f, 0.5f), "DEATH NOTE", 18);
            headerText.color = new Color(0.88f, 0.20f, 0.24f);
            headerText.fontStyle = FontStyles.Bold;
            headerText.alignment = TextAlignmentOptions.Center;

            TMP_Text entryText = CreateTMP(panel.transform, "EnteredNameText", new Vector2(0f, 118f), new Vector2(0.5f, 0.5f), "", 30);
            entryText.color = Color.white;
            entryText.fontStyle = FontStyles.Bold;
            entryText.alignment = TextAlignmentOptions.Center;

            TMP_Text feedbackText = CreateTMP(panel.transform, "FeedbackText", new Vector2(0f, 90f), new Vector2(0.5f, 0.5f), "", 18);
            feedbackText.color = new Color(0.95f, 0.72f, 0.35f);
            feedbackText.alignment = TextAlignmentOptions.Center;

            SetSerializedObjectRef(notebookUI, "panelRoot", panel);
            SetSerializedObjectRef(notebookUI, "enteredNameText", entryText);
            SetSerializedObjectRef(notebookUI, "feedbackText", feedbackText);

            string[] rows = { "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
            for (int r = 0; r < rows.Length; r++)
            {
                string row = rows[r];
                float startX = -(row.Length - 1) * 38f;
                float y = 42f - r * 54f;
                for (int c = 0; c < row.Length; c++)
                {
                    string letter = row[c].ToString();
                    Button key = CreateModernButton(panel.transform, $"Key_{letter}", new Vector2(startX + c * 76f, y), new Vector2(0.5f, 0.5f), new Vector2(64f, 46f), letter, new Color(0.16f, 0.18f, 0.23f, 0.95f), Color.white, roundedSprite);
                    UnityEventTools.AddStringPersistentListener(key.onClick, notebookUI.PressLetter, letter);
                }
            }

            Button backBtn = CreateModernButton(panel.transform, "BackspaceButton", new Vector2(-240f, -130f), new Vector2(0.5f, 0.5f), new Vector2(140f, 48f), "BACK", new Color(0.20f, 0.22f, 0.28f, 0.95f), Color.white, roundedSprite);
            Button clearBtn = CreateModernButton(panel.transform, "ClearButton", new Vector2(-80f, -130f), new Vector2(0.5f, 0.5f), new Vector2(140f, 48f), "CLEAR", new Color(0.20f, 0.22f, 0.28f, 0.95f), Color.white, roundedSprite);
            Button submitBtn = CreateModernButton(panel.transform, "SubmitButton", new Vector2(100f, -130f), new Vector2(0.5f, 0.5f), new Vector2(180f, 48f), "WRITE", new Color(0.82f, 0.16f, 0.20f, 0.98f), Color.white, roundedSprite);
            Button closeBtn = CreateModernButton(panel.transform, "CloseButton", new Vector2(280f, -130f), new Vector2(0.5f, 0.5f), new Vector2(140f, 48f), "CLOSE", new Color(0.16f, 0.18f, 0.22f, 0.95f), new Color(0.8f, 0.84f, 0.9f), roundedSprite);

            UnityEventTools.AddPersistentListener(backBtn.onClick, notebookUI.PressBackspace);
            UnityEventTools.AddPersistentListener(clearBtn.onClick, notebookUI.PressClear);
            UnityEventTools.AddPersistentListener(submitBtn.onClick, notebookUI.PressSubmit);
            UnityEventTools.AddPersistentListener(closeBtn.onClick, notebookUI.CloseNotebook);

            panel.SetActive(false);
            return notebookUI;
        }

        private static Sprite LoadKenneySprite(string name)
        {
            string path = $"Assets/_Project/Art/UI/Kenney/{name}.png";
            if (!File.Exists(path)) return null;
            AssetDatabase.ImportAsset(path);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void AddButtonIcon(Transform parent, Sprite icon, Vector2 offset, Vector2 size)
        {
            if (icon == null) return;
            var go = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = icon;
            img.color = Color.white;
            img.raycastTarget = false;
        }

        private static GameObject CreateHudPanel(Transform parent, string name, Vector2 pos, Vector2 anchor, Vector2 size, Color color, Sprite sprite = null)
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
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
            }
            img.color = color;
            img.raycastTarget = false;
            return go;
        }

        private static void CreateAccentBar(Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 sizeDelta, Color color, bool isTopBar = false)
        {
            var bar = new GameObject("AccentBar", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(parent, false);
            var rect = bar.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = isTopBar ? new Vector2(0.5f, 1f) : new Vector2(0f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = sizeDelta;
            var img = bar.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        private static Button CreateModernButton(Transform parent, string name, Vector2 pos, Vector2 anchor, Vector2 size, string label, Color bgColor, Color textColor, Sprite sprite, bool isCircle = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var img = go.GetComponent<Image>();
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = isCircle ? Image.Type.Simple : Image.Type.Sliced;
            }
            img.color = bgColor;

            var tmp = CreateTMP(go.transform, "Label", Vector2.zero, new Vector2(0.5f, 0.5f), label, 22);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = textColor;
            tmp.rectTransform.sizeDelta = size;
            tmp.raycastTarget = false;

            return go.GetComponent<Button>();
        }

        private static Sprite GetOrCreateUISprite(string name, int size, int radius, bool isCircle)
        {
            EnsureFolder("Assets/_Project/Art/UI");
            string path = $"Assets/_Project/Art/UI/{name}.png";
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null) return existing;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float alpha;
                    if (isCircle)
                    {
                        float dist = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half));
                        alpha = Mathf.Clamp01(half - dist + 0.5f);
                    }
                    else
                    {
                        float dx = Mathf.Max(0f, Mathf.Abs(x - half) - (half - radius));
                        float dy = Mathf.Max(0f, Mathf.Abs(y - half) - (half - radius));
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        alpha = Mathf.Clamp01(radius - dist + 0.5f);
                    }
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteBorder = isCircle ? Vector4.zero : new Vector4(radius, radius, radius, radius);
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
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
