namespace SwitchD.Core
{
    /// <summary>현재 시점. 3D = 현실 세계, 2D = 판타지 세계.</summary>
    public enum ViewMode
    {
        ThreeD,
        TwoD,
    }

    /// <summary>
    /// 시점 전환을 막을 수 있는 대상 (T18 SwitchValidator, 전환 금지 구역 등).
    /// ViewModeManager.RegisterGuard로 등록한다.
    /// </summary>
    public interface IViewSwitchGuard
    {
        /// <param name="next">바꾸려는 시점</param>
        /// <param name="reason">막을 때의 이유 (로그·피드백용)</param>
        bool CanSwitchTo(ViewMode next, out string reason);
    }
}
