using SwitchD.Core;
using SwitchD.Player;
using UnityEngine;

namespace SwitchD.World
{
    /// <summary>
    /// 전환 금지 구역 (P6, GDD 4.3). 플레이어 몸통이 이 영역 안에 있으면 시점 전환이 거부된다.
    /// 영역은 깊이 방향 전체를 덮도록 만드는 것을 권장 (2D에서 깊이가 바뀌어도 같은 판정이 되도록).
    /// 바닥 표시(보라색)는 별도 오브젝트로 둔다.
    /// </summary>
    public class NoSwitchZone : MonoBehaviour, IViewSwitchGuard
    {
        [Header("영역 (로컬)")]
        public Vector3 center = new Vector3(1.5f, 1.5f, 0f);
        public Vector3 size = new Vector3(3f, 3f, 16f);

        ViewModeManager modes;
        Transform player;

        public Bounds WorldBounds => new Bounds(transform.TransformPoint(center), size);

        void Start()
        {
            modes = ViewModeManager.Instance;
            if (modes != null) modes.RegisterGuard(this);
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (pc != null) player = pc.transform;
        }

        void OnDestroy()
        {
            if (modes != null) modes.UnregisterGuard(this);
        }

        public bool CanSwitchTo(ViewMode next, out string reason)
        {
            reason = null;
            if (player == null || !isActiveAndEnabled) return true;
            if (!WorldBounds.Contains(player.position + Vector3.up * 0.9f)) return true;
            reason = "전환 금지 구역입니다 (보라색 바닥)";
            return false;
        }

        void OnDrawGizmos()
        {
            var b = WorldBounds;
            Gizmos.color = new Color(0.7f, 0.3f, 1f, 0.5f);
            Gizmos.DrawWireCube(b.center, b.size);
        }
    }
}
