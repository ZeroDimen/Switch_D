using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using SwitchD.World;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.InputSystem;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;

namespace SwitchD.UI
{
    /// <summary>
    /// 아직 다운로드하지 않은 Addressable 에셋 목록 창.
    ///  - I: 창 열기 / 닫기. 열 때마다 서버에 새 에셋이 있는지 확인한다 (AddressableUpdater)
    ///  - Enter: (창이 열려 있을 때) 목록의 파일을 모두 다운로드
    /// 서버에 연결하지 못하면 마지막으로 받은 카탈로그(에셋 목록)를 기준으로 표시한다.
    /// 게임이 시작될 때 자동으로 만들어지므로 씬에 붙일 필요가 없다.
    /// </summary>
    public class DownloadWindow : MonoBehaviour
    {
        struct MissingFile
        {
            public string Address;
            public long Bytes;
        }

        const int MaxLines = 12;
        const float UpdateTimeout = 20f;

        /// <summary>창이 열려 있는지 (열려 있으면 Enter는 이 창이 처리한다).</summary>
        public static bool IsOpen { get; private set; }

        /// <summary>에셋 목록을 새로 확인했거나 다운로드가 끝났을 때 (일부만 받고 실패한 경우도 포함).</summary>
        public static event System.Action ContentChanged;

