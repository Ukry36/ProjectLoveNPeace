Shader "LoveAndPeace/KoreaSeason"
{
    Properties { _BaseMap ("Season palette", 2D) = "white" {} _DayTint ("Day/night tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half shade : TEXCOORD1; };
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            half4 _DayTint;
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.shade = 0.72h + 0.28h * saturate(dot(TransformObjectToWorldNormal(v.normalOS), normalize(float3(-0.4, 0.8, -0.3))));
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * i.shade * _DayTint.rgb, 1); }
            ENDHLSL
        }
    }
}
