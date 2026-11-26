using System;
using System.Collections.Generic;
using SwitchD.Core;
using SwitchD.World;
using UnityEngine;

namespace SwitchD.Player
{
    /// <summary>
    /// 깊이 스냅 "보이는 곳에 선다" (T17, TechDesign 4장).
    /// 2D 모드에서 바닥에 서 있는 동안, 발밑의 투영 프록시들을 보고
    ///  - 현재 깊이가 그중 하나의 원본 깊이 범위 안이면 → 그대로 유지
    ///  - 아니면 → 카메라에 가장 가까운(앞쪽) 발판의 깊이로 조용히 이동
    /// 착지 순간뿐 아니라, 2D에서 이어져 보이는 다른 깊이의 발판으로 걸어갈 때도 동작한다.
    /// 공중에서는 깊이를 바꾸지 않는다.
    /// </summary>
    [DefaultExecutionOrder(10)] // PlayerController(이동) 이후
    [RequireComponent(typeof(PlayerMotor), typeof(CharacterController))]
    public class DepthSnapper : MonoBehaviour
    {
        [Tooltip("발밑을 검사하는 두께 (m)")]
        public float probeThickness = 0.1f;
        [Tooltip("발밑 검사 폭을 캡슐 반경보다 줄이는 값 (옆 벽을 바닥으로 오인하지 않도록)")]
        public float probeInset = 0.05f;

        /// <summary>마지막으로 깊이를 옮긴 대상 발판 (디버그 F2).</summary>
        public ProjectionProxy LastSnapTarget { get; private set; }

        /// <summary>(대상 발판, 이전 깊이, 새 깊이)</summary>
        public event Action<ProjectionProxy, float, float> DepthSnapped;

        PlayerMotor motor;
        CharacterController controller;
        readonly Collider[] hits = new Collider[16];
        readonly List<ProjectionProxy> supports = new List<ProjectionProxy>(8);

        void Awake()
        {
            motor = GetComponent<PlayerMotor>();
            controller = GetComponent<CharacterController>();
        }

        void LateUpdate()
        {
            var mgr = ViewModeManager.Instance;
            if (mgr == null || !mgr.Is2D || !motor.IsGrounded) return;
            SnapNow(mgr.Axis);
        }

        /// <summary>지금 발밑 기준으로 깊이를 맞춘다. 옮겼으면 true.</summary>
        public bool SnapNow(ProjectionAxis axis)
        {
            CollectSupports(axis, supports);
            if (supports.Count == 0) return false;

            float current = axis.Depth(transform.position);
            if (!DepthSnapRules.TryChooseDepth(current, supports, controller.radius, out float target, out int index))
                return false;

            var proxy = supports[index];
            motor.MoveTo(axis.WithDepth(transform.position, target));
            LastSnapTarget = proxy;
            DepthSnapped?.Invoke(proxy, current, target);
            return true;
        }

        void CollectSupports(ProjectionAxis axis, List<ProjectionProxy> result)
        {
            result.Clear();
            Vector3 feet = transform.position + controller.center - Vector3.up * (controller.height * 0.5f);
            Vector3 center = feet - Vector3.up * (probeThickness * 0.5f - 0.01f);
            // 박스 로컬 축: x = 2D 가로, y = 위, z = 깊이 (프록시는 깊이 방향으로 스테이지 전체를 덮으므로 깊이 두께는 얇아도 됨)
            Vector3 half = new Vector3(Mathf.Max(0.01f, controller.radius - probeInset), probeThickness * 0.5f, 0.05f);

            int n = Physics.OverlapBoxNonAlloc(center, half, hits, axis.Rotation, GameLayers.Solid2DMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].TryGetComponent(out ProjectionProxy proxy)) result.Add(proxy);
            }
        }
    }

    /// <summary>깊이 스냅 선택 규칙 (물리 없이 테스트 가능하도록 분리).</summary>
    public static class DepthSnapRules
    {
        /// <summary>
        /// 발밑 발판들 중 서야 할 깊이를 고른다.
        /// 현재 깊이가 어느 발판 범위 안이면 false(이동 불필요).
        /// 아니면 MinDepth가 가장 작은(카메라에 가장 가까운) 발판을 골라, 그 범위 안쪽으로 깊이를 정한다.
        /// </summary>
        /// <param name="radius">플레이어 반경. 발판 깊이가 충분하면 가장자리에서 반경만큼 안쪽으로 들인다.</param>
        public static bool TryChooseDepth(float currentDepth, IReadOnlyList<ProjectionProxy> supports, float radius,
            out float targetDepth, out int index)
        {
            targetDepth = currentDepth;
            index = -1;

            float bestFront = float.PositiveInfinity;
            for (int i = 0; i < supports.Count; i++)
            {
                var s = supports[i];
                if (s == null) continue;
                if (s.ContainsDepth(currentDepth, 0.001f)) { index = -1; return false; }
                if (s.MinDepth < bestFront) { bestFront = s.MinDepth; index = i; }
            }
            if (index < 0) return false;

            targetDepth = ClampInto(currentDepth, supports[index].MinDepth, supports[index].MaxDepth, radius);
            return true;
        }

        /// <summary>깊이를 [min, max] 안으로, 가능하면 가장자리에서 radius만큼 안쪽으로.</summary>
        public static float ClampInto(float depth, float min, float max, float radius)
        {
            if (max - min <= radius * 2f) return (min + max) * 0.5f; // 좁은 발판은 가운데
            return Mathf.Clamp(depth, min + radius, max - radius);
        }
    }
}
