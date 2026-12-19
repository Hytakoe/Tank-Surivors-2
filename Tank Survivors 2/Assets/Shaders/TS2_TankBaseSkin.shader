Shader "TS2/TankBaseSkin"
{
    Properties
    {
        _BaseMap ("Palette Albedo", 2D) = "white" {}
        _EmissionMap ("Emission Mask", 2D) = "black" {}
        [PerRendererData] _BaseColor ("Skin Tint Color", Color) = (1, 1, 1, 1)
        [PerRendererData] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        [PerRendererData] _SkinBlend ("Skin Recolor Blend", Range(0, 1)) = 0
        [PerRendererData] _HitFlash ("Hit Flash", Range(0, 1)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            // Специально без SRP Batcher CBUFFER для _BaseColor/_EmissionColor/_SkinBlend,
            // чтобы MaterialPropertyBlock работал 100% надёжно на всех устройствах и в WebGL.
            float4 _BaseMap_ST;
            half _Smoothness;
            float4 _BaseColor;
            float4 _EmissionColor;
            float _SkinBlend;
            float _HitFlash;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = texCol.rgb;

                // UV-диапазон базовой песчаной брони игрока в Tex_ColorPalette_256
                // + цветовой фильтр в linear-пространстве для всех песочных/оливковых/коричневых фасок
                // (крышка двигателя, корма башни, люки), сохраняя оранжевые/красные фонари (g >= r * 0.48)
                // и не трогая тёмную сталь/решётки/свечение.
                float isUvSand = step(0.875, input.uv.y) * step(input.uv.x, 0.5);
                float isColorSand = step(albedo.b * 1.15, albedo.r)
                                  * step(albedo.b * 1.08, albedo.g)
                                  * step(0.05, albedo.r)
                                  * step(albedo.r * 0.48, albedo.g);
                float isBaseArmor = max(isUvSand, isColorSand);
                if (isBaseArmor > 0.5 && _SkinBlend > 0.001)
                {
                    float lum = dot(albedo, float3(0.299, 0.587, 0.114));
                    // Нормализация яркости относительно player_sand_base (~0.715), чтобы сохранить грани light/base/shadow
                    float shade = clamp(lum / 0.715, 0.45, 1.30);
                    half3 recolored = _BaseColor.rgb * shade;
                    albedo = lerp(albedo, recolored, saturate(_SkinBlend));
                }

                float3 normalWS = normalize(input.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half NdotL = saturate(dot(normalWS, mainLight.direction));
                half3 directDiffuse = mainLight.color * (NdotL * mainLight.shadowAttenuation);
                half3 ambient = SampleSH(normalWS);

                // Лёгкий блик (Blinn-Phong) в духе URP Simple Lit
                float3 viewDirWS = normalize(GetCameraPositionWS() - input.positionWS);
                float3 halfDir = normalize(mainLight.direction + viewDirWS);
                half specPower = exp2(10.0 * _Smoothness + 1.0);
                half spec = pow(saturate(dot(normalWS, halfDir)), specPower) * mainLight.shadowAttenuation * _Smoothness * 0.35;
                half3 specColor = mainLight.color * spec;

                half3 color = albedo * (directDiffuse + ambient) + specColor;

                half3 emissionMask = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb;
                color += emissionMask * _EmissionColor.rgb;

                // При явном hit-flash (_HitFlash = 1) подсвечиваем всю поверхность белым
                // (не зависит от HDR-яркости _EmissionColor редкостей Epic/Legendary/Mythic в Linear space).
                color = lerp(color, half3(1.0, 1.0, 1.0), saturate(_HitFlash));

                color = MixFog(color, input.fogCoord);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }

    FallBack "Universal Render Pipeline/Simple Lit"
}
