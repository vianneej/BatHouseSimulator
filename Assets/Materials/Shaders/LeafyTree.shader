// Fluffy, stylized foliage for the low-poly trees.
//
// The tree models use one shared color-palette texture for trunk and leaves, and each canopy is a
// plain blob (a low-poly ball whose origin is at its center). This shader keeps the canopy SOLID and
// makes it look like soft clumps of leaves:
//   1. Round shading: leaf parts are lit as if they were smooth balls (normals point away from the
//      blob's center), so the faceted low-poly look disappears.
//   2. Painted leaves: a leaf pattern is projected onto the canopy and used for color only, so you see
//      individual leaves, dark gaps between them for depth, and bigger light/dark clusters.
//   3. Leafy edge: only near the outline are leaf-shaped bites cut out, so the silhouette looks like
//      a cloud of leaves instead of a smooth ball. The inside stays solid.
//   4. Soft stylized light: warm highlights, cool shadow color, brighter on top.
// Leaf parts are found by color (green swatches = leaves, brown = trunk). The trunk is untouched.
Shader "BatHouse/Leafy Tree"
{
    Properties
    {
        [MainTexture] _BaseMap("Palette (Base Map)", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)

        [Header(Painted leaves)]
        _LeafTex("Leaf Pattern (alpha = leaf shape)", 2D) = "white" {}
        _LeafSize("Leaf size: meters per pattern tile (bigger = bigger leaves)", Range(0.5, 20)) = 5
        _LeafShadeAmount("Light/dark variation between leaves", Range(0, 1)) = 0.6
        _GapDarkness("Darkness between leaves (gives depth)", Range(0, 1)) = 0.4
        _ClumpSize("Cluster size in meters", Range(2, 40)) = 14
        _ClumpAmount("Light/dark variation between clusters", Range(0, 1)) = 0.5

        [Header(Fluffy edge)]
        _EdgeLeafiness("Leafy edge (0 = smooth solid ball)", Range(0, 1)) = 1
        _EdgeWidth("How far in from the edge the leaves start", Range(0.05, 0.9)) = 0.35
        _Cutoff("Leaf shape cutoff at the edge", Range(0.05, 0.95)) = 0.5
        _Smooth("Round shading (0 = faceted, 1 = smooth ball)", Range(0, 1)) = 0.9

        [Header(Color and light)]
        _ShadowTint("Shadow color", Color) = (0.62, 0.72, 1, 1)
        _HighlightTint("Highlight color", Color) = (1, 0.97, 0.82, 1)
        _TopLight("Brighter on top", Range(0, 1)) = 0.35
        _Wrap("Soft Light Wrap", Range(0, 1)) = 0.5
        [Toggle] _DappledShadows("Leafy, speckled shadows on the ground", Float) = 1

        [Header(Finding the leaves)]
        [Toggle] _AllLeaves("Treat the whole mesh as leaves", Float) = 0
        _GreenBias("Leaf detection bias (raise if some leaves stay trunk-like)", Range(-0.2, 0.2)) = 0

        [Header(Wind)]
        _WindStrength("Wind Strength (meters)", Range(0, 2)) = 0.5
        _WindSpeed("Wind Speed", Range(0, 5)) = 1.0
        _WindDirection("Wind Direction (X, Z)", Vector) = (1, 0, 0.35, 0)
        _Flutter("Flutter (small fast wobble)", Range(0, 1)) = 0.5
        _TreeHeight("Height in meters where sway is full", Range(1, 60)) = 25

        _TrunkTarget("Trunk brightness all trees are pulled towards", Range(0.002, 0.2)) = 0.025
        _TrunkUnify("How strongly (0 = keep original, 1 = all the same)", Range(0, 1)) = 0.8
        _TrunkDarken("Extra trunk darkening", Range(0.2, 1.5)) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _LeafSize;
            half _LeafShadeAmount;
            half _GapDarkness;
            float _ClumpSize;
            half _ClumpAmount;
            half _EdgeLeafiness;
            half _EdgeWidth;
            half _Cutoff;
            half _Smooth;
            half4 _ShadowTint;
            half4 _HighlightTint;
            half _TopLight;
            half _Wrap;
            half _DappledShadows;
            half _AllLeaves;
            half _GreenBias;
            float _WindStrength;
            float _WindSpeed;
            float4 _WindDirection;
            float _Flutter;
            float _TreeHeight;
            half _TrunkTarget;
            half _TrunkUnify;
            half _TrunkDarken;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_LeafTex);
        SAMPLER(sampler_LeafTex);

        // 1 on leaf-colored parts (green), 0 on the trunk (brown or grey).
        half LeafMask(half3 paletteColor)
        {
            if (_AllLeaves > 0.5h)
            {
                return 1.0h;
            }
            return saturate((paletteColor.g - paletteColor.r + _GreenBias) / 0.04h);
        }

        // Projects the leaf pattern from the X, Y and Z directions and blends by which way the surface faces.
        // `size` is how many meters one tile of the pattern covers.
        void SampleLeafPattern(float3 patternPos, float3 blendNormal, float size, out half alpha, out half shade)
        {
            float3 w = pow(abs(blendNormal), 4.0);
            w /= max(w.x + w.y + w.z, 0.0001);

            float s = max(size, 0.01);
            half4 sx = SAMPLE_TEXTURE2D(_LeafTex, sampler_LeafTex, patternPos.zy / s);
            half4 sy = SAMPLE_TEXTURE2D(_LeafTex, sampler_LeafTex, patternPos.xz / s);
            half4 sz = SAMPLE_TEXTURE2D(_LeafTex, sampler_LeafTex, patternPos.xy / s);

            alpha = sx.a * w.x + sy.a * w.y + sz.a * w.z;
            shade = sx.r * w.x + sy.r * w.y + sz.r * w.z;
        }

        // 0 in the middle of the canopy as seen from the camera, 1 right at its outline.
        half EdgeAmount(float3 positionWS, float3 radialWS, half leaf)
        {
            half3 viewDir = GetWorldSpaceNormalizeViewDir(positionWS);
            half rim = 1.0h - saturate(dot(normalize(radialWS), viewDir));
            return smoothstep(1.0h - _EdgeWidth, 1.0h, rim) * _EdgeLeafiness * leaf;
        }

        // Wind sway. Each vertex moves by an amount that depends on its height above its own pivot
        // (the base of the trunk, or the center of a leaf ball), so a leaf ball's top moves more than its bottom.
        float3 ApplyWind(float3 positionWS, float3 pivotWS)
        {
            float height = max(positionWS.y - pivotWS.y, 0.0);
            float amount = saturate(height / max(_TreeHeight, 0.01)) * _WindStrength;

            float2 dir = _WindDirection.xz;
            dir = dot(dir, dir) > 0.0001 ? normalize(dir) : float2(1, 0);

            float time = _Time.y * _WindSpeed;
            float phase = pivotWS.x * 0.13 + pivotWS.z * 0.17;
            float sway = sin(time + phase) * 0.5 + 0.5;
            float flutter = sin(time * 3.7 + positionWS.x * 1.3 + positionWS.y * 1.9 + positionWS.z * 1.1);

            positionWS.xz += dir * (sway + flutter * 0.25 * _Flutter) * amount;
            positionWS.y += flutter * 0.1 * _Flutter * amount;
            return positionWS;
        }

        // Where the leaf pattern sits on this vertex: relative to the pivot so it moves with the tree,
        // plus a per-object offset so neighbouring balls don't have the identical leaf layout.
        float3 PatternPosition(float3 positionWS, float3 pivotWS)
        {
            float h = frac(sin(dot(pivotWS.xz, float2(12.9898, 78.233))) * 43758.5453);
            return (positionWS - pivotWS) + float3(h, h * 1.7, h * 2.3) * 5.0;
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
                float3 radialWS : TEXCOORD3;
                float3 patternPos : TEXCOORD4;
                float fogFactor : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 pivotWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 restWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 positionWS = ApplyWind(restWS, pivotWS);

                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.radialWS = restWS - pivotWS;
                output.patternPos = PatternPosition(restWS, pivotWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 palette = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                half leaf = LeafMask(palette.rgb);

                half front = IS_FRONT_VFACE(face, 1.0, -1.0);
                float3 meshNormal = normalize(input.normalWS) * front;
                float3 radialNormal = normalize(input.radialWS);

                // Leaves are shaded as smooth balls; the trunk keeps the mesh's own normals.
                float3 normalWS = normalize(lerp(meshNormal, radialNormal, _Smooth * leaf));
                float3 blendNormal = lerp(meshNormal, radialNormal, leaf);

                half smallAlpha, smallShade, bigAlpha, bigShade;
                SampleLeafPattern(input.patternPos, blendNormal, _LeafSize, smallAlpha, smallShade);
                SampleLeafPattern(input.patternPos + 3.7, blendNormal, _ClumpSize, bigAlpha, bigShade);

                // The outline becomes leaf-shaped; the middle of the canopy stays solid.
                half edge = EdgeAmount(input.positionWS, input.radialWS, leaf);
                clip(lerp(1.0h, smallAlpha, edge) - _Cutoff);

                // Painted look: dark gaps between leaves, light/dark leaves, light/dark clusters.
                half leafLook = lerp(1.0h - _GapDarkness, 1.0h, smallAlpha)
                              * lerp(1.0h, smallShade, _LeafShadeAmount)
                              * lerp(1.0h - _ClumpAmount, 1.0h, bigAlpha);
                half3 albedo = palette.rgb * lerp(1.0h, leafLook, leaf);

                // Trunks: pale trunks are pulled down to the dark brown, dark trunks get a bit darker still.
                half trunkLum = max(dot(palette.rgb, half3(0.2126h, 0.7152h, 0.0722h)), 0.0005h);
                half3 trunk = palette.rgb * pow(_TrunkTarget / trunkLum, _TrunkUnify) * _TrunkDarken;
                albedo = lerp(trunk, albedo, leaf);

                // Seen from the far side (through the leafy edge), we are looking at the inside of the canopy.
                albedo *= lerp(1.0h, 0.55h, leaf * (front < 0.0h ? 1.0h : 0.0h));

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half ndotl = dot(normalWS, mainLight.direction);
                half wrapped = saturate((ndotl + _Wrap) / (1.0 + _Wrap));
                half lit = smoothstep(0.2h, 0.85h, wrapped) * mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                half3 direct = mainLight.color * lit * _HighlightTint.rgb;
                half up = normalWS.y * 0.5h + 0.5h;
                half3 ambient = SampleSH(normalWS) * _ShadowTint.rgb * lerp(1.0h - _TopLight, 1.0h + _TopLight, up);

                half3 color = MixFog(albedo * (direct + ambient), input.fogFactor);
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
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 radialWS : TEXCOORD1;
                float3 patternPos : TEXCOORD2;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);

                float3 pivotWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 restWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 positionWS = ApplyWind(restWS, pivotWS);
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
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.radialWS = restWS - pivotWS;
                output.patternPos = PatternPosition(restWS, pivotWS);
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                half leaf = LeafMask(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb);
                half smallAlpha, smallShade;
                SampleLeafPattern(input.patternPos, normalize(input.radialWS), _LeafSize, smallAlpha, smallShade);

                // Leafy shadows let some light through between leaves; with the toggle off the shadow is solid.
                clip(lerp(1.0h, smallAlpha, leaf * _DappledShadows) - _Cutoff);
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
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 radialWS : TEXCOORD2;
                float3 patternPos : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 pivotWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 restWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 positionWS = ApplyWind(restWS, pivotWS);

                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.radialWS = restWS - pivotWS;
                output.patternPos = PatternPosition(restWS, pivotWS);
                return output;
            }

            // Must cut exactly the same holes as ForwardLit, or the depth would not match what is drawn.
            half DepthFrag(Varyings input) : SV_Target
            {
                half leaf = LeafMask(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb);
                half smallAlpha, smallShade;
                SampleLeafPattern(input.patternPos, normalize(input.radialWS), _LeafSize, smallAlpha, smallShade);

                half edge = EdgeAmount(input.positionWS, input.radialWS, leaf);
                clip(lerp(1.0h, smallAlpha, edge) - _Cutoff);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
