Shader "TS2/EnergyShield"
{
    Properties
    {
        [PerRendererData] _BaseColor ("Base Color", Color) = (0.24, 0.72, 1.0, 1.0)
        [PerRendererData] _RimColor ("Rim Color", Color) = (0.55, 0.92, 1.0, 1.0)
        [PerRendererData] _RimPower ("Rim Power", Range(0.5, 8.0)) = 3.6
        [PerRendererData] _CenterAlpha ("Center Alpha", Range(0.0, 1.0)) = 0.015
        [PerRendererData] _EdgeAlpha ("Edge Alpha", Range(0.0, 1.0)) = 0.55
        [PerRendererData] _EdgeFade ("UV Edge Fade (Arc)", Range(0.0, 1.0)) = 0.0
        [PerRendererData] _ScanStrength ("Scanline Strength", Range(0.0, 1.0)) = 0.0
        [PerRendererData] _PulsePhase ("Pulse Phase", Float) = 0.0
        [PerRendererData] _HitFlash ("Hit Flash", Range(0.0, 1.0)) = 0.0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "EnergyShieldPass"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Intentionally outside UnityPerMaterial CBUFFER so MaterialPropertyBlock works reliably on WebGL2 (matches TS2_TankBaseSkin).
            float4 _BaseColor;
            float4 _RimColor;
            float _RimPower;
            float _CenterAlpha;
            float _EdgeAlpha;
            float _EdgeFade;
            float _ScanStrength;
            float _PulsePhase;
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
                output.uv = input.uv;
                output.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(GetCameraPositionWS() - input.positionWS);
                float ndotv = abs(dot(normalWS, viewDirWS));
                float fresnel = pow(saturate(1.0 - ndotv), max(0.25, _RimPower));

                float alpha = lerp(_CenterAlpha, _EdgeAlpha, fresnel);

                // Optional curved-arc border highlight and fade (used by Nova Lv.5 frontal shield).
                if (_EdgeFade > 0.001)
                {
                    float uDist = min(input.uv.x, 1.0 - input.uv.x);
                    float vDist = min(input.uv.y, 1.0 - input.uv.y);
                    float borderFadeU = smoothstep(0.0, 0.14, uDist);
                    float borderFadeV = smoothstep(0.0, 0.16, vDist);
                    float borderMask = lerp(1.0, borderFadeU * borderFadeV, saturate(_EdgeFade));

                    // Bright outline band near edges of the frontal shield arc.
                    float rimU = 1.0 - smoothstep(0.02, 0.11, uDist);
                    float rimV = 1.0 - smoothstep(0.02, 0.14, vDist);
                    float edgeBand = max(rimU, rimV) * _EdgeFade;
                    fresnel = saturate(fresnel + edgeBand * 0.75);
                    alpha = max(alpha * borderMask, edgeBand * _EdgeAlpha * 0.95);
                }

                // Subtle procedural energy scanlines (no textures required).
                if (_ScanStrength > 0.001)
                {
                    float wave = 0.5 + 0.5 * sin(input.uv.y * 38.0 - _PulsePhase * 4.0);
                    float pulse = 0.88 + 0.12 * sin(_PulsePhase * 2.2);
                    float scanBoost = lerp(1.0, 0.75 + 0.55 * wave, saturate(_ScanStrength));
                    alpha *= scanBoost * pulse;
                }

                half3 col = lerp(_BaseColor.rgb, _RimColor.rgb, fresnel);
                col = lerp(col, half3(1.0, 1.0, 1.0), saturate(_HitFlash));
                alpha = saturate(alpha + _HitFlash * 0.45);
                alpha *= _BaseColor.a;

                col = MixFog(col, input.fogCoord);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
