using System.Collections.Generic;
using UnityEngine;

namespace SwitchD.World
{
    /// <summary>방을 다시 시작할 때 처음 상태로 돌아가야 하는 오브젝트 (밀리는 상자 등).</summary>
    public interface IResettable
    {
        void ResetState();
    }

    /// <summary>
    /// 퍼즐 방 하나 = 퍼즐 하나 = 체크포인트 하나 (T28, GDD 8.2).
    /// 플레이어가 방 영역 안에 들어오면 현재 방이 되고, 떨어지거나 재시작하면 spawnPoint로 돌아가며
    /// 방 안의 IResettable이 모두 처음 상태로 돌아간다.
    /// </summary>
    public class Room : MonoBehaviour
    {
        public string title = "방";
        [TextArea(2, 4)] public string hint;
        public Transform spawnPoint;

        [Header("영역 (로컬)")]
        public Vector3 boundsCenter = new Vector3(10f, 5f, 0f);
        public Vector3 boundsSize = new Vector3(20f, 40f, 24f);

        static readonly List<Room> all = new List<Room>();
        public static IReadOnlyList<Room> All => all;

        IResettable[] resettables = new IResettable[0];

        void Awake()
        {
            resettables = GetComponentsInChildren<IResettable>(true);
        }

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        public Bounds WorldBounds => new Bounds(transform.TransformPoint(boundsCenter), boundsSize);

        public bool Contains(Vector3 point) => WorldBounds.Contains(point);

        public Vector3 SpawnPosition => spawnPoint != null ? spawnPoint.position : transform.position;

        public void ResetRoom()
        {
            foreach (var r in resettables) r?.ResetState();
        }

        void OnDrawGizmos()
        {
            var b = WorldBounds;
            Gizmos.color = new Color(1f, 1f, 1f, 0.15f);
            Gizmos.DrawWireCube(b.center, b.size);
            if (spawnPoint != null)
            {
                Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.9f);
                Gizmos.DrawWireSphere(spawnPoint.position + Vector3.up * 0.9f, 0.4f);
            }
        }
    }
}
