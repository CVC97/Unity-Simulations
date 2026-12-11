// The long exposure on the plate (CloudExposure): the accumulated stamps (red channel) as a faint white picture,
// saturating as film does (1 − e^−x), added over the black plate.
Shader "Noir/CloudPhoto" {
    Properties {
        _MainTex ("Exposure", 2D) = "black" {}
        _Exposure ("Exposure", Float) = 1.5
        _Strength ("White at saturation", Float) = 0.55
    }
    SubShader {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass {
            Name "Photo"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Exposure, _Strength;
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
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target {
                float v = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).r;
                float w = (1.0 - exp(-v * _Exposure)) * _Strength;
                return half4(w, w * 0.985, w * 0.96, 1);
            }
            ENDHLSL
        }
    }
}
