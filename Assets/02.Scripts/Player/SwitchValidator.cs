using System.Collections.Generic;
using SwitchD.Core;
using SwitchD.World;
using UnityEngine;

namespace SwitchD.Player
{
    /// <summary>
    /// 전환 검증 (T18, TechDesign 5장). ViewModeManager에 가드로 등록된다.
    ///  - 3D → 2D: 2D로 눌렀을 때 플레이어가 다른 물체의 투영(프록시)과 겹치면 실패
    ///  - 2D → 3D: 현재 깊이에서 3D 물체 안에 끼면, 가까운 깊이부터 빈 공간을 찾아 옮긴다.
    ///             (2D에서 서 있었다면 그 깊이에 3D 바닥도 있어야 함) 못 찾으면 실패
    /// 겹침 검사는 캡슐을 shrink만큼 줄여서 한다 (밟고 있는 바닥을 겹침으로 오인하지 않도록).
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(PlayerMotor))]
    public class SwitchValidator : MonoBehaviour, IViewSwitchGuard
    {
        [Tooltip("겹침 검사 시 캡슐 반경을 줄이는 값 (m)")]
        public float shrink = 0.05f;
        [Tooltip("2D→3D 빈 공간 탐색 간격 (m)")]
        public float searchStep = 0.5f;
        [Tooltip("2D→3D에서 '바닥이 있다'고 보는 발밑 거리 (m)")]
        public float groundCheckDistance = 0.15f;

        /// <summary>마지막 검사에서 걸린 원본 충돌체들 (디버그 F4 표시용).</summary>
        public IReadOnlyList<Collider> LastBlockers => blockers;

        CharacterController controller;
        PlayerMotor motor;
        ViewModeManager modes;
        readonly List<Collider> blockers = new List<Collider>();
        readonly Collider[] buffer = new Collider[16];
        Vector3? pendingPosition;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            motor = GetComponent<PlayerMotor>();
        }

        void Start()
        {
            modes = ViewModeManager.Instance;
            if (modes == null) return;
            modes.RegisterGuard(this);
            modes.ViewModeChanged += OnViewModeChanged;
            modes.SwitchRejected += OnSwitchRejected;
        }

        void OnDestroy()
        {
            if (modes == null) return;
            modes.UnregisterGuard(this);
            modes.ViewModeChanged -= OnViewModeChanged;
            modes.SwitchRejected -= OnSwitchRejected;
        }

        public bool CanSwitchTo(ViewMode next, out string reason)
        {
            reason = null;
            pendingPosition = null;
            blockers.Clear();

            var axis = modes != null ? modes.Axis : ProjectionAxis.Default;
            Vector3 pos = transform.position;

            if (next == ViewMode.TwoD)
            {
                int n = Overlap(pos, GameLayers.Solid2DMask);
                if (n == 0) return true;
                CollectBlockers(n);
                reason = $"2D로 바꾸면 '{BlockerName(0)}'와(과) 겹칩니다";
                return false;
            }

            // ---- 2D → 3D ----
            int hit = Overlap(pos, GameLayers.Solid3DMask);
            if (hit == 0) return true;
            CollectBlockers(hit);

            bool airborne = !motor.IsGrounded;
            float current = axis.Depth(pos);
            var builder = ProjectionColliderBuilder.Instance;
            float min = builder != null ? builder.StageMinDepth : current - 10f;
            float max = builder != null ? builder.StageMaxDepth : current + 10f;

            foreach (float depth in DepthSearch.Candidates(current, min, max, searchStep))
            {
                Vector3 candidate = axis.WithDepth(pos, depth);
                if (Overlap(candidate, GameLayers.Solid3DMask) > 0) continue;
                if (!airborne && !HasGround(candidate, controller.radius, groundCheckDistance, GameLayers.Solid3DMask)) continue;
                pendingPosition = candidate;
                return true;
            }

            reason = $"3D로 돌아갈 빈 공간이 없습니다 ('{BlockerName(0)}' 안)";
            return false;
        }

        void OnViewModeChanged(ViewMode mode)
        {
            if (mode == ViewMode.ThreeD && pendingPosition.HasValue)
                motor.MoveTo(pendingPosition.Value);
            pendingPosition = null;
        }

        void OnSwitchRejected(ViewMode next, string reason)
        {
            pendingPosition = null;
            Debug.Log($"[Switch_D] 전환 불가 → {next}: {reason}", this);
        }

        int Overlap(Vector3 rootPosition, LayerMask mask) =>
            OverlapCapsule(rootPosition, controller.center, controller.height, controller.radius, shrink, mask, buffer);

        void CollectBlockers(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var c = buffer[i];
                // 프록시라면 보기 쉬운 원본 충돌체로 바꿔 기록
                if (c.TryGetComponent(out ProjectionProxy proxy) && proxy.Source != null && proxy.Source.collider3D != null)
                    c = proxy.Source.collider3D;
                if (!blockers.Contains(c)) blockers.Add(c);
            }
        }

        string BlockerName(int i) => i < blockers.Count && blockers[i] != null ? blockers[i].name : "?";

        // ------------------------------------------------------------------
        // 정적 도우미 (테스트에서 직접 호출)
        // ------------------------------------------------------------------

        /// <summary>CharacterController와 같은 모양의 캡슐(반경만 shrink만큼 작게)로 겹침 검사.</summary>
        public static int OverlapCapsule(Vector3 rootPosition, Vector3 center, float height, float radius, float shrink,
            LayerMask mask, Collider[] results)
        {
            float r = Mathf.Max(0.01f, radius - shrink);
            float half = Mathf.Max(0f, height * 0.5f - radius);
            Vector3 c = rootPosition + center;
            Vector3 p1 = c + Vector3.up * half;
            Vector3 p2 = c - Vector3.up * half;
            return Physics.OverlapCapsuleNonAlloc(p1, p2, r, results, mask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>발밑(rootPosition 아래 distance 이내)에 바닥이 있는지.</summary>
        public static bool HasGround(Vector3 rootPosition, float radius, float distance, LayerMask mask)
        {
            Vector3 half = new Vector3(radius * 0.8f, distance * 0.5f, radius * 0.8f);
            Vector3 center = rootPosition - Vector3.up * (distance * 0.5f);
            return Physics.CheckBox(center, half, Quaternion.identity, mask, QueryTriggerInteraction.Ignore);
        }
    }

    /// <summary>깊이 탐색 순서 (물리 없이 테스트 가능하도록 분리).</summary>
    public static class DepthSearch
    {
        /// <summary>현재 깊이에서 가까운 순서로 +step, -step, +2step, -2step ... (범위 [min, max] 안만)</summary>
        public static IEnumerable<float> Candidates(float current, float min, float max, float step)
        {
            if (step <= 0f) yield break;
            int maxSteps = Mathf.CeilToInt(Mathf.Max(max - current, current - min) / step);
            for (int k = 1; k <= maxSteps; k++)
            {
                float plus = current + step * k;
                float minus = current - step * k;
                if (plus <= max) yield return plus;
                if (minus >= min) yield return minus;
            }
        }
    }
}
