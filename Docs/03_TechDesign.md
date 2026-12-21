# 03. 기술 설계 (Unity)

- 엔진: **Unity 6000.5.10f1**, URP 17.5 (`PC_RPAsset` 사용), Input System 1.20
- 언어: C#, 네임스페이스 `SwitchD.*`
- 목표 성능: 1080p 60fps (중급 PC 기준)

> 설계 목표: **하나의 레벨 데이터에서 3D와 2D를 모두 만들어 낸다.** 레벨을 3D와 2D로 따로 만들지 않는다. 그래야 스케일이 자동으로 일치하고, 1인 개발로도 레벨 수정 비용이 낮다.

---

## 1. 전체 구조

```
                ┌───────────────────────┐
  R 입력 ─────▶ │   ViewModeManager      │ ── OnViewModeChanged(ViewMode) ──┐
                │  - 현재 모드 / 전환 상태 │                                    │
                │  - SwitchValidator 호출 │                                    ▼
                └──────────┬────────────┘                 ┌──────────────────────────┐
                           │                              │ 구독자                    │
             ┌─────────────┼──────────────┐               │ - PlayerController        │
             ▼             ▼              ▼               │ - DimensionObject (전부)   │
   TransitionDirector  CameraRig3D   Camera2DFollow       │ - HUD / Audio            │
   (연출·시간 정지)    (3D 카메라)    (2D 카메라, 픽셀 스냅)  └──────────────────────────┘
```

### 1.1 레벨 오브젝트 한 개의 구성

```
StreetLamp (DimensionObject)          ← 루트: 위치·속성
 ├─ Model3D      [Layer: View3D]       ← 로우폴리 모델 (3D 카메라만 렌더)
 ├─ Collider3D   [Layer: World3D]      ← 3D 충돌용 BoxCollider
 └─ Sprite2D     [Layer: View2D]       ← 도트 스프라이트 (2D 카메라만 렌더)

(2D 충돌체는 ProjectionColliderBuilder가 별도 루트에 자동 생성)
```

## 2. 레이어와 충돌 매트릭스 `[확정]`

| 레이어 | 용도 |
|---|---|
| `Player` | 플레이어 루트 (CharacterController) |
| `World3D` | 3D 충돌체 |
| `World2D` | 2D용 **투영 프록시 충돌체** (깊이 방향으로 길게 늘린 박스) |
| `View3D` | 3D 모델 렌더링 전용 (충돌 없음) |
| `View2D` | 2D 스프라이트 렌더링 전용 (충돌 없음) |
| `Trigger` | 체크포인트, 전환 금지 구역 등 |

충돌 대상 전환은 플레이어의 `CharacterController.excludeLayers`를 바꿔서 처리한다.

| 모드 | 플레이어가 충돌하는 레이어 |
|---|---|
| 3D | World3D, Trigger |
| 2D | World2D, Trigger |

## 3. 페즈식 2D 충돌: 투영 프록시 방식 `[확정]`

### 3.1 아이디어
2D 모드에서 "깊이를 무시한다"는 것은, **모든 충돌체를 깊이 방향으로 무한히 늘린 것**과 같다.
그래서 2D용 충돌체를 따로 만들되, X·Y 크기는 원본과 같고 깊이(Z)만 스테이지 전체를 덮도록 길게 만든다. 이렇게 하면:

- 물리 엔진(PhysX)과 플레이어 컨트롤러를 **3D/2D 하나로 공유** → 점프 감각이 두 시점에서 완전히 같음
- 2D 전용 물리(Physics2D)와의 동기화 문제가 없음
- 플레이어의 Z 위치와 관계없이 화면에 겹쳐 보이는 모든 발판을 밟을 수 있음

