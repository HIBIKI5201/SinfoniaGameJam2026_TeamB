// 泣骸の衝撃波。写し取った画面を少しずらして描き、空間がゆがんで見えるようにする。色は足さない。
// WebGL2で使える書き方だけにしている。画面を写し取るのは NakigaraWarp.cs。
Shader "Yamamoto/NakigaraWarp"
{
    Properties
    {
        _Power ("ずらす量（画面の高さに対する割合）", Range(0, 0.05)) = 0.016
        [HideInInspector] _Zoom ("Zoom", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D_X(_WarpCopy);
            CBUFFER_START(UnityPerMaterial)
                float _Power, _Zoom;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 place : TEXCOORD0; // xy：板の中の場所（0から1）　z：強さ
            };

            Varyings Vert(float3 position : POSITION, float3 place : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.place = place;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.place.xy;
                // 板の端では0になり、境目が見えない。
                float edge = saturate(16 * p.x * (1 - p.x) * p.y * (1 - p.y)) * i.place.z;
                float2 wave = float2(sin(p.y * 15 - _Time.y * 22), cos(p.x * 11 + _Time.y * 17) * 0.6) + float2((p.x - 0.5) * 2, 0);
                float2 size = _ScaledScreenParams.xy;
                float2 uv = i.position.xy / size + wave * float2(size.y / size.x, 1) * (_Power * edge / _Zoom);
                half3 color = SAMPLE_TEXTURE2D_X(_WarpCopy, sampler_LinearClamp, saturate(uv)).rgb;
                return half4(color, saturate(edge * 4));
            }
            ENDHLSL
        }
    }
}
