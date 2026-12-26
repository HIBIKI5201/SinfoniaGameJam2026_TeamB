Shader "Yamamoto/TitleMist"
{
    Properties { [PerRendererData] _MainTex ("Smoke", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "UnityCG.cginc"

            Texture2D _MainTex;
            SamplerState sampler_LinearClamp;
            float4 _Region;
            float _Clearing, _Opacity, _GlowOnly;
            float4 _Feet;
            struct Varying
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 screen : TEXCOORD1;
            };
            Varying Vert(appdata_full v)
            {
                Varying o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.screen = ComputeScreenPos(o.position);
                o.color = v.color;
                o.uv = v.texcoord.xy;
                return o;
            }

            half4 Frag(Varying i) : SV_Target
            {
                float2 p = i.screen.xy / i.screen.w;
                float2 delta = (p - float2(0.5,0.8194)) * float2(1.77778,1);
                float light = exp2(-39 * dot(delta, delta));
                if (_GlowOnly > 0.5) return half4(1, 0.66, 0.18, 0.64 * light);

                // 霧は縁でのみ描画。灯火と四辺の間は元の背景をそのまま見せる。
                float side = 1 - smoothstep(0, 0.15, min(p.x, 1 - p.x));
                float top = smoothstep(0.82, 1, p.y);
                float bottom = 1 - smoothstep(0, 0.17, p.y);
                // 四隅で上下と左右の霧を重ねず、強い側の濃さだけを使う。
                float edge = max(side, max(0.7 * top, bottom)) * (1 - _Clearing * light);
                if (i.uv.x < 0)
                {
                    float2 ground = ((p - 0.5) * float2(1920,1080) - _Feet.xy) / (_Feet.z * float2(21, 2.1));
                    float shadow = 0.62 * exp2(-dot(ground,ground));
                    float veil = saturate(edge * _Opacity * 0.6);
                    float alpha = saturate(shadow + veil);
                    return half4(i.color.rgb * veil / max(alpha, 0.0001), alpha);
                }
                // 8pxの既存煙をこの描画時にだけ滑らかに補間。隣のコマは読まない。
                float2 uv = _Region.xy + _Region.zw * clamp(i.uv,0.063,0.937);
                float smoke = _MainTex.Sample(sampler_LinearClamp,uv).a;
                float2 offset = i.uv * 2 - 1;
                float density = saturate(1 - dot(offset,offset)) * smoke;
                density *= 0.45 * edge;
                return half4(i.color.rgb, saturate(i.color.a * density));
            }
            ENDHLSL
        }
    }
}
