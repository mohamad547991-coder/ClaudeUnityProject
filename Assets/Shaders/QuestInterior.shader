Shader "Curator/QuestInterior"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo",2D)="white" {}
        [MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
        _EmissionMap("Emission",2D)="white" {}
        _EmissionColor("Emission tint",Color)=(0,0,0,0)
        _BumpMap("Normal",2D)="bump" {}
        _BumpScale("Normal scale",Float)=1
        _Metallic("Metallic",Float)=0
        _Smoothness("Smoothness",Float)=0
        _Surface("Surface",Float)=0
        _SrcBlend("Source blend",Float)=1
        _DstBlend("Destination blend",Float)=0
        _ZWrite("Depth write",Float)=1
        _Cutoff("Alpha cutoff",Float)=0
        _Cull("Cull mode",Float)=2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "QuestForward"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _SURFACE_TYPE_TRANSPARENT
            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma multi_compile_instancing
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float _DebugLighting;
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _EmissionColor;
                float _Cutoff;
                float _BumpScale;
                float _Metallic;
                float _Smoothness;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS:POSITION;
                float3 normalOS:NORMAL;
                float4 tangentOS:TANGENT;
                float2 uv:TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float2 uv:TEXCOORD0;
                float3 positionWS:TEXCOORD1;
                half3 normalWS:TEXCOORD2;
                #if defined(_NORMALMAP)
                    half4 tangentWS:TEXCOORD3;
                #endif
                half fogFactor:TEXCOORD4;
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    half3 vertexLight:TEXCOORD5;
                #endif
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    float4 shadowCoord:TEXCOORD6;
                #endif
                float4 positionCS:SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionWS = vertexInput.positionWS;
                output.positionCS = vertexInput.positionCS;
                output.normalWS = normalInput.normalWS;
                #if defined(_NORMALMAP)
                    half sign = input.tangentOS.w * GetOddNegativeScale();
                    output.tangentWS = half4(normalInput.tangentWS.xyz, sign);
                #endif
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    output.vertexLight = VertexLighting(vertexInput.positionWS, normalInput.normalWS);
                #endif
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    output.shadowCoord = GetShadowCoord(vertexInput);
                #endif
                return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 albedo = SampleAlbedoAlpha(input.uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap));
                half alpha = Alpha(albedo.a, _BaseColor, _Cutoff);
                albedo.rgb *= _BaseColor.rgb;

                half3 normalWS;
                #if defined(_NORMALMAP)
                    half3 normalTS = SampleNormal(input.uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
                    half sgn = input.tangentWS.w;
                    half3 bitangentWS = sgn * cross(input.normalWS.xyz, input.tangentWS.xyz);
                    half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, bitangentWS.xyz, input.normalWS.xyz);
                    normalWS = TransformTangentToWorld(normalTS, tangentToWorld);
                #else
                    normalWS = input.normalWS;
                #endif
                normalWS = NormalizeNormalPerPixel(normalWS);
                half3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                BRDFData brdfData;
                InitializeBRDFData(albedo.rgb, saturate(_Metallic), half3(0.0, 0.0, 0.0), saturate(_Smoothness), alpha, brdfData);

                half3 ambient = max(SampleSH(normalWS), half3(0.0, 0.0, 0.0)) * brdfData.diffuse;
                half3 direct = half3(0.0, 0.0, 0.0);
                half4 shadowMask = half4(1.0, 1.0, 1.0, 1.0);
                float4 shadowCoord = float4(0.0, 0.0, 0.0, 0.0);
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    shadowCoord = input.shadowCoord;
                #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif

                Light mainLight = GetMainLight(shadowCoord, input.positionWS, shadowMask);
                direct += LightingPhysicallyBased(brdfData, mainLight, normalWS, viewDirectionWS);

                #if defined(_ADDITIONAL_LIGHTS)
                    uint lightCount = GetAdditionalLightsCount();
                    for (uint lightIndex = 0u; lightIndex < lightCount; ++lightIndex)
                    {
                        Light light = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                        #if defined(UNITY_PLATFORM_META_QUEST)
                            if (light.distanceAttenuation > 0.0)
                        #endif
                        {
                            direct += LightingPhysicallyBased(brdfData, light, normalWS, viewDirectionWS);
                        }
                    }
                #endif
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    direct += input.vertexLight * brdfData.diffuse;
                #endif

                half3 emission = SampleEmission(input.uv, _EmissionColor.rgb, TEXTURE2D_ARGS(_EmissionMap, sampler_EmissionMap));
                half3 lighting = ambient + direct + emission;
                if (_DebugLighting > 0.5 && _DebugLighting < 1.5) lighting = ambient;
                else if (_DebugLighting > 1.5 && _DebugLighting < 2.5) lighting = direct;
                else if (_DebugLighting > 2.5 && _DebugLighting < 3.5) lighting = albedo.rgb;
                else if (_DebugLighting > 3.5)
                {
                    half3 legacy = half3(0.30, 0.31, 0.33) + max(SampleSH(normalWS), half3(0.0, 0.0, 0.0));
                    legacy += mainLight.color * (mainLight.shadowAttenuation * saturate(dot(normalWS, mainLight.direction)));
                    #ifdef _ADDITIONAL_LIGHTS
                    for (uint legacyIndex = 0u; legacyIndex < lightCount; ++legacyIndex)
                    {
                        Light legacyLight = GetAdditionalLight(legacyIndex, input.positionWS, shadowMask);
                        legacy += legacyLight.color * (legacyLight.distanceAttenuation * legacyLight.shadowAttenuation * saturate(dot(normalWS, legacyLight.direction)));
                    }
                    #endif
                    lighting = albedo.rgb * min(legacy, half3(3.0, 3.0, 3.0)) + emission;
                }
                else if (_DebugLighting > 4.5 && _DebugLighting < 5.5) lighting = brdfData.diffuse;
                else if (_DebugLighting > 5.5) lighting = half3(1.0, 1.0, 1.0);
                half3 color = MixFog(lighting, input.fogFactor);
                return half4(color, alpha);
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
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _EmissionColor;
                float _Cutoff;
                float _BumpScale;
                float _Metallic;
                float _Smoothness;
            CBUFFER_END
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _EmissionColor;
                float _Cutoff;
                float _BumpScale;
                float _Metallic;
                float _Smoothness;
            CBUFFER_END
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
