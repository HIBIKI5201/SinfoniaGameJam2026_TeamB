Shader "Yamamoto/HolyShot"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Body ("Body", Color) = (1, 1, 1, 1)
        _Outer ("Glow", Color) = (1, 1, 1, 1)
        [HideInInspector] _UV ("UV Center and Inverse Half Size", Vector) = (0.5,0.5,2,2)
        [HideInInspector] _Expand ("Display Scale", Float) = 1
        [HideInInspector] _Rosary ("Ring", Float) = 0
        _Intensity ("Glow Strength", Range(0, 1)) = 0.48
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _UV, _Body, _Outer;
                float _Expand, _Intensity, _Rosary;
            CBUFFER_END
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 local : TEXCOORD1;
            };

            Varyings Vert(float3 pos : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings v;
                // バッチ描画でも安定するSpriteのUVから距離を求める。
                v.pos = TransformObjectToHClip(UnityFlipSprite(pos, unity_SpriteProps.xy));
                float2 offset = (uv - _UV.xy) * _Expand;
                v.uv = _UV.xy + offset;
                v.local = offset * _UV.zw;
                return v;
            }

            half4 Frag(Varyings v) : SV_Target
            {
                float r = length(v.local);
                float aa = max(.015, fwidth(r) * .6);
                half4 sprite = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, v.uv);
                float mask = sprite.a * (1 - smoothstep(1 - aa, 1 + aa, r));
                float core = 1 - smoothstep(.22, .8, r);
                float rim = smoothstep(.80, .99, r);
                // 明るい床でも輪郭が残るよう外縁に薄い影を置く。ロザリオには内側の細い輪。
                float ring = _Rosary * (1 - smoothstep(.025, .025 + aa, abs(r - .68)));
                half3 surface = lerp(_Body.rgb * sprite.rgb, 1, core);
                surface *= 1 - .29 * rim - .14 * ring;
                float halo = _Intensity * (1 - smoothstep(.91, 1.72, r));
                half3 light = lerp(1, _Outer.rgb, smoothstep(.98, 1.36, r));
                return half4(lerp(light, surface, mask), max(mask, halo));
            }
            ENDHLSL
        }
    }
}