### 3.2 ProjectionColliderBuilder
- 스테이지 로드 시(또는 에디터 메뉴로 미리 굽기) `solidIn2D == true`인 모든 `DimensionObject`의 3D 박스 바운즈를 읽어 프록시 생성.
- 프록시: `BoxCollider`, Layer `World2D`, 위치 `(bounds.center.x, bounds.center.y, stageCenterZ)`, 크기 `(bounds.size.x, bounds.size.y, stageDepth + 여유 10m)`.
- 각 프록시는 `ProjectionProxy` 컴포넌트로 **원본 DimensionObject를 참조** (깊이 조회용).
- 움직이는 오브젝트(밀 수 있는 상자 등)는 움직일 때 프록시 X·Y를 갱신.
- 판타지 전용 오브젝트는 3D 충돌체가 없고 프록시만 있음. 현실 전용은 반대.

### 3.3 방향 파라미터화 (4방향 확장 대비)
코드 어디에서도 `position.z`를 직접 "깊이"로 쓰지 않는다. 스테이지가 가진 `ProjectionAxis`로 계산한다.

```csharp
public readonly struct ProjectionAxis
{
    public readonly Vector3 Forward; // 2D 카메라가 바라보는 방향 (데모: Vector3.forward 고정)
    public readonly Vector3 Right;   // 2D 화면의 오른쪽
    public float Depth(Vector3 p)      => Vector3.Dot(p, Forward);
    public float Horizontal(Vector3 p) => Vector3.Dot(p, Right);
}
```
- 데모: 스테이지당 하나의 축 고정.
- 추후 4방향: 전환 순간 3D 카메라 방향을 90° 단위로 스냅 → 해당 축으로 프록시를 다시 빌드 (방 단위라 오브젝트 수가 적어 즉시 가능).

## 4. 깊이 스냅 (보이는 곳에 선다)

`DepthSnapper` — 2D 모드에서 플레이어가 **착지한 프레임**에 실행.

1. 발 밑으로 얇은 `Physics.OverlapBox` (World2D) → 밟고 있는 프록시들 수집.
2. 각 프록시의 원본 오브젝트 깊이 범위 `[minZ, maxZ]` 조회.
3. 선택 규칙
   - 현재 플레이어 깊이가 어느 범위 안에 있으면 → **그대로 유지**
   - 아니면 → **카메라에 가장 가까운(앞쪽) 오브젝트** 선택
4. 플레이어 깊이를 선택된 범위 안으로 이동 (범위 중앙 또는 가장 가까운 지점으로 클램프).
   - `CharacterController` 사용 시 위치를 직접 바꾼 뒤 `Physics.SyncTransforms()` 호출.
5. 2D 화면에서는 보이지 않는 변화이므로 연출 없음. 디버그 모드에서만 표시.

> 공중에 있는 동안에는 깊이를 바꾸지 않는다 (마지막 착지 깊이 유지).

## 5. 전환 검증 (SwitchValidator)

캡슐 검사는 스킨 두께(0.02m)만큼 줄여서 수행한다 (밟고 있는 바닥과의 접촉을 겹침으로 오인하지 않도록).

### 5.1 3D → 2D
```
if OverlapCapsule(플레이어 캡슐, World2D 레이어) 결과가 있음 → 실패
else → 성공
```
예: 3D에서 벽 바로 앞(카메라 쪽)에 서 있으면, 그 벽의 프록시가 플레이어와 겹쳐 실패.

### 5.2 2D → 3D
```
if 현재 위치에서 OverlapCapsule(World3D) 비어 있음 → 성공
else
    깊이를 ±0.5m 간격으로 가까운 순서대로 탐색 (스테이지 깊이 범위 내)
      조건: 겹침 없음 && (공중 상태였거나, 발 밑 0.1m 안에 World3D 바닥 있음)
    찾으면 → 그 깊이로 이동 후 성공
    못 찾으면 → 실패 (2D 유지)
```

### 5.3 전환 금지 구역
`NoSwitchZone` 트리거 안에서는 검증 전에 즉시 실패 처리 (피드백 종류만 다르게).

