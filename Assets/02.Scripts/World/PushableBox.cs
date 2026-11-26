using SwitchD.Core;
using UnityEngine;

namespace SwitchD.World
{
    /// <summary>
    /// 밀 수 있는 상자 (W4, TechDesign 9.2). 3D에서만 밀린다.
    /// 플레이어가 상자를 향해 pushDelay초 동안 밀면 1칸(1m)씩 이동하고, 이동이 끝나면 2D 프록시를 갱신한다.
    /// 이동할 칸이 막혀 있거나 바닥이 없으면 움직이지 않는다. 방을 다시 시작하면 처음 위치로 돌아간다.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class PushableBox : MonoBehaviour, IResettable
    {
        [Tooltip("밀기 시작까지 계속 밀어야 하는 시간 (s)")]
        public float pushDelay = 0.15f;
        [Tooltip("1칸 이동에 걸리는 시간 (s)")]
        public float moveDuration = 0.2f;
        public float step = 1f;

        public bool IsMoving { get; private set; }

        BoxCollider box;
        DimensionObject dim;
        Vector3 startPosition, from, to;
        float moveT, pushTimer, lastPushTime = float.NegativeInfinity;
        Vector3 pushDir;
        readonly Collider[] buffer = new Collider[8];

        void Awake()
        {
            box = GetComponent<BoxCollider>();
            dim = GetComponent<DimensionObject>();
            startPosition = transform.position;
        }

        /// <summary>플레이어가 미는 중일 때 매 프레임 호출 (direction = 미는 방향).</summary>
        public void Push(Vector3 direction, float deltaTime)
        {
            if (IsMoving) return;
            Vector3 d = Cardinal(direction);
            if (d == Vector3.zero) return;

            if (Time.time - lastPushTime > 0.1f || d != pushDir) pushTimer = 0f; // 접촉이 끊겼거나 방향이 바뀜
            pushDir = d;
            lastPushTime = Time.time;
            pushTimer += deltaTime;

            if (pushTimer >= pushDelay)
            {
                pushTimer = 0f;
                TryMove(d);
            }
        }

        static Vector3 Cardinal(Vector3 v)
        {
            v.y = 0f;
            if (v.sqrMagnitude < 1e-4f) return Vector3.zero;
            return Mathf.Abs(v.x) >= Mathf.Abs(v.z)
                ? new Vector3(Mathf.Sign(v.x), 0f, 0f)
                : new Vector3(0f, 0f, Mathf.Sign(v.z));
        }

        bool TryMove(Vector3 dir)
        {
            Vector3 target = transform.position + dir * step;
            Vector3 worldCenter = target + transform.rotation * box.center;
            Vector3 half = Vector3.Scale(box.size, transform.lossyScale) * 0.5f;

            // 이동할 칸이 비어 있는지
            int n = Physics.OverlapBoxNonAlloc(worldCenter, half * 0.95f, buffer, transform.rotation, GameLayers.Solid3DMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (buffer[i] != box) return false;

            // 이동할 칸 아래에 바닥이 있는지
            Vector3 below = worldCenter - Vector3.up * (half.y + 0.05f);
            if (!Physics.CheckBox(below, new Vector3(half.x * 0.5f, 0.05f, half.z * 0.5f), transform.rotation, GameLayers.Solid3DMask, QueryTriggerInteraction.Ignore))
                return false;

            from = transform.position;
            to = target;
            moveT = 0f;
            IsMoving = true;
            return true;
        }

        void Update()
        {
            if (!IsMoving) return;
            moveT += Time.deltaTime / Mathf.Max(0.01f, moveDuration);
            transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, moveT));
            if (moveT >= 1f)
            {
                transform.position = to;
                IsMoving = false;
                Physics.SyncTransforms();
                RefreshProxy();
            }
        }

        void RefreshProxy()
        {
            if (dim != null && ProjectionColliderBuilder.Instance != null)
                ProjectionColliderBuilder.Instance.Refresh(dim);
        }

        public void ResetState()
        {
            IsMoving = false;
            pushTimer = 0f;
            transform.position = startPosition;
            Physics.SyncTransforms();
            RefreshProxy();
        }
    }
}
