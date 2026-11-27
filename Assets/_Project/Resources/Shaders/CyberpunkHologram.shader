Shader "GoapSandbox/CyberpunkHologram"
{
    Properties
    {
        [HDR] _BaseColor("Base Color", Color) = (0.05, 0.90, 1.0, 1.0)
        [HDR] _RimColor("Rim Color", Color) = (0.25, 1.0, 0.85, 1.0)
        _FresnelPower("Fresnel Power", Range(0.5, 6.0)) = 2.6
        _ScanFreq("Scanline Frequency", Float) = 28.0
        _ScanSpeed("Scanline Speed", Float) = 4.5
        _Alpha("Alpha", Range(0.0, 1.0)) = 0.42
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "CyberpunkHologram"

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RimColor;
                float _FresnelPower;
                float _ScanFreq;
                float _ScanSpeed;
                float _Alpha;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 normalWS = normalize(input.normalWS);

                float ndotv = saturate(dot(normalWS, viewDir));
                float fresnel = pow(1.0 - ndotv, _FresnelPower);

                float scanWave = 0.5 + 0.5 * sin(input.positionWS.y * _ScanFreq - _Time.y * _ScanSpeed);
                float scanMask = lerp(0.55, 1.15, scanWave);
                float flicker = 0.92 + 0.08 * sin(_Time.y * 23.0 + input.positionWS.y * 5.0);

                half3 color = lerp(_BaseColor.rgb, _RimColor.rgb, fresnel) * scanMask * flicker;
                half alpha = saturate((_Alpha + fresnel * 0.55) * scanMask);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
