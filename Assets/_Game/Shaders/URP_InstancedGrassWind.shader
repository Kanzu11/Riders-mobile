Shader "RidersMobile/URP_InstancedGrassWind"
{
    Properties
    {
        _BaseColor ("Bottom Color", Color) = (0.14, 0.28, 0.11, 1)
        _TipColor ("Tip Color", Color) = (0.48, 0.68, 0.24, 1)
        _SSSColor ("Backlit SSS Color", Color) = (0.72, 0.92, 0.34, 1)
        _WindSpeed ("Wind Speed", Float) = 2.4
        _WindAmp ("Wind Amplitude", Range(0, 0.6)) = 0.24
        _FadeEndDist ("Fade Out Distance", Float) = 54.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _TipColor;
                half4 _SSSColor;
                float _WindSpeed;
                float _WindAmp;
                float _FadeEndDist;
            CBUFFER_END

            float4 _RiderWorldPos;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half   heightT    : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;

                float3 worldOrigin = TransformObjectToWorld(float3(0, 0, 0));
                float distToCam = distance(worldOrigin, _WorldSpaceCameraPos);
                float distScale = saturate((_FadeEndDist - distToCam) / 14.0);

                float3 posOS = input.positionOS.xyz * distScale;
                float hMask = saturate(input.uv.y);
                float3 posWS = TransformObjectToWorld(posOS);

                // Traveling organic meadow wind gusts
                float gust = sin(_Time.y * _WindSpeed + worldOrigin.x * 0.25 + worldOrigin.z * 0.19)
                           + cos(_Time.y * (_WindSpeed * 0.65) + worldOrigin.z * 0.37) * 0.5;
                posWS.x += gust * _WindAmp * hMask * hMask;
                posWS.z += gust * (_WindAmp * 0.55) * hMask * hMask;

                // Flatten grass dynamically away from passing bike/moto/ATV tires!
                float2 toGrass = posWS.xz - _RiderWorldPos.xz;
                float riderDist = length(toGrass);
                if (riderDist < 2.2 && riderDist > 0.01 && abs(posWS.y - _RiderWorldPos.y) < 3.0)
                {
                    float push = saturate((2.2 - riderDist) / 2.2);
                    float2 pushDir = toGrass / riderDist;
                    posWS.xz += pushDir * (push * 0.85 * hMask);
                    posWS.y -= push * 0.42 * hMask;
                }

                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.heightT = hMask;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input, half facing : VFACE) : SV_Target
            {
                half3 albedo = lerp(_BaseColor.rgb, _TipColor.rgb, input.heightT);
                half3 nWS = SafeNormalize(lerp(half3(0, 1, 0), input.normalWS * facing, 0.35h));
                half3 viewDirWS = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));

                half wrap = saturate((dot(nWS, mainLight.direction) + 0.45h) / 1.45h);
                half ao = lerp(0.45h, 1.0h, input.heightT);
                half3 direct = albedo * mainLight.color * (wrap * mainLight.shadowAttenuation * mainLight.distanceAttenuation);

                // Warm sunlit translucency through blades
                half sss = pow(saturate(dot(viewDirWS, -mainLight.direction)), 3.0h) * input.heightT * 0.65h;
                half3 backlit = _SSSColor.rgb * mainLight.color * (sss * mainLight.shadowAttenuation);

                half3 color = direct + SampleSH(nWS) * albedo * ao + backlit;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
