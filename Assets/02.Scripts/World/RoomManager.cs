using System;
using SwitchD.Core;
using SwitchD.Player;
using UnityEngine;

namespace SwitchD.World
{
    /// <summary>
    /// 현재 방 추적 + 리스폰 (T28).
    /// 플레이어 몸통 위치가 들어 있는 방이 현재 방. 떨어짐(killY 아래) 또는 Backspace 길게 → 현재 방 처음으로.
    /// 리스폰 시 항상 3D 시점으로 돌아간다.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class RoomManager : MonoBehaviour
    {
        public static RoomManager Instance { get; private set; }

        [Tooltip("이 높이 아래로 떨어지면 현재 방 처음으로")]
        public float killY = -8f;

        public Room Current { get; private set; }
        public event Action<Room> RoomChanged;
        public event Action<Room> PlayerRespawned;

        Transform player;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            var pc = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            if (pc != null) player = pc.transform;
            UpdateCurrentRoom();
        }

        void Update() => UpdateCurrentRoom();

        void UpdateCurrentRoom()
        {
            if (player == null) return;
            Vector3 body = player.position + Vector3.up * 0.9f;
            if (Current != null && Current.Contains(body)) return;

            foreach (var room in Room.All)
            {
                if (room == null || !room.Contains(body)) continue;
                Current = room;
                RoomChanged?.Invoke(room);
                return;
            }
        }

        public void RespawnPlayer(PlayerController pc)
        {
            var room = Current;
            if (room == null && Room.All.Count > 0) room = Room.All[0];
            if (room == null) return;

            room.ResetRoom();
            if (ViewModeManager.Instance != null) ViewModeManager.Instance.ForceMode(ViewMode.ThreeD);
            pc.TeleportTo(room.SpawnPosition);
            PlayerRespawned?.Invoke(room);
        }
    }
}
