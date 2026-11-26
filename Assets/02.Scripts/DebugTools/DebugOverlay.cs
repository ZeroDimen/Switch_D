using SwitchD.Core;
using SwitchD.Player;
using SwitchD.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace SwitchD.DebugTools
{
    /// <summary>
    /// 디버그 표시 (T19, TechDesign 11장).
    ///  F1: 2D 충돌 범위(투영 프록시) 와이어프레임
    ///  F2: 플레이어 깊이 정보 (깊이 방향 선, 수치, 마지막 깊이 스냅 대상)
    ///  F3: 2D 모드에서 3D 카메라를 오른쪽 위 작은 창(PIP)으로 동시에 보기
    ///  F4: 전환 검증 결과 (실패 이유 + 걸린 오브젝트를 빨간 상자로 표시)
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class DebugOverlay : MonoBehaviour
    {
        public bool showProxies = false;
        public bool showDepthInfo = true;
        public bool showPip = false;
        public bool showSwitchCheck = true;
        public bool showHud = true;

        public Color proxyColor = new Color(0f, 0.9f, 1f, 0.9f);
        public Color depthColor = new Color(1f, 0.85f, 0.1f, 1f);
        public Color snapColor = new Color(0.3f, 1f, 0.4f, 1f);
        public Color blockerColor = new Color(1f, 0.2f, 0.2f, 1f);

        [Tooltip("F3 작은 창 위치/크기 (화면 비율)")]
        public Rect pipRect = new Rect(0.68f, 0.66f, 0.3f, 0.3f);
        [Tooltip("전환 실패 표시 유지 시간 (s)")]
        public float rejectDisplayTime = 3f;

        Material lineMaterial;
        PlayerMotor playerMotor;
        DepthSnapper snapper;
        SwitchValidator validator;
        ViewModeManager modes;
        GUIStyle style;

        string lastRejectReason;
        float lastRejectTime = float.NegativeInfinity;
        Rect camera3DRect;
        float camera3DDepth;
        bool pipActive;

        void OnEnable() => RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
        void OnDisable() => RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;

        void Start()
        {
            playerMotor = Object.FindAnyObjectByType<PlayerMotor>();
            if (playerMotor != null)
            {
                snapper = playerMotor.GetComponent<DepthSnapper>();
                validator = playerMotor.GetComponent<SwitchValidator>();
            }

            modes = ViewModeManager.Instance;
            if (modes != null)
            {
                modes.SwitchRejected += OnSwitchRejected;
                modes.ViewModeChanged += OnViewModeChanged;
                if (modes.camera3D != null)
                {
                    camera3DRect = modes.camera3D.rect;
                    camera3DDepth = modes.camera3D.depth;
                }
            }
        }

        void OnDestroy()
        {
            if (modes != null)
            {
                modes.SwitchRejected -= OnSwitchRejected;
                modes.ViewModeChanged -= OnViewModeChanged;
            }
            if (lineMaterial != null) Destroy(lineMaterial);
        }

        void OnSwitchRejected(ViewMode next, string reason)
        {
            lastRejectReason = reason;
            lastRejectTime = Time.unscaledTime;
        }

        void OnViewModeChanged(ViewMode mode)
        {
            lastRejectReason = null;
        }

        bool RejectVisible => showSwitchCheck && lastRejectReason != null && Time.unscaledTime - lastRejectTime < rejectDisplayTime;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f1Key.wasPressedThisFrame) showProxies = !showProxies;
            if (kb.f2Key.wasPressedThisFrame) showDepthInfo = !showDepthInfo;
            if (kb.f3Key.wasPressedThisFrame) showPip = !showPip;
            if (kb.f4Key.wasPressedThisFrame) showSwitchCheck = !showSwitchCheck;
        }

        // ------------------------------------------------------------------
        // F3: 3D 카메라 작은 창
        // ------------------------------------------------------------------
        void LateUpdate()
        {
            if (modes == null || modes.camera3D == null || modes.camera2D == null) return;
            var cam3D = modes.camera3D;
            bool wantPip = showPip && modes.Is2D;

            if (wantPip)
            {
                cam3D.enabled = true;
                cam3D.rect = pipRect;
                cam3D.depth = modes.camera2D.depth + 1f;
                pipActive = true;
            }
            else if (pipActive)
            {
                cam3D.rect = camera3DRect;
                cam3D.depth = camera3DDepth;
                cam3D.enabled = !modes.Is2D;
                pipActive = false;
            }
        }

        static ProjectionAxis Axis =>
            ViewModeManager.Instance != null ? ViewModeManager.Instance.Axis : ProjectionAxis.Default;

        // ------------------------------------------------------------------
        // 선 그리기 (URP: 카메라 렌더링이 끝난 뒤 GL로 그림)
        // ------------------------------------------------------------------
        void OnEndCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            bool drawBlockers = RejectVisible && validator != null && validator.LastBlockers.Count > 0;
            if (!showProxies && !showDepthInfo && !drawBlockers) return;
            if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView) return;
            if (!EnsureMaterial()) return;

            lineMaterial.SetPass(0);
            GL.PushMatrix();
            GL.LoadProjectionMatrix(cam.projectionMatrix);
            GL.modelview = cam.worldToCameraMatrix;
            GL.Begin(GL.LINES);

            var builder = ProjectionColliderBuilder.Instance;

            if (showProxies && builder != null)
            {
                GL.Color(proxyColor);
                foreach (var proxy in builder.Proxies)
                {
                    if (proxy == null || proxy.Box == null) continue;
                    DrawWireBox(proxy.transform, proxy.Box.center, proxy.Box.size);
                }
            }

            if (showDepthInfo && playerMotor != null && builder != null)
            {
                var axis = Axis;
                Vector3 p = playerMotor.transform.position + Vector3.up * 0.05f;
                GL.Color(depthColor);
                GL.Vertex(axis.WithDepth(p, builder.StageMinDepth));
                GL.Vertex(axis.WithDepth(p, builder.StageMaxDepth));
                GL.Vertex(p - axis.Right * 0.5f); GL.Vertex(p + axis.Right * 0.5f);
                GL.Vertex(p - axis.Forward * 0.5f); GL.Vertex(p + axis.Forward * 0.5f);

                // 마지막 깊이 스냅 대상의 원본을 초록 상자로
                if (snapper != null && snapper.LastSnapTarget != null && snapper.LastSnapTarget.Source != null)
                {
                    var src = snapper.LastSnapTarget.Source.collider3D;
                    if (src != null)
                    {
                        GL.Color(snapColor);
                        DrawWireBox(src.transform, src.center, src.size);
                    }
                }
            }

            if (drawBlockers)
            {
                GL.Color(blockerColor);
                foreach (var c in validator.LastBlockers)
                {
                    if (c is BoxCollider box) DrawWireBox(box.transform, box.center, box.size);
                    else if (c != null) DrawWireBounds(c.bounds);
                }
            }

            GL.End();
            GL.PopMatrix();
        }

        static void DrawWireBox(Transform t, Vector3 center, Vector3 size)
        {
            Vector3 e = size * 0.5f;
            var c = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                c[i] = t.TransformPoint(center + new Vector3(
                    (i & 1) == 0 ? -e.x : e.x,
                    (i & 2) == 0 ? -e.y : e.y,
                    (i & 4) == 0 ? -e.z : e.z));
            }
            DrawEdges(c);
        }

        static void DrawWireBounds(Bounds b)
        {
            var c = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                c[i] = b.center + new Vector3(
                    (i & 1) == 0 ? -b.extents.x : b.extents.x,
                    (i & 2) == 0 ? -b.extents.y : b.extents.y,
                    (i & 4) == 0 ? -b.extents.z : b.extents.z);
            }
            DrawEdges(c);
        }

        static readonly int[] Edges = { 0, 1, 2, 3, 4, 5, 6, 7, 0, 2, 1, 3, 4, 6, 5, 7, 0, 4, 1, 5, 2, 6, 3, 7 };

        static void DrawEdges(Vector3[] c)
        {
            for (int i = 0; i < Edges.Length; i += 2)
            {
                GL.Vertex(c[Edges[i]]);
                GL.Vertex(c[Edges[i + 1]]);
            }
        }

        bool EnsureMaterial()
        {
            if (lineMaterial != null) return true;
            var shader = Shader.Find("Hidden/Internal-Colored");
            if (shader == null) return false;
            lineMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            lineMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            lineMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            lineMaterial.SetInt("_Cull", (int)CullMode.Off);
            lineMaterial.SetInt("_ZWrite", 0);
            lineMaterial.SetInt("_ZTest", (int)CompareFunction.Always); // 벽 뒤에 있어도 보이게
            return true;
        }

        // ------------------------------------------------------------------
        // 화면 텍스트
        // ------------------------------------------------------------------
        void OnGUI()
        {
            if (!showHud) return;
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 16, richText = true };

            string mode = modes == null ? "?" : (modes.Is2D ? "<color=#d0d0d0>2D (판타지)</color>" : "<color=#9fd0ff>3D (현실)</color>");
            string text = $"시점: <b>{mode}</b>   [R] 전환   [F1] 2D 충돌 {OnOff(showProxies)}   [F2] 깊이 {OnOff(showDepthInfo)}   [F3] 3D 작은 창 {OnOff(showPip)}   [F4] 전환 검증 {OnOff(showSwitchCheck)}";

            if (showDepthInfo && playerMotor != null)
            {
                var axis = Axis;
                Vector3 p = playerMotor.transform.position;
                string snap = snapper != null && snapper.LastSnapTarget != null && snapper.LastSnapTarget.Source != null
                    ? snapper.LastSnapTarget.Source.name : "-";
                text += $"\n깊이 {axis.Depth(p):0.00}   가로 {axis.Horizontal(p):0.00}   높이 {p.y:0.00}   접지 {(playerMotor.IsGrounded ? "O" : "X")}   마지막 깊이 스냅: {snap}";
            }

            if (RejectVisible)
                text += $"\n<color=#ff6b6b>전환 불가: {lastRejectReason}</color>";

            var rect = new Rect(12, 10, 1200, 90);
            var shadow = new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height);
            var prev = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.7f);
            GUI.Label(shadow, StripColor(text), style);
            GUI.color = prev;
            GUI.Label(rect, text, style);
        }

        static string OnOff(bool v) => v ? "ON" : "OFF";

        static string StripColor(string s) =>
            System.Text.RegularExpressions.Regex.Replace(s, "<color=[^>]+>|</color>", "");
    }
}
