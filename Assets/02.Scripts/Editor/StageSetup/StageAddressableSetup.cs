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
            var group = GetOrCreateGroup(settings);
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

        static string PathOf(Room room) => $"{PrefabFolder}/{room.name}.prefab";

        static AddressableAssetGroup GetOrCreateGroup(AddressableAssetSettings settings)
        {
            var group = settings.FindGroup(GroupName);
            if (group == null)
                group = settings.CreateGroup(GroupName, false, false, true, null,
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
