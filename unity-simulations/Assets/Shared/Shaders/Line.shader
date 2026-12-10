// Unlit lines, ribbons and flat marks: colour × vertex colour (or the colour alone, for meshes without vertex colours:
// the arrows' cylinder and cone), both faces (or as the material's cull), no depth write. Blend and
// depth test are the material's: additive (One One) for faint lines, opaque (One Zero) for marks; depth test Always
// (8) for helpers drawn on top of the apparatus (Newtons Eimer: the forces on a parcel at the surface, which point into
// the opaque ink, and the ideal parabola seen through it from the side). The colour may be HDR: above 1 it blooms.
// Depth test Greater (5) with back faces culled (_Cull 2) draws only what lies behind other geometry: the Kreisel's
// arrows inside the rod and behind the disk, dimmed.
// First used by Newtons Eimer (BucketSceneSetup).
Shader "Noir/Line" {
    Properties {
        [HDR] _Color ("Colour", Color) = (1, 1, 1, 1)
        [Toggle] _VertexColors ("Use vertex colours", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination blend", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth test", Float) = 8
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }
    SubShader {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+100" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass {
            Name "Line"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest [_ZTest]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _VertexColors;
            CBUFFER_END

            struct Attributes {
                float4 positionOS : POSITION;
                half4 color : COLOR;
            };

            struct Varyings {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input) {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target {
                half3 vertex = lerp(half3(1, 1, 1), input.color.rgb * input.color.a, _VertexColors);
                return half4(_Color.rgb * vertex, 1);
            }
            ENDHLSL
        }
    }
}
