using UnityEngine;

namespace SwitchD.World
{
    /// <summary>
    /// 2D용 투영 프록시 충돌체에 붙는 정보 (TechDesign 3.2).
    /// 원본 오브젝트와, 원본의 실제 깊이 범위를 기억한다 (T17 깊이 스냅에서 사용).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class ProjectionProxy : MonoBehaviour
    {
        public DimensionObject Source { get; private set; }

        /// <summary>원본의 깊이 범위 (ProjectionAxis.Depth 기준).</summary>
        public float MinDepth { get; private set; }
        public float MaxDepth { get; private set; }

        public BoxCollider Box { get; private set; }

        public void Init(DimensionObject source, float minDepth, float maxDepth)
        {
            Source = source;
            MinDepth = minDepth;
            MaxDepth = maxDepth;
            Box = GetComponent<BoxCollider>();
        }

        /// <summary>깊이 값이 원본의 깊이 범위 안인지.</summary>
        public bool ContainsDepth(float depth, float margin = 0f) =>
            depth >= MinDepth - margin && depth <= MaxDepth + margin;

        void OnDrawGizmosSelected()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) return;
            Gizmos.color = new Color(0f, 1f, 1f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(box.center, box.size);
        }
    }
}