## 6. 플레이어

### 6.1 구성
```
Player [Layer: Player]
 ├─ CharacterController (radius 0.35, height 1.8, skinWidth 0.02)
 ├─ PlayerInputReader   ← Input System 이벤트 → 값
 ├─ PlayerMotor         ← 속도·중력·점프·코요테·버퍼 (모드 무관 공통)
 ├─ PlayerController    ← 모드별 입력 해석, excludeLayers 전환
 ├─ DepthSnapper
 ├─ Visual3D  [View3D]  ← 3D 모델 + Animator
 └─ Visual2D  [View2D]  ← SpriteRenderer + Animator
```

### 6.2 모드별 입력 해석
| 모드 | 이동 벡터 계산 |
|---|---|
| 3D | 입력(x, y)를 3D 카메라의 수평 forward/right 기준으로 변환 |
| 2D | `axis.Right * input.x` 만 사용. 깊이 방향 속도는 0으로 고정 |

수치는 GDD 6.1을 따른다: 이동 5 m/s, 중력 25 m/s², 점프 초속 = √(2·25·2.2) ≈ **10.5 m/s**.

### 6.3 Input System 설정
기존 `Assets/InputSystem_Actions.inputactions`의 `Player` 맵을 사용하고 다음을 추가/수정한다.

| 액션 | 바인딩 | 비고 |
|---|---|---|
| `SwitchView` (Button) | `<Keyboard>/r`, `<Gamepad>/buttonNorth` | **신규 추가** |
| `Interact` | `<Keyboard>/e`, `<Gamepad>/buttonWest` | 기본 템플릿의 Hold 인터랙션은 제거(즉시 반응) |
| `Restart` (Button) | `<Keyboard>/backspace` (Hold 0.6s), `<Gamepad>/select` (Hold) | 신규 |
| `Move`, `Look`, `Jump` | 템플릿 기본값 사용 | |

"Generate C# Class" 옵션으로 래퍼 클래스를 생성해 사용.

## 7. 카메라와 렌더링

### 7.1 카메라 2대 구성

| | Cam3D | Cam2D |
|---|---|---|
| 투영 | Perspective (FOV 50) | Orthographic, size = 270 / 16 / 2 = **8.4375** |
| Culling Mask | View3D (+UI 제외) | View2D |
| 그림자 / 후처리 | 켬 (실시간 그림자, SSAO) | **끔** — `renderShadows = false`, `renderPostProcessing = false`, 렌더러 `PC_Renderer_2D` (PC_Renderer 복사본에서 SSAO 끔, 에디터 메뉴가 자동 생성) |
| 출력 | 화면 | **RenderTexture 480×270** (Filter: Point, 깊이 버퍼 포함) |
| 이동 | 3인칭 궤도 카메라 (마우스), 벽 충돌 시 당김 | 플레이어 추적, 위치를 1/16 유닛 단위로 반올림(픽셀 스냅) |
| 방향 | 자유 | `ProjectionAxis.Forward` 고정 |

- Cam2D의 RenderTexture는 Screen Space 캔버스의 `RawImage`로 화면 전체에 출력 (정수 배율 + 레터박스는 `PixelRenderTarget` 스크립트에서 계산).
- 이 `RawImage`의 머티리얼이 **흑백 4톤 필터**(7.3)를 적용한다.
- 비활성 모드의 카메라는 `enabled = false`로 꺼서 비용 절약 (전환 연출 중에만 둘 다 켬).

### 7.2 2D 스프라이트 정렬과 깊이 톤
- 스프라이트는 원본 오브젝트와 같은 X·Y·**Z**에 배치 → 정사영 카메라가 Z 거리로 자동 정렬(앞쪽 물체가 위에 그려짐).
- 플레이어 스프라이트는 Sorting Order를 높게 해 항상 맨 위.
- 깊이 톤(아트 가이드 3.3): `DepthTint`가 플레이어 깊이 기준으로 각 스프라이트의 색을 `MaterialPropertyBlock`으로 조정. 착지 시(깊이 스냅 후)에만 갱신.
- 스프라이트 머티리얼: URP `Sprite-Unlit-Default`.

