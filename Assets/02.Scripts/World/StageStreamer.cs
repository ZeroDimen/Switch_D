using System;
using System.Collections;
using System.Collections.Generic;
using SwitchD.Core;
using SwitchD.Player;
using SwitchD.UI;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.ResourceManagement;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.Exceptions;

namespace SwitchD.World
{
    /// <summary>
    /// 스테이지(방) 순차 불러오기.
    ///  - 첫 번째 방만 씬에 들어 있고, 나머지는 Addressable 프리팹
    ///  - 다음 방을 아직 다운로드하지 않았으면 지금 방 끝에 불투명한 벽을 세운다
    ///  - 방이 열릴 때, 다운로드가 끝날 때, 에셋 목록을 새로 받았을 때마다 다음 방을 받았는지 확인하고, 받았으면 벽을 없앤다
    ///  - 다음 방을 받은 상태에서 지금 방 끝에 도착하면 클리어 → 다음 방 생성
    ///  - 마지막 방 끝에는 벽이 계속 남는다
    /// 다운로드: Enter = 다음 방만, I 창(DownloadWindow) = 전부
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

        [Tooltip("씬에 들어 있는 첫 번째 방")]
        public Room firstRoom;
        [Tooltip("두 번째 방부터 순서대로")]
        public List<Stage> stages = new List<Stage>();

        [Tooltip("방 끝에서 이 거리 안에 서면 클리어 (m)")]
        public float clearDistance = 3f;
        [Tooltip("벽에 이 거리 안으로 다가가면 안내를 표시 (m)")]
        public float hintDistance = 6f;
        [Tooltip("켜면 Enter를 누르지 않아도 다음 방을 미리 다운로드")]
        public bool autoDownload = false;
        [Tooltip("불투명한 벽의 색")]
        public Color wallColor = new Color(0.80f, 0.35f, 0.32f);
        [Tooltip("테스트용: 켜면 시작할 때마다 받은 파일을 지우고 다시 다운로드")]
        public bool clearCacheOnStart = false;

        /// <summary>방을 클리어했을 때 (클리어한 방).</summary>
        public event Action<Room> StageCleared;

        const string NotPublished = "아직 공개되지 않은 스테이지입니다.";

        PlayerMotor player;
        int nextIndex = -1;    // 다음에 열릴 방 (stages 번호). -1이면 기다리는 방 없음
        bool nextReady;        // 다음 방을 다운로드했는지
        bool nextPublished;    // 다음 방이 에셋 목록(카탈로그)에 있는지. 없으면 받을 수 없음
        bool downloading;
        bool serverDown;
        GameObject barrier, wallVisual;
        Material wallMaterial;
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

            // Addressables가 준비된 뒤에 오류 처리기를 바꿔야 유지된다
            yield return Addressables.InitializeAsync();
            InstallErrorHandler();

            if (clearCacheOnStart) Caching.ClearCache();

            Room current = firstRoom;
            for (int i = 0; i < stages.Count; i++)
            {
                PlaceBarrier(stages[i].position.x);
                nextReady = false;
                nextPublished = true;
                serverDown = false;
                nextIndex = i;
                yield return CheckNextStage();
                if (autoDownload && !nextReady && nextPublished) StartCoroutine(Download(i));

                bool cleared = false;
                Room next = null;
                while (next == null)
                {
                    if (!cleared && IsCleared(current))
                    {
                        cleared = true;
                        Show($"{current.title} 클리어!");
                        StageCleared?.Invoke(current);
                    }

                    if (cleared && nextReady)
                    {
                        var handle = stages[i].prefab.InstantiateAsync(stages[i].position, Quaternion.identity, firstRoom.transform.parent);
                        yield return handle;
                        if (handle.Status == AsyncOperationStatus.Succeeded)
                            next = handle.Result.GetComponent<Room>();
                        if (next != null) break;

                        // 생성 실패 → 받지 않은 것으로 보고 벽을 다시 세운다
                        Debug.LogError($"[Switch_D] '{stages[i].title}'을(를) 생성하지 못했습니다.", this);
                        if (handle.Status == AsyncOperationStatus.Succeeded) Addressables.ReleaseInstance(handle);
                        else if (handle.IsValid()) Addressables.Release(handle);
                        SetNextReady(false);
                        yield return new WaitForSecondsRealtime(1f);
                    }
                    else if (!nextReady && IsNearEnd(current))
                    {
                        Show(!nextPublished ? NotPublished
                            : downloading ? "다음 스테이지를 받는 중..."
                            : serverDown ? "서버가 꺼져 있습니다. 서버를 켠 뒤 Enter를 누르세요."
                            : "다음 스테이지가 없습니다.  [Enter] 다운로드   [I] 목록 보기", false);
                    }
                    yield return null;
                }
                nextIndex = -1;

                // 새 방의 충돌체를 반영하고 2D 투영 충돌을 다시 만든 뒤 길을 연다
                Physics.SyncTransforms();
                if (ProjectionColliderBuilder.Instance != null) ProjectionColliderBuilder.Instance.Rebuild();
                if (barrier != null) Destroy(barrier);

                Show($"{next.title} 열림!");
                current = next;
            }