        readonly List<MissingFile> missing = new List<MissingFile>();
        readonly HashSet<string> newAddresses = new HashSet<string>(); // 실행 중에 새로 발견한 에셋
        long totalBytes;
        string notice; // 목록 위에 표시할 안내
        bool busy;
        string text = "";
        GUIStyle style;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            IsOpen = false;
            var go = new GameObject("[DownloadWindow]");
            DontDestroyOnLoad(go);
            go.AddComponent<DownloadWindow>();
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.iKey.wasPressedThisFrame)
            {
                IsOpen = !IsOpen;
                if (IsOpen && !busy) StartCoroutine(UpdateAndCheck());
            }
            else if (IsOpen && !busy && missing.Count > 0 && keyboard.enterKey.wasPressedThisFrame)
            {
                StartCoroutine(DownloadAll());
            }
        }

        /// <summary>서버에서 새 에셋이 있는지 확인한 뒤, 받지 않은 파일 목록을 만든다.</summary>
        IEnumerator UpdateAndCheck()
        {
            busy = true;
            text = "서버에서 새 에셋이 있는지 확인하는 중...";
            yield return Addressables.InitializeAsync();

            var before = CollectAddresses();
            bool done = false, updated = false;
            GetUpdater().AddressableUpdate(ok => { updated = ok; done = true; });

            float deadline = Time.realtimeSinceStartup + UpdateTimeout;
            while (!done && Time.realtimeSinceStartup < deadline) yield return null;

            int found = 0;
            foreach (string address in CollectAddresses())
                if (!before.Contains(address) && newAddresses.Add(address)) found++;

            notice = !updated ? "서버에서 목록을 확인하지 못했습니다. 마지막으로 받은 목록입니다."
                : found > 0 ? $"새로운 에셋 {found}개를 발견했습니다!"
                : "새로 추가된 에셋이 없습니다.";

            ContentChanged?.Invoke();
            yield return Check();
        }

        static AddressableUpdater GetUpdater() =>
            AddressableUpdater.Instance != null
                ? AddressableUpdater.Instance
                : new GameObject("[AddressableUpdater]").AddComponent<AddressableUpdater>();

        /// <summary>카탈로그에 등록된 에셋 주소. 번들 파일 자체와 내부용 에셋(주소가 '_'로 시작)은 뺀다.</summary>
        static SortedSet<string> CollectAddresses()
        {
            var addresses = new SortedSet<string>(System.StringComparer.Ordinal);
            foreach (var locator in Addressables.ResourceLocators)
                foreach (var location in locator.AllLocations)
                    if (location.HasDependencies && location.ResourceType != typeof(IAssetBundleResource)
                        && !location.PrimaryKey.StartsWith("_", System.StringComparison.Ordinal))
                        addresses.Add(location.PrimaryKey);
            return addresses;
        }

        /// <summary>카탈로그의 모든 에셋 중 아직 받지 않은 것을 찾는다.</summary>
        IEnumerator Check()
        {
            busy = true;
            text = "파일을 확인하는 중...";
            missing.Clear();
            totalBytes = 0;

            foreach (string address in CollectAddresses())
            {
                var handle = Addressables.GetDownloadSizeAsync(address);
                yield return handle;
                if (handle.Status == AsyncOperationStatus.Succeeded && handle.Result > 0)
                    missing.Add(new MissingFile { Address = address, Bytes = handle.Result });
                Addressables.Release(handle);
            }

            if (missing.Count > 0)
            {
                // 여러 에셋이 같은 번들을 함께 쓸 수 있으므로 합계는 따로 계산한다
                var handle = Addressables.GetDownloadSizeAsync(Keys());
                yield return handle;
                if (handle.Status == AsyncOperationStatus.Succeeded) totalBytes = handle.Result;
                Addressables.Release(handle);
            }

            text = BuildList();
            Debug.Log("[Switch_D] " + text);
            busy = false;
        }

        IEnumerator DownloadAll()
        {
            busy = true;
            var handle = Addressables.DownloadDependenciesAsync(Keys(), Addressables.MergeMode.Union);
            while (!handle.IsDone)
            {
                text = $"다운로드 중... {handle.GetDownloadStatus().Percent:P0}";
                yield return null;
            }

            bool ok = handle.Status == AsyncOperationStatus.Succeeded;
            bool serverDown = !ok && StageStreamer.FindConnectionError(handle.OperationException) != null;
            Addressables.Release(handle);
            ContentChanged?.Invoke();

            // 일부만 받았을 수도 있으므로 목록을 다시 확인한다
            notice = ok ? null
                : serverDown ? "서버가 꺼져 있어 받지 못했습니다."
                : "다운로드하지 못했습니다. 콘솔을 확인하세요.";
            yield return Check();
        }

        List<string> Keys() => missing.Select(m => m.Address).ToList();

        string BuildList()
        {
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(notice)) sb.Append(notice).Append("\n\n");
            if (missing.Count == 0) return sb.Append("모든 파일을 받았습니다.\n\n[I] 닫기").ToString();

            sb.Append($"다운로드하지 않은 파일 {missing.Count}개 (합계 {Size(totalBytes)})\n\n");
            foreach (var m in missing.Take(MaxLines))
                sb.Append($"  {m.Address}   {Size(m.Bytes)}{(newAddresses.Contains(m.Address) ? "   [NEW]" : "")}\n");
            if (missing.Count > MaxLines) sb.Append($"  ... 외 {missing.Count - MaxLines}개\n");
            sb.Append("\n[Enter] 모두 다운로드    [I] 닫기");
            return sb.ToString();
        }

        static string Size(long bytes) =>
            bytes >= 1024 * 1024 ? $"{bytes / (1024f * 1024f):F1}MB" : $"{bytes / 1024f:F1}KB";

        void OnGUI()
        {
            if (!IsOpen) return;
            if (style == null)
                style = new GUIStyle(GUI.skin.window)
                {
                    fontSize = 18,
                    alignment = TextAnchor.UpperLeft,
                    padding = new RectOffset(24, 24, 20, 20),
                };

            Vector2 size = style.CalcSize(new GUIContent(text));
            size.x = Mathf.Max(size.x, 420f);
            GUI.depth = -10; // 다른 안내보다 앞에 표시
            GUI.Box(new Rect((Screen.width - size.x) * 0.5f, (Screen.height - size.y) * 0.5f, size.x, size.y), text, style);
        }
    }
}
