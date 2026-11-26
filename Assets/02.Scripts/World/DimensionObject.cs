using System.Collections.Generic;
using SwitchD.Core;
using UnityEngine;

namespace SwitchD.World
{
    /// <summary>
    /// 레벨 오브젝트의 시점별 속성 (TechDesign 9.1, GDD 5장).
    /// 지금은 충돌 플래그만 사용한다. 외형 분리(model3D/sprite2D)는 레이어와 카메라가 담당.
    /// 2D 충돌체(투영 프록시)는 ProjectionColliderBuilder가 이 컴포넌트를 기준으로 만든다.
    /// </summary>
    [DisallowMultipleComponent]
    public class DimensionObject : MonoBehaviour
    {
        [Header("충돌")]
        [Tooltip("3D 시점에서 밟거나 부딪히는지")]
        public bool solidIn3D = true;
        [Tooltip("2D 시점에서 밟거나 부딪히는지 (투영 프록시 생성)")]
        public bool solidIn2D = true;

        [Header("표시 (임시)")]
        [Tooltip("2D 카메라가 임시로 3D 모델을 그리는 동안, 2D 시점에서 이 오브젝트의 3D 모델을 보이게 할지.\n" +
                 "3D 전용 오브젝트(유리문 등)는 끈다. 도트 스프라이트가 생기면 레이어로 대체된다.")]
        public bool visibleIn2D = true;

        [Header("참조")]
        [Tooltip("크기 기준이 되는 박스 충돌체. solidIn3D가 꺼져 있어도 크기 계산에는 사용")]
        public BoxCollider collider3D;
        public GameObject model3D;
        public GameObject sprite2D;

        static readonly List<DimensionObject> all = new List<DimensionObject>();

        /// <summary>현재 활성화된 모든 DimensionObject.</summary>
        public static IReadOnlyList<DimensionObject> All => all;

        void Reset()
        {
            collider3D = GetComponent<BoxCollider>();
            var model = transform.Find("Model3D");
            if (model != null) model3D = model.gameObject;
        }

        void Awake()
        {
            if (collider3D == null) collider3D = GetComponent<BoxCollider>();
            if (collider3D != null) collider3D.enabled = solidIn3D;
        }

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        ViewModeManager modes;
        Renderer[] modelRenderers;

        void Start()
        {
            if (visibleIn2D) return; // 항상 보이는 오브젝트는 신경 쓸 필요 없음
            modes = ViewModeManager.Instance;
            if (modes == null || model3D == null) return;
            modelRenderers = model3D.GetComponentsInChildren<Renderer>();
            modes.ViewModeChanged += ApplyVisibility;
            ApplyVisibility(modes.Current);
        }

        void OnDestroy()
        {
            if (modes != null) modes.ViewModeChanged -= ApplyVisibility;
        }

        void ApplyVisibility(ViewMode mode)
        {
            bool visible = mode == ViewMode.ThreeD || visibleIn2D;
            foreach (var r in modelRenderers)
                if (r != null) r.enabled = visible;
        }

        /// <summary>
        /// collider3D 기준 월드 AABB. 충돌체가 꺼져 있어도 계산된다.
        /// </summary>
        public bool TryGetWorldBounds(out Bounds bounds)
        {
            bounds = default;
            if (collider3D == null) return false;

            Transform t = collider3D.transform;
            Vector3 c = collider3D.center;
            Vector3 e = collider3D.size * 0.5f;

            bool first = true;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = c + new Vector3(
                    (i & 1) == 0 ? -e.x : e.x,
                    (i & 2) == 0 ? -e.y : e.y,
                    (i & 4) == 0 ? -e.z : e.z);
                Vector3 world = t.TransformPoint(corner);
                if (first) { bounds = new Bounds(world, Vector3.zero); first = false; }
                else bounds.Encapsulate(world);
            }
            return true;
        }
    }
}
