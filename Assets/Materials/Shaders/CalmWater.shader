// Stylised-realistic lake water for the bat house scene (URP, single pass instanced VR safe).
//
// Opaque on purpose: no scene-colour / depth texture reads, so it is cheap in VR and does not need any
// URP asset setting turned on. Look comes from:
//   * rippled normals made from world-space noise (scrolling in different directions, so no tiling and
//     no stretching on the huge scaled water box)
//   * Fresnel: looking straight down you see the water body colour, at a grazing angle it turns into a
//     mirror of the sky (the sunset reflection probe)
//   * a sharp sun glint that follows the ripples (the sparkling path under a low sun)
Shader "BatHouse/Calm Water"
{
    Properties
    {
        _ShallowColor("Shallow colour (looking down)", Color) = (0.10, 0.28, 0.30, 1)
        _DeepColor("Deep colour (grazing angle)", Color) = (0.015, 0.05, 0.10, 1)
        _BodyLight("Body lit by sun/sky", Range(0, 2)) = 0.8

        _ReflectionStrength("Sky reflection", Range(0, 2)) = 1
        _ReflectionTint("Reflection tint", Color) = (0.85, 0.92, 1, 1)
        _FresnelPower("Fresnel power (higher = less mirror)", Range(1, 8)) = 4
        _Roughness("Reflection blur", Range(0, 1)) = 0.08

        _RippleScale("Ripple size (1 / metres)", Range(0.02, 2)) = 0.3
        _RippleStrength("Ripple strength", Range(0, 1.5)) = 0.06
        _RippleSpeed("Ripple speed", Range(0, 3)) = 0.25
        _RippleFade("Calm out at distance (m)", Range(20, 500)) = 160

        _GlowColor("Glow colour", Color) = (0.12, 0.42, 0.55, 1)
        _GlowStrength("Glow (emission)", Range(0, 3)) = 0.5
        _DepthDistance("Depth fade distance (m)", Range(5, 300)) = 60

        _SunGlint("Sun glint brightness", Range(0, 10)) = 1
        _SunSharpness("Sun glint sharpness", Range(20, 2000)) = 150
        _CrestAmount("Light wave crests", Range(0, 1)) = 0.05
        _CrestColor("Crest colour", Color) = (0.7, 0.85, 0.9, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _ShallowColor;
            half4 _DeepColor;
            half _BodyLight;
            half _ReflectionStrength;
            half4 _ReflectionTint;
            half _FresnelPower;
            half _Roughness;
            float _RippleScale;
            half _RippleStrength;
            float _RippleSpeed;
            float _RippleFade;
            half4 _GlowColor;
            half _GlowStrength;
            float _DepthDistance;
            half _SunGlint;
            half _SunSharpness;
            half _CrestAmount;
            half4 _CrestColor;
        CBUFFER_END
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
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
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Wave height at a world-space xz position: three layers drifting in different directions.
            float WaveHeight(float2 p, float t)
            {
                float2 q = p * _RippleScale;
                float h = ValueNoise(q + float2(0.31, 0.12) * t) * 0.55;
                h += ValueNoise(q * 2.3 + float2(-0.21, 0.27) * t) * 0.30;
                h += ValueNoise(q * 5.1 + float2(0.17, -0.33) * t) * 0.15;
                return h;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float dist = length(GetCameraPositionWS() - input.positionWS);

                // Ripples on the top face only (the sides of the water box are never really seen).
                float t = _Time.y * _RippleSpeed;
                float2 p = input.positionWS.xz;
                float e = 0.15 / max(_RippleScale, 0.001);
                float h0 = WaveHeight(p, t);
                float hx = WaveHeight(p + float2(e, 0), t);
                float hz = WaveHeight(p + float2(0, e), t);
                float calm = saturate(1.0 - dist / _RippleFade);
                float strength = _RippleStrength * calm * calm;
                float3 rippleNormal = normalize(float3(-(hx - h0) / e * strength * 6.0, 1.0, -(hz - h0) / e * strength * 6.0));
                float topFace = saturate(normalize(input.normalWS).y * 4.0 - 2.0);
                float3 N = normalize(lerp(normalize(input.normalWS), rippleNormal, topFace));

                half ndotv = saturate(dot(N, viewDir));
                half fresnel = 0.02h + 0.98h * pow(1.0h - ndotv, _FresnelPower);
                fresnel = saturate(fresnel * _ReflectionStrength);

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 lightColor = mainLight.color * mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                // Water body: lighter and greener straight down, darker and bluer at a shallow angle.
                // Fake depth: water looks shallow and light close by, and deepens with distance and at low angles.
                half depthT = saturate(dist / _DepthDistance);
                half3 body = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(ndotv * 2.0h) * (1.0h - depthT * 0.8h));
                half3 sky = SampleSH(half3(0, 1, 0));
                half3 bodyLit = body * (sky + lightColor * 0.25h) * _BodyLight;

                // Mirror of the sky / sunset.
                half3 reflectVec = reflect(-viewDir, N);
                half3 reflection = GlossyEnvironmentReflection(reflectVec, _Roughness, 1.0h) * _ReflectionTint.rgb;

                half3 color = lerp(bodyLit, reflection, fresnel);

                // Pale crests on the tops of the ripples.
                half crest = smoothstep(0.62, 0.85, h0) * _CrestAmount * calm;
                color += _CrestColor.rgb * (sky * 0.6h + lightColor * 0.2h) * crest;

                // Sun glint: sharp highlight that breaks up on the ripples.
                float3 halfVec = normalize(mainLight.direction + viewDir);
                half spec = pow(saturate(dot(N, halfVec)), _SunSharpness) * _SunGlint;
                color += lightColor * spec * topFace;

                // Soft glow from the water itself, a little stronger further out so the lake reads at night.
                color += _GlowColor.rgb * _GlowStrength * lerp(0.6h, 1.0h, depthT) * topFace;

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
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
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half DepthFrag(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
