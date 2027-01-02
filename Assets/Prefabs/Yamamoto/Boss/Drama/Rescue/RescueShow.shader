// 描き上がった救済の絵を画面に出す。sRGBの数字のまま入っているので、ここで元に戻す。
Shader "Yamamoto/RescueShow"
{
    Properties { [PerRendererData] _MainTex ("Picture", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct Varying
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varying Vert(float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Varying o;
                o.position = UnityObjectToClipPos(vertex);
                o.uv = uv;
                return o;
            }

            float4 Frag(Varying i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                c = c <= 0.04045 ? c / 12.92 : pow(max((c + 0.055) / 1.055, 0.0001), 2.4);
                #endif
                return float4(c, 1);
            }
            ENDHLSL
        }
    }
}
