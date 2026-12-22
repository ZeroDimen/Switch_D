using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.InputSystem;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace SwitchD
{
    public class DownloadTest : MonoBehaviour
    {
        [Tooltip("다운로드할 프리팹 (Addressable로 등록된 것)")]
        [SerializeField] AssetReferenceGameObject[] prefabs;

        [Tooltip("켜면 매번 처음부터 다시 다운로드")]
        [SerializeField] bool clearCacheOnStart = true;

        [Tooltip("첫 번째 프리팹이 생기는 위치")]
        [SerializeField] Vector3 spawnPosition = new Vector3(4f, 0.5f, 1f);

        [Tooltip("프리팹 사이 간격")]
        [SerializeField] float spacing = 1.2f;

        string message = "";

        IEnumerator Start()
        {
            if (clearCacheOnStart) Caching.ClearCache();

            // 0. 빈 칸 제외
            var validPrefabs = prefabs.Where(p => p != null && p.RuntimeKeyIsValid()).ToArray();
            if (validPrefabs.Length == 0)
            {
                Show("등록된 프리팹이 없습니다. 인스펙터의 Prefabs를 확인하세요.");
                yield break;
            }

            var keys = validPrefabs.Select(p => p.RuntimeKey).ToList();

            // 1. 받을 용량 확인
            Show("추가 데이터 확인 중...");
            var sizeHandle = Addressables.GetDownloadSizeAsync(keys);
            yield return sizeHandle;
            bool ok = sizeHandle.Status == AsyncOperationStatus.Succeeded;
            long size = ok ? sizeHandle.Result : 0;
            Addressables.Release(sizeHandle);
            if (!ok) { Show("확인 실패"); yield break; }

            // 2. 받을 것이 있으면 물어보고 다운로드
            if (size > 0)
            {
                Show($"추가 데이터 {size / 1024f:F1}KB가 있습니다. Enter를 누르면 받습니다.");
                yield return new WaitUntil(() =>
                    Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame);

                var download = Addressables.DownloadDependenciesAsync(keys, Addressables.MergeMode.Union);
                while (!download.IsDone)
                {
                    message = $"다운로드 중... {download.GetDownloadStatus().Percent:P0}";
                    yield return null;
                }
                ok = download.Status == AsyncOperationStatus.Succeeded;
                Addressables.Release(download);
                if (!ok) { Show("다운로드 실패"); yield break; }
            }

            // 3. 옆으로 나란히 생성
            Show($"준비 완료! ({validPrefabs.Length}개)");
            for (int i = 0; i < validPrefabs.Length; i++)
            {
                Vector3 pos = spawnPosition + Vector3.up * spacing * i;
                validPrefabs[i].InstantiateAsync(pos, Quaternion.identity);
            }
        }

        void Show(string text)
        {
            message = text;
            Debug.Log("[DownloadTest] " + text);
        }

        void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.box) { fontSize = 26 };
            GUI.Label(new Rect(12, 120, 900, 50), message, style);
        }
    }
}