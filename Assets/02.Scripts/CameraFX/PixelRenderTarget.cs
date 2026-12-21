using SwitchD.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SwitchD.CameraFX
{
    /// <summary>
    /// 2D 도트 출력 (T39, TechDesign 7.1·7.3).
    ///  - 2D 카메라를 480×270 렌더 텍스처(Point 필터)에 그린다
    ///  - 화면에는 RawImage로 정수 배율 확대 + 남는 곳은 검은 여백(레터박스)
    ///  - RawImage 머티리얼 = 흑백 4톤 필터 (Grayscale4Tone, T54)
    /// 출력용 캔버스와 검은 배경 카메라는 실행 중에만 만들어진다 (씬에 저장되지 않음).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class PixelRenderTarget : MonoBehaviour
    {
        [Header("내부 해상도")]
        public int width = 480;
        public int height = 270;

        [Header("출력")]
        [Tooltip("흑백 4톤 필터 머티리얼 (SwitchD/Grayscale4Tone). 비우면 셰이더로 새로 만듦")]
        public Material outputMaterial;
        [Tooltip("흑백 필터 강도. 0 = 원본 색, 1 = 4톤 흑백")]
        [Range(0f, 1f)] public float grayscaleStrength = 1f;
        public Color letterboxColor = Color.black;

        public RenderTexture Texture => renderTexture;

        static readonly int StrengthId = Shader.PropertyToID("_Strength");

        Camera cam;
        RenderTexture renderTexture;
        Material runtimeMaterial;
        GameObject outputRoot;
        Canvas canvas;
        RawImage screenImage;
        Camera clearCamera;
        ViewModeManager modes;
        float appliedStrength = -1f;

        void Awake()
        {
            cam = GetComponent<Camera>();

            renderTexture = new RenderTexture(width, height, 24)
            {
                name = "Pixel2D_RT",
                filterMode = FilterMode.Point,
                antiAliasing = 1,
                useMipMap = false,
            };
            renderTexture.Create();
            cam.targetTexture = renderTexture;

            if (outputMaterial != null) runtimeMaterial = new Material(outputMaterial);
            else
            {
                var shader = Shader.Find("SwitchD/Grayscale4Tone");
                if (shader != null) runtimeMaterial = new Material(shader);
            }

            BuildOutput();
        }

        void Start()
        {
            modes = ViewModeManager.Instance;
            if (modes != null)
            {
                modes.ViewModeChanged += Apply;
                Apply(modes.Current);
            }
            else Apply(ViewMode.TwoD);
        }

        void BuildOutput()
        {
            outputRoot = new GameObject("[Pixel2D_Output]");

            // 아무것도 그리지 않고 화면만 검게 지우는 카메라 (2D일 때만)
            clearCamera = new GameObject("ClearCamera").AddComponent<Camera>();
            clearCamera.transform.SetParent(outputRoot.transform, false);
            clearCamera.cullingMask = 0;
            clearCamera.clearFlags = CameraClearFlags.SolidColor;
            clearCamera.backgroundColor = letterboxColor;
            clearCamera.depth = -100f;

            canvas = new GameObject("Canvas").AddComponent<Canvas>();
            canvas.transform.SetParent(outputRoot.transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -100; // HUD 등 다른 UI보다 아래
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;

            var letterbox = new GameObject("Letterbox").AddComponent<RawImage>();
            letterbox.transform.SetParent(canvas.transform, false);
            letterbox.color = letterboxColor;
            letterbox.raycastTarget = false;
            var lr = letterbox.rectTransform;
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = Vector2.one;
            lr.offsetMin = Vector2.zero;
            lr.offsetMax = Vector2.zero;

            screenImage = new GameObject("Screen2D").AddComponent<RawImage>();
            screenImage.transform.SetParent(canvas.transform, false);
            screenImage.texture = renderTexture;
            screenImage.material = runtimeMaterial;
            screenImage.raycastTarget = false;
            var sr = screenImage.rectTransform;
            sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 0.5f);
            sr.pivot = new Vector2(0.5f, 0.5f);
            sr.anchoredPosition = Vector2.zero;

            UpdateLayout();
        }

        void Apply(ViewMode mode)
        {
            bool on = mode == ViewMode.TwoD;
            if (canvas != null) canvas.enabled = on;
            if (clearCamera != null) clearCamera.enabled = on;
        }

        void Update()
        {
            UpdateLayout();
            if (runtimeMaterial != null && !Mathf.Approximately(appliedStrength, grayscaleStrength))
            {
                runtimeMaterial.SetFloat(StrengthId, grayscaleStrength);
                appliedStrength = grayscaleStrength;
            }
        }

        /// <summary>화면에 들어가는 가장 큰 정수 배율로 확대 (화면이 480×270보다 작으면 비율 유지 축소).</summary>
        void UpdateLayout()
        {
            if (screenImage == null) return;
            float fit = Mathf.Min(Screen.width / (float)width, Screen.height / (float)height);
            float scale = fit >= 1f ? Mathf.Floor(fit) : fit;
            screenImage.rectTransform.sizeDelta = new Vector2(width * scale, height * scale);
        }

        /// <summary>전환 연출에서 흑백 강도를 바꿀 때 사용 (M3 T41).</summary>
        public void SetGrayscaleStrength(float strength) => grayscaleStrength = Mathf.Clamp01(strength);

        void OnDestroy()
        {
            if (modes != null) modes.ViewModeChanged -= Apply;
            if (cam != null) cam.targetTexture = null;
            if (renderTexture != null)
            {
                renderTexture.Release();
                Destroy(renderTexture);
            }
            if (runtimeMaterial != null) Destroy(runtimeMaterial);
            if (outputRoot != null) Destroy(outputRoot);
        }
    }
}
