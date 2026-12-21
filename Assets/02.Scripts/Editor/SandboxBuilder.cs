using System.IO;
using SwitchD.CameraFX;
using SwitchD.Core;
using SwitchD.Player;
using SwitchD.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SwitchD.EditorTools
{
    /// <summary>
    /// T10 테스트 지형 + 플레이어 + 3D/2D 카메라 + [Game](시점 관리, 투영 프록시, 디버그)을 Sandbox_Projection 씬에 배치한다.
    /// 메뉴: Switch_D > Sandbox 테스트 지형 생성
    /// 다시 실행하면 지형([Sandbox_Terrain])만 새로 만들고, 플레이어 프리팹은 이미 있으면 그대로 사용한다.
    ///
    /// 지형 구성 (1칸 = 1m, 코스는 +X 방향으로 진행. 나중에 2D 카메라는 +Z 방향을 바라봄)
    ///  - 높이 테스트: 1칸 / 2칸 / 3칸 기둥  → 2칸까지 오르고 3칸은 못 올라야 정상
    ///  - 틈 테스트  : 높이 2칸 발판 사이 틈 3칸 / 4칸 / 5칸
    ///  - 깊이 테스트: 깊이(Z)가 다른 두 발판 (2D에서 이어져 보이고, 건너가면 깊이가 바뀌어야 함)
    ///  - 유리문 테스트: 3D에서만 막히는 유리벽 (2D로 통과 / 유리 안에서 3D로 돌아오면 옆 깊이로 밀려나야 함)
    /// </summary>
    public static class SandboxBuilder
    {
        const string SandboxScenePath = "Assets/01.Scenes/Sandbox_Projection.unity";
        const string PlayerPrefabPath = "Assets/03.Prefabs/Player.prefab";
        internal const string MaterialFolder = "Assets/04.Art/3D/Materials/Debug";
        const string TextureFolder = "Assets/04.Art/3D/Textures/Debug";
        const string CheckerPath = TextureFolder + "/T_Debug_Checker.png";
        const string TerrainRootName = "[Sandbox_Terrain]";

        static readonly Vector3 SpawnPosition = new Vector3(-5f, 0.1f, 0f);

        [MenuItem("Switch_D/Sandbox 테스트 지형 생성", priority = 20)]
        public static void Build()
        {
            if (!OpenSandboxScene()) return;

            if (GameLayers.World3D < 0 || GameLayers.View3D < 0 || GameLayers.Player < 0)
            {
                EditorUtility.DisplayDialog("Switch_D", "레이어가 없습니다. 먼저 'Switch_D > 프로젝트 초기 설정 실행'을 실행하세요.", "확인");
                return;
            }

            EnsureFolder(MaterialFolder);
            EnsureFolder(TextureFolder);

            var mats = CreateMaterials();

            BuildTerrain(mats);
            var player = PlacePlayer(mats);
            var cam3D = SetupCamera(player);
            var cam2D = SetupCamera2D(player);
            SetupGameSystems(cam3D, cam2D);

            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log("[Switch_D] Sandbox 생성 완료. ▶ 플레이: WASD 이동, Space 점프, 마우스 시점, R 시점 전환, F1 2D 충돌 범위, F2 깊이 정보, Esc 커서 해제, Backspace 길게 = 처음 위치");
        }

        // ------------------------------------------------------------------
        // 씬
        // ------------------------------------------------------------------
        static bool OpenSandboxScene()
        {
            var active = EditorSceneManager.GetActiveScene();
            if (active.path == SandboxScenePath) return true;

            if (!File.Exists(SandboxScenePath))
            {
                EditorUtility.DisplayDialog("Switch_D", "Sandbox_Projection 씬이 없습니다. 먼저 'Switch_D > 프로젝트 초기 설정 실행'을 실행하세요.", "확인");
                return false;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            EditorSceneManager.OpenScene(SandboxScenePath, OpenSceneMode.Single);
            return true;
        }

        // ------------------------------------------------------------------
        // 지형
        // ------------------------------------------------------------------
        internal static Materials CreateMaterials()
        {
            EnsureFolder(MaterialFolder);
            EnsureFolder(TextureFolder);
            return new Materials
            {
            Ground = GetOrCreateMaterial("M_Debug_Ground", new Color(0.85f, 0.85f, 0.85f), CheckerTexture(), new Vector2(19f, 8f)),
            Climb = GetOrCreateMaterial("M_Debug_Climb", new Color(0.45f, 0.65f, 0.95f)),
            Gap = GetOrCreateMaterial("M_Debug_Gap", new Color(0.98f, 0.65f, 0.35f)),
            Depth = GetOrCreateMaterial("M_Debug_Depth", new Color(0.70f, 0.55f, 0.95f)),
            Glass = GetOrCreateTransparentMaterial("M_Debug_Glass", new Color(0.55f, 0.85f, 1f, 0.35f)),
            PlayerBody = GetOrCreateMaterial("M_Debug_PlayerBody", new Color(0.92f, 0.92f, 0.95f)),
            PlayerScarf = GetOrCreateMaterial("M_Debug_PlayerScarf", new Color(1f, 0.82f, 0.15f)),
            };
        }

        internal struct Materials
        {
            public Material Ground, Climb, Gap, Depth, Glass, PlayerBody, PlayerScarf;
        }

        static void BuildTerrain(Materials m)
        {
            var old = GameObject.Find(TerrainRootName);
            if (old != null) Undo.DestroyObjectImmediate(old);

            var root = new GameObject(TerrainRootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Sandbox Terrain");

            // 바닥: x -6~32, z -7~9, 윗면 y=0
            Block(root, "Ground", new Vector3(-6, -1, -7), new Vector3(38, 1, 16), m.Ground);

            // 높이 테스트 (z -1~1)
            var climb = Group(root, "ClimbTest (1·2·3칸)");
            Block(climb, "Step_H1", new Vector3(1, 0, -1), new Vector3(2, 1, 2), m.Climb);
            Block(climb, "Step_H2", new Vector3(4, 0, -1), new Vector3(2, 2, 2), m.Climb);
            Block(climb, "Step_H3", new Vector3(7, 0, -1), new Vector3(2, 3, 2), m.Climb);

            // 틈 테스트: 높이 2칸 발판, 틈 3 / 4 / 5칸
            var gap = Group(root, "GapTest (틈 3·4·5칸)");
            Block(gap, "Gap_Start", new Vector3(11, 0, -1), new Vector3(2, 2, 2), m.Gap);
            Block(gap, "Gap_After3", new Vector3(16, 0, -1), new Vector3(2, 2, 2), m.Gap);
            Block(gap, "Gap_After4", new Vector3(22, 0, -1), new Vector3(2, 2, 2), m.Gap);
            Block(gap, "Gap_After5", new Vector3(29, 0, -1), new Vector3(2, 2, 2), m.Gap);

            // 깊이 테스트: x로는 붙어 있지만 z가 다른 두 발판 (3D에서는 대각선으로 떨어져 있음)
            var depth = Group(root, "DepthTest (2D에서 이어짐)");
            Block(depth, "Depth_Back", new Vector3(-4, 0, 4), new Vector3(2, 1, 2), m.Depth);
            Block(depth, "Depth_Front", new Vector3(-2, 0, -6), new Vector3(2, 1, 2), m.Depth);

            // 유리문 테스트 (W1 미리보기): 3D에서만 단단함, 2D에서는 없음
            var glassGroup = Group(root, "GlassTest (3D 전용)");
            var glass = Block(glassGroup, "GlassWall", new Vector3(9.8f, 0, -3), new Vector3(0.4f, 3, 6), m.Glass);
            var glassDim = glass.GetComponent<DimensionObject>();
            glassDim.solidIn2D = false;
            glassDim.visibleIn2D = false;
        }

        internal static GameObject Group(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        /// <summary>
        /// 블록 1개 = 루트(World3D, BoxCollider) + 자식 Model3D(View3D, 메쉬만).
        /// TechDesign 1.1 구조와 같다. min은 블록의 최소 꼭짓점, size는 크기(m).
        /// </summary>
        internal static GameObject Block(GameObject parent, string name, Vector3 min, Vector3 size, Material material)
        {
            var root = new GameObject(name) { layer = GameLayers.World3D };
            root.transform.SetParent(parent.transform, false);
            root.transform.position = min + size * 0.5f;
            var col = root.AddComponent<BoxCollider>();
            col.size = size;

            var model = GameObject.CreatePrimitive(PrimitiveType.Cube);
            model.name = "Model3D";
            model.layer = GameLayers.View3D;
            Object.DestroyImmediate(model.GetComponent<Collider>());
            model.transform.SetParent(root.transform, false);
            model.transform.localScale = size;
            model.GetComponent<MeshRenderer>().sharedMaterial = material;

            var dim = root.AddComponent<DimensionObject>();
            dim.collider3D = col;
            dim.model3D = model;
            dim.sprite2D = Sprite2DKit.BlockSprites(root, min, size, Sprite2DKit.StyleFor(material)); // 2D 도트 외형
            return root;
        }

        // ------------------------------------------------------------------
        // 플레이어
        // ------------------------------------------------------------------
        internal static GameObject PlacePlayer(Materials m) => PlacePlayer(m, SpawnPosition);

        internal static GameObject PlacePlayer(Materials m, Vector3 spawn)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (prefab == null) prefab = CreatePlayerPrefab(m);
            EnsurePlayerComponents();

            var existing = Object.FindAnyObjectByType<PlayerController>();
            if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(player, "Place Player");
            player.transform.SetPositionAndRotation(spawn, Quaternion.identity);
            return player;
        }

        static GameObject CreatePlayerPrefab(Materials m)
        {
            var go = new GameObject("Player") { layer = GameLayers.Player, tag = "Player" };

            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.skinWidth = 0.02f;
            cc.stepOffset = 0.3f;
            cc.slopeLimit = 45f;
            cc.minMoveDistance = 0f;

            go.AddComponent<PlayerInputReader>();
            go.AddComponent<PlayerMotor>();
            var controller = go.AddComponent<PlayerController>();
            go.AddComponent<DepthSnapper>();
            go.AddComponent<SwitchValidator>();

            // 외형 (View3D): 흰 몸통 + 노란 목도리 + 앞쪽 표시
            var visual = new GameObject("Visual3D") { layer = GameLayers.View3D };
            visual.transform.SetParent(go.transform, false);

            Part(visual, PrimitiveType.Capsule, "Body", new Vector3(0f, 0.9f, 0f), new Vector3(0.7f, 0.9f, 0.7f), m.PlayerBody);
            Part(visual, PrimitiveType.Cylinder, "Scarf", new Vector3(0f, 1.42f, 0f), new Vector3(0.76f, 0.06f, 0.76f), m.PlayerScarf);
            Part(visual, PrimitiveType.Cube, "ScarfTail", new Vector3(0f, 1.3f, -0.36f), new Vector3(0.18f, 0.3f, 0.06f), m.PlayerScarf);
            Part(visual, PrimitiveType.Cube, "FacingMark", new Vector3(0f, 1.15f, 0.34f), new Vector3(0.25f, 0.12f, 0.06f), m.PlayerScarf);

            controller.visualRoot = visual.transform;
            Sprite2DKit.EnsurePlayerSprite(go);

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PlayerPrefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>이미 있는 플레이어 프리팹에 새 컴포넌트(T17 DepthSnapper, T18 SwitchValidator)를 추가.</summary>
        static void EnsurePlayerComponents()
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope(PlayerPrefabPath))
            {
                var root = scope.prefabContentsRoot;
                if (root.GetComponent<DepthSnapper>() == null) root.AddComponent<DepthSnapper>();
                if (root.GetComponent<SwitchValidator>() == null) root.AddComponent<SwitchValidator>();
                Sprite2DKit.EnsurePlayerSprite(root);
            }
        }

        static void Part(GameObject parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var p = GameObject.CreatePrimitive(type);
            p.name = name;
            p.layer = GameLayers.View3D;
            Object.DestroyImmediate(p.GetComponent<Collider>());
            p.transform.SetParent(parent.transform, false);
            p.transform.localPosition = pos;
            p.transform.localScale = scale;
            p.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        // ------------------------------------------------------------------
        // 카메라
        // ------------------------------------------------------------------
        internal static Camera SetupCamera(GameObject player)
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                Undo.RegisterCreatedObjectUndo(camGo, "Create Camera");
            }

            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.1f;

            var rig = cam.GetComponent<CameraRig3D>();
            if (rig == null) rig = Undo.AddComponent<CameraRig3D>(cam.gameObject);
            rig.target = player.transform;
            rig.input = player.GetComponent<PlayerInputReader>();
            rig.collisionMask = GameLayers.Solid3DMask;
            EditorUtility.SetDirty(rig);

            var controller = player.GetComponent<PlayerController>();
            controller.cameraTransform = cam.transform;
            PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
            EditorUtility.SetDirty(controller);

            // 에디터에서 보기 좋게 초기 위치 배치
            Quaternion rot = Quaternion.Euler(rig.pitch, rig.yaw, 0f);
            cam.transform.SetPositionAndRotation(player.transform.position + rig.targetOffset + rot * Vector3.back * rig.distance, rot);

            // 3D 카메라는 2D 스프라이트(View2D)를 그리지 않음
            cam.cullingMask = ~(1 << GameLayers.View2D);
            EditorUtility.SetDirty(cam);
            return cam;
        }

        const string Camera2DName = "Camera2D";

        internal static Camera SetupCamera2D(GameObject player)
        {
            var go = GameObject.Find(Camera2DName);
            if (go == null)
            {
                go = new GameObject(Camera2DName);
                Undo.RegisterCreatedObjectUndo(go, "Create Camera2D");
            }

            var cam = go.GetComponent<Camera>();
            if (cam == null) cam = Undo.AddComponent<Camera>(go);
            cam.orthographic = true;
            cam.orthographicSize = 270f / 16f * 0.5f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 500f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.92f, 0.92f, 0.92f); // 하늘 = 4톤 중 가장 밝은 톤
            cam.cullingMask = 1 << GameLayers.View2D;              // 2D는 도트 스프라이트만
            cam.enabled = false;

            // 2D: 그림자·후처리·SSAO 없음 (아트 가이드 3.2, TechDesign 7.1)
            var camData = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
            camData.renderShadows = false;
            camData.renderPostProcessing = false;
            int rendererIndex = Rendering2DSetup.EnsureRenderer2D();
            if (rendererIndex >= 0) camData.SetRenderer(rendererIndex);
            EditorUtility.SetDirty(camData);

            // 480×270 렌더 텍스처 + 정수 배율 출력 + 흑백 4톤 필터 (T39, T54)
            var pixel = go.GetComponent<PixelRenderTarget>();
            if (pixel == null) pixel = Undo.AddComponent<PixelRenderTarget>(go);
            pixel.outputMaterial = Sprite2DKit.FilterMaterial();
            EditorUtility.SetDirty(pixel);

            var follow = go.GetComponent<Camera2DFollow>();
            if (follow == null) follow = Undo.AddComponent<Camera2DFollow>(go);
            follow.target = player.transform;

            EditorUtility.SetDirty(cam);
            EditorUtility.SetDirty(follow);
            return cam;
        }

        const string GameRootName = "[Game]";

        internal static void SetupGameSystems(Camera cam3D, Camera cam2D, bool withRooms = false)
        {
            var go = GameObject.Find(GameRootName);
            if (go == null)
            {
                go = new GameObject(GameRootName);
                Undo.RegisterCreatedObjectUndo(go, "Create Game Systems");
            }

            var mgr = go.GetComponent<ViewModeManager>();
            if (mgr == null) mgr = Undo.AddComponent<ViewModeManager>(go);
            mgr.camera3D = cam3D;
            mgr.camera2D = cam2D;

            if (go.GetComponent<ProjectionColliderBuilder>() == null) Undo.AddComponent<ProjectionColliderBuilder>(go);
            if (go.GetComponent<SwitchD.DebugTools.DebugOverlay>() == null) Undo.AddComponent<SwitchD.DebugTools.DebugOverlay>(go);
            if (go.GetComponent<SwitchFeedback>() == null) Undo.AddComponent<SwitchFeedback>(go);
            if (withRooms)
            {
                if (go.GetComponent<RoomManager>() == null) Undo.AddComponent<RoomManager>(go);
                if (go.GetComponent<SwitchD.UI.RoomHUD>() == null) Undo.AddComponent<SwitchD.UI.RoomHUD>(go);
            }

            EditorUtility.SetDirty(mgr);
        }

        // ------------------------------------------------------------------
        // 에셋 유틸
        // ------------------------------------------------------------------
        internal static Material GetOrCreateMaterial(string name, Color color, Texture2D tex = null, Vector2? tiling = null)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.1f);
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                if (tiling.HasValue) mat.SetTextureScale("_BaseMap", tiling.Value);
            }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        internal static Material GetOrCreateTransparentMaterial(string name, Color color)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader);
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);   // Alpha
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.8f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>1m 간격 체커 텍스처 (2×2 픽셀, Point 필터). 바닥에서 칸 수를 세기 위한 용도.</summary>
        static Texture2D CheckerTexture()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(CheckerPath);
            if (tex != null) return tex;

            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var a = new Color(0.95f, 0.95f, 0.95f);
            var b = new Color(0.78f, 0.78f, 0.80f);
            t.SetPixels(new[] { a, b, b, a });
            t.Apply();
            File.WriteAllBytes(CheckerPath, t.EncodeToPNG());
            Object.DestroyImmediate(t);

            AssetDatabase.ImportAsset(CheckerPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(CheckerPath);
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Texture2D>(CheckerPath);
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