            // 마지막 방: 뒤에 이어질 방이 없으므로 벽을 계속 세워 둔다
            PlaceBarrier(current.WorldBounds.max.x);
            wallVisual.SetActive(true);

            while (!IsCleared(current)) yield return null;
            StageCleared?.Invoke(current);
            Show("모든 스테이지 클리어!");
        }

        void Update()
        {
            // I 창이 열려 있으면 Enter는 그 창이 처리한다
            if (nextIndex < 0 || nextReady || downloading || DownloadWindow.IsOpen) return;
            if (Keyboard.current == null || !Keyboard.current.enterKey.wasPressedThisFrame) return;

            if (nextPublished) StartCoroutine(Download(nextIndex));
            else Show(NotPublished, false);
        }

        // ------------------------------------------------------------------
        // 다음 방을 받았는지 확인
        // ------------------------------------------------------------------

        void OnEnable() => DownloadWindow.ContentChanged += OnContentChanged;
        void OnDisable() => DownloadWindow.ContentChanged -= OnContentChanged;

        /// <summary>I 창에서 목록을 새로 확인했거나 다운로드가 끝나면 다음 방의 상태를 한 번 확인한다.</summary>
        void OnContentChanged()
        {
            if (nextIndex >= 0) StartCoroutine(CheckNextStage());
        }

        /// <summary>내 PC에 저장된 파일만 확인하므로 서버가 꺼져 있어도 된다. 남은 용량이 0이면 받은 것.</summary>
        IEnumerator CheckNextStage()
        {
            int index = nextIndex;
            if (index < 0 || !HasPrefab(index)) { SetNextReady(false); yield break; }

            // 목록에 없는 방의 용량을 물으면 InvalidKeyException이 나므로 먼저 확인한다
            bool wasPublished = nextPublished;
            nextPublished = IsPublished(index);
            if (!nextPublished)
            {
                if (wasPublished) Debug.Log($"[Switch_D] '{stages[index].title}': {NotPublished}", this);
                SetNextReady(false);
                yield break;
            }

            var handle = Addressables.GetDownloadSizeAsync(stages[index].prefab.RuntimeKey);
            yield return handle;
            bool ready = handle.Status == AsyncOperationStatus.Succeeded && handle.Result == 0;
            Addressables.Release(handle);

            if (index == nextIndex) SetNextReady(ready);
        }

        void SetNextReady(bool ready)
        {
            bool wallWasUp = wallVisual != null && wallVisual.activeSelf;
            nextReady = ready;
            if (wallVisual != null) wallVisual.SetActive(!ready);
            if (ready && wallWasUp) Show($"'{stages[nextIndex].title}' 준비 완료! 벽이 사라졌습니다.");
        }

        /// <summary>이 방이 게임이 가진 에셋 목록(카탈로그)에 등록되어 있는지.</summary>
        bool IsPublished(int i)
        {
            foreach (var locator in Addressables.ResourceLocators)
                if (locator.Locate(stages[i].prefab.RuntimeKey, typeof(GameObject), out _)) return true;
            return false;
        }

        bool HasPrefab(int i) => stages[i].prefab != null && stages[i].prefab.RuntimeKeyIsValid();

        bool IsNearEnd(Room room) =>
            room != null && player.transform.position.x >= room.WorldBounds.max.x - hintDistance;

        /// <summary>플레이어가 이 방의 끝부분(+X 쪽) 바닥에 서 있는지.</summary>
        bool IsCleared(Room room)
        {
            if (room == null || !player.IsGrounded) return false;
            Vector3 p = player.transform.position;
            return room.Contains(p + Vector3.up * 0.9f) && p.x >= room.WorldBounds.max.x - clearDistance;
        }

        IEnumerator Download(int i)
        {
            if (!HasPrefab(i))
            {
                Debug.LogError($"[Switch_D] {i + 2}번째 스테이지의 프리팹이 비어 있습니다.", this);
                yield break;
            }

            downloading = true;
            var handle = Addressables.DownloadDependenciesAsync(stages[i].prefab.RuntimeKey);
            yield return handle;
            bool ok = handle.Status == AsyncOperationStatus.Succeeded;
            serverDown = !ok && FindConnectionError(handle.OperationException) != null;
            Addressables.Release(handle);
            downloading = false;

            Debug.Log($"[Switch_D] '{stages[i].title}' 다운로드 {(ok ? "완료" : "실패")}", this);
            if (ok && i == nextIndex) yield return CheckNextStage();
        }

        // ------------------------------------------------------------------
        // 서버 연결 오류 처리
        //  연결 실패 하나가 Addressables 내부 단계마다 반복해서 찍히므로, 알아보기 쉬운 로그 한 줄로 바꾼다.
        //  그 밖의 오류는 원래대로 출력한다.
        // ------------------------------------------------------------------
        static Action<AsyncOperationHandle, Exception> defaultErrorHandler;

        static void InstallErrorHandler()
        {
            if (ResourceManager.ExceptionHandler == OnAddressablesError) return;
            defaultErrorHandler = ResourceManager.ExceptionHandler;
            ResourceManager.ExceptionHandler = OnAddressablesError;
        }

        void OnDestroy()
        {
            if (ResourceManager.ExceptionHandler == OnAddressablesError)
                ResourceManager.ExceptionHandler = defaultErrorHandler;
            if (wallMaterial != null) Destroy(wallMaterial);
        }

        static void OnAddressablesError(AsyncOperationHandle op, Exception ex)
        {
            var connectionError = FindConnectionError(ex);
            if (!IsConnectionError(ex))
            {
                defaultErrorHandler?.Invoke(op, ex);
                return;
            }

            // 처음 발생한 곳에서 한 번만 출력 (이후 단계는 같은 오류를 감싼 것)
            if (connectionError != null && ReferenceEquals(connectionError, ex))
                Debug.LogWarning($"[Switch_D] 서버에 연결할 수 없습니다. 인터넷 연결을 확인하세요.\n{connectionError.WebRequestResult.Url}");
        }

        /// <summary>
        /// 서버에 연결하지 못해서 생긴 오류인지. 카탈로그 확인 오류는 원래 오류를 문장으로만 전달하므로 문장도 확인한다.
        /// </summary>
        internal static bool IsConnectionError(Exception ex) =>
            FindConnectionError(ex) != null
            || (ex is OperationException && ex.Message.Contains(nameof(UnityWebRequest.Result.ConnectionError)));

        /// <summary>감싸진 오류를 따라가며 '서버에 연결하지 못함' 오류를 찾는다. 없으면 null.</summary>
        internal static RemoteProviderException FindConnectionError(Exception ex)
        {
            for (; ex != null; ex = ex.InnerException)
                if (ex is RemoteProviderException remote && remote.WebRequestResult != null
                    && remote.WebRequestResult.Result == UnityWebRequest.Result.ConnectionError)
                    return remote;
            return null;
        }

        // ------------------------------------------------------------------
        // 벽
        // ------------------------------------------------------------------

        /// <summary>
        /// x 위치에 3D·2D 시점 모두를 막는 벽을 세운다. 처음에는 보이지 않고,
        /// 다음 방을 받지 않았으면 wallVisual을 켜서 불투명하게 보여 준다.
        /// </summary>
        void PlaceBarrier(float x)
        {
            barrier = new GameObject("[StageBarrier]");
            barrier.transform.position = new Vector3(x + 0.25f, 5f, 0f);
            AddWall(GameLayers.World3D);
            AddWall(GameLayers.World2D);

            wallVisual = new GameObject("Visual");
            wallVisual.transform.SetParent(barrier.transform, false);
            wallVisual.SetActive(false);
            AddVisual(GameLayers.View3D);
            AddVisual(GameLayers.View2D);
        }

        void AddWall(int layer)
        {
            if (layer < 0) return;
            var wall = new GameObject("Wall") { layer = layer };
            wall.transform.SetParent(barrier.transform, false);
            wall.AddComponent<BoxCollider>().size = new Vector3(0.5f, 60f, 100f);
        }

        void AddVisual(int layer)
        {
            // 첫 번째 방 블록의 큐브 메시와 재질을 빌려 쓴다 (빌드에 반드시 들어 있음)
            var sample = firstRoom.GetComponentInChildren<MeshRenderer>(true);
            if (layer < 0 || sample == null) return;
            if (wallMaterial == null)
                wallMaterial = new Material(sample.sharedMaterial) { color = wallColor, mainTexture = null };

            var visual = new GameObject("Wall") { layer = layer };
            visual.transform.SetParent(wallVisual.transform, false);
            visual.transform.localScale = new Vector3(0.5f, 40f, 24f);
            visual.AddComponent<MeshFilter>().sharedMesh = sample.GetComponent<MeshFilter>().sharedMesh;
            var renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = wallMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
