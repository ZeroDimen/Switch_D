using System.Collections.Generic;
using SwitchD.Core;
using UnityEngine;

namespace SwitchD.World
{
    /// <summary>
    /// 페즈식 2D 충돌을 위한 투영 프록시 생성기 (T13, TechDesign 3.2).
    /// solidIn2D인 DimensionObject마다, 2D 화면 크기(가로·세로)는 원본과 같고
    /// 깊이만 스테이지 전체를 덮는 BoxCollider를 World2D 레이어에 만든다.
    /// → 2D 모드에서 플레이어(World2D와 충돌)는 깊이와 관계없이 화면에 겹쳐 보이는 모든 발판을 밟는다.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class ProjectionColliderBuilder : MonoBehaviour
    {
        public static ProjectionColliderBuilder Instance { get; private set; }

        [Tooltip("스테이지 깊이 범위 바깥으로 프록시를 더 늘리는 여유 (m)")]
        public float depthMargin = 10f;

        /// <summary>모든 원본을 감싸는 깊이 범위.</summary>
        public float StageMinDepth { get; private set; }
        public float StageMaxDepth { get; private set; }

        public IReadOnlyCollection<ProjectionProxy> Proxies => proxies.Values;

        readonly Dictionary<DimensionObject, ProjectionProxy> proxies = new Dictionary<DimensionObject, ProjectionProxy>();
        Transform proxyRoot;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // DimensionObject들이 OnEnable에서 등록된 뒤에 만들기 위해 Start에서 실행
        void Start()
        {
            Rebuild();
        }

        ProjectionAxis Axis => ViewModeManager.Instance != null ? ViewModeManager.Instance.Axis : ProjectionAxis.Default;

        /// <summary>모든 프록시를 지우고 다시 만든다 (추후 4방향 회전 시 축이 바뀔 때도 호출).</summary>
        public void Rebuild() => Rebuild(DimensionObject.All);

        /// <summary>지정한 원본들로 프록시를 다시 만든다 (테스트에서 직접 호출).</summary>
        public void Rebuild(IEnumerable<DimensionObject> sources)
        {
            var list = new List<DimensionObject>(sources);
            if (proxyRoot != null) DestroySafe(proxyRoot.gameObject);
            proxies.Clear();

            proxyRoot = new GameObject("[Projection2D_Proxies]").transform;
            proxyRoot.SetParent(transform, false);

            var axis = Axis;
            int world2D = GameLayers.World2D;
            if (world2D < 0)
            {
                Debug.LogError("[Switch_D] World2D 레이어가 없습니다. 'Switch_D > 프로젝트 초기 설정 실행'을 먼저 실행하세요.");
                return;
            }

            // 1) 스테이지 깊이 범위
            bool any = false;
            float min = float.PositiveInfinity, max = float.NegativeInfinity;
            foreach (var obj in list)
            {
                if (obj == null || !obj.solidIn2D || !obj.TryGetWorldBounds(out Bounds b)) continue;
                float center = axis.Depth(b.center);
                float ext = axis.DepthExtent(b.extents);
                min = Mathf.Min(min, center - ext);
                max = Mathf.Max(max, center + ext);
                any = true;
            }
            if (!any) { StageMinDepth = StageMaxDepth = 0f; return; }
            StageMinDepth = min;
            StageMaxDepth = max;

            // 2) 프록시 생성
            foreach (var obj in list)
            {
                if (obj == null || !obj.solidIn2D) continue;
                CreateProxy(obj, axis, world2D);
            }
        }

        /// <summary>원본이 움직였을 때 해당 프록시만 갱신 (T27 밀리는 상자 등).</summary>
        public void Refresh(DimensionObject obj)
        {
            if (obj == null) return;
            if (proxies.TryGetValue(obj, out var proxy) && proxy != null)
            {
                DestroySafe(proxy.gameObject);
                proxies.Remove(obj);
            }
            if (obj.solidIn2D) CreateProxy(obj, Axis, GameLayers.World2D);
        }

        static void DestroySafe(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        void CreateProxy(DimensionObject obj, ProjectionAxis axis, int layer)
        {
            if (!obj.TryGetWorldBounds(out Bounds b)) return;

            float depthCenter = axis.Depth(b.center);
            float depthExt = axis.DepthExtent(b.extents);
            float stageCenter = (StageMinDepth + StageMaxDepth) * 0.5f;
            float stageDepth = (StageMaxDepth - StageMinDepth) + depthMargin * 2f;

            var go = new GameObject($"Proxy_{obj.name}") { layer = layer };
            go.transform.SetParent(proxyRoot, false);
            go.transform.SetPositionAndRotation(axis.WithDepth(b.center, stageCenter), axis.Rotation);

            var box = go.AddComponent<BoxCollider>();
            // 프록시의 로컬 축: x = 2D 가로(Right), y = 위, z = 깊이(Forward)
            box.size = new Vector3(axis.HorizontalExtent(b.extents) * 2f, b.size.y, stageDepth);

            var proxy = go.AddComponent<ProjectionProxy>();
            proxy.Init(obj, depthCenter - depthExt, depthCenter + depthExt);
            proxies[obj] = proxy;
        }
    }
}
