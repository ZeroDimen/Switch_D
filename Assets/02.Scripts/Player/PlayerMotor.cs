using System;
using UnityEngine;

namespace SwitchD.Player
{
    /// <summary>
    /// 이동·중력·점프(코요테 타임, 점프 버퍼, 가변 점프)를 담당한다. 3D/2D 공통.
    /// 입력 해석(카메라 기준 방향, 2D에서 좌우만 등)은 PlayerController가 하고,
    /// 여기에는 "원하는 이동 방향"만 전달된다.
    /// 기본값은 GDD 6.1 / 시트 '이동수치'와 같다.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        [Header("이동")]
        [Tooltip("최대 이동 속도 (m/s)")]
        public float moveSpeed = 5f;
        [Tooltip("지상 가속도 (m/s²). 클수록 즉각적으로 반응")]
        public float groundAcceleration = 60f;
        [Tooltip("공중 가속도 (m/s²)")]
        public float airAcceleration = 30f;

        [Header("점프")]
        [Tooltip("중력 (m/s²)")]
        public float gravity = 25f;
        [Tooltip("점프 키를 끝까지 누르고 있을 때의 최고 높이 (m)")]
        public float jumpHeight = 2.2f;
        [Tooltip("발판에서 떨어진 뒤에도 점프를 허용하는 시간 (s)")]
        public float coyoteTime = 0.1f;
        [Tooltip("착지 직전에 누른 점프를 기억하는 시간 (s)")]
        public float jumpBufferTime = 0.1f;
        [Tooltip("상승 중 점프 키를 떼면 중력에 곱하는 값. 1이면 가변 점프 없음")]
        public float jumpCutGravityMultiplier = 2.5f;
        [Tooltip("최대 낙하 속도 (m/s)")]
        public float maxFallSpeed = 30f;

        [Header("오르기 (2D 덩굴)")]
        [Tooltip("덩굴을 오르내리는 속도 (m/s)")]
        public float climbSpeed = 3f;
        [Tooltip("오르는 중 좌우 이동 속도 배율")]
        public float climbLateralMultiplier = 0.4f;
        [Tooltip("오르다가 점프할 때 점프 높이 배율")]
        public float climbJumpMultiplier = 0.75f;

        const float GroundStickVelocity = -2f;

        public Vector3 Velocity => velocity;
        public bool IsGrounded { get; private set; }
        public float JumpVelocity => Mathf.Sqrt(2f * gravity * jumpHeight);
        public bool IsClimbing { get; private set; }
        /// <summary>마지막으로 오르기를 끝낸 시각 (바로 다시 붙잡지 않도록).</summary>
        public float LastClimbExitTime { get; private set; } = float.NegativeInfinity;

        public event Action Jumped;
        public event Action Landed;

