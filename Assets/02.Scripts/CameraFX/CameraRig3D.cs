using SwitchD.Core;
using SwitchD.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SwitchD.CameraFX
{
    /// <summary>
    /// 3인칭 궤도 카메라. 마우스/오른쪽 스틱으로 회전, 벽에 가리면 앞으로 당겨진다.
    /// 커서: 플레이 시작 시 잠김, Esc로 해제, 게임 화면 클릭으로 다시 잠김.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraRig3D : MonoBehaviour
    {
        [Header("대상")]
        public Transform target;
        public PlayerInputReader input;
        [Tooltip("대상 발밑 기준으로 바라볼 지점")]
        public Vector3 targetOffset = new Vector3(0f, 1.4f, 0f);

        [Header("거리 / 각도")]
        public float distance = 7f;
        public float minDistance = 1.5f;
        [Tooltip("좌우 각도. 90이면 +X 방향을 바라봄")]
        public float yaw = 90f;
        [Tooltip("위아래 각도. 양수일수록 위에서 내려다봄")]
        public float pitch = 25f;
        public float minPitch = -20f;
        public float maxPitch = 70f;

        [Header("감도")]
        [Tooltip("마우스 1픽셀당 회전 각도")]
        public float mouseSensitivity = 0.15f;
        [Tooltip("게임패드 스틱 최대 회전 속도 (도/초)")]
        public float stickSensitivity = 180f;
        public bool invertY = false;

        [Header("추적 / 충돌")]
        [Tooltip("클수록 대상을 빨리 따라감")]
        public float followSharpness = 15f;
        public LayerMask collisionMask;
        public float collisionRadius = 0.25f;

        [Header("커서")]
        public bool lockCursor = true;

        Vector3 focus;

        void Reset()
        {
            collisionMask = GameLayers.Solid3DMask;
        }

        void Start()
        {
            if (target != null) focus = target.position + targetOffset;
            if (lockCursor) SetCursorLocked(true);
        }

        void Update()
        {
            if (!lockCursor) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                SetCursorLocked(false);
            else if (Cursor.lockState != CursorLockMode.Locked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                SetCursorLocked(true);
        }

        void LateUpdate()
        {
            if (target == null) return;

            // ---- 회전 입력 ----
            bool is2D = ViewModeManager.Instance != null && ViewModeManager.Instance.Is2D;
            if (input != null && !is2D) // 2D에서는 3D 카메라를 돌리지 않음 (돌아왔을 때 시점 유지)
            {
                bool pointer = input.LookIsPointer;
                bool canUsePointer = !lockCursor || Cursor.lockState == CursorLockMode.Locked;
                if (!pointer || canUsePointer)
                {
                    Vector2 look = input.LookDelta;
                    float scale = pointer ? mouseSensitivity : stickSensitivity * Time.deltaTime;
                    yaw += look.x * scale;
                    pitch += (invertY ? 1f : -1f) * look.y * scale;
                }
            }
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

            // ---- 추적 ----
            Vector3 desiredFocus = target.position + targetOffset;
            float t = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            focus = Vector3.Lerp(focus, desiredFocus, t);

            // ---- 배치 + 벽 충돌 ----
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = rotation * Vector3.back;
            float d = distance;
            if (Physics.SphereCast(focus, collisionRadius, back, out RaycastHit hit, distance, collisionMask, QueryTriggerInteraction.Ignore))
                d = Mathf.Max(minDistance, hit.distance);

            transform.SetPositionAndRotation(focus + back * d, rotation);
        }

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
