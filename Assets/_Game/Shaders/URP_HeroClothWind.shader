Shader "RidersMobile/URP_HeroClothWind"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 1.15
        [NoScaleOffset] _MetallicGlossMap ("Metallic (RGB) Smoothness (A)", 2D) = "black" {}
        _Metallic ("Metallic", Range(0, 1)) = 1.0
        _Smoothness ("Smoothness", Range(0, 1)) = 1.0
        _VelvetRimColor ("Fabric Rim Sheen Color", Color) = (0.78, 0.86, 1.0, 1)
        _VelvetRimStrength ("Fabric Rim Strength", Range(0, 1)) = 0.28
        _ClothFlutterAmp ("Cloth Flutter Amplitude", Range(0, 0.05)) = 0.022
        _ClothWaveFreq ("Cloth Wave Frequency", Float) = 24.0
        _ClothWrinkleStrength ("Dynamic Wrinkle Normal Strength", Range(0, 1.5)) = 0.65
        _RiderWindDirOS ("Wind Dir OS", Vector) = (0, 0, -1, 0)
        _RiderWindStrength ("Wind Strength", Range(0, 2)) = 0.35
        _GrimeAmount ("Mud/Snow/Dust Buildup", Range(0, 1)) = 0.0
        _GrimeColor ("Grime Color", Color) = (0.90, 0.94, 0.99, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _VelvetRimColor;
            half4 _RiderWindDirOS;
            half4 _GrimeColor;
            half _BumpScale;
            half _Metallic;
            half _Smoothness;
            half _VelvetRimStrength;
            half _ClothFlutterAmp;
            float _ClothWaveFreq;
            half _ClothWrinkleStrength;
            half _RiderWindStrength;
            half _GrimeAmount;
        CBUFFER_END

        float ComputeClothMask(float3 posOS)
        {
            // Keep helmet/head (>1.46m), boots (<0.36m) and hands/forearms on grips (|x|>0.30m) rigid
            float yLow = smoothstep(0.32, 0.56, posOS.y);
            float yHigh = 1.0 - smoothstep(1.30, 1.48, posOS.y);
            float armMask = 1.0 - smoothstep(0.24, 0.34, abs(posOS.x));
            return saturate(yLow * yHigh * armMask);
        }

        float3 ApplyClothWind(float3 posOS, float3 normalOS, out float wrinkleSlope, out float clothMask)
        {
            clothMask = ComputeClothMask(posOS);
            float windAmt = saturate(_RiderWindStrength);
            if (clothMask < 0.001 || windAmt < 0.001)
            {
                wrinkleSlope = 0.0;
                return posOS;
            }

            float3 windDir = length(_RiderWindDirOS.xyz) > 0.01 ? normalize(_RiderWindDirOS.xyz) : float3(0, 0, -1);
            float t = _Time.y * (_ClothWaveFreq * (0.45 + 0.75 * windAmt));
            float phase1 = posOS.y * 19.0 + posOS.x * 11.0 - t;
            float phase2 = posOS.y * 31.0 - posOS.z * 16.0 - t * 1.42;
            float wave1 = sin(phase1);
            float wave2 = cos(phase2) * 0.55;
            float combined = (wave1 + wave2) * 0.65;

            // Back edge of jersey/pants billows harder into the wind stream
            float backBias = lerp(0.55, 1.15, saturate(-posOS.z * 4.0 + 0.5));
            float disp = combined * _ClothFlutterAmp * windAmt * clothMask * backBias;

            wrinkleSlope = (cos(phase1) + sin(phase2) * 0.7) * windAmt * clothMask;
            return posOS + normalOS * disp + windDir * (abs(disp) * 0.65);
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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);           SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);           SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap);  SAMPLER(sampler_MetallicGlossMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 tangentWS  : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
                half3  clothData  : TEXCOORD5; // x = wrinkleSlope, y = clothMask, z = localY
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float wrinkleSlope, clothMask;
                float3 displacedOS = ApplyClothWind(input.positionOS.xyz, input.normalOS, wrinkleSlope, clothMask);

                VertexPositionInputs posInputs = GetVertexPositionInputs(displacedOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.tangentWS = float4(normInputs.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                output.clothData = half3(wrinkleSlope, clothMask, input.positionOS.y);
                return output;
            }

            half4 Frag(Varyings input, half facing : VFACE) : SV_Target
            {
                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half4 mrTex = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, input.uv);
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);

                // Dynamic traveling cloth wrinkle perturbation so sunlight catches rippling folds!
                nTS.xy += half2(input.clothData.x * 0.36h, input.clothData.x * 0.22h) * _ClothWrinkleStrength;
                nTS = SafeNormalize(nTS);

                half3 N = SafeNormalize(input.normalWS * facing);
                half3 T = SafeNormalize(input.tangentWS.xyz);
                half3 B = cross(N, T) * input.tangentWS.w;
                half3 normalWS = SafeNormalize(T * nTS.x + B * nTS.y + N * nTS.z);
                half3 viewDirWS = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));

                SurfaceData surfaceData = (SurfaceData)0;
                half3 albedo = baseTex.rgb * _BaseColor.rgb;
                half smooth = saturate(mrTex.a * _Smoothness);

                // Progressive lower-body mud/snow/canyon-dust splatter buildup
                if (_GrimeAmount > 0.005h)
                {
                    half lowMask = 1.0h - smoothstep(0.18h, 0.96h, input.clothData.z);
                    half grain = frac(sin(dot(floor(input.uv * 42.0), float2(12.9898, 78.233))) * 43758.5453);
                    half splat = saturate(lowMask * (0.45h + 0.55h * smoothstep(0.28h, 0.85h, grain))) * _GrimeAmount;
                    albedo = lerp(albedo, _GrimeColor.rgb, splat * 0.85h);
                    smooth = lerp(smooth, 0.14h, splat * 0.65h);
                }

                surfaceData.albedo = albedo;
                surfaceData.metallic = saturate(mrTex.r * _Metallic);
                surfaceData.smoothness = smooth;
                surfaceData.normalTS = nTS;
                surfaceData.occlusion = 1.0h;
                surfaceData.alpha = 1.0h;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                half4 col = UniversalFragmentPBR(inputData, surfaceData);

                // Sun-aligned velvet rim backlight so rider & helmet pop crisply against dark forests
                Light mainLight = GetMainLight();
                half rim = pow(1.0h - saturate(dot(normalWS, viewDirWS)), 3.2h);
                half sunBacklit = saturate(dot(-mainLight.direction, viewDirWS) * 0.5h + 0.5h);
                half3 rimCol = lerp(_VelvetRimColor.rgb, mainLight.color * 1.15h, sunBacklit * 0.6h);
                col.rgb += rimCol * (rim * (_VelvetRimStrength * (0.35h + 0.65h * input.clothData.y)) * (0.55h + 0.65h * sunBacklit));
                col.rgb = MixFog(col.rgb, input.fogFactor);
                return half4(col.rgb, 1.0h);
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                float ws, cm;
                float3 displacedOS = ApplyClothWind(input.positionOS.xyz, input.normalOS, ws, cm);
                float3 posWS = TransformObjectToWorld(displacedOS);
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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                float ws, cm;
                output.positionCS = TransformObjectToHClip(ApplyClothWind(input.positionOS.xyz, input.normalOS, ws, cm));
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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings output;
                float ws, cm;
                output.positionCS = TransformObjectToHClip(ApplyClothWind(input.positionOS.xyz, input.normalOS, ws, cm));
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
