Shader "Custom/URP/Plane Auto Holes Shadow AO"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1,1,1,1)
        _Alpha ("Alpha", Range(0,1)) = 1
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.5
        _ShadowStrength ("Shadow Strength", Range(0,1)) = 1
        _AOStrength ("AO Strength", Range(0,1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="TransparentCutout"
            "Queue"="AlphaTest"
        }

        HLSLINCLUDE
        #pragma target 3.5

        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        #define MAX_CIRCLES 64
        #define MAX_RECTS 64

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float _Alpha;
            float _Cutoff;
            float _ShadowStrength;
            float _AOStrength;
        CBUFFER_END

        int _CircleCount;
        int _RectCount;

        // xy = center in Plane local XZ, z = radius, w = softness
        float4 _HoleCircles[MAX_CIRCLES];

        // xy = center in Plane local XZ, zw = size
        float4 _HoleRectsA[MAX_RECTS];

        // x = rotation radians, y = softness
        float4 _HoleRectsB[MAX_RECTS];

        float CircleMask(float2 p, float4 circle)
        {
            float2 center = circle.xy;
            float radius = circle.z;
            float softness = max(circle.w, 0.0001);
            float d = distance(p, center);
            return smoothstep(radius, radius + softness, d);
        }

        float RectSDF(float2 p, float2 halfSize)
        {
            float2 d = abs(p) - halfSize;
            return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
        }

        float RectMask(float2 p, float4 rectA, float4 rectB)
        {
            float2 center = rectA.xy;
            float2 size = max(rectA.zw, float2(0.0001, 0.0001));
            float angle = rectB.x;
            float softness = max(rectB.y, 0.0001);

            float2 q = p - center;
            float s = sin(-angle);
            float c = cos(-angle);

            float2 rotated;
            rotated.x = q.x * c - q.y * s;
            rotated.y = q.x * s + q.y * c;

            float sdf = RectSDF(rotated, size * 0.5);
            return smoothstep(0.0, softness, sdf);
        }

        float GetHoleMask(float2 localXZ)
        {
            float mask = 1.0;

            [loop]
            for (int i = 0; i < _CircleCount; i++)
                mask = min(mask, CircleMask(localXZ, _HoleCircles[i]));

            [loop]
            for (int i = 0; i < _RectCount; i++)
                mask = min(mask, RectMask(localXZ, _HoleRectsA[i], _HoleRectsB[i]));

            return mask;
        }

        void ClipHoles(float2 uv, float2 localXZ)
        {
            half textureAlpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a;
            half alpha = textureAlpha * _BaseColor.a * _Alpha * GetHoleMask(localXZ);
            clip(alpha - _Cutoff);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/AmbientOcclusion.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float2 localXZ : TEXCOORD3;
                half fogFactor : TEXCOORD4;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS);
                VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS);

                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = nrm.normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.localXZ = input.positionOS.xz;
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            half4 frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                ClipHoles(input.uv, input.localXZ);

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                half3 albedo = baseSample.rgb;

                half3 normalWS = normalize(input.normalWS);
                normalWS *= isFrontFace ? 1.0h : -1.0h;

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenUV);

                // Preserve the original texture hue. This shader is intentionally
                // "unlit + shadow/AO", rather than a fully lit material.
                // Directional light is normally the URP main light.
                half combinedShadow = mainLight.shadowAttenuation;

                // Point and spot lights are normally additional lights. Include
                // their shadow maps too, otherwise a scene lit only by a point/
                // spot light appears to have no realtime shadow on this material.
                #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light light = GetAdditionalLight(lightIndex, input.positionWS);
                    half affectsPixel = saturate(light.distanceAttenuation);
                    half additionalShadow = lerp(1.0h, light.shadowAttenuation, affectsPixel);
                    combinedShadow = min(combinedShadow, additionalShadow);
                LIGHT_LOOP_END
                #endif

                half shadowFactor = lerp(1.0h, combinedShadow, _ShadowStrength);
                half aoFactor = lerp(1.0h, ao.indirectAmbientOcclusion, _AOStrength);

                half3 color = albedo * shadowFactor * aoFactor;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 localXZ : TEXCOORD1;
            };

            float4 GetShadowPositionHClip(Attributes input)
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));

                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif

                return positionCS;
            }

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetShadowPositionHClip(input);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.localXZ = input.positionOS.xz;
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                ClipHoles(input.uv, input.localXZ);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }

            ZWrite On
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 localXZ : TEXCOORD1;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.localXZ = input.positionOS.xz;
                return output;
            }

            half4 DepthFrag(Varyings input) : SV_Target
            {
                ClipHoles(input.uv, input.localXZ);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }

            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float2 localXZ : TEXCOORD2;
            };

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.localXZ = input.positionOS.xz;
                return output;
            }

            half4 DepthNormalsFrag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                ClipHoles(input.uv, input.localXZ);

                float3 normalWS = normalize(input.normalWS);
                normalWS *= isFrontFace ? 1.0 : -1.0;

                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                    half3 packedNormalWS = PackFloat2To888(remappedOctNormalWS);
                    return half4(packedNormalWS, 0.0);
                #else
                    return half4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}
