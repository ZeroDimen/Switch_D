using SwitchD.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SwitchD.Player
{
    /// <summary>
    /// Input System(GameInput) 값을 매 프레임 읽어 다른 스크립트에 제공한다.
    /// 다른 스크립트보다 먼저 실행되어, 같은 프레임 안에서는 모두 같은 입력 값을 본다.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerInputReader : MonoBehaviour
    {
        GameInput input;

        /// <summary>이동 입력 (크기 0~1).</summary>
        public Vector2 Move { get; private set; }

        /// <summary>시점 회전 입력. 마우스면 이번 프레임 이동 픽셀, 게임패드면 -1~1 스틱 값.</summary>
        public Vector2 LookDelta { get; private set; }

        /// <summary>LookDelta가 마우스(포인터)에서 온 값인지.</summary>
        public bool LookIsPointer { get; private set; }

        public bool JumpPressed { get; private set; }
        public bool JumpHeld { get; private set; }
        public bool SwitchViewPressed { get; private set; }
        public bool InteractPressed { get; private set; }

        /// <summary>재시작 키를 0.6초 이상 눌러 완료된 프레임.</summary>
        public bool RestartTriggered { get; private set; }

        void Awake()
        {
            input = new GameInput();
        }

        void OnEnable() => input.Player.Enable();
        void OnDisable() => input.Player.Disable();
        void OnDestroy() => input.Dispose();

        void Update()
        {
            var p = input.Player;

            Move = Vector2.ClampMagnitude(p.Move.ReadValue<Vector2>(), 1f);
            LookDelta = p.Look.ReadValue<Vector2>();
            LookIsPointer = p.Look.activeControl?.device is Pointer;

            JumpPressed = p.Jump.WasPressedThisFrame();
            JumpHeld = p.Jump.IsPressed();
            SwitchViewPressed = p.SwitchView.WasPressedThisFrame();
            InteractPressed = p.Interact.WasPressedThisFrame();
            RestartTriggered = p.Restart.WasPerformedThisFrame();
        }
    }
}
