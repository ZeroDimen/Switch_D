using UnityEngine;

namespace SwitchD.Core
{
    /// <summary>2D 카메라가 바라보는 방향. 데모는 PositiveZ 고정, 추후 4방향 회전용으로 나머지도 정의.</summary>
    public enum ProjectionDirection
    {
        PositiveZ,
        NegativeZ,
        PositiveX,
        NegativeX,
    }

    /// <summary>
    /// 2D 투영 축 (TechDesign 3.3).
    /// 코드에서 position.z를 직접 "깊이"로 쓰지 말고 항상 이 구조체로 계산한다.
    ///  - Forward    : 2D 카메라가 바라보는 방향 = 깊이 방향
    ///  - Right      : 2D 화면의 오른쪽 = 2D 좌우 이동 방향
    ///  - Up         : 항상 월드 위쪽
    /// </summary>
    public readonly struct ProjectionAxis
    {
        public readonly Vector3 Forward;
        public readonly Vector3 Right;
        public static readonly Vector3 Up = Vector3.up;

        public ProjectionAxis(Vector3 forward)
        {
            forward.y = 0f;
            Forward = forward.normalized;
            Right = Vector3.Cross(Up, Forward);
        }

        public static ProjectionAxis Default => From(ProjectionDirection.PositiveZ);

        public static ProjectionAxis From(ProjectionDirection direction) => direction switch
        {
            ProjectionDirection.NegativeZ => new ProjectionAxis(Vector3.back),
            ProjectionDirection.PositiveX => new ProjectionAxis(Vector3.right),
            ProjectionDirection.NegativeX => new ProjectionAxis(Vector3.left),
            _ => new ProjectionAxis(Vector3.forward),
        };

        /// <summary>2D 카메라의 회전값.</summary>
        public Quaternion Rotation => Quaternion.LookRotation(Forward, Up);

        /// <summary>점의 깊이 (Forward 방향 좌표).</summary>
        public float Depth(Vector3 p) => Vector3.Dot(p, Forward);

        /// <summary>점의 2D 화면 가로 좌표 (Right 방향 좌표).</summary>
        public float Horizontal(Vector3 p) => Vector3.Dot(p, Right);

        /// <summary>점의 깊이만 바꾼 위치.</summary>
        public Vector3 WithDepth(Vector3 p, float depth) => p + Forward * (depth - Depth(p));

        /// <summary>벡터에서 깊이 성분을 제거 (2D 전환 시 속도 등).</summary>
        public Vector3 Flatten(Vector3 v) => v - Forward * Vector3.Dot(v, Forward);

        /// <summary>박스(축 정렬) 크기 중 깊이 방향 반경.</summary>
        public float DepthExtent(Vector3 extents) => Mathf.Abs(Forward.x) * extents.x + Mathf.Abs(Forward.z) * extents.z;

        /// <summary>박스(축 정렬) 크기 중 2D 가로 방향 반경.</summary>
        public float HorizontalExtent(Vector3 extents) => Mathf.Abs(Right.x) * extents.x + Mathf.Abs(Right.z) * extents.z;
    }
}
