using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwitchD.Core
{
    /// <summary>
    /// 현재 시점(3D/2D)을 관리하고 전환 이벤트를 알린다 (T11).
    /// 지금은 즉시 전환 (연출은 M3의 TransitionDirector에서 추가).
    /// 다른 스크립트는 Start에서 Instance.Current를 읽어 초기 상태를 맞추고, ViewModeChanged를 구독한다.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class ViewModeManager : MonoBehaviour
    {
        public static ViewModeManager Instance { get; private set; }

        [Header("시점")]
        [SerializeField] ViewMode startMode = ViewMode.ThreeD;
        [Tooltip("이 스테이지의 2D 카메라 방향 (데모는 PositiveZ 고정)")]
        [SerializeField] ProjectionDirection projectionDirection = ProjectionDirection.PositiveZ;
        [Tooltip("전환 후 다시 전환할 수 있을 때까지의 시간 (s)")]
        [SerializeField] float cooldown = 0.2f;

        [Header("카메라")]
        public Camera camera3D;
        public Camera camera2D;

        public ViewMode Current { get; private set; }
        public bool Is2D => Current == ViewMode.TwoD;
        public ProjectionAxis Axis => ProjectionAxis.From(projectionDirection);

        /// <summary>전환이 끝난 직후 (새 시점).</summary>
        public event Action<ViewMode> ViewModeChanged;

        /// <summary>전환이 막혔을 때 (바꾸려던 시점, 이유).</summary>
        public event Action<ViewMode, string> SwitchRejected;

        readonly List<IViewSwitchGuard> guards = new List<IViewSwitchGuard>();
        float lastSwitchTime = float.NegativeInfinity;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[Switch_D] ViewModeManager가 두 개 있습니다. 하나만 남기세요.", this);
                return;
            }
            Instance = this;
            Current = startMode;
            ApplyCameras();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void RegisterGuard(IViewSwitchGuard guard)
        {
            if (guard != null && !guards.Contains(guard)) guards.Add(guard);
        }

        public void UnregisterGuard(IViewSwitchGuard guard) => guards.Remove(guard);

        /// <summary>시점을 토글한다. 쿨다운 중이거나 가드가 막으면 false.</summary>
        public bool TrySwitch()
        {
            if (Time.time - lastSwitchTime < cooldown) return false;

            ViewMode next = Current == ViewMode.ThreeD ? ViewMode.TwoD : ViewMode.ThreeD;
            foreach (var guard in guards)
            {
                if (!guard.CanSwitchTo(next, out string reason))
                {
                    SwitchRejected?.Invoke(next, reason);
                    return false;
                }
            }

            Current = next;
            lastSwitchTime = Time.time;
            ApplyCameras();
            ViewModeChanged?.Invoke(Current);
            return true;
        }

        /// <summary>가드·쿨다운 없이 시점을 강제로 지정 (방 리스폰 등). 같은 시점이면 아무것도 하지 않음.</summary>
        public void ForceMode(ViewMode mode)
        {
            if (Current == mode) return;
            Current = mode;
            lastSwitchTime = Time.time;
            ApplyCameras();
            ViewModeChanged?.Invoke(Current);
        }

        void ApplyCameras()
        {
            if (camera3D != null) camera3D.enabled = Current == ViewMode.ThreeD;
            if (camera2D != null) camera2D.enabled = Current == ViewMode.TwoD;
        }
    }
}
