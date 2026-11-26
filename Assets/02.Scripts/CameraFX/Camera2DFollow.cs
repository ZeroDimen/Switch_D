using SwitchD.Core;
using SwitchD.World;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SwitchD.CameraFX
{
    /// <summary>
    /// 2D 정사영 카메라 (T15). ProjectionAxis.Forward 방향을 바라보며 플레이어를 좌우·상하로 따라간다.
    /// 위치는 1/PPU 단위로 반올림해 도트가 흔들리지 않게 한다.
    /// 지금은 임시로 3D 모델(View3D)도 렌더링한다 → 도트 스프라이트(View2D)가 생기면 끈다.
    /// 2D 화면에는 그림자·후처리를 그리지 않는다 (아트 가이드 3.2: 평면 도트). SSAO는 2D 전용 렌더러에서 꺼져 있음.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class Camera2DFollow : MonoBehaviour
    {
        public Transform target;
        [Tooltip("대상 발밑 기준 화면 중심 오프셋 (세로)")]
        public float verticalOffset = 2f;
        [Tooltip("클수록 빨리 따라감. 0이면 즉시")]
        public float followSharpness = 10f;

        [Header("픽셀")]
        public int pixelsPerUnit = 16;
        [Tooltip("내부 해상도 세로 픽셀 (Orthographic Size = 세로 / PPU / 2)")]
        public int referenceHeight = 270;
        public bool pixelSnap = true;

        [Header("깊이 배치")]
        [Tooltip("스테이지 가장 앞쪽보다 이만큼 카메라 쪽에 둔다 (m)")]
        public float depthPadding = 20f;

        Camera cam;
        float horizontal, vertical;
        bool initialized;

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = referenceHeight / (float)pixelsPerUnit * 0.5f;

            // 2D: 그림자·후처리 없음
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.renderShadows = false;
                data.renderPostProcessing = false;
            }
        }

        void OnEnable()
        {
            SnapToTarget(); // 2D로 바뀌는 순간 멀리서 미끄러져 오지 않도록
        }

        public void SnapToTarget()
        {
            if (target == null) return;
            var axis = CurrentAxis;
            horizontal = axis.Horizontal(target.position);
            vertical = target.position.y + verticalOffset;
            initialized = true;
            Apply(axis);
        }

        void LateUpdate()
        {
            if (target == null) return;
            var axis = CurrentAxis;
            if (!initialized) SnapToTarget();

            float h = axis.Horizontal(target.position);
            float v = target.position.y + verticalOffset;
            float t = followSharpness <= 0f ? 1f : 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            horizontal = Mathf.Lerp(horizontal, h, t);
            vertical = Mathf.Lerp(vertical, v, t);
            Apply(axis);
        }

        void Apply(ProjectionAxis axis)
        {
            float h = horizontal, v = vertical;
            if (pixelSnap && pixelsPerUnit > 0)
            {
                h = Mathf.Round(h * pixelsPerUnit) / pixelsPerUnit;
                v = Mathf.Round(v * pixelsPerUnit) / pixelsPerUnit;
            }

            float frontDepth = ProjectionColliderBuilder.Instance != null
                ? ProjectionColliderBuilder.Instance.StageMinDepth
                : axis.Depth(target.position);
            float camDepth = frontDepth - depthPadding;

            Vector3 pos = axis.Right * h + ProjectionAxis.Up * v + axis.Forward * camDepth;
            transform.SetPositionAndRotation(pos, axis.Rotation);
        }

        static ProjectionAxis CurrentAxis =>
            ViewModeManager.Instance != null ? ViewModeManager.Instance.Axis : ProjectionAxis.Default;
    }
}