### 7.3 2D 흑백 4톤 필터 (Grayscale4Tone)

GDD 4.4 / 아트 가이드 3.2.1 구현.

```hlsl
// 입력: 480×270 RenderTexture (Point 샘플링)
float  L   = dot(color.rgb, float3(0.299, 0.587, 0.114)); // 밝기
int    idx = min(3, (int)floor(saturate(L) * 4));          // 0~3 단계
float3 outColor = _Tone[idx];                              // 4톤 팔레트
outColor = lerp(color.rgb, outColor, _Strength);           // 전환 연출용 (0=원본, 1=흑백)
```

- **저해상도 RT 단계에서** 처리 → 화면에 확대되기 전 픽셀 단위로 확정되어 경계가 번지지 않음.
- 팔레트는 머티리얼 프로퍼티 `_Tone0~3` (아트 가이드 3.2.1 값). 나중에 바꿀 때 셰이더 수정 불필요.
- `_Strength`를 전환 연출(8장)에서 0→1(3D→2D), 1→0(2D→3D)으로 애니메이션.
- 깊이 톤(7.2 DepthTint)은 필터 **이전**에 스프라이트 밝기를 올려 처리 → 필터가 한 톤 위로 양자화.
- 구현 `[완료]`: HLSL 셰이더 `Assets/05.Shaders/Grayscale4Tone.shader` (`SwitchD/Grayscale4Tone`), 머티리얼 `M_Grayscale4Tone.mat`. 경계 밝기는 `_Thresholds` (기본 0.25 / 0.5 / 0.75, 감마 공간 밝기 기준).
- 출력 `[완료]`: `PixelRenderTarget` (Camera2D에 부착) — 480×270 RT, 정수 배율 RawImage, 검은 레터박스. 출력 캔버스는 실행 중에만 생성.

### 7.3.1 2D 스프라이트 배치 `[완료, 임시 타일]`
- 블록마다 2D 화면 크기(가로×높이)에 맞춰 도트 타일을 반복(Tiled)해 깐다: 맨 윗줄 = 윗면 타일, 나머지 = 채움 타일.
- 스프라이트는 블록 **앞면 깊이**에 놓고, 2D 카메라가 깊이 순서대로 겹쳐 그린다. 정렬 순서: 지형 0 / 표시물(덩굴·가시·그림자) 10 / 플레이어 100.
- 외형 종류(TileStyle): Ground(흙·풀), Stone(성벽), Wood(판자), Dark(막는 기둥), Chest(상자). 그레이박스 색(머티리얼)으로 자동 선택.
- 2D 카메라는 이제 **View2D만** 그린다 (3D 모델 임시 렌더 종료).
- 코드: `Editor/Sprite2DKit.cs`, `Editor/SpriteImportRules.cs`(임포트 자동 설정), `Player/PlayerSprite2D.cs`.
- 남은 일: 깊이 톤(먼 물체 한 톤 밝게, DepthTint), 플레이어 애니메이션(T38), 정식 타일(T37), 4방향 회전 시 축별 배치.
- 프로토타입 단계(지금)는 2D 카메라가 3D 모델을 임시로 그리므로, 필터를 미리 붙여 보면 "흑백 2D" 느낌을 일찍 확인할 수 있다 (M3 이전 선택 사항).

