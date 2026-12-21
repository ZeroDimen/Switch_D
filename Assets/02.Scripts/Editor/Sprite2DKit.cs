using System.IO;
using SwitchD.Core;
using SwitchD.Player;
using UnityEditor;
using UnityEngine;

namespace SwitchD.EditorTools
{
    /// <summary>블록의 2D 도트 외형 종류.</summary>
    internal enum TileStyle
    {
        None,
        Ground, // 흙 + 풀 (바닥)
        Stone,  // 성벽 돌 (건물)
        Wood,   // 나무 판자 (발판)
        Dark,   // 어두운 돌 (2D에서 막는 기둥·벽)
        Chest,  // 보물 상자 (밀 수 있는 상자)
    }

    /// <summary>
    /// 2D 스프라이트 배치 시스템 (M3).
    /// 블록의 2D 화면 크기(가로·높이)에 맞춰 도트 타일을 반복(Tiled)해 깐다.
    /// 맨 윗줄 1칸은 "윗면" 타일(밟을 수 있는 면 하이라이트), 나머지는 "채움" 타일.
    /// 스프라이트는 블록의 앞면 깊이에 놓여 2D 카메라가 깊이 순서대로 겹쳐 그린다.
    /// 지금은 2D 방향 +Z 기준 (4방향 회전 시 축별 배치로 확장).
    /// </summary>
    internal static class Sprite2DKit
    {
        const string Folder = "Assets/04.Art/2D/Sprites/Placeholder";
        const string FilterMaterialPath = "Assets/05.Shaders/M_Grayscale4Tone.mat";

        public const int OrderTerrain = 0;
        public const int OrderMarker = 10;
        public const int OrderPlayer = 100;

        internal static Sprite Load(string name)
        {
            string path = $"{Folder}/{name}.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null && File.Exists(path))
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate); // 임포트 규칙 적용 후 다시
                sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            if (sprite == null) Debug.LogWarning($"[Switch_D] 스프라이트를 찾을 수 없습니다: {path}");
            return sprite;
        }

        /// <summary>머티리얼 이름으로 블록 외형 종류를 고른다 (그레이박스 색 → 2D 타일).</summary>
        internal static TileStyle StyleFor(Material mat)
        {
            if (mat == null) return TileStyle.Stone;
            string n = mat.name;
            if (n.Contains("Glass")) return TileStyle.None;
            if (n.Contains("Ground")) return TileStyle.Ground;
            if (n.Contains("Gap")) return TileStyle.Wood;
            if (n.Contains("Blocker")) return TileStyle.Dark;
            if (n.Contains("Box")) return TileStyle.Chest;
            return TileStyle.Stone;
        }

        static (Sprite top, Sprite fill) Tiles(TileStyle style) => style switch
        {
            TileStyle.Ground => (Load("T_Ground_Top"), Load("T_Ground_Fill")),
            TileStyle.Wood => (Load("T_Wood_Top"), Load("T_Wood_Fill")),
            TileStyle.Dark => (Load("T_Dark_Top"), Load("T_Dark_Fill")),
            TileStyle.Chest => (Load("T_Chest"), null),
            _ => (Load("T_Stone_Top"), Load("T_Stone_Fill")),
        };

        /// <summary>블록(최소 꼭짓점 min, 크기 size)의 2D 외형을 blockRoot 아래에 만든다.</summary>
        internal static GameObject BlockSprites(GameObject blockRoot, Vector3 min, Vector3 size, TileStyle style)
        {
            if (style == TileStyle.None) return null;
            var (top, fill) = Tiles(style);

            var holder = new GameObject("Sprite2D") { layer = GameLayers.View2D };
            holder.transform.SetParent(blockRoot.transform, false);
            holder.transform.position = min;

            float w = size.x, h = size.y;
            if (style == TileStyle.Chest || fill == null)
            {
                Tiled(holder, "Body", top, min, new Vector2(w, h), OrderTerrain);
                return holder;
            }

            float topH = Mathf.Min(1f, h);
            if (h > topH) Tiled(holder, "Fill", fill, min, new Vector2(w, h - topH), OrderTerrain);
            Tiled(holder, "Top", top, min + Vector3.up * (h - topH), new Vector2(w, topH), OrderTerrain);
            return holder;
        }

        /// <summary>왼쪽 아래 = min (월드)에서 시작해 size만큼 스프라이트를 반복해 깐다.</summary>
        internal static SpriteRenderer Tiled(GameObject parent, string name, Sprite sprite, Vector3 min, Vector2 size, int order)
        {
            var go = new GameObject(name) { layer = GameLayers.View2D };
            go.transform.SetParent(parent.transform, false);
            go.transform.position = min;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = size;
            sr.sortingOrder = order;
            return sr;
        }

        /// <summary>플레이어 프리팹 루트에 Visual2D(도트 스프라이트)가 없으면 추가.</summary>
        internal static void EnsurePlayerSprite(GameObject playerRoot)
        {
            var existing = playerRoot.transform.Find("Visual2D");
            if (existing != null) return;

            var go = new GameObject("Visual2D") { layer = GameLayers.View2D };
            go.transform.SetParent(playerRoot.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Load("T_Player");
            sr.sortingOrder = OrderPlayer;
            go.AddComponent<PlayerSprite2D>();
        }

        /// <summary>흑백 4톤 필터 머티리얼 (없으면 만듦).</summary>
        internal static Material FilterMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(FilterMaterialPath);
            if (mat != null) return mat;
            var shader = Shader.Find("SwitchD/Grayscale4Tone");
            if (shader == null)
            {
                Debug.LogWarning("[Switch_D] SwitchD/Grayscale4Tone 셰이더를 찾을 수 없습니다.");
                return null;
            }
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, FilterMaterialPath);
            return mat;
        }
    }
}
