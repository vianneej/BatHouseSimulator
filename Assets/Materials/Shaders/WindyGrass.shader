// Grass that sways in the wind. Works on terrain detail meshes (Paint Details) and normal meshes.
// The bottom of each blade stays put and the top moves, with gusts rolling across the field.
// Lighting is simple and soft (wraps around the blade) so thin grass doesn't look flat-shaded.
Shader "BatHouse/Windy Grass"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)

        [Header(Wind)]
        _WindStrength("Wind Strength (meters at the tip)", Range(0, 1)) = 0.12
        _WindSpeed("Wind Speed", Range(0, 5)) = 1.3
        _GustSize("Gust Size (bigger = wider waves)", Range(1, 60)) = 12
        _WindDirection("Wind Direction (X, Z)", Vector) = (1, 0, 0.35, 0)
        _Flutter("Flutter (small fast wobble)", Range(0, 1)) = 0.3
        _GrassHeight("Grass Height in meters (where sway is full)", Range(0.05, 5)) = 0.8

        [Header(Lighting)]
        _Wrap("Soft Light Wrap", Range(0, 1)) = 0.5
        _BottomDarkening("Darker at the roots", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _WindStrength;
            float _WindSpeed;
            float _GustSize;
            float4 _WindDirection;
            float _Flutter;
            float _GrassHeight;
            half _Wrap;
            half _BottomDarkening;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        // 0 at the root of the blade, 1 at the height where it sways fully.
        float BendAmount(float3 positionWS, float3 rootWS)
        {
            float t = saturate((positionWS.y - rootWS.y) / max(_GrassHeight, 0.01));
            return t * t;
        }

        // Moves a vertex with the wind. Returns the new world position.
        float3 ApplyWind(float3 positionOS, out float bend)
        {
            float3 positionWS = TransformObjectToWorld(positionOS);
            float3 rootWS = TransformObjectToWorld(float3(0, 0, 0)); // each clump's own origin
            bend = BendAmount(positionWS, rootWS);

            float2 dir = _WindDirection.xz;
            dir = dot(dir, dir) > 0.0001 ? normalize(dir) : float2(1, 0);

            float time = _Time.y * _WindSpeed;
            // Big slow gusts travelling along the wind direction...
            float along = dot(rootWS.xz, dir) / max(_GustSize, 0.01);
            float gust = sin(time - along) * 0.5 + 0.5;
            gust = gust * 0.75 + (sin(time * 0.37 - along * 0.5) * 0.5 + 0.5) * 0.25;
            // ...plus a little fast flutter that differs per clump.
            float flutter = sin(time * 4.1 + rootWS.x * 1.7 + rootWS.z * 2.3) * _Flutter;

            float push = (gust + flutter * 0.5) * _WindStrength * bend;
            positionWS.xz += dir * push;
            positionWS.y -= abs(push) * 0.25 * bend; // tips dip a little as they lean
            return positionWS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                float bend : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float bend;
                float3 positionWS = ApplyWind(input.positionOS.xyz, bend);

                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                output.bend = bend;
                return output;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;

                float3 normalWS = normalize(input.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half ndotl = dot(normalWS, mainLight.direction);
                half wrapped = saturate((ndotl + _Wrap) / (1.0 + _Wrap));
                half3 lighting = mainLight.color * (mainLight.distanceAttenuation * mainLight.shadowAttenuation * wrapped);
                lighting += SampleSH(normalWS);

                // Roots sit in the shade of the blades around them.
                half rootShade = lerp(1.0 - _BottomDarkening, 1.0, saturate(sqrt(input.bend)));

                half3 color = albedo.rgb * lighting * rootShade;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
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

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);

                float bend;
                float3 positionWS = ApplyWind(input.positionOS.xyz, bend);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirection = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirection = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float bend;
                output.positionCS = TransformWorldToHClip(ApplyWind(input.positionOS.xyz, bend));
                return output;
            }

            half DepthFrag(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
