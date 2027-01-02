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
            float4 _Options, _Halo, _Outer, _Violet, _Plan;
            float _Recovery;
            float4 _Hero, _Damage, _HeroGold;
            float4 _EdgeFog, _EdgeOpacity, _EdgeWave;
            // 憑依中の瘴気：枠のすぐ外の濃さ、画面端の濃さ、端までの遠さ、流れ
            float4 _GhostFog, _GhostMist;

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

            // 符号付き距離を本体・縁・光に共用する。p は16:9の画面中心からの1080p基準距離。
            float4 _Turn, _TurnAxis, _TurnArc, _TurnInk, _TurnRim, _TurnLight;
            float4 _Route, _NearMark, _MidMark, _FarMark, _RouteInk, _RouteRim, _RouteLight;

            void PaintMark(inout half4 dest, float d, float width, float opacity,
                           half4 ink, half4 rim, half4 light)
            {
                half body = saturate(.5 - d);
                half border = saturate(width + .5 - d) - body;
                half glow = exp2(-abs(d - width) * .24) * light.a;
                half4 mark = 0;
                Over(mark, light.rgb, glow);
                Over(mark, rim.rgb, border * rim.a);
                Over(mark, ink.rgb, body * ink.a);
                dest = dest * (1 - mark.a * opacity) + mark * opacity;
            }

            float TurnDistance(float2 p)
            {
                // 矢尻を右側に置いた座標へ戻し、時計回りは上下も反転する。
                float2 v = float2(dot(p, _TurnAxis.xy),
                    (p.y * _TurnAxis.x - p.x * _TurnAxis.y) * _TurnAxis.z);
                float r = _Turn.z;
                // 下半円に折り返して、次の矢尻の分だけ弧を切り欠く。
                float2 arc = v.y > 0 ? -v : v;
                float band = max(abs(length(arc) - r) - _TurnArc.z, -dot(arc, _TurnArc.xy));
                float2 tip = v.x < 0 ? -v : v;
                float h = _TurnAxis.w;
                float tipDistance = max(-tip.y - .55*h, (abs(tip.x - r) + .55*(tip.y - .45*h)) * .876);
                return min(band, tipDistance);
            }

            float Chevron(float2 p, float4 mark)
            {
                if (mark.z == 0) return 10000;
                float2 v = float2(p.x - mark.x, abs(p.y));
                float a = (v.x + v.y) * .7071;
                float b = (v.y - v.x) * .7071;
                return max(abs(a - .12 * mark.y) - .085 * mark.y, b - .5 * mark.y);
            }

            void DirectionMarks(inout half4 result, float2 p)
            {
                float2 delta = p - _Turn.xy;
                if (_Turn.w > 0 && max(abs(delta.x), abs(delta.y)) < _Turn.z + _TurnAxis.w + 26)
                    PaintMark(result, TurnDistance(delta), _TurnArc.w, _Turn.w, _TurnInk, _TurnRim, _TurnLight);

                if (_Route.z > 0)
                {
                    float2 axis = _Route.xy;
                    float2 local = float2(dot(p, axis), axis.x * p.y - axis.y * p.x);
                    float limit = max(_NearMark.y, max(_MidMark.y, _FarMark.y)) * .5 + 28;
                    if (abs(local.y) < limit && local.x > _NearMark.x - limit && local.x < _FarMark.x + limit)
                    {
                        float d = min(Chevron(local, _NearMark), Chevron(local, _MidMark));
                        d = min(d, Chevron(local, _FarMark));
                        PaintMark(result, d, _Route.w, _Route.z, _RouteInk, _RouteRim, _RouteLight);
                    }
                }
            }

            void Ring(inout half4 result, float2 p, float2 shape, float4 tint, float recovery)
            {
                if (tint.a > 0 && shape.y > 0 && max(abs(p.x),abs(p.y)) < shape.x + 32)
                {
                    float d = abs(length(p) - shape.x);
                    float ring = 1 - smoothstep(shape.y*.5, shape.y*.5 + 1, d);
                    float glow = exp2(-d * .24);
                    Over(result, tint.rgb * float3(.26,.13,.07), .58 * tint.a * saturate(shape.y*.5+3-d));
                    Over(result, lerp(tint.rgb, 1, saturate(recovery)), tint.a *
                        (.52 * ring + (.27 + recovery) * glow));
                }
            }

            // 画面端だけで、周期の異なる波を重ねて霧の幅と濃さを揺らす。
            void EdgeFog(inout half4 result, float2 uv, float2 p)
            {
                float2 margin = min(uv, 1 - uv);
                if (min(margin.x, margin.y) >= _EdgeFog.a) return;

                float t = _EdgeWave.x;
                float drift = sin(.022*p.x + .015*p.y + t + 1.35*sin(.009*p.x - .018*p.y - .7*t));
                float cloud = cos(.010*p.x - .021*p.y + .48*t + drift);
                float ripple = sin(.051*p.x + .039*p.y - 1.19*t + 1.24*cloud);
                float wave = .5*cloud + .31*drift + .19*ripple;
                float density = 1 - .5*_EdgeWave.y*(1 - wave);
                float width = max(.0001, _EdgeFog.a*density);
                float2 opacity = float2(uv.x < .5 ? _EdgeOpacity.x : _EdgeOpacity.y,
                                        uv.y < .5 ? _EdgeOpacity.z : _EdgeOpacity.w);
                opacity *= 1 - smoothstep(0, width, margin);

                // 四隅では両辺を反映し、聖女の近くだけ薄くして顔と足元を見せる。
                float alpha = max(opacity.x, opacity.y) + .25*min(opacity.x, opacity.y);
                float clear = smoothstep(28, 106, length(p - _Hero.xy));
                alpha = min(alpha, _EdgeWave.z) * density * lerp(.59, 1, clear);
                Over(result, _EdgeFog.rgb, alpha);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p), f = p - cell;
                f = f * f * (3 - 2*f);
                float4 h = frac(sin(float4(0,1,57,58) + dot(cell, float2(1,57))) * 4375.85);
                return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
            }

            // 枠の中心を0、枠の辺を1とした距離。画面の端までどの辺でも同じ割合で濃くなる。
            float FrameRatio(float2 p, float2 halfSize)
            {
                float2 ratio = abs(p) / max(halfSize, 1);
                return max(ratio.x, ratio.y);
            }

            // 判定の枠（回転中は開始時の枠も）の外だけを覆う。edge は _Area の境界線と同じ距離。
            void GhostFog(inout half4 result, float2 p, float2 bounds, float edge)
            {
                if (_GhostFog.y <= 0 || edge <= 0) return;
                float ratio = min(FrameRatio(p, bounds), FrameRatio(Turn(p, _Angles.xy), bounds));
                float depth = saturate((ratio - 1) / _GhostFog.z);

                // 大きなうねりで位置をずらした雲を重ね、煙のように流す。
                float t = _GhostFog.w;
                float2 q = p * .0062;
                float swirl = Noise(q + float2(.7*t, -.4*t));
                float cloud = .65 * Noise(1.9*q + 2.2*swirl + float2(-.5*t, .6*t)) +
                              .35 * Noise(4.3*q - 1.7*swirl + float2(.8*t, .3*t));
                float alpha = lerp(_GhostFog.x, _GhostFog.y, depth) * (.82 + .36*cloud);
                // 外へ出たシスターが見えるよう、近くだけ薄くする。
                alpha *= lerp(.55, 1, smoothstep(28, 106, length(p - _Hero.xy)));
                Over(result, _GhostMist.rgb * lerp(.22, 1.5, cloud*cloud) * lerp(1, .55, depth), min(alpha, .96));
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
                EdgeFog(result, i.uv, p);
                // 被弾の赤い縁と危険の警告を隠さないよう、それより先に塗る。
                GhostFog(result, p, bounds, edge);
                // 瘴気の境界・進路表示をこの上から描く。警告タイマーは共有しない。
                if (_Hero.w > 0 || _Damage.y > 0 || _Damage.w > 0)
                {
                    float distancePx = length(p - _Hero.xy);
                    float unit = distancePx / max(_Hero.z, 1);
                    float halo = _Hero.w * exp2(-abs(unit - .46) * 7);
                    float ring = abs(distancePx - (1 - _Damage.y * _Damage.y) * _Damage.z);
                    float light = _Damage.y * (exp2(-ring * .16) + saturate(3 - ring));
                    Over(result, _HeroGold.rgb, halo);
                    Over(result, lerp(_HeroGold.rgb, 1, .62), saturate(light + _Damage.w * .4 * exp2(-unit)));
                }
                if (_Damage.x > 0)
                {
                    float rimDistance = min(960 - abs(p.x), 540 - abs(p.y));
                    Over(result, float3(1,.012,.006), .77 * _Damage.x * exp2(-rimDistance * .014));
                }
                if (_Area.z > 0)
                {
                    if (edge > 0 && _GhostFog.y <= 0)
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
                DirectionMarks(result, p);
                float2 dir = _Arrow.xy;
                float2 local = float2(dot(dir,p),dir.x*p.y-dir.y*p.x);
                float2 shift = float2(_Arrow.z,0);
                float2 q = (local - shift) / _Arrow.w;
                float flash = _Pulse.x;
                Over(result, _Gold.rgb, .6*_Pulse.y * exp2(-dot(p,p)*.00047));

                Ring(result, p, _Options.zw, _Halo, _Recovery);
                Ring(result, p, _Outer.xy, _Violet, _Outer.z);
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
                if (dot(_Plan.zw,_Plan.zw) > .5)
                {
                    float2 v = p - _Plan.xy;
                    float2 arrow = float2(dot(v,_Plan.zw), _Plan.z*v.y-_Plan.w*v.x);
                    float a = Arrow((arrow - float2(48,0))/36,36);
                    Over(result, float3(.11,.02,.19), saturate(a+2));
                    Over(result, lerp(_Violet.rgb,1,.24), saturate(a));
                }
                return result;
            }
            ENDHLSL
        }
    }
}
