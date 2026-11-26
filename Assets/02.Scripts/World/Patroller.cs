using UnityEngine;

namespace SwitchD.World
{
    /// <summary>
    /// 두 지점 사이를 왕복 (H2 그림자 순찰자 등). Hazard와 함께 붙이면 움직이는 위험이 된다.
    /// 방을 다시 시작하면 시작 지점으로 돌아간다.
    /// </summary>
    public class Patroller : MonoBehaviour, IResettable
    {
        [Tooltip("시작 위치 기준 왕복 지점 A / B")]
        public Vector3 pointA = Vector3.zero;
        public Vector3 pointB = new Vector3(5f, 0f, 0f);
        [Tooltip("이동 속도 (m/s)")]
        public float speed = 2.5f;
        [Tooltip("끝에서 멈추는 시간 (s)")]
        public float waitTime = 0.3f;

        Vector3 origin;
        float t, wait;
        int dir = 1;

        void Awake()
        {
            origin = transform.position;
            transform.position = origin + pointA;
        }

        void Update()
        {
            if (wait > 0f) { wait -= Time.deltaTime; return; }

            Vector3 a = origin + pointA, b = origin + pointB;
            float length = Vector3.Distance(a, b);
            if (length < 1e-3f) return;

            t += dir * speed * Time.deltaTime / length;
            if (t >= 1f) { t = 1f; dir = -1; wait = waitTime; }
            else if (t <= 0f) { t = 0f; dir = 1; wait = waitTime; }
            transform.position = Vector3.Lerp(a, b, t);
        }

        public void ResetState()
        {
            t = 0f;
            dir = 1;
            wait = 0f;
            transform.position = origin + pointA;
        }
    }
}
