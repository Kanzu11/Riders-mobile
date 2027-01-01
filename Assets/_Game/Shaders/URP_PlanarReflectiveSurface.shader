Shader "RidersMobile/URP_PlanarReflectiveSurface"
{
    Properties
    {
        _BaseColor ("Surface Tint", Color) = (0.72, 0.88, 0.98, 0.82)
        [NoScaleOffset] _BumpMap ("Ripple / Ice Normal", 2D) = "bump" {}
        _BumpTiling ("Normal Tiling", Float) = 6.0
        _BumpScale ("Normal Strength", Range(0, 2)) = 0.28
        _RippleSpeed ("Ripple Scroll XY / ZW", Vector) = (0.025, 0.015, -0.02, 0.022)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.92
        _FresnelPower ("Fresnel Power", Range(1, 8)) = 4.2
        _MinReflection ("Base Reflection (F0)", Range(0, 1)) = 0.14
        _Distortion ("Reflection Distortion", Range(0, 0.15)) = 0.028
        _EdgeSoftness ("Edge Radial Fade", Range(0.01, 1)) = 0.28
        _ReflectionActive ("Planar RT Active", Float) = 0
        [HideInInspector] _PlanarReflectionTex ("Planar Reflection Tex", 2D) = "black" {}
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-10"
        }
        LOD 250

        Pass
        {
            Name "PlanarReflectiveForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BumpMap);             SAMPLER(sampler_BumpMap);
            TEXTURE2D(_PlanarReflectionTex); SAMPLER(sampler_PlanarReflectionTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _RippleSpeed;
                float _BumpTiling;
                half _BumpScale;
                half _Smoothness;
                half _FresnelPower;
                half _MinReflection;
                half _Distortion;
                half _EdgeSoftness;
                half _ReflectionActive;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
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
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 geomN = SafeNormalize(input.normalWS);
                half3 viewDirWS = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));

                // Dual scrolling normal ripples / ice micro-scratches
                float2 uvA = input.uv * _BumpTiling + _RippleSpeed.xy * _Time.y;
                float2 uvB = input.uv * (_BumpTiling * 1.43) + _RippleSpeed.zw * _Time.y;
                half3 nA = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvA), _BumpScale);
                half3 nB = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvB), _BumpScale * 0.7h);
                half3 rippleTS = SafeNormalize(half3(nA.xy + nB.xy, 1.0h));
                half3 normalWS = SafeNormalize(half3(geomN.x + rippleTS.x * 0.5h, geomN.y, geomN.z + rippleTS.y * 0.5h));

                // Schlick Fresnel
                half NdotV = saturate(dot(normalWS, viewDirWS));
                half fresnel = lerp(_MinReflection, 1.0h, pow(1.0h - NdotV, _FresnelPower));

                // Fallback HDRI skybox reflection (always active even when planar RT auto-sleeps!)
                half3 reflectDir = reflect(-viewDirWS, normalWS);
                half3 hdriRefl = GlossyEnvironmentReflection(reflectDir, 1.0h - _Smoothness, 1.0h);

                half3 reflColor = hdriRefl;
                if (_ReflectionActive > 0.5h)
                {
                    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    screenUV.x = 1.0 - screenUV.x;
                    float2 reflUV = clamp(screenUV + rippleTS.xy * _Distortion, float2(0.002, 0.002), float2(0.998, 0.998));
                    half3 planarSample = SAMPLE_TEXTURE2D(_PlanarReflectionTex, sampler_PlanarReflectionTex, reflUV).rgb;
                    reflColor = lerp(hdriRefl, planarSample, 0.82h);
                }

                // Crisp sun specular highlight
                Light mainLight = GetMainLight();
                half3 halfVec = SafeNormalize(mainLight.direction + viewDirWS);
                half specPower = lerp(32.0h, 240.0h, _Smoothness);
                half spec = pow(saturate(dot(normalWS, halfVec)), specPower) * _Smoothness;
                half3 sunSpec = mainLight.color * (spec * 1.4h);

                half3 surfaceColor = lerp(_BaseColor.rgb, reflColor, fresnel) + sunSpec;
                surfaceColor = MixFog(surfaceColor, input.fogFactor);

                // Soft organic edge fade (zero harsh rectangular borders on puddles/ice sheets)
                float2 centered = input.uv * 2.0 - 1.0;
                float edgeDist = length(centered);
                half edgeAlpha = 1.0h - smoothstep(1.0h - _EdgeSoftness, 1.0h, edgeDist);
                half finalAlpha = saturate(edgeAlpha * lerp(_BaseColor.a, 0.96h, fresnel));

                return half4(surfaceColor, finalAlpha);
            }
            ENDHLSL
        }
    }
}
