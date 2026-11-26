using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SwitchD.EditorTools
{
    /// <summary>
    /// 로드맵 M0 초기 설정(T03 폴더, T04 레이어·충돌 매트릭스, T06 씬)을 한 번에 적용한다.
    /// 메뉴: Switch_D > 프로젝트 초기 설정 실행
    /// 여러 번 실행해도 안전하다(이미 있는 것은 건너뜀).
    /// </summary>
    public static class ProjectSetup
    {
        // ---------------------------------------------------------------
        // 레이어 (TechDesign 2장)
        // ---------------------------------------------------------------
        public const string Player = "Player";
        public const string World3D = "World3D";
        public const string World2D = "World2D";
        public const string View3D = "View3D";
        public const string View2D = "View2D";
        public const string Trigger = "Trigger";

        static readonly (int index, string name)[] Layers =
        {
            (6, Player),
            (7, World3D),
            (8, World2D),
            (9, View3D),
            (10, View2D),
            (11, Trigger),
        };

        // ---------------------------------------------------------------
        // 폴더 (TechDesign 10장)
        // ---------------------------------------------------------------
        static readonly string[] Folders =
        {
            "Assets/01.Scenes",
            "Assets/02.Scripts/Core",
            "Assets/02.Scripts/Player",
            "Assets/02.Scripts/World",
            "Assets/02.Scripts/CameraFX",
            "Assets/02.Scripts/UI",
            "Assets/02.Scripts/DebugTools",
            "Assets/02.Scripts/Editor",
            "Assets/03.Prefabs/Env",
            "Assets/03.Prefabs/Props",
            "Assets/03.Prefabs/Gimmicks",
            "Assets/04.Art/3D/Models",
            "Assets/04.Art/3D/Materials",
            "Assets/04.Art/3D/Textures",
            "Assets/04.Art/2D/Sprites",
            "Assets/04.Art/2D/Animations",
            "Assets/04.Art/2D/Palettes",
            "Assets/05.Shaders",
            "Assets/06.Audio/BGM",
            "Assets/06.Audio/SFX",
            "Assets/07.Data/DimensionPresets",
            "Assets/07.Data/StageData",
        };

        // ---------------------------------------------------------------
        // 씬 (T06)
        // ---------------------------------------------------------------
        const string BootScene = "Assets/01.Scenes/Boot.unity";
        const string SandboxScene = "Assets/01.Scenes/Sandbox_Projection.unity";
        const string SampleScene = "Assets/01.Scenes/SampleScene.unity";

        [MenuItem("Switch_D/프로젝트 초기 설정 실행", priority = 0)]
        public static void RunAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.LogWarning("[Switch_D] 저장하지 않은 씬이 있어 초기 설정을 취소했습니다.");
                return;
            }

            CreateFolders();
            bool layersOk = SetupLayers();
            if (layersOk) SetupCollisionMatrix();
            CreateScenes();
            SetupBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (layersOk)
                Debug.Log("[Switch_D] 초기 설정 완료: 폴더 / 레이어 6종 / 충돌 매트릭스 / Boot·Sandbox_Projection 씬 / 빌드 설정");
            else
                Debug.LogError("[Switch_D] 레이어 설정 중 문제가 있어 충돌 매트릭스를 적용하지 않았습니다. 위 경고를 확인하세요.");
        }

        // -------------------- T03 폴더 --------------------
        static void CreateFolders()
        {
            foreach (var folder in Folders) EnsureFolder(folder);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // -------------------- T04 레이어 --------------------
        static bool SetupLayers()
        {
            var tagManagerAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset").FirstOrDefault();
            if (tagManagerAsset == null)
            {
                Debug.LogError("[Switch_D] TagManager.asset을 찾을 수 없습니다.");
                return false;
            }

            var tagManager = new SerializedObject(tagManagerAsset);
            var layersProp = tagManager.FindProperty("layers");
            bool ok = true;

            foreach (var (index, name) in Layers)
            {
                var slot = layersProp.GetArrayElementAtIndex(index);
                if (slot.stringValue == name) continue;

                if (string.IsNullOrEmpty(slot.stringValue))
                {
                    slot.stringValue = name;
                }
                else
                {
                    Debug.LogWarning($"[Switch_D] 레이어 {index}번에 이미 '{slot.stringValue}'가 있어 '{name}'을(를) 넣지 못했습니다.");
                    ok = false;
                }
            }

            tagManager.ApplyModifiedPropertiesWithoutUndo();
            return ok;
        }

        // -------------------- T04 충돌 매트릭스 --------------------
        // Player  : World3D, World2D, Trigger, Default 와 충돌 (3D/2D 구분은 런타임에 excludeLayers로 전환)
        // World3D : Player, World3D, Default 와 충돌 (밀리는 상자 등)
        // World2D : Player 와만 충돌 (투영 프록시)
        // Trigger : Player 와만 충돌
        // View3D / View2D : 렌더링 전용, 아무것과도 충돌하지 않음
        static void SetupCollisionMatrix()
        {
            int player = LayerMask.NameToLayer(Player);
            int world3D = LayerMask.NameToLayer(World3D);
            int world2D = LayerMask.NameToLayer(World2D);
            int view3D = LayerMask.NameToLayer(View3D);
            int view2D = LayerMask.NameToLayer(View2D);
            int trigger = LayerMask.NameToLayer(Trigger);
            const int defaultLayer = 0;

            var custom = new HashSet<int> { player, world3D, world2D, view3D, view2D, trigger };

            bool Collides(int a, int b)
            {
                if (a == view3D || a == view2D || b == view3D || b == view2D) return false;
                if (a == world2D || b == world2D) return a == player || b == player;
                if (a == trigger || b == trigger) return a == player || b == player;
                if (a == player || b == player)
                {
                    int other = a == player ? b : a;
                    return other == world3D || other == defaultLayer;
                }
                if (a == world3D || b == world3D)
                {
                    int other = a == world3D ? b : a;
                    return other == world3D || other == defaultLayer;
                }
                return true;
            }

            var dynamicsAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset").FirstOrDefault();
            if (dynamicsAsset == null)
            {
                Debug.LogError("[Switch_D] DynamicsManager.asset을 찾을 수 없습니다.");
                return;
            }

            var dynamics = new SerializedObject(dynamicsAsset);
            var matrix = dynamics.FindProperty("m_LayerCollisionMatrix");
            if (matrix == null || !matrix.isArray || matrix.arraySize != 32)
            {
                Debug.LogError("[Switch_D] 충돌 매트릭스(m_LayerCollisionMatrix)를 읽을 수 없습니다. Project Settings > Physics에서 직접 설정하세요.");
                return;
            }

            // 행 a의 b번째 비트 = a와 b가 충돌함
            var rows = new uint[32];
            for (int i = 0; i < 32; i++) rows[i] = (uint)matrix.GetArrayElementAtIndex(i).longValue;

            for (int a = 0; a < 32; a++)
            {
                for (int b = a; b < 32; b++)
                {
                    if (!custom.Contains(a) && !custom.Contains(b)) continue; // 기본 레이어끼리는 건드리지 않음
                    bool on = Collides(a, b);
                    SetBit(ref rows[a], b, on);
                    SetBit(ref rows[b], a, on);
                }
            }

            for (int i = 0; i < 32; i++) matrix.GetArrayElementAtIndex(i).longValue = rows[i];
            dynamics.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetBit(ref uint row, int bit, bool on)
        {
            if (on) row |= 1u << bit;
            else row &= ~(1u << bit);
        }

        // -------------------- T06 씬 --------------------
        static void CreateScenes()
        {
            CreateSceneIfMissing(BootScene, NewSceneSetup.EmptyScene);
            CreateSceneIfMissing(SandboxScene, NewSceneSetup.DefaultGameObjects);
        }

        static void CreateSceneIfMissing(string path, NewSceneSetup setup)
        {
            if (File.Exists(path)) return;

            UnityEngine.SceneManagement.Scene scene;
            try
            {
                scene = EditorSceneManager.NewScene(setup, NewSceneMode.Additive);
            }
            catch (System.InvalidOperationException e)
            {
                Debug.LogError($"[Switch_D] '{path}' 씬을 만들지 못했습니다. 현재 열린 씬을 한 번 저장한 뒤 다시 실행하세요.\n{e.Message}");
                return;
            }
            if (path == BootScene)
            {
                // 이후 GameManager 등을 붙일 자리
                var boot = new GameObject("Boot");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(boot, scene);
            }

            EditorSceneManager.SaveScene(scene, path);
            EditorSceneManager.CloseScene(scene, true);
        }

        static void SetupBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(BootScene, true),
                new EditorBuildSettingsScene(SandboxScene, true),
            };

            // SampleScene은 파일은 그대로 두고 빌드에서만 제외 (필요 없으면 직접 삭제)
            if (File.Exists(SampleScene))
                scenes.Add(new EditorBuildSettingsScene(SampleScene, false));

            // 사용자가 추가한 다른 씬은 유지
            foreach (var existing in EditorBuildSettings.scenes)
            {
                if (scenes.Any(s => s.path == existing.path)) continue;
                scenes.Add(existing);
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