        CharacterController controller;
        Vector3 velocity;
        float lastGroundedTime = float.NegativeInfinity;
        float lastJumpPressedTime = float.NegativeInfinity;
        bool isJumping;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
        }

        /// <param name="moveDirection">원하는 이동 방향 (월드 기준, 크기 0~1. y는 무시)</param>
        /// <param name="jumpPressed">이번 프레임에 점프 키를 눌렀는지</param>
        /// <param name="jumpHeld">점프 키를 누르고 있는지 (가변 점프용)</param>
        public void Tick(Vector3 moveDirection, bool jumpPressed, bool jumpHeld, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            float now = Time.time;
            if (jumpPressed) lastJumpPressedTime = now;

            // ---- 수평 이동 ----
            moveDirection.y = 0f;
            Vector3 targetPlanar = Vector3.ClampMagnitude(moveDirection, 1f) * moveSpeed;
            Vector3 planar = new Vector3(velocity.x, 0f, velocity.z);
            float accel = IsGrounded ? groundAcceleration : airAcceleration;
            planar = Vector3.MoveTowards(planar, targetPlanar, accel * deltaTime);

            // ---- 점프 (버퍼 + 코요테) ----
            bool buffered = now - lastJumpPressedTime <= jumpBufferTime;
            bool canUseGround = IsGrounded || now - lastGroundedTime <= coyoteTime;
            if (buffered && canUseGround && !isJumping)
            {
                velocity.y = JumpVelocity;
                isJumping = true;
                IsGrounded = false;
                lastGroundedTime = float.NegativeInfinity;
                lastJumpPressedTime = float.NegativeInfinity;
                Jumped?.Invoke();
            }

            // ---- 중력 ----
            if (!IsGrounded)
            {
                float g = gravity;
                if (velocity.y > 0f && !jumpHeld) g *= jumpCutGravityMultiplier;
                velocity.y = Mathf.Max(velocity.y - g * deltaTime, -maxFallSpeed);
            }

            velocity.x = planar.x;
            velocity.z = planar.z;

            // ---- 이동 및 충돌 처리 ----
            CollisionFlags flags = controller.Move(velocity * deltaTime);
            bool wasGrounded = IsGrounded;
            IsGrounded = (flags & CollisionFlags.Below) != 0;

            if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f)
                velocity.y = 0f; // 천장에 머리 부딪힘

            if (IsGrounded)
            {
                lastGroundedTime = now;
                if (velocity.y < 0f)
                {
                    velocity.y = GroundStickVelocity; // 바닥에 붙여 두어 다음 프레임에도 접지 판정 유지
                    isJumping = false;
                }
                if (!wasGrounded) Landed?.Invoke();
            }
        }

        // ------------------------------------------------------------------
        // 오르기 (W2 덩굴, 2D 전용)
        // ------------------------------------------------------------------
        public void StartClimbing()
        {
            IsClimbing = true;
            isJumping = false;
            velocity = Vector3.zero;
        }

        /// <param name="hopHeight">끝낼 때 위로 살짝 뛰어오를 높이 (덩굴 꼭대기에서 올라서기용). 0이면 그냥 놓음</param>
        public void StopClimbing(float hopHeight)
        {
            if (!IsClimbing) return;
            IsClimbing = false;
            LastClimbExitTime = Time.time;
            velocity.y = hopHeight > 0f ? Mathf.Sqrt(2f * gravity * hopHeight) : 0f;
            IsGrounded = false;
        }

        /// <param name="lateral">좌우 이동 방향 (월드, 크기 0~1)</param>
        /// <param name="vertical">위(+1) / 아래(-1) 입력</param>
        public void TickClimb(Vector3 lateral, float vertical, bool jumpPressed, float deltaTime)
        {
            if (deltaTime <= 0f || !IsClimbing) return;
            lateral.y = 0f;
            lateral = Vector3.ClampMagnitude(lateral, 1f);

            if (jumpPressed)
            {
                IsClimbing = false;
                LastClimbExitTime = Time.time;
                velocity = lateral * moveSpeed;
                velocity.y = JumpVelocity * climbJumpMultiplier;
                isJumping = true;
                IsGrounded = false;
                Jumped?.Invoke();
                return;
            }

            velocity = lateral * (moveSpeed * climbLateralMultiplier) + Vector3.up * (Mathf.Clamp(vertical, -1f, 1f) * climbSpeed);
            CollisionFlags flags = controller.Move(velocity * deltaTime);
            IsGrounded = (flags & CollisionFlags.Below) != 0;
            if (IsGrounded) lastGroundedTime = Time.time;
        }

        /// <summary>즉시 위치 이동 (리스폰, 추후 깊이 스냅 등). 속도는 0이 된다.</summary>
        public void Teleport(Vector3 position)
        {
            controller.enabled = false;
            transform.position = position;
            controller.enabled = true;
            velocity = Vector3.zero;
            IsGrounded = false;
            isJumping = false;
            IsClimbing = false;
        }

        /// <summary>
        /// 속도와 접지 상태는 유지한 채 위치만 옮긴다 (깊이 스냅, 전환 시 깊이 보정).
        /// 충돌 검사 없이 이동하므로, 옮길 위치가 비어 있는지는 호출하는 쪽이 확인해야 한다.
        /// </summary>
        public void MoveTo(Vector3 position)
        {
            controller.enabled = false;
            transform.position = position;
            controller.enabled = true;
        }

        /// <summary>속도를 직접 지정 (추후 시점 전환 시 깊이 성분 제거 등).</summary>
        public void SetVelocity(Vector3 newVelocity) => velocity = newVelocity;
    }
}
