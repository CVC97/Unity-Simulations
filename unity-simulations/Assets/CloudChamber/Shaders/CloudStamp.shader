// The long exposure's stamps (CloudExposure): quads already in the texture's coordinates (clip space, x and y −1 … 1),
// a soft dot each, added up (One One) in the red channel of the exposure texture. On platforms whose textures start at
// the top, y is flipped, so the texture's v always runs along the plate's z.
Shader "Noir/CloudStamp" {
    Properties { }
    SubShader {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass {
            Name "Stamp"
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input) {
                Varyings o;
                o.positionCS = float4(input.positionOS.xy, 0.5, 1.0);
                #if UNITY_UV_STARTS_AT_TOP
                o.positionCS.y = -o.positionCS.y;
                #endif
                o.uv = input.uv;
                o.color = input.color;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target {
                float r2 = dot(input.uv, input.uv);
                float a = exp(-2.5 * r2) * saturate(1.0 - r2);
                return half4(input.color.r * a, 0, 0, 0);
            }
            ENDHLSL
        }
    }
}