### 7.4 2D 도트 품질 체크리스트
- [ ] 스프라이트 Import: PPU 16, Point, Compression None, Pivot Bottom
- [ ] Cam2D 위치 픽셀 스냅, 스프라이트 위치도 1/16 그리드
- [ ] RenderTexture Point 필터, 안티에일리어싱 끔
- [ ] Cam2D에 후처리 끄기 (블룸 등이 도트를 뭉갬)
- [ ] Cam2D 그림자 끄기 + SSAO 없는 2D 전용 렌더러 (`PC_Renderer_2D`) — **프로토타입에 적용 완료**
- [ ] 스프라이트 머티리얼은 Unlit (조명·그림자 영향 없음)
- [ ] 흑백 4톤 필터가 RT 해상도에서 적용되는지 (확대 후 적용 금지)

## 8. 전환 연출 (TransitionDirector)

| 시간 | 3D → 2D | 구현 |
|---|---|---|
| 0.00 | `Time.timeScale = 0`, 입력 잠금 | 연출은 `unscaledDeltaTime` 사용 |
| 0.00~0.25 | Cam3D가 2D 방향 측면으로 회전·이동, 원근→정사영 | 투영 행렬 보간: `Matrix4x4` 각 요소 Lerp (원근 ↔ 정사영) |
| 0.20~0.40 | 모자이크 증가 + **흑백 필터 `_Strength` 0→1** (색이 빠짐) | URP **Full Screen Pass Renderer Feature** + Shader Graph 모자이크 셰이더 (`_CellSize`, `_Blend` 애니메이션) |
| 0.40 | Cam3D 끄고 Cam2D RenderTexture 표시 | |
| 0.40~0.50 | 모자이크 감소하며 도트 화면 정착 | 같은 셰이더를 2D 출력 위에 적용 |
| 0.50 | `timeScale = 1`, 입력 해제, 쿨다운 0.2s | `OnViewModeChanged` 발생 |

2D → 3D는 역순. **프로토타입(M1)은 즉시 전환**으로 만들고 연출은 M3에서 추가한다.

> 시간 정지 중 플레이어의 속도는 `PlayerMotor`가 보관하고 있다가 재개 시 그대로 사용 (2D 전환 시 깊이 성분만 0).

## 9. 월드 오브젝트

### 9.1 DimensionObject
```csharp
public class DimensionObject : MonoBehaviour
{
    [Header("존재")]
    public bool visibleIn3D = true;
    public bool visibleIn2D = true;
    [Header("충돌")]
    public bool solidIn3D = true;
    public bool solidIn2D = true;
    [Header("참조")]
    public GameObject model3D;
    public GameObject sprite2D;
    public BoxCollider collider3D;

    // OnViewModeChanged 구독: 필요시 상태 연출(반짝임 등)만 처리.
    // 렌더링 분리는 카메라 Culling Mask가, 충돌 분리는 레이어가 담당하므로 대부분 아무것도 안 해도 됨.
}
```
GDD 5장의 분류는 이 플래그 조합의 **프리셋**(ScriptableObject `DimensionPreset`)으로 제공.

### 9.2 상호작용 / 연동
- `Interactable` (추상): `CanInteract(ViewMode)`, `Interact()`. 사용 가능한 시점을 명시.
- `LinkedState`: 두 오브젝트를 하나의 상태(bool/int)로 묶음. 예) 가로등(3D, Interactable) ↔ 마법 등불·어둠 장벽(2D, 상태 반영).
- `PushableBox`: 3D에서만 밀림 (그리드 1m 단위 이동, 0.2초 트윈). 이동 후 프록시 갱신.

### 9.3 방(Room)과 리셋
- `Room`: 경계 트리거, 체크포인트 위치, 방 안의 리셋 대상 목록 보관.
- 낙사/재시작 시 `Room.ResetRoom()` → 플레이어 위치·모드, 상자, 연동 상태를 초기값으로.
- 세이브: 마지막 방 ID와 해금 정보만 JSON으로 `Application.persistentDataPath`에 저장.

## 10. 폴더 구조

기존 폴더(`01.Scenes`, `02.Scripts`, `03.Prefabs`, `Settings`)를 유지하며 확장한다.

