Shader "RidersMobile/URP_VolumetricLightBeam"
{
    Properties
    {
        _BeamColor ("Beam Color", Color) = (1.0, 0.93, 0.74, 0.22)
        _FresnelPower ("Edge Softness (Fresnel)", Range(0.5, 6)) = 2.2
        _DepthFadeDistance ("Terrain Soft-Intersection Fade (m)", Range(0.5, 20)) = 5.5
        _NoiseScale ("Dust Mote Scale", Float) = 3.5
        _NoiseSpeed ("Dust Scroll Speed", Vector) = (0.08, -0.14, 0.0, 0.0)
        _Intensity ("Intensity Multiplier", Range(0, 3)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+20"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VolumetricBeam"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BeamColor;
                half4 _NoiseSpeed;
                half _FresnelPower;
                float _DepthFadeDistance;
                float _NoiseScale;
                half _Intensity;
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
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normalWS = SafeNormalize(input.normalWS);
                half3 viewDirWS = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));

                // Smooth Fresnel falloff so beams never show harsh edges
                half fresnel = pow(saturate(abs(dot(normalWS, viewDirWS))), _FresnelPower);

                // Longitudinal fade (soft top entry and smooth bottom dissipation)
                half lengthFade = smoothstep(0.0h, 0.22h, (half)input.uv.y) * smoothstep(1.0h, 0.10h, (half)input.uv.y);

                // Near-camera fade so player never walks through a bright white wall
                float partZ = input.positionCS.w;
                half nearFade = saturate((partZ - 1.5) / 5.0);

                // Camera Depth Soft-Intersection Fade against terrain/props
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneZ = LinearEyeDepth(rawDepth, _ZBufferParams);
                half depthFade = saturate((sceneZ - partZ) / max(0.25, _DepthFadeDistance));

                // Dual scrolling dust-mote modulation
                float2 nUV1 = input.uv * _NoiseScale + _NoiseSpeed.xy * _Time.y;
                float2 nUV2 = input.uv * (_NoiseScale * 1.9) - _NoiseSpeed.xy * (_Time.y * 0.65);
                half dust = (half)(ValueNoise(nUV1) * 0.6 + ValueNoise(nUV2) * 0.4);
                half moteBoost = lerp(0.55h, 1.35h, dust);

                half alpha = _BeamColor.a * fresnel * lengthFade * nearFade * depthFade * moteBoost * _Intensity;
                return half4(_BeamColor.rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
