Shader "RidersMobile/URP_RadialSpeedBlur"
{
    Properties
    {
        _RadialBlurParams ("Strength, ClearRadius, EdgeRadius, Unused", Vector) = (0.0, 0.24, 0.78, 0.0)
        _RadialBlurCenter ("Center UV", Vector) = (0.5, 0.52, 0.0, 0.0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            Name "RadialSpeedBlurPass"

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _RadialBlurParams;
            float4 _RadialBlurCenter;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float2 toCenter = _RadialBlurCenter.xy - uv;

                // Aspect-friendly ellipse keeps rider & upcoming terrain crystal clear
                float dist = length(toCenter * float2(1.35, 1.0));
                half mask = smoothstep(_RadialBlurParams.y, _RadialBlurParams.z, dist);
                half strength = mask * (half)_RadialBlurParams.x;

                half4 baseSample = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                if (strength < 0.0005h)
                {
                    return baseSample;
                }

                // 6-tap directional radial accumulation with decaying weights
                half3 accum = baseSample.rgb * 1.0h;
                half weightSum = 1.0h;

                [unroll]
                for (int i = 1; i < 6; i++)
                {
                    half t = (half)i * 0.2h;
                    half w = 1.0h - t * 0.55h;
                    float2 sampleUV = clamp(uv + toCenter * (t * strength), float2(0.001, 0.001), float2(0.999, 0.999));
                    accum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, sampleUV).rgb * w;
                    weightSum += w;
                }

                return half4(accum / weightSum, baseSample.a);
            }
            ENDHLSL
        }
    }
}
