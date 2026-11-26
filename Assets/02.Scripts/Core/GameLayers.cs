using UnityEngine;

namespace SwitchD.Core
{
    /// <summary>
    /// 프로젝트 레이어 이름과 마스크 (TechDesign 2장).
    /// 레이어 번호는 ProjectSetup 메뉴가 6~11번에 등록한다.
    /// </summary>
    public static class GameLayers
    {
        public const string PlayerName = "Player";
        public const string World3DName = "World3D";
        public const string World2DName = "World2D";
        public const string View3DName = "View3D";
        public const string View2DName = "View2D";
        public const string TriggerName = "Trigger";

        public static int Player => LayerMask.NameToLayer(PlayerName);
        public static int World3D => LayerMask.NameToLayer(World3DName);
        public static int World2D => LayerMask.NameToLayer(World2DName);
        public static int View3D => LayerMask.NameToLayer(View3DName);
        public static int View2D => LayerMask.NameToLayer(View2DName);
        public static int Trigger => LayerMask.NameToLayer(TriggerName);

        /// <summary>3D 시점에서 벽·바닥으로 취급하는 레이어 (카메라 충돌 등).</summary>
        public static LayerMask Solid3DMask => LayerMask.GetMask("Default", World3DName);

        /// <summary>2D 시점에서 벽·바닥으로 취급하는 레이어 (투영 프록시).</summary>
        public static LayerMask Solid2DMask => LayerMask.GetMask(World2DName);
    }
}
