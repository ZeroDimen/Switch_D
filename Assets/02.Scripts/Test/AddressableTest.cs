using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.InputSystem;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace SwitchD
{
    public class AddressableTest : MonoBehaviour
    {
        [SerializeField] string address = "TestCube";
        AsyncOperationHandle<GameObject> handle;

        void Update()
        {
            if (Keyboard.current == null) return;

            // 1번 키: 불러와서 생성
            if (Keyboard.current.digit1Key.wasPressedThisFrame && !handle.IsValid())
            {
                handle = Addressables.InstantiateAsync(address, Vector3.zero, Quaternion.identity);
                handle.Completed += op => Debug.Log($"로드 결과: {op.Status}");
            }

            // 2번 키: 제거하고 메모리 해제
            if (Keyboard.current.digit2Key.wasPressedThisFrame && handle.IsValid() && handle.IsDone)
            {
                Addressables.ReleaseInstance(handle);
                handle = default;
            }
        }
    }
}