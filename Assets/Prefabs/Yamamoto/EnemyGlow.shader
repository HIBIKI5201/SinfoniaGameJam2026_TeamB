// 敵の絵の透明度を形の見本にして、薄い赤・輪郭・外の光を重ねる。Bloomは使わない。
// 絵の周りを決まった回数だけ調べる。WebGL2で使える書き方だけにしている。
Shader "Yamamoto/EnemyGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("敵の画像", 2D) = "white" {}
        _Color ("輪郭と本体の赤", Color) = (1, 0.13, 0.13, 1)
        _HaloColor ("外の光の赤", Color) = (1, 0.2, 0.16, 1)
        _Body ("本体に重ねる濃さ", Range(0, 1)) = 0.12
        _Halo ("外の光の濃さ", Range(0, 1)) = 0.6
        _Line ("輪郭の太さ（1080pのピクセル）", Range(0.5, 6)) = 2
        _Reach ("外の光が届く距離（1080pのピクセル）", Range(2, 24)) = 11
        _Low ("明滅でいちばん暗いとき", Range(0, 1)) = 0.85
        [HideInInspector] _Pulse ("Pulse", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _HaloColor;
                float _Body, _Halo, _Line, _Reach, _Low, _Pulse;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 frame : TEXCOORD1; // コマの範囲（左・下・右・上）
                float4 step : TEXCOORD2;  // xy：1ピクセル分の長さ　z：明滅のずれ　w：絵の透明度
            };

            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0, float4 frame : TEXCOORD1, float4 step : TEXCOORD2)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                o.frame = frame;
                o.step = step;
                return o;
            }

            // コマの外は透明として扱い、画像の中で隣り合う別のコマを拾わない。
            float Shape(float2 uv, float4 frame)
            {
                float2 inside = step(frame.xy, uv) * step(uv, frame.zw);
                float alpha = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).a;
                return smoothstep(0.1, 0.5, alpha) * inside.x * inside.y;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float body = Shape(i.uv, i.frame);
                float edge = 0, halo = 0;
                for (int n = 0; n < 12; n++)
                {
                    float angle = n * 0.5235988; // 30度ずつ
                    float2 way = float2(cos(angle), sin(angle)) * i.step.xy;
                    edge = max(edge, Shape(i.uv + way * _Line, i.frame));
                    edge = max(edge, Shape(i.uv + way * _Line * 0.5, i.frame));
                    // 近いほど強く数えると、離れるにつれて薄くなる。
                    halo += Shape(i.uv + way * _Reach * 0.35, i.frame) * 0.5;
                    halo += Shape(i.uv + way * _Reach * 0.65, i.frame) * 0.3;
                    halo += Shape(i.uv + way * _Reach * 0.95, i.frame) * 0.2;
                }
                edge *= 1 - body;
                halo = saturate(halo / 12 * 1.8) * (1 - body) * (1 - edge);
                float wave = 0.5 + 0.5 * cos((_Pulse + i.step.z) * 6.2831853);
                halo *= _Halo * lerp(_Low, 1, wave); // 明滅するのは外の光だけ

                float solid = (body * _Body + edge) * i.step.w;
                float soft = halo * i.step.w;
                return half4(_Color.rgb * solid + _HaloColor.rgb * soft, solid + soft);
            }
            ENDHLSL
        }
    }
}
