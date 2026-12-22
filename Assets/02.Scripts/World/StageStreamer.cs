using System;
using System.Collections;
using System.Collections.Generic;
using SwitchD.Core;
using SwitchD.Player;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.InputSystem;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace SwitchD.World
{
    /// <summary>
    /// 스테이지(방) 순차 불러오기.
    ///  - 첫 번째 방만 씬에 들어 있고, 나머지는 Addressable 프리팹
    ///  - 지금 방을 플레이하는 동안 다음 방을 미리 다운로드
    ///  - 지금 방의 끝에 도착하면 클리어 → 다음 방 생성
    ///  - 다음 방이 생기기 전에는 보이지 않는 벽으로 막아 떨어지지 않게 한다
    /// 목록은 'Switch_D > 스테이지 2 이후를 Addressable로 변환' 메뉴가 채운다.
    /// </summary>
    public class StageStreamer : MonoBehaviour
    {
        [Serializable]
        public class Stage
        {
            public string title;
            public AssetReferenceGameObject prefab;
            [Tooltip("방이 생성될 월드 위치")]
            public Vector3 position;
        }

        enum DownloadState { None, Running, Ready, Failed }

        [Tooltip("씬에 들어 있는 첫 번째 방")]
        public Room firstRoom;
        [Tooltip("두 번째 방부터 순서대로")]
        public List<Stage> stages = new List<Stage>();

        [Tooltip("방 끝에서 이 거리 안에 서면 클리어 (m)")]
        public float clearDistance = 3f;
        [Tooltip("테스트용: 켜면 시작할 때마다 받은 파일을 지우고 다시 다운로드")]
        public bool clearCacheOnStart = false;

        /// <summary>방을 클리어했을 때 (클리어한 방).</summary>
        public event Action<Room> StageCleared;

        PlayerMotor player;
        DownloadState[] states;
        GameObject barrier;
        string message;
        float messageUntil;
        GUIStyle style;

        IEnumerator Start()
        {
            player = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();
            if (player == null || firstRoom == null)
            {
                Debug.LogError("[Switch_D] StageStreamer: 플레이어 또는 첫 번째 방이 없습니다.", this);
                yield break;
            }

            if (clearCacheOnStart) Caching.ClearCache();
            states = new DownloadState[stages.Count];

            Room current = firstRoom;
            for (int i = 0; i < stages.Count; i++)
            {
                PlaceBarrier(stages[i].position.x);
                StartCoroutine(Download(i));

                while (!IsCleared(current)) yield return null;
                Show($"{current.title} 클리어!");
                StageCleared?.Invoke(current);

                Room next = null;
                while (next == null)
                {
                    // 다운로드가 끝날 때까지 대기, 실패하면 Enter로 다시 시도
                    while (states[i] == DownloadState.Running)
                    {
                        Show("다음 스테이지를 받는 중...", false);
                        yield return null;
                    }

                    if (states[i] == DownloadState.Ready)
                    {
                        var handle = stages[i].prefab.InstantiateAsync(stages[i].position, Quaternion.identity, firstRoom.transform.parent);
                        yield return handle;
                        if (handle.Status == AsyncOperationStatus.Succeeded)
                            next = handle.Result.GetComponent<Room>();
                        if (next != null) break;

                        if (handle.Status == AsyncOperationStatus.Succeeded) Addressables.ReleaseInstance(handle);
                        else if (handle.IsValid()) Addressables.Release(handle);
                        states[i] = DownloadState.Failed;
                    }

                    Show("스테이지를 받지 못했습니다. Enter를 누르면 다시 시도합니다.", false);
                    if (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame)
                        StartCoroutine(Download(i));
                    yield return null;
                }

                // 새 방의 충돌체를 반영하고 2D 투영 충돌을 다시 만든 뒤 길을 연다
                Physics.SyncTransforms();
                if (ProjectionColliderBuilder.Instance != null) ProjectionColliderBuilder.Instance.Rebuild();
                if (barrier != null) Destroy(barrier);

                Show($"{next.title} 열림!");
                current = next;
            }

            while (!IsCleared(current)) yield return null;
            StageCleared?.Invoke(current);
            Show("모든 스테이지 클리어!");
        }

        /// <summary>플레이어가 이 방의 끝부분(+X 쪽) 바닥에 서 있는지.</summary>
        bool IsCleared(Room room)
        {
            if (room == null || !player.IsGrounded) return false;
            Vector3 p = player.transform.position;
            return room.Contains(p + Vector3.up * 0.9f) && p.x >= room.WorldBounds.max.x - clearDistance;
        }

        IEnumerator Download(int i)
        {
            states[i] = DownloadState.Running;

            if (stages[i].prefab == null || !stages[i].prefab.RuntimeKeyIsValid())
            {
                Debug.LogError($"[Switch_D] {i + 2}번째 스테이지의 프리팹이 비어 있습니다.", this);
                states[i] = DownloadState.Failed;
                yield break;
            }

            var handle = Addressables.DownloadDependenciesAsync(stages[i].prefab.RuntimeKey);
            yield return handle;
            bool ok = handle.Status == AsyncOperationStatus.Succeeded;
            Addressables.Release(handle);

            states[i] = ok ? DownloadState.Ready : DownloadState.Failed;
            Debug.Log($"[Switch_D] '{stages[i].title}' 다운로드 {(ok ? "완료" : "실패")}", this);
        }

        /// <summary>x 위치에 3D·2D 시점 모두를 막는 보이지 않는 벽을 세운다.</summary>
        void PlaceBarrier(float x)
        {
            barrier = new GameObject("[StageBarrier]");
            barrier.transform.position = new Vector3(x + 0.25f, 10f, 0f);
            AddWall(GameLayers.World3D);
            AddWall(GameLayers.World2D);
        }

        void AddWall(int layer)
        {
            if (layer < 0) return;
            var wall = new GameObject("Wall") { layer = layer };
            wall.transform.SetParent(barrier.transform, false);
            wall.AddComponent<BoxCollider>().size = new Vector3(0.5f, 60f, 100f);
        }

        void Show(string text, bool log = true)
        {
            message = text;
            messageUntil = Time.unscaledTime + 3f;
            if (log) Debug.Log("[Switch_D] " + text, this);
        }

        void OnGUI()
        {
            if (string.IsNullOrEmpty(message) || Time.unscaledTime > messageUntil) return;
            if (style == null) style = new GUIStyle(GUI.skin.box) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
            float w = Mathf.Min(760f, Screen.width - 24f);
            GUI.Label(new Rect((Screen.width - w) * 0.5f, 120f, w, 48f), message, style);
        }
    }
}
