using System.Collections.Generic;
using SwitchD.Core;
using UnityEngine;

namespace SwitchD.World
{
    /// <summary>
    /// 2D에서만 오를 수 있는 덩굴 (W2). 3D에서는 벽의 그림(낙서)일 뿐이다.
    /// 판정은 깊이를 무시하고 2D 화면 좌표(가로·높이)로만 한다 → 플레이어가 어느 깊이에 있든
    /// 화면에서 덩굴과 겹쳐 보이면 오를 수 있다 (페즈식 규칙과 같음).
    /// </summary>
    public class Climbable2D : MonoBehaviour
    {
        [Header("오를 수 있는 영역 (로컬)")]
        public Vector3 center = new Vector3(0f, 3f, 0f);
        public Vector3 size = new Vector3(0.7f, 6f, 2f);

        static readonly List<Climbable2D> all = new List<Climbable2D>();

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        public Bounds WorldBounds => new Bounds(transform.TransformPoint(center), size);

        /// <summary>발 위치가 2D 화면상 덩굴 영역 안인지.</summary>
        public bool ContainsProjected(Vector3 feet, float radius, ProjectionAxis axis)
        {
            var b = WorldBounds;
            float hCenter = axis.Horizontal(b.center);
            float hExt = axis.HorizontalExtent(b.extents);
            float h = axis.Horizontal(feet);
            return h >= hCenter - hExt - radius * 0.5f
                && h <= hCenter + hExt + radius * 0.5f
                && feet.y >= b.min.y - 0.1f
                && feet.y <= b.max.y;
        }

        public static Climbable2D FindAt(Vector3 feet, float radius, ProjectionAxis axis)
        {
            foreach (var c in all)
                if (c != null && c.ContainsProjected(feet, radius, axis)) return c;
            return null;
        }

        void OnDrawGizmos()
        {
            var b = WorldBounds;
            Gizmos.color = new Color(0.3f, 0.9f, 0.3f, 0.6f);
            Gizmos.DrawWireCube(b.center, b.size);
        }
    }
}
