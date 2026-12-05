Shader "Custom/HDRP_WeaponCeilingDebris"
{
    Properties
    {
        [KeywordEnum(Whitewash_Salt, Plaster_Chunks, Faint_Haze)] _WeaponType ("Effect Mode", Float) = 0
        _LitColor ("Lit Color", Color) = (0.96, 0.95, 0.92, 1.0)
        _ShadowColor ("Shadow Color", Color) = (0.65, 0.63, 0.60, 1.0)
        _Opacity ("Overall Opacity", Range(0.0, 2.0)) = 1.0
        _DustSoftness ("Haze Softness", Range(0.1, 1.0)) = 0.9
        _NoiseScale ("Perlin Noise Scale", Float) = 4.0
        _NoiseErosion ("Cloud Breakup", Range(0.0, 1.0)) = 0.45
        _Jaggedness ("Angular Sharpness", Range(0.1, 1.0)) = 0.7
        _FacetRelief ("3D Facet Depth", Range(0.2, 3.0)) = 1.6
    }

    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "ForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _WEAPONTYPE_WHITEWASH_SALT _WEAPONTYPE_PLASTER_CHUNKS _WEAPONTYPE_FAINT_HAZE

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _LitColor;
                float4 _ShadowColor;
                float _Opacity;
                float _DustSoftness;
                float _NoiseScale;
                float _NoiseErosion;
                float _Jaggedness;
                float _FacetRelief;
            CBUFFER_END

            float hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float2 hash22(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return -1.0 + 2.0 * frac(sin(p) * 43758.5453123);
            }

            float perlinNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(dot(hash22(i + float2(0.0, 0.0)), f - float2(0.0, 0.0)),
                         dot(hash22(i + float2(1.0, 0.0)), f - float2(1.0, 0.0)), u.x),
                    lerp(dot(hash22(i + float2(0.0, 1.0)), f - float2(0.0, 1.0)),
                         dot(hash22(i + float2(1.0, 1.0)), f - float2(1.0, 1.0)), u.x),
                    u.y) * 0.5 + 0.5;
            }

            float evaluateShardSDF(float2 p, float seed, float jagged, int sides)
            {
                float maxPlane = -10.0;
                float stepAng = 6.2831853 / float(sides);
                for (int i = 0; i < sides; i++)
                {
                    float fi = float(i);
                    float ang = (fi * stepAng) + (hash11(seed + fi * 13.7) - 0.5) * jagged * 1.3;
                    float distOffset = lerp(0.45, 0.80, hash11(seed * 1.9 + fi * 7.3));
                    float2 dir = float2(cos(ang), sin(ang));
                    float plane = dot(p, dir) - distOffset;
                    maxPlane = max(maxPlane, plane);
                }
                return maxPlane;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 positionRWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionRWS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv.xy;
                float2 p = (uv - 0.5) * 2.0;
                float age = saturate(input.uv.z);
                float seed = input.uv.w * 73.19 + 1.0;

                float3 finalRGB = float3(1, 1, 1);
                float alpha = 0.0;

                #if defined(_WEAPONTYPE_WHITEWASH_SALT)
                    // Крупинки побелки / соли: четкие 4-гранные белые кристаллики
                    float eps = 0.03;
                    float dC = evaluateShardSDF(p, seed, _Jaggedness * 0.6, 4);
                    float dR = evaluateShardSDF(p + float2(eps, 0.0), seed, _Jaggedness * 0.6, 4);
                    float dU = evaluateShardSDF(p + float2(0.0, eps), seed, _Jaggedness * 0.6, 4);

                    float mask = smoothstep(0.05, -0.05, dC);
                    float3 n = normalize(float3((dC - dR) * _FacetRelief * 5.0, (dC - dU) * _FacetRelief * 5.0, 1.0));
                    float ndotl = saturate(dot(n, normalize(float3(-0.3, 0.8, 0.6))) * 0.5 + 0.5);

                    finalRGB = lerp(_ShadowColor.rgb, _LitColor.rgb, ndotl);
                    float fadeOut = smoothstep(1.0, 0.8, age);
                    alpha = saturate(mask * fadeOut * _Opacity * input.color.a);

                #elif defined(_WEAPONTYPE_PLASTER_CHUNKS)
                    // Кусочки штукатурки и камешки: 7-гранные осколки с глубоким рельефом
                    float eps = 0.025;
                    float dC = evaluateShardSDF(p, seed, _Jaggedness, 7);
                    float dR = evaluateShardSDF(p + float2(eps, 0.0), seed, _Jaggedness, 7);
                    float dU = evaluateShardSDF(p + float2(0.0, eps), seed, _Jaggedness, 7);

                    float mask = smoothstep(0.02, -0.04, dC);
                    float3 n = normalize(float3((dC - dR) * _FacetRelief * 9.0, (dC - dU) * _FacetRelief * 9.0, 1.0));
                    float ndotl = saturate(dot(n, normalize(float3(-0.4, 0.7, 0.6))) * 0.75 + 0.25);

                    finalRGB = lerp(_ShadowColor.rgb, _LitColor.rgb, ndotl);
                    float fadeOut = smoothstep(1.0, 0.75, age);
                    alpha = saturate(mask * fadeOut * _Opacity * input.color.a);

                #elif defined(_WEAPONTYPE_FAINT_HAZE)
                    // Едва заметная легкая взвесь побелки в воздухе (без густого тумана)
                    float2 noiseUV = uv * _NoiseScale + float2(seed * 0.37, age * 0.2);
                    float n1 = perlinNoise(noiseUV);
                    float n2 = perlinNoise(noiseUV * 2.1 + float2(5.2, 9.1)) * 0.5;
                    float dustNoise = saturate((n1 + n2) / 1.5);

                    float dist = length(p) + (dustNoise - 0.5) * _NoiseErosion;
                    float softMask = 1.0 - smoothstep(0.95 - _DustSoftness, 0.95, dist);

                    finalRGB = lerp(_ShadowColor.rgb, _LitColor.rgb, dustNoise);
                    float fadeIn = smoothstep(0.0, 0.15, age);
                    float fadeOut = smoothstep(1.0, 0.55, age);
                    alpha = saturate(softMask * fadeIn * fadeOut * _Opacity * input.color.a);
                #endif

                if (alpha <= 0.001) discard;
                return float4(finalRGB * input.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}