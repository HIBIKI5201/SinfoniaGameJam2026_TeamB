// 本編のマップとボス部屋の、外側を覆う瘴気。憑依中の瘴気（DivineEye.shader の GhostFog）と同じ雲を、ワールド座標に固定して描く。
Shader "Yamamoto/BossRoomMist"
{
    Properties
    {
        _Color ("瘴気の色", Color) = (0.27, 0.08, 0.46, 1)
        _Density ("ボス部屋の外の濃さ", Range(0, 1)) = 1
        _MainDensity ("本編のマップの外の濃さ", Range(0, 1)) = 0.6
        _Reach ("部屋の内側へかかる幅（ユニット）", Range(0, 6)) = 2.4
        _Sway ("縁のゆらぎの大きさ（ユニット）", Range(0, 10)) = 6
        _Soft ("縁のぼかしの幅（ユニット）", Range(0.1, 4)) = 1.3
        _Speed ("流れる速さ", Range(0, 3)) = 0.6
        _Scale ("雲の細かさ", Range(0.05, 2)) = 0.28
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

            CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float _Density, _MainDensity, _Reach, _Sway, _Soft, _Speed, _Scale;
            CBUFFER_END
            static const float CornerRound = 3;
            float4 _RoomHalf; // 部屋の縦横の半分
            float _Flow;      // 流れた時間

            struct Varyings { float4 position : SV_POSITION; float2 p : TEXCOORD0; };
            Varyings Vert(float3 position : POSITION)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.p = position.xy; // 部屋の中心から見た位置
                return o;
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p), f = p - cell;
                f = f * f * (3 - 2*f);
                float4 h = frac(sin(float4(0,1,57,58) + dot(cell, float2(1,57))) * 4375.85);
                return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // 部屋の縁からの距離。外が正、内が負。角は丸くつなぐ。
                float2 side = abs(i.p) - _RoomHalf.xy + CornerRound;
                float away = length(max(side, 0)) + min(max(side.x, side.y), 0) - CornerRound;

                float t = _Flow * _Speed;
                float2 q = i.p * _Scale;
                float swirl = Noise(q + float2(.7*t, -.4*t));
                float cloud = .65 * Noise(1.9*q + 2.2*swirl + float2(-.5*t, .6*t)) +
                              .35 * Noise(4.3*q - 1.7*swirl + float2(.8*t, .3*t));
                float depth = 1, alpha = 1;
                if (away < 3.5) // ここより外は、ゆらいでも必ず一番濃い
                {
                    // 縁の位置を、大きさの違う3つの雲でゆらす。部屋の辺とそろわないように、向きを斜めにする。
                    float2 r = float2(.82*i.p.x - .57*i.p.y, .57*i.p.x + .82*i.p.y);
                    float large = Noise(.17*r + float2(.13*t, -.1*t));
                    float middle = Noise(.43*r.yx + 2*large + float2(-.17*t, .12*t));
                    float fine = Noise(1.1*r + 1.6*middle + float2(.2*t, -.25*t));
                    float wave = .5*large + .33*middle + .17*fine - .5;
                    depth = smoothstep(-_Soft, _Soft, away + .9 + _Sway*wave);
                    // 内側へ入るほど薄くして、足場と壁の形を残す。
                    alpha = depth * smoothstep(-_Reach, .4, away);
                    // ゆらぎで薄くなる所でも、外の地形は見せない。
                    alpha = max(alpha, smoothstep(-1.4, .8, away));
                }
                float3 color = _Color.rgb * lerp(.22, 1.5, cloud*cloud) * lerp(1, .55, depth);
                return half4(color, alpha * _Density);
            }
            ENDHLSL
        }
    }
}
