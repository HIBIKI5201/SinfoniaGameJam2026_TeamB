// 救済の絵を描く。色はsRGBの数字のまま計算する。塗り方の番号は RescueStillPainter と同じ。
Shader "Yamamoto/RescuePaint"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "white" {}
        _DstBlend ("Blend", Float) = 10
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Blend One [_DstBlend]
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _SisterLight; // x:堂の明るさ y:水色の縁 z:金の縁

            struct Varying
            {
                float4 position : SV_POSITION;
                float4 color : COLOR;
                float3 uv : TEXCOORD0; // zは塗り方の番号
            };

            Varying Vert(float4 vertex : POSITION, float4 color : COLOR, float3 uv : TEXCOORD0)
            {
                Varying o;
                float2 p = vertex.xy * 2 - 1;
                // 絵の上端が v=1 になるように、環境ごとの上下の違いを合わせる。
                #if !UNITY_UV_STARTS_AT_TOP
                p.y = -p.y;
                #endif
                o.position = float4(p, 0.5, 1);
                o.color = color;
                o.uv = uv;
                return o;
            }

            float4 Picture(float2 uv)
            {
                float4 c = tex2Dlod(_MainTex, float4(uv, 0, 0));
                #ifndef UNITY_COLORSPACE_GAMMA
                c.rgb = c.rgb <= 0.0031308 ? c.rgb * 12.92 : 1.055 * pow(max(c.rgb, 0.0031308), 1 / 2.4) - 0.055;
                #endif
                return c;
            }

            // 右隣が透明な点か。シスターの右の縁だけが光る。
            bool IsEdge(float2 uv, float2 cell)
            {
                return cell.x > 6 && cell.x < 63 && tex2Dlod(_MainTex, float4(uv, 0, 0)).a > 0.5 &&
                    tex2Dlod(_MainTex, float4(uv.x + _MainTex_TexelSize.x, uv.y, 0, 0)).a <= 0.5;
            }

            float4 Sister(float2 uv)
            {
                float4 c = Picture(uv);
                // 1コマを 64×120 と見たときの、左上からの位置。
                float2 cell = float2(frac(uv.x * 4) * 64, frac((1 - uv.y) * 5) * 120);
                float bright = _SisterLight.x;
                c.rgb = lerp(c.rgb, float3(9, 17, 46) / 255, 0.35 - 0.24 * bright);
                float side = saturate(dot(cell - float2(32, 48), float2(13, -1)) / 170);
                float3 rim = float3(255 - 92 * bright, 204 + 40 * bright, 131 + 124 * bright) / 255;
                c.rgb = lerp(c.rgb, lerp(float3(186, 223, 255) / 255, rim, side), 0.2 * side);
                if (cell.y > 1 && cell.y < 116)
                {
                    bool edge = IsEdge(uv, cell);
                    bool inner = IsEdge(uv + float2(_MainTex_TexelSize.x, 0), cell + float2(1, 0));
                    if (edge) c.rgb = lerp(c.rgb, float3(141, 234, 252) / 255, _SisterLight.y);
                    if (edge || inner) c.rgb = lerp(c.rgb, float3(255, 204, 100) / 255, _SisterLight.z);
                }
                return c;
            }

            float4 Frag(Varying i) : SV_Target
            {
                float4 c = i.color;
                if (i.uv.z > 3.5) c *= tex2Dlod(_MainTex, float4(i.uv.xy, 0, 0)); // もうsRGBの数字になっている
                else if (i.uv.z > 2.5) c *= Sister(i.uv.xy);
                else if (i.uv.z > 1.5) c *= Picture(i.uv.xy);
                else if (i.uv.z > 0.5) c.a *= saturate(1 - length(i.uv.xy));
                return float4(c.rgb * c.a, c.a);
            }
            ENDHLSL
        }
    }
}
