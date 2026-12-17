Shader "Yamamoto/DivineEye"
{
    SubShader
    {
        Tags { "Queue"="Transparent+50" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position);
                o.uv = uv;
                return o;
            }

            float4 _Area, _Angles, _Warning, _Arrow, _Pulse, _DebugLines;
            float4 _Mist, _Border, _Red, _Gold;
            // 候補の寸法・不透明度、光輪の半径・線幅（1080p基準）
            float4 _Options, _Halo;
            float _Recovery;

            float Arrow(float2 q, float size)
            {
                float wing = abs(q.y);
                float sd = max(wing-.49, max(q.x+.96*wing-.49, -q.x-.96*wing+.06));
                float2 sv = abs(q) - float2(.32,.115);
                sd = min(sd, max(sv.x,sv.y));
                return .5 - sd * size;
            }

            float2 Turn(float2 p, float2 axis)
            {
                return float2(p.x * axis.x - p.y * axis.y, dot(p, axis.yx));
            }
            float Box(float2 p, float2 halfSize)
            {
                float2 side = abs(p) - halfSize;
                return max(side.x, side.y);
            }
            void Over(inout half4 dest, half3 color, half a)
            {
                a = saturate(a);
                dest = dest * (1 - a) + half4(color * a, a);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // 1080p換算の画面座標。現在・開始・完了の3矩形は中心を共有する。
                float2 p = (i.uv - .5) * float2(1920,1080);
                float2 bounds = _Area.xy;
                float current = Box(p, bounds);
                float previous = Box(Turn(p, _Angles.xy), bounds);
                float edge = min(previous, current);
                half4 result = 0;
                if (_Area.z > 0)
                {
                    if (edge > 0)
                    {
                        float t = _Area.w;
                        float wave = sin(p.y*.020 + t + 1.6*sin(.009*p.x-t));
                        float fog = wave * cos(p.x*.011 + p.y*.007 + .7*t);
                        Over(result, _Mist.rgb, _Mist.a * (1 + .15*fog));
                    }
                    float rim = 1 - smoothstep(_Border.a*.5, _Border.a*.5+1, abs(edge));
                    Over(result, _Border.rgb, .94*rim + _Pulse.w * exp2(-abs(edge)*.23));
                }

                float4 distances = float4(bounds+p,bounds-p);
                float4 fade = saturate(1 - distances / (bounds.xyxy * _Red.a));
                float4 amount = fade * _Warning.xzyw;
                float danger = max(max(amount.x,amount.z),max(amount.y,amount.w));
                if (current <= 0) Over(result, _Red.rgb, danger * _Pulse.z);

                if (_DebugLines.x > 0 && abs(previous+3)<1.5) Over(result, float3(.1,.95,1),.95);
                if (_DebugLines.y > 0 && abs(current+1.5)<1.5) Over(result, float3(.35,1,.39),.95);
                if (_DebugLines.z > 0 && abs(Box(Turn(p,_Angles.zw),bounds)+5)<1.5)
                    Over(result, float3(1,.34,.86),.95);

                // 進行方向をローカル右に取る。残り3方向も同じ基準で回転する。
                float2 dir = _Arrow.xy;
                float2 local = float2(dot(dir,p),dir.x*p.y-dir.y*p.x);
                float2 shift = float2(_Arrow.z,0);
                float2 q = (local - shift) / _Arrow.w;
                float flash = _Pulse.x;
                Over(result, _Gold.rgb, .6*_Pulse.y * exp2(-dot(p,p)*.00047));

                if (_Halo.a > 0 && _Options.w > 0 && max(abs(p.x),abs(p.y)) < _Options.z + 32)
                {
                    float d = abs(length(p) - _Options.z);
                    float ring = 1 - smoothstep(_Options.w*.5, _Options.w*.5 + 1, d);
                    float glow = exp2(-d * .24);
                    Over(result, _Halo.rgb * float3(.26,.13,.07), .58 * _Halo.a * saturate(_Options.w*.5+3-d));
                    Over(result, lerp(_Halo.rgb, 1, saturate(_Recovery)), _Halo.a *
                        (.52 * ring + (.27 + _Recovery) * glow));
                }
                if (_Options.y > 0 && max(abs(p.x),abs(p.y)) < _Arrow.z + _Options.x)
                {
                    float2 side = float2(local.y,-local.x);
                    float a = Arrow((-local-shift)/_Options.x, _Options.x);
                    a = max(a, Arrow((side-shift)/_Options.x, _Options.x));
                    a = max(a, Arrow((-side-shift)/_Options.x, _Options.x));
                    // 淡い背景でも金色の内側を保ち、候補だけが強く見えないようにする。
                    Over(result, float3(.08,.04,.012), saturate(a+1.25) * (1-saturate(a)) * _Options.y);
                    Over(result, _Gold.rgb, saturate(a) * _Options.y);
                }
                Over(result, _Gold.rgb, flash*.78 * exp2(-dot(q,q)*2.6));
                float head = Arrow(q,_Arrow.w);
                Over(result, float3(.08,.04,.012), saturate(head+1.25) * (1-saturate(head)) * _Gold.a * .6);
                Over(result, lerp(_Gold.rgb,1,.72*flash), _Gold.a * saturate(head));
                return result;
            }
            ENDHLSL
        }
    }
}
