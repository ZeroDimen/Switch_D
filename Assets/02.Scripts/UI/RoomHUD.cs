using SwitchD.World;
using UnityEngine;

namespace SwitchD.UI
{
    /// <summary>
    /// 그레이박스용 임시 방 안내 (화면 왼쪽 아래): 방 이름 + 힌트.
    /// M4에서 정식 HUD로 교체.
    /// </summary>
    public class RoomHUD : MonoBehaviour
    {
        public bool showHint = true;

        GUIStyle titleStyle, hintStyle;

        void OnGUI()
        {
            var rm = RoomManager.Instance;
            if (rm == null || rm.Current == null) return;

            titleStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
            hintStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };

            var room = rm.Current;
            float w = Mathf.Min(720f, Screen.width - 24f);
            float y = Screen.height - 110f;

            Shadowed(new Rect(14, y, w, 30), room.title, titleStyle);
            string body = (showHint && !string.IsNullOrEmpty(room.hint) ? room.hint + "\n" : "") + "[Backspace 길게] 이 방 처음부터";
            Shadowed(new Rect(14, y + 32, w, 70), body, hintStyle);
        }

        static void Shadowed(Rect r, string text, GUIStyle style)
        {
            var prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.75f);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, style);
            GUI.color = prev;
            GUI.Label(r, text, style);
        }
    }
}
