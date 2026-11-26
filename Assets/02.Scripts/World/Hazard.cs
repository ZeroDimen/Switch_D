using System;
using SwitchD.Core;
using SwitchD.Player;
using UnityEngine;

namespace SwitchD.World
{
    /// <summary>
    /// 위험 요소 (H1 가시 덤불, H2 그림자 순찰자 등). 닿으면 현재 방 처음으로.
    /// 기본값은 "2D에서만 위험" — 판타지 세계의 위험이다. 3D에서는 화단·비둘기처럼 무해한 물건.
    ///
    /// 2D 판정은 깊이를 무시한다 (페즈식): 어느 깊이에 있든 화면에서 겹쳐 보이면 닿은 것.
    /// → 2D에서는 깊이 전체의 위험이 한 줄에 모이므로, 2D가 지름길이지만 위험한 세계가 된다.
    /// </summary>
    public class Hazard : MonoBehaviour
    {
        [Header("어느 시점에서 위험한가")]
        public bool activeIn2D = true;
        public bool activeIn3D = false;

        [Header("판정 영역 (로컬)")]
        public Vector3 center = new Vector3(0f, 0.5f, 0f);
        public Vector3 size = Vector3.one;
        [Tooltip("판정을 가장자리에서 이만큼 줄인다 (살짝 스친 것은 봐줌)")]
        public float forgiveness = 0.1f;

        /// <summary>플레이어가 위험에 닿았을 때 (피드백용).</summary>
        public static event Action<Hazard> PlayerHit;

        PlayerController player;
        CharacterController controller;
        ViewModeManager modes;

        public Bounds WorldBounds => new Bounds(transform.TransformPoint(center), size);

        void Start()
        {
            player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            if (player != null) controller = player.GetComponent<CharacterController>();
            modes = ViewModeManager.Instance;
        }

        void Update()
        {
            if (player == null || controller == null || modes == null) return;
            bool is2D = modes.Is2D;
            if (is2D ? !activeIn2D : !activeIn3D) return;

            if (Touches(is2D, modes.Axis))
            {
                PlayerHit?.Invoke(this);
                player.Respawn();
            }
        }

        bool Touches(bool is2D, ProjectionAxis axis)
        {
            var b = WorldBounds;
            b.Expand(-forgiveness * 2f);

            Vector3 feet = player.transform.position + controller.center - Vector3.up * (controller.height * 0.5f);
            float r = controller.radius;
            if (feet.y + controller.height < b.min.y || feet.y > b.max.y) return false;

            if (is2D)
                return Overlaps2D(feet, r, b, axis);

            return feet.x + r >= b.min.x && feet.x - r <= b.max.x
                && feet.z + r >= b.min.z && feet.z - r <= b.max.z;
        }

        /// <summary>2D 화면 좌표(가로)로만 겹침 판정. 높이는 호출 전에 확인.</summary>
        public static bool Overlaps2D(Vector3 feet, float radius, Bounds hazard, ProjectionAxis axis)
        {
            float hc = axis.Horizontal(hazard.center);
            float he = axis.HorizontalExtent(hazard.extents);
            return Mathf.Abs(axis.Horizontal(feet) - hc) <= he + radius;
        }

        void OnDrawGizmos()
        {
            var b = WorldBounds;
            Gizmos.color = new Color(1f, 0.1f, 0.1f, 0.6f);
            Gizmos.DrawWireCube(b.center, b.size);
        }
    }
}
