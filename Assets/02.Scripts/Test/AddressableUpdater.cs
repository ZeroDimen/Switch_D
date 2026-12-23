using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using SwitchD.World;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace SwitchD
{
    public class AddressableUpdater : MonoBehaviour
    {
        public static AddressableUpdater Instance { get; private set; }

        private bool isInitialized = false;
        private bool isUpdating = false;

        public bool IsReady => isInitialized && !isUpdating;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        // 외부 스크립트에서 호출하는 업데이트 함수
        public void AddressableUpdate(Action<bool> onComplete = null)
        {
            if (isUpdating)
            {
                Debug.LogWarning("Addressables 업데이트가 이미 진행 중입니다.");
                onComplete?.Invoke(false); // 결과를 기다리는 쪽이 멈추지 않도록 알려 준다
                return;
            }

            StartCoroutine(UpdateCatalogCoroutine(onComplete));
        }

        private IEnumerator UpdateCatalogCoroutine(Action<bool> onComplete)
        {
            isUpdating = true;

            bool success = false;

            // 1. Addressables 초기화
            // 초기화 핸들은 끝나면 자동으로 해제되므로, 끝난 뒤에 Status를 읽거나 Release하면 예외가 난다.
            // 그래서 핸들 대신 에셋 목록(카탈로그)이 준비됐는지로 성공 여부를 확인한다.
            yield return Addressables.InitializeAsync();

            if (!Addressables.ResourceLocators.Any())
            {
                Debug.LogError("Addressables 초기화 실패");
                isUpdating = false;
                onComplete?.Invoke(false);
                yield break;
            }

            isInitialized = true;

            // 2. Catalog 업데이트 확인
            var checkHandle = Addressables.CheckForCatalogUpdates(false);

            yield return checkHandle;

            if (checkHandle.Status != AsyncOperationStatus.Succeeded)
            {
                if (StageStreamer.IsConnectionError(checkHandle.OperationException))
                    Debug.LogWarning("Catalog 확인 실패: 서버가 꺼져 있음");
                else
                    Debug.LogError("Catalog 확인 실패: " + checkHandle.OperationException);

                Addressables.Release(checkHandle);
                isUpdating = false;
                onComplete?.Invoke(false);
                yield break;
            }

            List<string> catalogs = checkHandle.Result;

            Addressables.Release(checkHandle);

            // 3. 업데이트할 Catalog가 있는지 확인
            if (catalogs != null && catalogs.Count > 0)
            {
                Debug.Log("새로운 Addressables 콘텐츠 발견");

                // 4. Catalog 업데이트
                var updateHandle = Addressables.UpdateCatalogs(catalogs, false);

                yield return updateHandle;

                if (updateHandle.Status == AsyncOperationStatus.Succeeded)
                {
                    Debug.Log("Catalog 업데이트 성공");
                    success = true;
                }
                else
                {
                    Debug.LogError("Catalog 업데이트 실패: " + updateHandle.OperationException);
                }

                Addressables.Release(updateHandle);
            }
            else
            {
                Debug.Log("최신 Addressables 콘텐츠입니다.");
                success = true;
            }

            isUpdating = false;

            Debug.Log("Addressables 업데이트 완료");

            onComplete?.Invoke(success);
        }

        // Addressable 에셋 로드
        public void LoadAsset<T>(string address, Action<T> onComplete)
            where T : UnityEngine.Object
        {
            if (!IsReady)
            {
                Debug.LogError("Addressables 업데이트가 완료되지 않았습니다.");
                onComplete?.Invoke(null);
                return;
            }

            var handle = Addressables.LoadAssetAsync<T>(address);

            handle.Completed += operation =>
            {
                if (operation.Status == AsyncOperationStatus.Succeeded)
                {
                    onComplete?.Invoke(operation.Result);
                }
                else
                {
                    Debug.LogError("에셋 로드 실패: " + address);
                    onComplete?.Invoke(null);
                }
            };
        }
    }
}
