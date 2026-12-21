using SwitchD.Core;
using SwitchD.Player;
using SwitchD.World;
using UnityEngine;

namespace SwitchD.CameraFX
{
    /// <summary>
    /// 전환 실패 피드백 (T18, GDD 4.3): 화면 살짝 흔들림 + "덜컥" 소리 + 캐릭터 붉은 깜빡임.
    /// 소리는 임시로 코드에서 만든 효과음을 사용 (M3에서 실제 효과음으로 교체).
    /// 카메라 스크립트들이 매 프레임 위치를 새로 정하므로, 이 스크립트는 그 뒤에 흔들림만 더한다.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class SwitchFeedback : MonoBehaviour
    {
        [Header("흔들림")]
        public float shakeDuration = 0.18f;
        public float shakeAmplitude = 0.12f;

        [Header("깜빡임")]
        public float flashDuration = 0.3f;
        public Color flashColor = new Color(1f, 0.25f, 0.2f);

        [Header("소리")]
        [Tooltip("비우면 임시 효과음을 코드로 생성")]
        public AudioClip rejectClip;
        [Range(0f, 1f)] public float volume = 0.6f;

        ViewModeManager modes;
        AudioSource audioSource;
        Renderer[] playerRenderers = new Renderer[0];
        SpriteRenderer[] playerSprites = new SpriteRenderer[0];
        MaterialPropertyBlock block;
        float shakeTimer, flashTimer;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        void Start()
        {
            modes = ViewModeManager.Instance;
            if (modes != null) modes.SwitchRejected += OnSwitchRejected;
            Hazard.PlayerHit += OnHazardHit;

            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            if (rejectClip == null) rejectClip = CreateThunkClip();

            var player = Object.FindAnyObjectByType<PlayerController>();
            if (player != null && player.visualRoot != null)
                playerRenderers = player.visualRoot.GetComponentsInChildren<Renderer>();
            if (player != null)
                playerSprites = player.GetComponentsInChildren<SpriteRenderer>(true);
            block = new MaterialPropertyBlock();
        }

        void OnDestroy()
        {
            if (modes != null) modes.SwitchRejected -= OnSwitchRejected;
            Hazard.PlayerHit -= OnHazardHit;
        }

        void OnHazardHit(Hazard hazard)
        {
            shakeTimer = shakeDuration * 1.5f;
            if (rejectClip != null) audioSource.PlayOneShot(rejectClip, volume);
        }

        void OnSwitchRejected(ViewMode next, string reason)
        {
            shakeTimer = shakeDuration;
            flashTimer = flashDuration;
            if (rejectClip != null) audioSource.PlayOneShot(rejectClip, volume);
        }

        void LateUpdate()
        {
            // ---- 흔들림 ----
            if (shakeTimer > 0f && modes != null)
            {
                shakeTimer -= Time.unscaledDeltaTime;
                var cam = modes.Is2D ? modes.camera2D : modes.camera3D;
                if (cam != null)
                {
                    float k = Mathf.Clamp01(shakeTimer / shakeDuration);
                    Vector2 r = Random.insideUnitCircle * shakeAmplitude * k;
                    Vector3 offset = cam.transform.right * r.x + cam.transform.up * r.y;
                    if (modes.Is2D) // 2D는 픽셀 단위로
                        offset = cam.transform.right * Mathf.Round(r.x * 16f) / 16f + cam.transform.up * Mathf.Round(r.y * 16f) / 16f;
                    cam.transform.position += offset;
                }
            }

            // ---- 깜빡임 ----
            if (flashTimer > 0f)
            {
                flashTimer -= Time.unscaledDeltaTime;
                bool on = flashTimer > 0f && ((int)(flashTimer * 20f)) % 2 == 0;
                foreach (var r in playerRenderers)
                {
                    if (r == null) continue;
                    if (on)
                    {
                        r.GetPropertyBlock(block);
                        block.SetColor(BaseColorId, flashColor);
                        r.SetPropertyBlock(block);
                    }
                    else r.SetPropertyBlock(null);
                }
                // 2D 도트는 흑백이라 색 대신 깜빡임(보였다 안 보였다)으로 표시
                foreach (var s in playerSprites)
                    if (s != null) s.enabled = !on;
            }
        }

        /// <summary>낮게 떨어지는 짧은 "덜컥" 소리 (0.15초).</summary>
        static AudioClip CreateThunkClip()
        {
            const int rate = 44100;
            int length = (int)(rate * 0.15f);
            var data = new float[length];
            float phase = 0f;
            var rng = new System.Random(7);
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)rate;
                float freq = Mathf.Lerp(170f, 70f, t / 0.15f);
                phase += 2f * Mathf.PI * freq / rate;
                float env = Mathf.Exp(-t * 28f);
                float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 90f) * 0.35f;
                data[i] = (Mathf.Sin(phase) * 0.8f + noise) * env;
            }
            var clip = AudioClip.Create("SwitchReject_Temp", length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
