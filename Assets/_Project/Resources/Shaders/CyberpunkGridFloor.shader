Shader "GoapSandbox/CyberpunkGridFloor"
{
    Properties
    {
        _BgColor("Background Color", Color) = (0.03, 0.04, 0.08, 1.0)
        _MinorGridColor("Minor Grid Color", Color) = (0.06, 0.22, 0.34, 1.0)
        _MajorGridColor("Major Grid Color", Color) = (0.08, 0.72, 0.92, 1.0)
        _PulseColor("Pulse Color", Color) = (0.95, 0.16, 0.55, 1.0)
        _GridScale("Grid Scale", Float) = 0.5
        _PulseSpeed("Pulse Speed", Float) = 1.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "CyberpunkGridFloor"

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fogFactor   : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BgColor;
                half4 _MinorGridColor;
                half4 _MajorGridColor;
                half4 _PulseColor;
                float _GridScale;
                float _PulseSpeed;
            CBUFFER_END

            float GridLineMask(float2 coord, float thickness)
            {
                float2 deriv = max(fwidth(coord), float2(0.0001, 0.0001));
                float2 grid = abs(frac(coord - 0.5) - 0.5) / deriv;
                float d = min(grid.x, grid.y);
                return 1.0 - saturate(d - thickness);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float2 xz = input.positionWS.xz;
                float2 minorCoord = xz * (_GridScale * 2.0);
                float2 majorCoord = xz * (_GridScale * 0.5);

                float minorMask = GridLineMask(minorCoord, 0.5);
                float majorMask = GridLineMask(majorCoord, 0.9);

                // Subtle circuit node dots at major intersections
                float2 cellDelta = abs(frac(majorCoord - 0.5) - 0.5);
                float dotMask = 1.0 - smoothstep(0.04, 0.09, length(cellDelta));

                // Expanding subtle radar pulse ring across the arena
                float radialDist = length(xz);
                float pulseRadius = fmod(_Time.y * _PulseSpeed * 4.5, 22.0);
                float ringMask = exp(-abs(radialDist - pulseRadius) * 2.2) * (1.0 - saturate(pulseRadius / 22.0));

                // Edge vignette darkening near arena perimeter
                float edgeVignette = 1.0 - smoothstep(10.0, 20.0, radialDist) * 0.35;

                half3 col = _BgColor.rgb * edgeVignette;
                col = lerp(col, _MinorGridColor.rgb, minorMask * 0.65);
                col = lerp(col, _MajorGridColor.rgb, saturate(majorMask + dotMask * 0.75) * 0.85);
                col += _PulseColor.rgb * ringMask * (0.28 + majorMask * 0.45);

                col = MixFog(col, input.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