```
Switch_D/
├─ Docs/                       ← 이 문서들 (Assets 밖 → Unity가 임포트하지 않음)
└─ Assets/
   ├─ 01.Scenes/   Boot, MainMenu, Stage01, Sandbox_Projection(테스트)
   ├─ 02.Scripts/
   │   ├─ Core/        GameManager, ViewModeManager, ViewMode, ProjectionAxis, GameEvents
   │   ├─ Player/      PlayerController, PlayerMotor, PlayerInputReader, DepthSnapper, SwitchValidator
   │   ├─ World/       DimensionObject, ProjectionColliderBuilder, ProjectionProxy,
   │   │               Interactable, LinkedState, PushableBox, NoSwitchZone, Room, Checkpoint
   │   ├─ CameraFX/    CameraRig3D, Camera2DFollow, TransitionDirector, PixelRenderTarget, DepthTint
   │   ├─ UI/          HUDView, PauseMenu
   │   ├─ DebugTools/  ProjectionGizmos, DebugOverlay
   │   └─ Editor/      GridSnapTool, BakeProjectionMenu
   ├─ 03.Prefabs/   Player, Env/, Props/, Gimmicks/
   ├─ 04.Art/
   │   ├─ 3D/  Models/, Materials/, Textures/(팔레트)
   │   └─ 2D/  Sprites/, Animations/, Palettes/
   ├─ 05.Shaders/   Grayscale4Tone.shader, M_Grayscale4Tone.mat, (Mosaic — T41)
   ├─ 06.Audio/     BGM/, SFX/
   ├─ 07.Data/      DimensionPresets/, StageData/
   └─ Settings/     (URP 에셋)
```

## 11. 디버그 도구 (초기부터 만들 것)

| 키 | 기능 |
|---|---|
| F1 | 투영 프록시 와이어프레임 표시 (3D 화면에서 2D 충돌 범위 확인) |
| F2 | 플레이어 현재 깊이 / 마지막 스냅 대상 표시 |
| F3 | 2D 모드에서 3D 카메라를 PIP(작은 창)로 동시에 보기 |
| F4 | 전환 검증 결과 로그 (실패 원인 오브젝트 하이라이트) |

> 페즈식 압축은 "보이지 않는 깊이"를 다루므로, F1·F3가 없으면 레벨 제작과 버그 추적이 매우 어렵다.

## 12. 테스트

Unity Test Framework (이미 설치됨)로 핵심 규칙만 자동화한다.

- `DepthSnapperTests`: 겹친 발판 중 현재 깊이 유지 / 앞쪽 우선 규칙
- `SwitchValidatorTests`: 벽 앞 3D→2D 실패, 2D→3D 깊이 탐색 성공·실패
- `ProjectionBuilderTests`: 프록시 크기·위치가 원본 바운즈와 일치
- 수동 테스트 씬 `Sandbox_Projection`: 모든 기믹의 최소 사례를 한 곳에 배치

## 13. 버전 관리

- 이미 git 저장소 + Unity용 `.gitignore` 존재.
- **Git LFS 추가 권장**: `.gitattributes`에 `*.fbx *.png *.psd *.aseprite *.wav *.ogg *.mp3 *.blend` 등록.
- Unity 설정: Version Control Mode = Visible Meta Files, Asset Serialization = Force Text (기본값 확인).
- 커밋 단위: 기능 하나 또는 방 하나.

---

## 변경 이력
| 날짜 | 버전 | 내용 |
|---|---|---|
| 2026-11-26 | 0.1 | 최초 작성 |
| 2026-11-26 | 0.2 | 2D 흑백 4톤 필터(7.3) 추가, 전환 연출 갱신 |
| 2026-11-26 | 0.3 | 2D 카메라 그림자·SSAO 끔, 2D 전용 렌더러 (7.1, 7.4) |
| 2026-11-30 | 0.4 | 흑백 필터·픽셀 출력·2D 스프라이트 배치 구현 반영 (7.3, 7.3.1) |
