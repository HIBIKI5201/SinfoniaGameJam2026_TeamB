Shader "Yamamoto/DamageSprite"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} }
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
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            Varyings Vert(float3 pos:POSITION, float2 uv:TEXCOORD0, half4 tint:COLOR)
            {
                Varyings v;
                v.pos = TransformObjectToHClip(UnityFlipSprite(pos, unity_SpriteProps.xy));
                v.uv = uv;
                v.color = tint * unity_SpriteColor;
                return v;
            }
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize, _Flash, _Aura;
            half4 Frag(Varyings v):SV_Target
            {
                half4 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, v.uv) * v.color;
                float2 d = _MainTex_TexelSize.xy;
                half rim = 1 - min(min(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,v.uv+float2(d.x,0)).a,
                                        SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,v.uv-float2(d.x,0)).a),
                                   min(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,v.uv+float2(0,d.y)).a,
                                        SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,v.uv-float2(0,d.y)).a));
                col.rgb += _Aura.rgb * _Aura.a * (.1 + .88 * rim);
                col.rgb = lerp(col.rgb, _Flash.rgb, _Flash.a);
                return col;
            }
            ENDHLSL
        }
    }
}
