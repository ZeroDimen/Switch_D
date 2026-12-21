// 2D 흑백 4톤 필터 (GDD 4.4, 아트 가이드 3.2.1, TechDesign 7.3)
// 480x270 2D 렌더 텍스처를 화면에 출력하는 RawImage에 사용한다.
// 밝기(감마 공간 기준)를 4단계로 나눠 팔레트 색으로 바꾼다. _Strength: 0 = 원본 색, 1 = 완전 흑백 (전환 연출용).
Shader "SwitchD/Grayscale4Tone"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Tone0 ("Tone 0 (검정)", Color) = (0.0784, 0.0784, 0.0784, 1)
        _Tone1 ("Tone 1 (진회색)", Color) = (0.3529, 0.3529, 0.3529, 1)
        _Tone2 ("Tone 2 (연회색)", Color) = (0.6588, 0.6588, 0.6588, 1)
        _Tone3 ("Tone 3 (흰색)", Color) = (0.9490, 0.9490, 0.9490, 1)
        _Thresholds ("경계 밝기 (x: 0|1, y: 1|2, z: 2|3)", Vector) = (0.25, 0.5, 0.75, 0)
        _Strength ("흑백 강도", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            sampler2D _MainTex;
            float4 _Tone0, _Tone1, _Tone2, _Tone3;
            float4 _Thresholds;
            float _Strength;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);

                // 밝기는 사람이 보는 감마 공간 기준으로 계산
                float3 g = c.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                g = LinearToGammaSpace(g);
                #endif
                float L = dot(saturate(g), float3(0.299, 0.587, 0.114));

                float idx = step(_Thresholds.x, L) + step(_Thresholds.y, L) + step(_Thresholds.z, L);
                float3 tone = idx < 0.5 ? _Tone0.rgb : (idx < 1.5 ? _Tone1.rgb : (idx < 2.5 ? _Tone2.rgb : _Tone3.rgb));

                c.rgb = lerp(c.rgb, tone, _Strength);
                c.a = 1;
                return c * i.color;
            }
            ENDCG
        }
    }
}
