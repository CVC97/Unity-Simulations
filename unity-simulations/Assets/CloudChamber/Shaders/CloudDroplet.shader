// The Nebelkammer's droplets (CloudDropletRenderer): camera-facing quads, each droplet's whole life computed here from
// its birth and the simulation's clock (_CloudTime, wrapping at _Period): it forms and grows over 0.25 s, sinks, drifts
// with the gas and spreads by diffusion, and fades over the last 45 % of its life. Lit only by the LED strip's band of
// light grazing across the plate: bright up to _BandBase above the plate, falling off over _BandHeight above it, a
// little dimmer far from the strip. Small drops scatter forward (Mie): with _ForwardScatter > 0 a droplet is brighter
// seen against the light (Henyey–Greenstein, normalised to 1 at a right angle, capped). Additive, faint per droplet:
// the Galton-Brett's lesson, thousands of bright things bloom into a mush. Held droplets (a measured track) keep the
// look of 55 % of their life; flag 2 draws them in the marker's red.
Shader "Noir/CloudDroplet" {
    Properties {
        _Gain ("Brightness of one droplet", Float) = 0.5
        [HDR] _RedColor ("Measured track", Color) = (2.6, 0.25, 0.35, 1)
        _BandBase ("Band: full up to (m)", Float) = 0.012
        _BandHeight ("Band: falls off over (m)", Float) = 0.03
        _StripX ("The strip's x (local, m)", Float) = -0.225
        _StripFalloff ("Dimmer per m from the strip", Float) = 1.2
        _LightDir ("The light's direction (world)", Vector) = (1, 0, 0, 0)
        _ForwardScatter ("Forward scattering 0 … 1", Range(0, 1)) = 0.6
        _Anisotropy ("Henyey–Greenstein g", Range(0, 0.9)) = 0.45
        _MaxPhase ("Forward scattering at most", Float) = 3
        _CloudTime ("Clock (s, wrapped)", Float) = 0
        _Period ("Clock period (s)", Float) = 512
    }
    SubShader {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass {
            Name "Droplets"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Gain;
                half4 _RedColor;
                float _BandBase, _BandHeight, _StripX, _StripFalloff;
                float4 _LightDir;
                float _ForwardScatter, _Anisotropy, _MaxPhase;
                float _CloudTime, _Period;
            CBUFFER_END

            struct Attributes {
                float3 positionOS : POSITION;
                float4 a : TEXCOORD0;                                           // corner x, corner y, birth, life
                float4 b : TEXCOORD1;                                           // size, brightness, sink, seed
                float4 c : TEXCOORD2;                                           // drift x, drift z, flags, spread
            };

            struct Varyings {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 color : COLOR;
            };

            Varyings Vert(Attributes input) {
                Varyings o;
                float life = input.a.w;
                float age = fmod(_CloudTime - input.a.z + _Period, _Period);
                float held = step(0.5, input.c.z);
                age = lerp(age, 0.55 * life, held);
                float alive = step(1e-4, life) * step(age, life);

                float grow = smoothstep(0.0, 0.25, age);
                float fade = 1.0 - smoothstep(0.55 * life, life, age);

                // sinking, drifting, spreading (a direction of its own from the seed)
                float3 p = input.positionOS;
                p.xz += input.c.xy * age;
                p.y -= input.b.z * age;
                float s = input.b.w * 6.2831853;
                float3 wander = float3(cos(s), 0.5 * sin(3.7 * s), sin(s));
                p += wander * input.c.w * sqrt(age);

                float size = input.b.x * lerp(0.4, 1.0, grow) * (1.0 + 0.5 * age / max(life, 1e-3)) * alive;
                float3 centre = TransformObjectToWorld(p);
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float3 world = centre + (right * input.a.x + up * input.a.y) * size;
                o.positionCS = TransformWorldToHClip(world);
                o.uv = input.a.xy;

                // the band of light
                float above = max(0.0, p.y - _BandBase);
                float band = exp(-above * above / (_BandHeight * _BandHeight));
                float strip = 1.0 / (1.0 + _StripFalloff * max(0.0, p.x - _StripX));
                // forward scattering: brighter when the camera looks against the light
                float3 toCamera = normalize(_WorldSpaceCameraPos - centre);
                float cosS = dot(normalize(_LightDir.xyz), toCamera);
                float g = _Anisotropy;
                float hg = pow((1.0 + g * g) / max(1e-3, 1.0 + g * g - 2.0 * g * cosS), 1.5);
                float phase = lerp(1.0, min(hg, _MaxPhase), _ForwardScatter);

                float bright = input.b.y * grow * fade * band * strip * phase * _Gain * alive;
                bright = lerp(bright, input.b.y * _Gain * 1.4, held);              // measured: steady, unlit by the band
                half3 white = half3(1.0, 0.985, 0.96);
                o.color = (input.c.z > 1.5 ? _RedColor.rgb : white) * bright;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target {
                float r2 = dot(input.uv, input.uv);
                float a = exp(-3.0 * r2) * saturate(1.0 - r2);
                return half4(input.color * a, 1);
            }
            ENDHLSL
        }
    }
}
