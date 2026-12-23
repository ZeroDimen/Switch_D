using System.Collections.Generic;
using System.IO;
using System.Linq;
using SwitchD.World;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace SwitchD.EditorTools
{
    /// <summary>
    /// Stage01_Graybox의 두 번째 방부터를 프리팹으로 저장하고 원격 Addressable 그룹에 등록한 뒤 씬에서 뺀다.
    /// 첫 번째 방은 씬(게임 본체)에 그대로 남는다. 변환 전 씬은 복사본으로 보관한다.
    /// 메뉴: Switch_D > 스테이지 2 이후를 Addressable로 변환
    /// </summary>
    public static class StageAddressableSetup
    {
        const string ScenePath = "Assets/01.Scenes/Stage01_Graybox.unity";
        const string BackupPath = "Assets/01.Scenes/Stage01_Graybox_Backup.unity";
        const string PrefabFolder = "Assets/03.Prefabs/Stages";
        const string RootName = "[Stage01_Rooms]";
        const string GroupName = "Stages";
        const string Title = "Switch_D";

        // 주소가 '_'로 시작하는 에셋은 I 창(DownloadWindow)에 표시하지 않는다
        const string AnchorAddress = "_ScriptAnchor";
        const string AnchorPath = "Assets/03.Prefabs/_ScriptAnchor.prefab";
        const string AnchorGroupName = "SharedScripts";

        [MenuItem("Switch_D/스테이지 2 이후를 Addressable로 변환", priority = 22)]
        public static void Convert()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Alert("플레이 모드를 끄고 실행하세요."); return; }

            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) { Alert("Addressables 설정이 없습니다. Groups 창에서 먼저 만드세요."); return; }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var root = GameObject.Find(RootName);
            var manager = Object.FindAnyObjectByType<RoomManager>();
            if (root == null || manager == null) { Alert($"씬에서 {RootName} 또는 RoomManager를 찾지 못했습니다."); return; }

            var rooms = root.GetComponentsInChildren<Room>(true).OrderBy(r => r.transform.position.x).ToList();
            if (rooms.Count < 2) { Alert("옮길 방이 없습니다. 이미 변환된 것 같습니다."); return; }

            if (!EditorUtility.DisplayDialog(Title,
                    $"'{rooms[0].title}'만 씬에 남기고, 나머지 {rooms.Count - 1}개 방을 Addressable 프리팹으로 옮깁니다.\n\n" +
                    $"프리팹: {PrefabFolder}\n변환 전 씬 복사본: {BackupPath}", "변환", "취소")) return;

            // 1) 씬 복사본
            string backup = AssetDatabase.GenerateUniqueAssetPath(BackupPath);
            if (!AssetDatabase.CopyAsset(ScenePath, backup)) { Alert("씬 복사본을 만들지 못해 중단했습니다."); return; }

            // 2) 프리팹 저장 (하나라도 실패하면 씬은 건드리지 않음)
            Directory.CreateDirectory(PrefabFolder);
            AssetDatabase.Refresh();
            var remote = rooms.Skip(1).ToList();
            foreach (var room in remote)
            {
                PrefabUtility.SaveAsPrefabAsset(room.gameObject, PathOf(room), out bool ok);
                if (!ok) { Alert($"'{room.name}' 프리팹을 저장하지 못해 중단했습니다. 씬은 바뀌지 않았습니다."); return; }
            }

            // 3) 원격 그룹 등록 (방마다 번들 하나)
            var group = GetOrCreateGroup(settings, GroupName);
            var stages = new List<StageStreamer.Stage>();
            foreach (var room in remote)
            {
                string guid = AssetDatabase.AssetPathToGUID(PathOf(room));
                settings.CreateOrMoveEntry(guid, group).SetAddress($"Stage/{room.name}");
                stages.Add(new StageStreamer.Stage
                {
                    title = room.title,
                    prefab = new AssetReferenceGameObject(guid),
                    position = room.transform.position,
                });
            }
            UpdateScriptAnchor(settings);
            settings.SetDirty(AddressableAssetSettings.ModificationEvent.BatchModification, null, true, true);

            // 4) 씬 정리
            var streamer = manager.GetComponent<StageStreamer>();
            if (streamer == null) streamer = manager.gameObject.AddComponent<StageStreamer>();
            streamer.firstRoom = rooms[0];
            streamer.stages = stages;
            EditorUtility.SetDirty(streamer);

            foreach (var room in remote) Object.DestroyImmediate(room.gameObject);

            // 연습용 DownloadTest는 시작할 때 캐시를 지우므로 꺼 둔다
            foreach (var go in scene.GetRootGameObjects())
                foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb != null && mb.GetType().Name == "DownloadTest") { mb.enabled = false; EditorUtility.SetDirty(mb); }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[Switch_D] 변환 완료: 방 {stages.Count}개를 '{GroupName}' 그룹으로 옮김. 변환 전 씬: {backup}");
            Alert($"방 {stages.Count}개를 옮겼습니다.\n\n이제 Addressables Groups 창에서\nBuild > New Build > Default Build Script 를 실행하세요.");
        }

        /// <summary>
        /// Addressable 프리팹이 쓰는 스크립트를 모두 붙인 빈 프리팹을 만들어 항상 함께 빌드되게 한다.
        ///
        /// Addressables는 빌드에 포함된 스크립트 목록을 monoscripts 번들 하나에 담는데, 그룹에 넣은 방에 따라 목록이 달라지면
        /// 이 번들도 바뀐다. 게임 도중에는 이미 불러온 예전 번들과 충돌해 새 번들을 불러오지 못하고, 새 방의 스크립트가 빠진다.
        /// 이 프리팹이 있으면 어떤 방을 넣고 빼도 목록이 항상 같아서 번들이 바뀌지 않는다.
        /// 새 스크립트를 쓰는 프리팹을 추가했다면 이 메뉴를 다시 실행하고 게임(.exe)도 다시 빌드한다.
        /// </summary>
        [MenuItem("Switch_D/Addressable 스크립트 묶음 갱신", priority = 23)]
        public static void UpdateScriptAnchorMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Alert("플레이 모드를 끄고 실행하세요."); return; }

            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) { Alert("Addressables 설정이 없습니다. Groups 창에서 먼저 만드세요."); return; }

            int count = UpdateScriptAnchor(settings);
            settings.SetDirty(AddressableAssetSettings.ModificationEvent.BatchModification, null, true, true);
            AssetDatabase.SaveAssets();
            Alert(count > 0
                ? $"스크립트 {count}종류를 묶었습니다.\n\n이제 Addressables를 빌드하세요."
                : "스크립트를 쓰는 프리팹을 찾지 못했습니다.");
        }

        static int UpdateScriptAnchor(AddressableAssetSettings settings)
        {
            // 방 프리팹은 지금 그룹에서 빠져 있어도 모두 포함한다
            var paths = AssetDatabase.IsValidFolder(PrefabFolder)
                ? AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }).Select(AssetDatabase.GUIDToAssetPath).ToList()
                : new List<string>();
            foreach (var g in settings.groups)
                if (g != null) paths.AddRange(g.entries.Select(e => e.AssetPath).Where(p => p.EndsWith(".prefab")));

            var types = paths.Distinct().Where(p => p != AnchorPath)
                .Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p)).Where(go => go != null)
                .SelectMany(go => go.GetComponentsInChildren<MonoBehaviour>(true)).Where(mb => mb != null)
                .Select(mb => mb.GetType()).Distinct().OrderBy(t => t.FullName, System.StringComparer.Ordinal).ToList();
            if (types.Count == 0) return 0;

            var anchor = new GameObject(AnchorAddress);
            anchor.SetActive(false); // 불러오더라도 아무 동작도 하지 않게
            foreach (var type in types)
                if (anchor.GetComponent(type) == null) anchor.AddComponent(type);
            PrefabUtility.SaveAsPrefabAsset(anchor, AnchorPath, out bool ok);
            Object.DestroyImmediate(anchor);
            if (!ok) { Debug.LogError($"[Switch_D] {AnchorPath}을(를) 저장하지 못했습니다."); return 0; }

            var group = GetOrCreateGroup(settings, AnchorGroupName);
            settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(AnchorPath), group).SetAddress(AnchorAddress);
            Debug.Log($"[Switch_D] 스크립트 묶음 갱신: {string.Join(", ", types.Select(t => t.Name))}");
            return types.Count;
        }

        static string PathOf(Room room) => $"{PrefabFolder}/{room.name}.prefab";

        static AddressableAssetGroup GetOrCreateGroup(AddressableAssetSettings settings, string name)
        {
            var group = settings.FindGroup(name);
            if (group == null)
                group = settings.CreateGroup(name, false, false, true, null,
                    typeof(BundledAssetGroupSchema), typeof(ContentUpdateGroupSchema));

            var schema = group.GetSchema<BundledAssetGroupSchema>();
            if (schema == null) schema = group.AddSchema<BundledAssetGroupSchema>();
            schema.BuildPath.SetVariableByName(settings, AddressableAssetSettings.kRemoteBuildPath);
            schema.LoadPath.SetVariableByName(settings, AddressableAssetSettings.kRemoteLoadPath);
            schema.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackSeparately;
            EditorUtility.SetDirty(schema);
            return group;
        }

        static void Alert(string text) => EditorUtility.DisplayDialog(Title, text, "확인");
    }
}
