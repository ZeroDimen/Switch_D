using SwitchD.Core;
using UnityEngine;

namespace SwitchD.Player
{
    /// <summary>
    /// 플레이어 2D 도트 스프라이트 (Visual2D, View2D 레이어).
    /// 이동 방향에 따라 좌우 반전하고, 항상 2D 카메라를 향하도록 회전을 맞춘다.
    /// 애니메이션은 T38에서 추가 (지금은 1프레임).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class PlayerSprite2D : MonoBehaviour
    {
        SpriteRenderer sprite;
        PlayerMotor motor;

        void Awake()
        {
            sprite = GetComponent<SpriteRenderer>();
            motor = GetComponentInParent<PlayerMotor>();
        }

        void LateUpdate()
        {
            var axis = ViewModeManager.Instance != null ? ViewModeManager.Instance.Axis : ProjectionAxis.Default;
            transform.rotation = axis.Rotation;

            if (motor == null) return;
            float vx = Vector3.Dot(motor.Velocity, axis.Right);
            if (vx > 0.1f) sprite.flipX = false;
            else if (vx < -0.1f) sprite.flipX = true;
        }
    }
}
