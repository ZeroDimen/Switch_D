using System.Collections.Generic;
using System.IO;
using System.Linq;
using SwitchD.Core;
using SwitchD.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SwitchD.EditorTools
{
    /// <summary>
    /// T29 회색 박스 퍼즐 방 생성 (설계: Docs/05_PuzzleRooms.md).
    /// 메뉴: Switch_D > 스테이지 1 그레이박스 생성
    /// Stage01_Graybox 씬을 만들거나 열고, [Stage01_Rooms] 아래에 방 7개를 다시 만든다.
    ///
    /// 좌표 규칙: 1칸 = 1m, 코스는 +X로 진행, 2D 카메라는 +Z를 바라봄 (깊이 = z).
    /// 각 방은 로컬 x=0에서 시작하며 바닥 윗면 y=0, 깊이 범위 z -9 ~ 9.
    /// 블록은 (최소 꼭짓점 x, y, z) + (크기 x, y, z)로 적는다.
    /// </summary>
    public static class StageBuilder
    {
        const string ScenePath = "Assets/01.Scenes/Stage01_Graybox.unity";
        const string RootName = "[Stage01_Rooms]";
        const float Marker2DDepth = -16f; // 2D 전용 표시물을 모든 물체보다 앞에 두는 깊이 (가장 앞 발판 z -15보다 앞)

        struct Mats
        {
            public SandboxBuilder.Materials Base;
            public Material Building, Piece, Blocker, Vine, NoSwitch, Box, Thorn, FlowerBed, Soil, Pigeon, Shadow;
        }

        [MenuItem("Switch_D/스테이지 1 그레이박스 생성", priority = 21)]
        public static void Build()
        {
            if (GameLayers.World3D < 0 || GameLayers.View2D < 0)
            {
                EditorUtility.DisplayDialog("Switch_D", "레이어가 없습니다. 먼저 'Switch_D > 프로젝트 초기 설정 실행'을 실행하세요.", "확인");
                return;
            }
            if (!OpenOrCreateScene()) return;

            var baseMats = SandboxBuilder.CreateMaterials();
            var m = new Mats
            {
                Base = baseMats,
                Building = baseMats.Climb,
                Piece = baseMats.Gap,
                Blocker = SandboxBuilder.GetOrCreateMaterial("M_Debug_Blocker", new Color(0.80f, 0.35f, 0.32f)),
                Vine = SandboxBuilder.GetOrCreateMaterial("M_Debug_Vine", new Color(0.30f, 0.70f, 0.32f)),
                NoSwitch = SandboxBuilder.GetOrCreateMaterial("M_Debug_NoSwitch", new Color(0.62f, 0.30f, 0.85f)),
                Box = SandboxBuilder.GetOrCreateMaterial("M_Debug_Box", new Color(0.78f, 0.52f, 0.28f)),
                Thorn = SandboxBuilder.GetOrCreateMaterial("M_Debug_Thorn2D", new Color(0.15f, 0.05f, 0.08f)),
                FlowerBed = SandboxBuilder.GetOrCreateMaterial("M_Debug_FlowerBed", new Color(0.95f, 0.60f, 0.75f)),
                Soil = SandboxBuilder.GetOrCreateMaterial("M_Debug_Soil", new Color(0.45f, 0.33f, 0.24f)),
                Pigeon = SandboxBuilder.GetOrCreateMaterial("M_Debug_Pigeon", new Color(0.60f, 0.62f, 0.68f)),
                Shadow = SandboxBuilder.GetOrCreateMaterial("M_Debug_Shadow2D", new Color(0.08f, 0.06f, 0.12f)),
            };

            var old = GameObject.Find(RootName);
            if (old != null) Undo.DestroyObjectImmediate(old);
            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Stage01");

            var rooms = new List<Room>();
            float ox = 0f;
            rooms.Add(Room1_BrokenFence(root, m, ref ox));
            rooms.Add(Room2_Rooftops(root, m, ref ox));
            rooms.Add(Room3_Store(root, m, ref ox));
            rooms.Add(Room4_GraffitiWall(root, m, ref ox));
            rooms.Add(Room5_Construction(root, m, ref ox));
            rooms.Add(Room6_Warehouse(root, m, ref ox));
            rooms.Add(Room7_ThornGarden(root, m, ref ox));

            var player = SandboxBuilder.PlacePlayer(m.Base, rooms[0].SpawnPosition);
            var cam3D = SandboxBuilder.SetupCamera(player);
            var cam2D = SandboxBuilder.SetupCamera2D(player);
            SandboxBuilder.SetupGameSystems(cam3D, cam2D, withRooms: true);

            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettings();
            AssetDatabase.SaveAssets();

            Debug.Log($"[Switch_D] 스테이지 1 그레이박스 생성 완료: 방 {rooms.Count}개, 전체 길이 {ox:0}m. 설계·정답은 Docs/05_PuzzleRooms.md");
        }

        // ==================================================================
        // 방 1. 끊긴 담장 (P1 착시 다리)
        //  넓은 구덩이 위 담장 조각 3개가 서로 다른 깊이에 흩어져 있음.
        //  3D: 시작 바닥에서 어떤 조각에도 못 감 (깊이 차 5m 이상)
        //  2D: 조각들이 한 줄로 이어져 보여 걸어서 건넘
        // ==================================================================
        static Room Room1_BrokenFence(GameObject root, Mats m, ref float ox)
        {
            const float width = 22f;
            var r = NewRoom(root, 1, "1. 끊긴 담장",
                "구덩이가 너무 넓다. 그런데 흩어진 담장 조각들을 옆에서 보면…?  [R] 시점 전환", ox, width);

            B(r, ox, "StartGround", 0, -1, -2, 6, 1, 4, m.Base.Ground);
            B(r, ox, "Fence_A", 6, -1, 7, 4, 1, 2, m.Piece);    // x 6~10,  z  7~9
            B(r, ox, "Fence_B", 10, -1, -9, 3, 1, 2, m.Piece);  // x 10~13, z -9~-7
            B(r, ox, "Fence_C", 13, -1, 7, 3, 1, 2, m.Piece);   // x 13~16, z  7~9
            B(r, ox, "GoalGround", 16, -1, -2, 6, 1, 4, m.Base.Ground);

            ox += width;
            return r;
        }

        // ==================================================================
        // 방 2. 건너편 옥상 (P2 깊이 점프 + P4 2D의 벽)
        //  앞쪽 건물 A와 뒤쪽 건물 B. 3D로는 깊이 6m 차이라 못 건넘.
        //  2D로 A→B를 걸어가면 B의 깊이로 옮겨짐. 그런데 앞쪽 기둥이 2D 길을 막음
        //  → B 위에서 3D로 돌아와 기둥 뒤로 지나감.
        // ==================================================================
        static Room Room2_Rooftops(GameObject root, Mats m, ref float ox)
        {
            const float width = 28f;
            var r = NewRoom(root, 2, "2. 건너편 옥상",
                "2D에서 밟은 곳이 3D로 돌아왔을 때의 위치가 된다. 막히면 다시 3D로!", ox, width);

            B(r, ox, "Entrance", 0, -1, -8, 4, 1, 16, m.Base.Ground);
            B(r, ox, "Step_1", 1, 0, -7, 1, 1, 4, m.Building);
            B(r, ox, "Step_2", 2, 0, -7, 1, 2, 4, m.Building);
            B(r, ox, "Step_3", 3, 0, -7, 1, 3, 4, m.Building);
            B(r, ox, "Building_A_Front", 4, -6, -7, 6, 10, 4, m.Building);  // 옥상 y=4, z -7~-3
            B(r, ox, "Building_B_Back", 10, -6, 3, 14, 10, 4, m.Building);  // 옥상 y=4, z  3~7
            B(r, ox, "Pillar_Front", 18, -6, -7, 1, 16, 2, m.Blocker);       // y -6~10, 2D에서 옥상 길을 막음
            B(r, ox, "Exit", 24, -1, -8, 4, 1, 16, m.Base.Ground);

            ox += width;
            return r;
        }

        // ==================================================================
        // 방 3. 편의점 (W1 유리문 + P4 2D의 벽)
        //  깊이 전체를 막는 유리문 2개(3D 전용) 사이에 앞쪽 진열대(2D에서 벽).
        //  유리문 = 2D로 통과, 진열대 = 3D로 돌아서 통과, 다시 유리문 = 2D.
        // ==================================================================
        static Room Room3_Store(GameObject root, Mats m, ref float ox)
        {
            const float width = 24f;
            var r = NewRoom(root, 3, "3. 편의점",
                "유리문은 현실(3D)에만 있다. 진열대는 판타지(2D)에서도 벽이다.", ox, width);

            B(r, ox, "Floor", 0, -1, -8, 24, 1, 16, m.Base.Ground);
            ThreeDOnly(B(r, ox, "GlassDoor_In", 8, 0, -9, 0.4f, 4, 18, m.Base.Glass)); // 바닥 끝(±8)보다 넓게 → 가장자리로 돌아갈 수 없음
            B(r, ox, "Shelf_Front", 14, 0, -8, 1, 5, 3, m.Blocker); // z -8~-5
            ThreeDOnly(B(r, ox, "GlassDoor_Out", 20, 0, -9, 0.4f, 4, 18, m.Base.Glass));

            ox += width;
            return r;
        }

        // ==================================================================
        // 방 4. 먼 곳의 덩굴 (W2 덩굴 + P3 납작한 계단)
        //  깊이 전체를 막는 6m 벽. 덩굴은 3D로는 닿을 수 없는 뒤쪽 건물(바닥 끝에서 3m 떨어짐)에 있다.
        //  2D로 보면 그 건물이 벽과 겹쳐져, 덩굴이 벽 앞에 붙어 있는 것처럼 보이고 오를 수 있다.
        //  벽 위에서 흩어진 발판(깊이 다름)이 2D에서는 2칸씩 오르는 계단 → 높은 출구로.
        // ==================================================================
        static Room Room4_GraffitiWall(GameObject root, Mats m, ref float ox)
        {
            const float width = 24f;
            var r = NewRoom(root, 4, "4. 먼 곳의 덩굴",
                "저 멀리 뒤쪽 건물의 덩굴… 3D로는 닿지 않는다. 옆에서 보면? (2D에서 W로 오르기 / Space로 뛰어내리기)", ox, width);

            B(r, ox, "StartGround", 0, -1, -8, 10, 1, 16, m.Base.Ground);
            B(r, ox, "Wall", 10, -6, -8, 2, 12, 16, m.Building);                  // y -6~6, z -8~8
            B(r, ox, "BackBuilding_Vine", 10, -6, 11, 2, 12, 2, m.Building);      // y -6~6, z 11~13 (바닥 끝 z=8에서 3m 떨어짐)

            // 덩굴: 3D에서는 뒤쪽 건물 왼쪽 면에 (손이 닿지 않음), 2D에서는 맨 앞 깊이에 표시 + 오르기 영역
            var vine = new GameObject("Vine_FarBuilding");
            vine.transform.SetParent(r.transform, false);
            vine.transform.position = new Vector3(ox + 9.65f, 0f, 12f);
            var climb = vine.AddComponent<Climbable2D>();
            climb.center = new Vector3(0f, 3f, 0f);
            climb.size = new Vector3(0.7f, 6f, 2f);
            Visual(vine, "Vine3D", GameLayers.View3D, new Vector3(ox + 9.8f, 0f, 11.2f), new Vector3(0.2f, 6f, 1.6f), m.Vine);
            Visual(vine, "Vine2D", GameLayers.View2D, new Vector3(ox + 9.3f, 0f, Marker2DDepth), new Vector3(0.7f, 6f, 0.05f), m.Vine);

            // 납작한 계단: 3D에서는 깊이가 제각각, 2D에서는 2칸씩 오르는 계단
            B(r, ox, "Stair_1_Back", 12, 6, 6, 2, 2, 2, m.Piece);     // 윗면 8,  z  6~8
            B(r, ox, "Stair_2_Front", 14, 8, -8, 2, 2, 2, m.Piece);   // 윗면 10, z -8~-6
            B(r, ox, "Stair_3_Mid", 16, 10, 2, 2, 2, 2, m.Piece);     // 윗면 12, z  2~4
            B(r, ox, "ExitLedge", 18, 11, -8, 6, 1, 16, m.Building);  // 윗면 12, 깊이 전체

            ox += width;
            return r;
        }

        // ==================================================================
        // 방 5. 공사장 (P5 전환 위치 찾기 + P6 전환 금지 구역)
        //  깊이가 번갈아 놓인 철골 4개 + 3D 전용 철판 다리 + 앞쪽 기둥(2D 막힘).
        //  기둥 앞 철골(P4)은 전환 금지 구역 → 2D로 끝까지 가면 3D로 못 돌아옴.
        //  정답: 2D로 P2(뒤쪽)까지 가서 3D로 → 철판 다리 → P4 → 기둥 뒤로 통과.
        // ==================================================================
        static Room Room5_Construction(GameObject root, Mats m, ref float ox)
        {
            const float width = 30f;
            var r = NewRoom(root, 5, "5. 공사장",
                "보라색 바닥에서는 시점을 바꿀 수 없다. 어디서 바꿔야 할까?", ox, width);

            B(r, ox, "Entrance", 0, -1, -8, 4, 1, 16, m.Base.Ground);
            B(r, ox, "Beam_P1_Front", 4, -1, -8, 5, 1, 2, m.Piece);   // x 4~9,   z -8~-6
            B(r, ox, "Beam_P2_Back", 9, -1, 4, 4, 1, 4, m.Piece);     // x 9~13,  z  4~8
            B(r, ox, "Beam_P3_Front", 13, -1, -8, 3, 1, 2, m.Piece);  // x 13~16, z -8~-6
            B(r, ox, "Beam_P4_Back", 16, -1, 4, 8, 1, 4, m.Piece);    // x 16~24, z  4~8
            ThreeDOnly(B(r, ox, "SteelPlank_3D", 13, -1, 5, 3, 1, 2, m.Base.Glass)); // P2→P4, 3D에만
            B(r, ox, "Column_Front", 19, -6, -8, 1, 14, 2, m.Blocker);              // y -6~8
            B(r, ox, "Exit", 24, -1, -8, 6, 1, 16, m.Base.Ground);

            // 전환 금지 구역: P4 앞부분 x 16~19, 깊이 전체
            var zoneGo = new GameObject("NoSwitchZone");
            zoneGo.transform.SetParent(r.transform, false);
            zoneGo.transform.position = new Vector3(ox + 16f, 0f, 0f);
            var zone = zoneGo.AddComponent<NoSwitchZone>();
            zone.center = new Vector3(1.5f, 1.5f, 0f);
            zone.size = new Vector3(3f, 3f, 18f);
            Visual(zoneGo, "Floor3D", GameLayers.View3D, new Vector3(ox + 16f, 0f, 4f), new Vector3(3f, 0.04f, 4f), m.NoSwitch);
            Visual(zoneGo, "Marker2D", GameLayers.View2D, new Vector3(ox + 16f, -0.3f, Marker2DDepth), new Vector3(3f, 0.3f, 0.05f), m.NoSwitch);

            ox += width;
            return r;
        }

        // ==================================================================
        // 방 6. 택배 창고 (W4 상자 밀기)
        //  높이 3 선반(뒤쪽)은 3D에서는 유리 칸막이로 접근 불가, 2D에서는 3칸이라 못 오름.
        //  3D에서 상자를 선반 왼쪽(x 11~12, 깊이 무관)까지 밀어 두면 2D에서 계단이 된다.
        //  상자 → 선반 → 높이 5 벽 위 → 출구.
        // ==================================================================
        static Room Room6_Warehouse(GameObject root, Mats m, ref float ox)
        {
            const float width = 26f;
            var r = NewRoom(root, 6, "6. 택배 창고",
                "선반이 너무 높다. 3D에서 상자를 밀어 두면, 2D에서는 어떻게 보일까? (상자가 끼면 Backspace)", ox, width);

            B(r, ox, "Floor", 0, -1, -8, 20, 1, 16, m.Base.Ground);
            var box = B(r, ox, "DeliveryBox", 5, 0, 0, 1, 1, 1, m.Box);
            box.AddComponent<PushableBox>();
            B(r, ox, "Shelf_Back", 12, 0, 4, 8, 3, 4, m.Building);                         // 윗면 3, z 4~8
            ThreeDOnly(B(r, ox, "GlassPartition_Front", 11.6f, 0, 3.6f, 8.4f, 4.5f, 0.4f, m.Base.Glass));
            ThreeDOnly(B(r, ox, "GlassPartition_Side", 11.6f, 0, 4, 0.4f, 4.5f, 4, m.Base.Glass));
            B(r, ox, "Wall", 20, 0, -9, 1, 5, 18, m.Blocker);                              // 윗면 5, 바닥보다 넓게
            B(r, ox, "Exit", 21, -1, -8, 5, 1, 16, m.Base.Ground);

            ox += width;
            return r;
        }

        // ==================================================================
        // 방 7. 가시 화단 (H1 가시 덤불 + H2 그림자 순찰자) — 2D는 지름길이지만 위험하다
        //  ① 유리문(3D 전용) 바로 뒤에 가시 덤불(2D 전용 위험) → 유리문은 2D로, 덤불은 3D로 (전환 틈 약 2m)
        //  ② 넓은 구덩이: 아주 먼 깊이의 발판 3개 → 2D로만 건넘. 그 위를 그림자 순찰자가 왕복 → 점프로 넘기
        //  ③ 앞쪽 화단의 가시 덤불 밭(2D 전용 위험) → 착지 직후 3D로 바꿔 화단 옆으로 통과
        //  3D에서 덤불은 키 작은 화단, 순찰자는 비둘기 (둘 다 무해).
        // ==================================================================
        static Room Room7_ThornGarden(GameObject root, Mats m, ref float ox)
        {
            const float width = 30f;
            var r = NewRoom(root, 7, "7. 가시 화단",
                "판타지(2D)에는 판타지의 위험이 있다. 2D에서는 모든 깊이의 위험이 한 줄에 겹친다!", ox, width);

            B(r, ox, "Ground_1", 0, -1, -8, 12, 1, 16, m.Base.Ground);
            ThreeDOnly(B(r, ox, "GlassDoor", 4, 0, -9, 0.4f, 4, 18, m.Base.Glass));
            ThornBush(r, ox, "ThornBush_Back", 7, 2, 3, 5, 3, m);                 // x 7~9, 3D 화단은 z 5~8 (뒤쪽)

            B(r, ox, "FarStep_1", 12, -1, 13, 3, 1, 2, m.Piece);   // x 12~15, z  13~15
            B(r, ox, "FarStep_2", 15, -1, -15, 2, 1, 2, m.Piece);  // x 15~17, z -15~-13
            B(r, ox, "FarStep_3", 17, -1, 13, 3, 1, 2, m.Piece);   // x 17~20, z  13~15
            ShadowPatroller(r, ox, 12.6f, 19.4f, 13.5f, m);

            B(r, ox, "Ground_2", 20, -1, -8, 10, 1, 16, m.Base.Ground);
            ThornBush(r, ox, "ThornField_Front", 22, 4, 3, -8, 3, m);              // x 22~26, 3D 화단은 z -8~-5 (앞쪽)

            ox += width;
            return r;
        }

        /// <summary>
        /// 가시 덤불 (H1): 2D에서만 위험 (높이 h, 화면상 x ~ x+w). 3D에서는 깊이 z0 ~ z0+d의 키 작은 화단 (무해, 통과 가능).
        /// </summary>
        static void ThornBush(Room r, float ox, string name, float x, float w, float h, float z0, float d, Mats m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(r.transform, false);
            go.transform.position = new Vector3(ox + x, 0f, z0);
            var hz = go.AddComponent<Hazard>();
            hz.activeIn2D = true;
            hz.activeIn3D = false;
            hz.center = new Vector3(w * 0.5f, h * 0.5f, d * 0.5f);
            hz.size = new Vector3(w, h, d);

            // 3D: 흙 화단 + 작은 꽃들 (무해). 2D에서는 숨김
            var bed = new GameObject("FlowerBed3D");
            bed.transform.SetParent(go.transform, false);
            Visual(bed, "Soil", GameLayers.View3D, new Vector3(ox + x, 0f, z0), new Vector3(w, 0.3f, d), m.Soil);
            int i = 0;
            for (float fx = 0.3f; fx < w - 0.1f; fx += 0.6f)
            {
                for (float fz = 0.3f; fz < d - 0.1f; fz += 0.6f, i++)
                {
                    float fh = 0.18f + (i % 3) * 0.08f;
                    Visual(bed, "Flower", GameLayers.View3D, new Vector3(ox + x + fx - 0.1f, 0.3f, z0 + fz - 0.1f),
                        new Vector3(0.2f, fh, 0.2f), i % 2 == 0 ? m.FlowerBed : m.Base.PlayerScarf);
                }
            }
            bed.AddComponent<ViewOnlyVisual>().showIn2D = false;

            // 2D: 가시 덤불 실루엣 (몸통 + 위쪽·옆쪽 가시). 맨 앞 깊이에 표시
            var thorns = new GameObject("Thorns2D");
            thorns.transform.SetParent(go.transform, false);
            const float spike = 0.42f;                 // 회전한 정사각형(마름모) 크기
            float bodyTop = h - spike * 0.7f;
            Visual(thorns, "Body", GameLayers.View2D, new Vector3(ox + x + 0.1f, 0f, Marker2DDepth), new Vector3(w - 0.2f, bodyTop, 0.05f), m.Thorn);
            for (float sx = 0.25f; sx <= w - 0.2f; sx += 0.5f)
                Spike(thorns, new Vector3(ox + x + sx, bodyTop, Marker2DDepth), spike, m.Thorn);
            for (float sy = 0.5f; sy < bodyTop; sy += 0.7f)
            {
                Spike(thorns, new Vector3(ox + x + 0.1f, sy, Marker2DDepth), spike * 0.8f, m.Thorn);
                Spike(thorns, new Vector3(ox + x + w - 0.1f, sy, Marker2DDepth), spike * 0.8f, m.Thorn);
            }
        }

        /// <summary>2D용 가시 하나 (z축으로 45° 돌린 얇은 정사각형 = 마름모).</summary>
        static void Spike(GameObject parent, Vector3 center, float size, Material mat)
        {
            var v = GameObject.CreatePrimitive(PrimitiveType.Cube);
            v.name = "Spike";
            v.layer = GameLayers.View2D;
            Object.DestroyImmediate(v.GetComponent<Collider>());
            v.transform.SetParent(parent.transform, false);
            v.transform.SetPositionAndRotation(center + new Vector3(0f, 0f, 0.025f), Quaternion.Euler(0f, 0f, 45f));
            v.transform.localScale = new Vector3(size, size, 0.05f);
            v.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>그림자 순찰자 (H2): 2D에서만 위험한 1×1 그림자가 x1~x2를 왕복. 3D에서는 깊이 z의 비둘기.</summary>
        static void ShadowPatroller(Room r, float ox, float x1, float x2, float z, Mats m)
        {
            var go = new GameObject("ShadowPatroller");
            go.transform.SetParent(r.transform, false);
            go.transform.position = new Vector3(ox + x1, 0f, z);

            var hz = go.AddComponent<Hazard>();
            hz.activeIn2D = true;
            hz.activeIn3D = false;
            hz.center = new Vector3(0f, 0.5f, 0f);
            hz.size = new Vector3(1f, 1f, 1f);

            var patrol = go.AddComponent<Patroller>();
            patrol.pointA = Vector3.zero;
            patrol.pointB = new Vector3(x2 - x1, 0f, 0f);
            patrol.speed = 2.5f;
            patrol.waitTime = 0.4f;

            var pigeon = Visual(go, "Pigeon3D", GameLayers.View3D, new Vector3(ox + x1 - 0.2f, 0f, z - 0.2f), new Vector3(0.4f, 0.35f, 0.4f), m.Pigeon);
            pigeon.AddComponent<ViewOnlyVisual>().showIn2D = false;
            Visual(go, "Shadow2D", GameLayers.View2D, new Vector3(ox + x1 - 0.5f, 0f, Marker2DDepth), new Vector3(1f, 1f, 0.05f), m.Shadow);
        }

        // ==================================================================
        // 도우미
        // ==================================================================
        static Room NewRoom(GameObject root, int index, string title, string hint, float ox, float width)
        {
            var go = new GameObject($"Room{index:00}");
            go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector3(ox, 0f, 0f);

            var room = go.AddComponent<Room>();
            room.title = title;
            room.hint = hint;
            room.boundsCenter = new Vector3(width * 0.5f, 5f, 0f);
            room.boundsSize = new Vector3(width, 40f, 24f);

            var spawn = new GameObject("Spawn");
            spawn.transform.SetParent(go.transform, false);
            spawn.transform.localPosition = new Vector3(1.5f, 0.1f, 0f);
            room.spawnPoint = spawn.transform;
            return room;
        }

        /// <summary>방 로컬 x 기준 블록. (x, y, z) = 최소 꼭짓점, (sx, sy, sz) = 크기.</summary>
        static GameObject B(Room r, float ox, string name, float x, float y, float z, float sx, float sy, float sz, Material mat) =>
            SandboxBuilder.Block(r.gameObject, name, new Vector3(ox + x, y, z), new Vector3(sx, sy, sz), mat);

        /// <summary>3D에서만 단단하고 보이는 오브젝트로 설정 (유리 등).</summary>
        static GameObject ThreeDOnly(GameObject block)
        {
            var d = block.GetComponent<DimensionObject>();
            d.solidIn2D = false;
            d.visibleIn2D = false;
            return block;
        }

        /// <summary>충돌 없는 표시용 상자 (layer로 3D/2D 중 어디에 보일지 결정).</summary>
        static GameObject Visual(GameObject parent, string name, int layer, Vector3 min, Vector3 size, Material mat)
        {
            var v = GameObject.CreatePrimitive(PrimitiveType.Cube);
            v.name = name;
            v.layer = layer;
            Object.DestroyImmediate(v.GetComponent<Collider>());
            v.transform.SetParent(parent.transform, false);
            v.transform.position = min + size * 0.5f;
            v.transform.localScale = size;
            v.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return v;
        }

        static bool OpenOrCreateScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            if (File.Exists(ScenePath))
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            else
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            return true;
        }

        static void AddToBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == ScenePath)) return;
            int index = scenes.FindIndex(s => s.path.EndsWith("Boot.unity"));
            scenes.Insert(index >= 0 ? index + 1 : 0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
