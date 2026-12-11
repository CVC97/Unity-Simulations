// The Talbot carpet laid into the beam (GINIX, the carpet tab's helper): a faint glowing sheet in the carpet's colours
// (inferno, an RGBA32 texture), additive, both faces, no depth write, faded at the ends of the scan (UV u 0 … 1) and at
// grazing angles (the sheet seen edge-on vanishes, as the Dipol's field plane).
Shader "Noir/GinixSheet" {
    Properties {
        _MainTex ("Carpet (RGB)", 2D) = "black" {}
        [HDR] _Color ("Colour", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity", Float) = 0.6
        _EndFade ("End fade (share of u)", Float) = 0.04
        _EdgeOn ("Grazing fade (power of |n·v|)", Float) = 0.6
    }
    SubShader {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass {
            Name "Sheet"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half _Intensity;
                half _EndFade;
                half _EdgeOn;
            CBUFFER_END

            struct Attributes {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input) {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.uv = input.uv;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetCameraPositionWS() - position.positionWS;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target {
                half3 g = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb;
                half ends = saturate(input.uv.x / max(_EndFade, 1e-3)) * saturate((1 - input.uv.x) / max(_EndFade, 1e-3));
                half facing = pow(abs(dot(normalize(input.normalWS), normalize(input.viewDirWS))), _EdgeOn);
                return half4(_Color.rgb * (g * _Intensity * ends * facing), 1);
            }
            ENDHLSL
        }
    }
}
