Shader "RidersMobile/URP_FoliageSSS"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.18
        _SSSColor ("Foliage SSS Color", Color) = (0.478, 0.839, 0.271, 1)
        _SSSDistortion ("SSS Distortion", Range(0, 1)) = 0.45
        _SSSPower ("SSS Power", Range(1, 10)) = 3.0
        _SSSScale ("SSS Scale", Range(0, 2)) = 0.95
        _WindSway ("Wind Sway Amplitude", Range(0, 0.5)) = 0.12
        _WindSpeed ("Wind Speed", Float) = 1.8
        _UseAlphaClip ("Use Alpha Clip", Float) = 0.0
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 250

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _SSSColor;
            half _Smoothness;
            half _SSSDistortion;
            half _SSSPower;
            half _SSSScale;
            half _WindSway;
            float _WindSpeed;
            half _UseAlphaClip;
            half _Cutoff;
        CBUFFER_END

        float3 ApplyWindSway(float3 positionOS)
        {
            float heightMask = saturate(positionOS.y * 0.35);
            float3 worldOrigin = TransformObjectToWorld(float3(0, 0, 0));
            float phase = _Time.y * _WindSpeed + worldOrigin.x * 0.37 + worldOrigin.z * 0.29;
            float sway = sin(phase + positionOS.y * 0.65) * _WindSway * heightMask;
            float swayZ = cos(phase * 0.8 + positionOS.x * 0.5) * (_WindSway * 0.65) * heightMask;
            positionOS.x += sway;
            positionOS.z += swayZ;
            return positionOS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            ZTest LEqual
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

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            float4 _CloudWindParams;

            float EvalFoliageCloudShadow(float2 xz)
            {
                float2 p = xz * 0.0034 + _CloudWindParams.xy;
                float n1 = sin(p.x * 6.2831 + cos(p.y * 5.1) * 1.3) * 0.5 + 0.5;
                float n2 = cos(p.y * 7.5 - sin(p.x * 4.3) * 1.1) * 0.5 + 0.5;
                return smoothstep(0.42, 0.78, n1 * 0.58 + n2 * 0.42);
            }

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
                float2 uv         : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                float3 swayedOS = ApplyWindSway(input.positionOS.xyz);
                VertexPositionInputs posInputs = GetVertexPositionInputs(swayedOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input, half facing : VFACE) : SV_Target
            {
                half3 normalWS = SafeNormalize(input.normalWS * facing);
                half3 viewDirWS = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                if (_UseAlphaClip > 0.5h) clip(tex.a - _Cutoff);
                half3 albedo = tex.rgb * _BaseColor.rgb;

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 lightDirWS = mainLight.direction;

                // Soft wrapped diffuse + synced world-space cloud shadows for lush pine needles
                half cloudSh = lerp(1.0h, 0.50h, (half)EvalFoliageCloudShadow(input.positionWS.xz) * (half)_CloudWindParams.z);
                half wrapNdotL = saturate((dot(normalWS, lightDirWS) + 0.35h) / 1.35h);
                half atten = mainLight.distanceAttenuation * lerp(0.55h, 1.0h, mainLight.shadowAttenuation) * cloudSh;
                half3 directLit = albedo * mainLight.color * (wrapNdotL * atten);

                // Subtle specular sheen
                half3 halfVec = SafeNormalize(lightDirWS + viewDirWS);
                half spec = pow(saturate(dot(normalWS, halfVec)), 24.0h) * _Smoothness * 0.25h * mainLight.shadowAttenuation;

                // Fast backlit foliage Subsurface Scattering
                half3 sssHalf = SafeNormalize(lightDirWS + normalWS * _SSSDistortion);
                half sss = pow(saturate(dot(viewDirWS, -sssHalf)), _SSSPower) * _SSSScale;
                half3 sssColor = _SSSColor.rgb * mainLight.color * (sss * mainLight.distanceAttenuation);

                half3 indirect = SampleSH(normalWS) * albedo;
                half3 color = directLit + indirect + mainLight.color * spec + sssColor;
                float camDistF = distance(input.positionWS, _WorldSpaceCameraPos);
                half vMist = exp(-max(0.0h, (half)(input.positionWS.y - 75.0)) * 0.013h);
                half dMist = (1.0h - exp(-(half)camDistF * 0.0018h)) * lerp(0.25h, 0.90h, vMist);
                color = lerp(color, unity_FogColor.rgb, saturate(dMist * 0.62h));
                color = MixFog(color, lerp(1.0, input.fogFactor, vMist * 0.65 + 0.35));
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings ShadowVert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                float3 swayedOS = ApplyWindSway(input.positionOS.xyz);
                float3 posWS = TransformObjectToWorld(swayedOS);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDirWS));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = posCS;
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(ApplyWindSway(input.positionOS.xyz));
                return output;
            }

            half4 DepthFrag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
            };

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(ApplyWindSway(input.positionOS.xyz));
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DepthNormalsFrag(Varyings input, half facing : VFACE) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS * facing), 0.0h);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
