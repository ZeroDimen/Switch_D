using System.Collections;
using System.Linq;
using SwitchD.World;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.InputSystem;

namespace SwitchD.UI
{
    /// <summary>
    /// 종료 키와 화면 안내 (화면 오른쪽 아래).
    ///  - P: 게임 종료
    ///  - O: 다운로드한 Addressable 파일을 모두 삭제하고 종료 → 다음 실행 때 다시 다운로드
    /// 게임이 시작될 때 자동으로 만들어지므로 씬에 붙일 필요가 없다.
    /// </summary>
    public class QuitControls : MonoBehaviour
    {
        const string Help = "[Enter]  다음 스테이지 다운로드\n[I]  없는 파일 확인·다운로드\n[P]  게임 종료\n[O]  다운로드 파일 삭제 후 종료";
        const float DeleteTimeout = 5f;

        bool busy;
        string status;
        GUIStyle style;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            var go = new GameObject("[QuitControls]");
            DontDestroyOnLoad(go);
            go.AddComponent<QuitControls>();
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.pKey.wasPressedThisFrame) Quit();
            else if (keyboard.oKey.wasPressedThisFrame && !busy) StartCoroutine(DeleteAndQuit());
        }

        IEnumerator DeleteAndQuit()
        {
            busy = true;
            status = "다운로드 파일을 삭제하는 중...";
            Time.timeScale = 0f; // 바닥이 사라져도 플레이어가 떨어지지 않게 멈춘다

            // 1) 새 다운로드·생성을 멈춘다
            var streamer = FindAnyObjectByType<StageStreamer>();
            if (streamer != null)
            {
                streamer.StopAllCoroutines();
                streamer.enabled = false;
            }

            // 2) 다운로드한 방을 내린다 (사용 중인 파일은 삭제되지 않음)
            foreach (var room in Room.All.ToArray())
                if (room != null) Addressables.ReleaseInstance(room.gameObject);
            yield return null;
            yield return null;

            // 3) 파일이 풀릴 때까지 잠깐 기다리며 삭제를 시도한다
            bool deleted = Caching.ClearCache();
            float deadline = Time.realtimeSinceStartup + DeleteTimeout;
            while (!deleted && Time.realtimeSinceStartup < deadline)
            {
                yield return new WaitForSecondsRealtime(0.2f);
                deleted = Caching.ClearCache();
            }

            if (deleted)
            {
                Debug.Log("[Switch_D] 다운로드 파일을 삭제하고 종료합니다.");
                Quit();
                yield break;
            }

            Debug.LogWarning("[Switch_D] 사용 중인 파일이 있어 삭제하지 못했습니다.");
            status = "삭제하지 못했습니다. [O] 다시 시도 / [P] 종료";
            busy = false; // 방을 이미 내렸으므로 게임은 멈춘 채로 두고 O / P 입력만 받는다
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OnGUI()
        {
            if (style == null)
                style = new GUIStyle(GUI.skin.box)
                {
                    fontSize = 16,
                    alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(12, 12, 8, 8),
                };

            string text = string.IsNullOrEmpty(status) ? Help : Help + "\n" + status;
            Vector2 size = style.CalcSize(new GUIContent(text));
            // 왼쪽 아래의 방 안내(RoomHUD)와 겹치지 않게 그 위쪽에 표시
            GUI.Label(new Rect(Screen.width - size.x - 12f, Screen.height - size.y - 118f, size.x, size.y), text, style);
        }
    }
}
