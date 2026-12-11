// A monitor's picture (GINIX): a grey image from the red channel of an R8 texture, unlit, opaque. The brightest grey
// stays below the bloom threshold (1): a white monitor is the failure mode (the Kreisel's disk, design notes §10).
// _Black lifts the darkest grey a little (an LCD's black is not black), _Gamma shapes the mid tones. With _RGB = 1 the
// texture's colours are shown instead (the carpet in inferno, an RGBA32 texture).
Shader "Noir/GinixScreen" {
    Properties {
        _MainTex ("Picture (R)", 2D) = "black" {}
        _Brightness ("White level", Float) = 0.8
        _Black ("Black level", Float) = 0.012
        _Gamma ("Gamma", Float) = 1.0
        _RGB ("Colour picture (0/1)", Float) = 0
    }
    SubShader {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass {
            Name "Screen"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Brightness;
                half _Black;
                half _Gamma;
                half _RGB;
            CBUFFER_END

            struct Attributes {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input) {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half3 g = lerp(t.rrr, t.rgb, _RGB);
                g = pow(saturate(g), _Gamma);
                return half4(_Black + (_Brightness - _Black) * g, 1);
            }
            ENDHLSL
        }
    }
}
