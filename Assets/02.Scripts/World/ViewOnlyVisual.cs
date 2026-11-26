using SwitchD.Core;
using UnityEngine;

namespace SwitchD.World
{
    /// <summary>
    /// 시점에 따라 외형을 켜고 끈다 (예: 3D의 화단은 2D에서 숨기고, 대신 2D용 가시 덤불 표시를 보여줌).
    /// 2D 카메라가 임시로 3D 모델도 그리는 동안 필요하다. 도트 스프라이트가 생기면 레이어로 대체 가능.
    /// </summary>
    public class ViewOnlyVisual : MonoBehaviour
    {
        public bool showIn3D = true;
        public bool showIn2D = true;

        Renderer[] renderers = new Renderer[0];
        ViewModeManager modes;

        void Start()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            modes = ViewModeManager.Instance;
            if (modes == null) return;
            modes.ViewModeChanged += Apply;
            Apply(modes.Current);
        }

        void OnDestroy()
        {
            if (modes != null) modes.ViewModeChanged -= Apply;
        }

        void Apply(ViewMode mode)
        {
            bool on = mode == ViewMode.ThreeD ? showIn3D : showIn2D;
            foreach (var r in renderers)
                if (r != null) r.enabled = on;
        }
    }
}
