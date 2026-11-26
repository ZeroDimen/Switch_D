using SwitchD.Core;
using SwitchD.World;
using UnityEngine;

namespace SwitchD.Player
{
    /// <summary>
    /// 입력을 해석해 PlayerMotor에 전달한다.
    ///  - 3D: 카메라 기준 8방향 이동, World3D/Default와 충돌, 상자 밀기(W4)
    ///  - 2D: ProjectionAxis.Right 방향 좌우 이동만, World2D(투영 프록시)와 충돌, 덩굴 오르기(W2)
    /// R키(SwitchView)를 ViewModeManager에 전달하고, 떨어지거나 재시작하면 현재 방 처음으로 돌아간다.
    /// </summary>
    [RequireComponent(typeof(PlayerMotor), typeof(PlayerInputReader), typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Tooltip("3D 이동 방향 기준이 되는 카메라. 비우면 Main Camera")]
        public Transform cameraTransform;

        [Tooltip("이동 방향으로 회전시킬 외형 (Visual3D). 루트는 회전하지 않는다")]
        public Transform visualRoot;

        [Tooltip("외형 회전 속도 (도/초)")]
        public float turnSpeed = 720f;

        [Tooltip("RoomManager가 없을 때 쓰는 낙하 기준 높이")]
        public float killY = -20f;

        [Tooltip("덩굴 꼭대기에서 올라설 때 살짝 뛰어오르는 높이 (m)")]
        public float climbTopHop = 0.7f;

        PlayerMotor motor;
        PlayerInputReader input;
        CharacterController controller;
        ViewModeManager modes;
        Vector3 spawnPosition;

        void Awake()
        {
            motor = GetComponent<PlayerMotor>();
            input = GetComponent<PlayerInputReader>();
            controller = GetComponent<CharacterController>();
            if (cameraTransform == null && Camera.main != null)
                cameraTransform = Camera.main.transform;

            ApplyCollisionLayers(ViewMode.ThreeD); // 기본값: 3D 충돌
        }

        void Start()
        {
            spawnPosition = transform.position;

            modes = ViewModeManager.Instance;
            if (modes != null)
            {
                modes.ViewModeChanged += OnViewModeChanged;
                ApplyCollisionLayers(modes.Current);
            }
        }

        void OnDestroy()
        {
            if (modes != null) modes.ViewModeChanged -= OnViewModeChanged;
        }

        bool Is2D => modes != null && modes.Is2D;
        float KillY => RoomManager.Instance != null ? RoomManager.Instance.killY : killY;
        Vector3 Feet => transform.position + controller.center - Vector3.up * (controller.height * 0.5f);

        void Update()
        {
            if (input.SwitchViewPressed && modes != null && !motor.IsClimbing)
                modes.TrySwitch();

            bool is2D = Is2D;
            Vector3 moveDir = is2D
                ? modes.Axis.Right * input.Move.x
                : CameraRelative(input.Move);

            UpdateClimbState(is2D);

            if (motor.IsClimbing)
                motor.TickClimb(moveDir, input.Move.y, input.JumpPressed, Time.deltaTime);
            else
                motor.Tick(moveDir, input.JumpPressed, input.JumpHeld, Time.deltaTime);

            FaceTowards(moveDir);

            if (transform.position.y < KillY || input.RestartTriggered)
                Respawn();
        }

        // ------------------------------------------------------------------
        // W2 덩굴 오르기 (2D 전용)
        // ------------------------------------------------------------------
        void UpdateClimbState(bool is2D)
        {
            Climbable2D vine = is2D ? Climbable2D.FindAt(Feet, controller.radius, modes.Axis) : null;
            float up = input.Move.y;

            if (motor.IsClimbing)
            {
                if (vine == null)
                    motor.StopClimbing(up > 0.1f ? climbTopHop : 0f); // 꼭대기를 넘었거나 옆으로 벗어남
                else if (motor.IsGrounded && up < -0.1f)
                    motor.StopClimbing(0f);                            // 바닥까지 내려옴
            }
            else if (vine != null && up > 0.5f && Time.time - motor.LastClimbExitTime > 0.25f)
            {
                motor.StartClimbing();
            }
        }

        // ------------------------------------------------------------------
        // W4 상자 밀기 (3D 전용)
        // ------------------------------------------------------------------
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (Is2D || motor.IsClimbing || !motor.IsGrounded) return;
            if (Mathf.Abs(hit.normal.y) > 0.3f) return; // 옆면에 부딪힌 경우만
            if (input.Move.sqrMagnitude < 0.25f) return;  // 실제로 밀고 있을 때만

            var box = hit.collider.GetComponentInParent<PushableBox>();
            if (box != null) box.Push(-hit.normal, Time.deltaTime);
        }

        void OnViewModeChanged(ViewMode mode)
        {
            ApplyCollisionLayers(mode);
            if (mode == ViewMode.TwoD)
                motor.SetVelocity(modes.Axis.Flatten(motor.Velocity)); // 깊이 방향 속도 제거
            else
                motor.StopClimbing(0f);
        }

        void ApplyCollisionLayers(ViewMode mode)
        {
            // 충돌 매트릭스상 Player는 World3D·World2D·Default 모두와 충돌 가능 → 모드별로 반대쪽을 제외
            controller.excludeLayers = mode == ViewMode.TwoD
                ? (LayerMask)LayerMask.GetMask("Default", GameLayers.World3DName)
                : GameLayers.Solid2DMask;
        }

        Vector3 CameraRelative(Vector2 move)
        {
            if (cameraTransform == null) return new Vector3(move.x, 0f, move.y);

            Vector3 forward = cameraTransform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) forward = cameraTransform.up; // 바로 위/아래를 볼 때
            forward.y = 0f;
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);

            return forward * move.y + right * move.x;
        }

        void FaceTowards(Vector3 dir)
        {
            if (visualRoot == null || dir.sqrMagnitude < 0.01f) return;
            Quaternion target = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z));
            visualRoot.rotation = Quaternion.RotateTowards(visualRoot.rotation, target, turnSpeed * Time.deltaTime);
        }

        /// <summary>현재 방 처음으로 (RoomManager가 없으면 씬 시작 위치로).</summary>
        public void Respawn()
        {
            if (RoomManager.Instance != null) RoomManager.Instance.RespawnPlayer(this);
            else TeleportTo(spawnPosition);
        }

        public void TeleportTo(Vector3 position)
        {
            motor.Teleport(position);
            if (visualRoot != null) visualRoot.rotation = Quaternion.LookRotation(Vector3.right);
        }
    }
}
