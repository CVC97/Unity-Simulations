// The field of the transmitting dipole, computed per pixel from the closed form (dipole_plan.md §4.1). The C# mirror is
// Antenna.PsiNormalised (Assets/Dipole/Physics/DipoleAntenna.cs): keep the two in step; the tests check the C# side
// against the exact fields.
//
// Drawn on two surfaces, additive, no depth write, both faces:
//   _Mode 0, a vertical plane through the antennas' axes (the bench's line of sight):
//     Feldlinien  the contour lines of the stream function Ψ (E is tangent to them; equal steps of Ψ are equal steps of
//                 flux), at the half-integer levels of Ψn·_LineDensity, a constant width in pixels (fwidth), faded
//                 where they crowd closer than about two pixels; only with one source (with the reflector's image the
//                 field is no longer axisymmetric and has no stream function)
//     Feldstärke  a glow ∝ |E| (both sources), the far field's 1/r compensated, so a standing wave shows its nodes
//     B           a grid of ⊙ / ⊗ (B out of / into the plane as seen from the camera), the size ∝ √|B|
//   _Mode 1, the horizontal plane through the transmitter's centre (its equator): Wellenfronten, the crests of the
//     vertical E (the only component there), 1/r compensated.
// All quantities in the units of Ψn: Ψ divided by its far-field amplitude on the equator. Time τ in the transmitter's
// cycles (the controller's slowed phase), the switching as a smoothstep envelope (four events).
Shader "Noir/DipoleField" {
    Properties {
        _Mode ("Mode (0 meridian plane, 1 equatorial plane)", Float) = 0
        _Kind ("Antenna (0 Hertz, 1 linear)", Float) = 1
        _K ("Wavenumber k (rad/m)", Float) = 9.09
        _Lambda ("Wavelength (m)", Float) = 0.6908
        _HalfLength ("Half length h (m)", Float) = 0.1727
        _CosKH ("cos kh", Float) = 0
        _Tau ("Time (cycles)", Float) = 0
        _EnvInitial ("Envelope start level", Float) = 1
        _EnvRamp ("Envelope ramp (cycles)", Float) = 1
        _EnvTimes ("Envelope event times", Vector) = (0, 0, 0, 0)
        _EnvSteps ("Envelope event steps", Vector) = (0, 0, 0, 0)
        _Source0 ("Transmitter (world centre, sign)", Vector) = (0, 1, 0, 1)
        _Source1 ("Image (world centre, sign; 0 = none)", Vector) = (0, 1, 0, 0)
        _PlateX ("Reflector plane (world x)", Float) = 1000
        [HDR] _LineColor ("Line colour", Color) = (1, 1, 1, 1)
        _Lines ("Field lines", Float) = 1
        _LineDensity ("Lines per unit of Ψn", Float) = 3
        _LineWidth ("Line width (px)", Float) = 1.6
        [HDR] _GlowColor ("Glow colour", Color) = (1, 1, 1, 1)
        _Glow ("Field strength glow", Float) = 0
        [HDR] _BColor ("B colour", Color) = (1, 0.82, 0.04, 1)
        _BField ("B symbols", Float) = 0
        _BCell ("B grid (m)", Float) = 0.1
        _Fronts ("Wave fronts", Float) = 0
        _FadeRadius ("Fade radius (m)", Float) = 2.6
        _NearRadius ("Fade near the transmitter (m)", Float) = 0
        _EdgeFade ("Edge fade (uv)", Float) = 0.06
    }
    SubShader {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass {
            Name "DipoleField"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // TWO_PI comes from the core library (Macros.hlsl)

            CBUFFER_START(UnityPerMaterial)
                float _Mode, _Kind, _K, _Lambda, _HalfLength, _CosKH, _Tau;
                float _EnvInitial, _EnvRamp;
                float4 _EnvTimes, _EnvSteps;
                float4 _Source0, _Source1;
                float _PlateX;
                half4 _LineColor;
                float _Lines, _LineDensity, _LineWidth;
                half4 _GlowColor;
                float _Glow;
                half4 _BColor;
                float _BField, _BCell;
                float _Fronts;
                float _FadeRadius, _NearRadius, _EdgeFade;
            CBUFFER_END

            struct Attributes {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input) {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.uv = input.uv;
                // the meridian plane is the object's x-y plane, the equatorial one its x-z plane
                output.normalWS = normalize(mul((float3x3)UNITY_MATRIX_M, _Mode < 0.5 ? float3(0, 0, 1) : float3(0, 1, 0)));
                return output;
            }


            // ---- the switching envelope (Envelope in C#) ----

            float Smooth(float x) {
                x = saturate(x);
                return x * x * (3 - 2 * x);
            }

            float SmoothSlope(float x) {
                return (x <= 0 || x >= 1) ? 0 : 6 * x * (1 - x);
            }

            float Level(float tau) {
                float4 s = float4(Smooth((tau - _EnvTimes.x) / _EnvRamp), Smooth((tau - _EnvTimes.y) / _EnvRamp),
                                  Smooth((tau - _EnvTimes.z) / _EnvRamp), Smooth((tau - _EnvTimes.w) / _EnvRamp));
                return _EnvInitial + dot(_EnvSteps, s);
            }

            float Slope(float tau) {
                float4 s = float4(SmoothSlope((tau - _EnvTimes.x) / _EnvRamp), SmoothSlope((tau - _EnvTimes.y) / _EnvRamp),
                                  SmoothSlope((tau - _EnvTimes.z) / _EnvRamp), SmoothSlope((tau - _EnvTimes.w) / _EnvRamp));
                return dot(_EnvSteps, s) / _EnvRamp;
            }


            // ---- Ψn of one antenna at (ρ, z) from its centre, at time τ (Antenna.PsiNormalised) ----

            float Term(float r, float delay, float tau) {
                return Level(tau - delay - r / _Lambda) * cos(TWO_PI * (r / _Lambda - tau));
            }

            // the Hertzian dipole, exact for any p(t): sin²θ [p(t_r)/kr + ṗ(t_r)/ω], p ∝ A(τ) sin 2πτ
            float PsiHertz(float rho, float z, float tau) {
                float r = max(sqrt(rho * rho + z * z), 1e-4);
                float sin2 = rho * rho / (r * r);
                float t = tau - r / _Lambda;
                float a = Level(t), da = Slope(t);
                float s, c;
                sincos(TWO_PI * t, s, c);
                float q = a * s;
                float dq = da * s + TWO_PI * a * c;
                return sin2 * (q / (_K * r) + dq / TWO_PI);
            }

            // the linear antenna: the feed and the two ends, each with its own retarded switching
            float PsiLinear(float rho, float z, float tau) {
                float h = _HalfLength;
                float r0 = sqrt(rho * rho + z * z);
                float r1 = sqrt(rho * rho + (z - h) * (z - h));
                float r2 = sqrt(rho * rho + (z + h) * (z + h));
                float delay = h / _Lambda;
                return (Term(r1, delay, tau) + Term(r2, delay, tau) - 2 * _CosKH * Term(r0, 0, tau)) / (2 * (1 - _CosKH));
            }

            float Psi(float rho, float z, float tau) {
                return _Kind < 0.5 ? PsiHertz(rho, z, tau) : PsiLinear(rho, z, tau);
            }

            // one source's E (world, in units of Ψn per m²) at a world point, from Ψ's derivatives: E = ∇Ψ × φ̂ / ρ
            float3 FieldE(float4 source, float3 p, float tau) {
                const float eps = 0.002;
                float3 d = p - source.xyz;
                float rho = length(d.xz);
                float rhoEval = max(rho, 2 * eps);
                float2 radial = rho > 1e-5 ? d.xz / rho : float2(1, 0);
                float dRho = (Psi(rhoEval + eps, d.y, tau) - Psi(rhoEval - eps, d.y, tau)) / (2 * eps);
                float dZ = (Psi(rhoEval, d.y + eps, tau) - Psi(rhoEval, d.y - eps, tau)) / (2 * eps);
                float eRho = -dZ / rhoEval, eZ = dRho / rhoEval;
                return source.w * float3(eRho * radial.x, eZ, eRho * radial.y);
            }

            // one source's B (world, in units of Ψn per m: ρ H_φ ∝ ∂Ψ/∂t, the field a quarter period behind)
            float3 FieldB(float4 source, float3 p, float tau) {
                const float dt = 0.01;
                float3 d = p - source.xyz;
                float rho = max(length(d.xz), 1e-3);
                float rhoH = (Psi(rho, d.y, tau + dt) - Psi(rho, d.y, tau - dt)) / (2 * dt) / TWO_PI;
                // φ̂ = ŷ × ρ̂ in a right-handed frame; in Unity's left-handed one (−d.z, 0, d.x) / ρ
                return source.w * (rhoH / rho) * float3(-d.z, 0, d.x) / rho;
            }


            // ---- drawing ----

            // distance (in pixels) to the nearest half-integer level of f, and the levels' crowding
            float ContourLine(float f, float width) {
                float w = max(fwidth(f), 1e-6);
                float dist = abs(frac(f) - 0.5) / w;
                float coverage = saturate(0.5 * width - dist + 0.5);
                float crowd = saturate((0.55 - w) / 0.3);                // closer than ~2 px: fade out
                return coverage * crowd;
            }

            // ⊙ (b > 0, towards the camera) or ⊗ in a cell, its radius ∝ √|b|; px: metres per pixel
            float BSymbol(float2 q, float b, float cell, float px) {
                float radius = 0.34 * cell * sqrt(saturate(abs(b)));
                if (radius < 2.5 * px) return 0;
                float width = 1.1 * px;
                float d = length(q);
                float ring = saturate(1 - abs(d - radius) / width);
                float inner;
                if (b > 0) {
                    inner = saturate(1 - (d - 0.22 * radius) / px);
                } else {
                    float2 rq = float2(q.x + q.y, q.x - q.y) * 0.70710678;
                    float arm = min(abs(rq.x), abs(rq.y));
                    inner = saturate(1 - arm / width) * step(d, 0.62 * radius);
                }
                return max(ring, inner) * saturate((radius - 2.5 * px) / (2 * px));
            }

            half4 Frag(Varyings input) : SV_Target {
                // no discard: the contour lines and symbols need screen-space derivatives in uniform control flow
                float3 p = input.positionWS;
                float behind = step(p.x, _PlateX);                          // behind the reflector: no field
                float tau = _Tau;
                float2 uv = input.uv;
                float edge = saturate(min(min(uv.x, 1 - uv.x), min(uv.y, 1 - uv.y)) / _EdgeFade);
                float3 toCamera = GetCameraPositionWS() - p;
                float facing = abs(dot(input.normalWS, normalize(toCamera)));
                float grazing = saturate((facing - 0.05) / 0.25);            // seen edge-on: fade
                float rT = max(length(p - _Source0.xyz), 1e-3);
                float radial = 1 - 0.55 * saturate(rT / _FadeRadius);
                float near = _NearRadius > 0 ? saturate((rT - _NearRadius) / (0.5 * _NearRadius)) : 1;
                float fade = edge * grazing * radial * near * behind;
                bool image = _Source1.w != 0;
                float3 color = 0;

                if (_Mode < 0.5) {
                    if (_Lines > 0 && !image) {
                        float3 d = p - _Source0.xyz;
                        float psi = Psi(length(d.xz), d.y, tau);
                        color += _LineColor.rgb * _Lines * ContourLine(psi * _LineDensity, _LineWidth);
                    }
                    if (_Glow > 0) {
                        float3 e = FieldE(_Source0, p, tau);
                        if (image) e += FieldE(_Source1, p, tau);
                        float g = length(e) * rT / _K;                       // 1 far out on the equator, in a travelling wave
                        color += _GlowColor.rgb * _Glow * pow(saturate(0.5 * g), 1.6);
                    }
                    if (_BField > 0) {
                        // the grid aligned with the transmitter, in the plane's x and y
                        float2 local = p.xy - _Source0.xy;
                        float2 cellIndex = floor(local / _BCell);
                        float2 centre = (cellIndex + 0.5) * _BCell;
                        float3 c = float3(centre + _Source0.xy, p.z);
                        float3 b = FieldB(_Source0, c, tau);
                        if (image) b += FieldB(_Source1, c, tau);
                        float side = dot(input.normalWS, toCamera) >= 0 ? 1 : -1;
                        float rc = max(length(c - _Source0.xyz), 0.05);
                        float bn = side * dot(b, input.normalWS) * rc;     // towards the camera, 1/r compensated
                        float px = length(fwidth(p));
                        color += _BColor.rgb * _BField * BSymbol(local - centre, bn, _BCell, px);
                    }
                } else if (_Fronts > 0) {
                    float3 e = FieldE(_Source0, p, tau);
                    if (image) e += FieldE(_Source1, p, tau);
                    float s = e.y * rT / _K;
                    color += _GlowColor.rgb * _Fronts * pow(saturate(s), 2.0);
                }
                return half4(color * fade, 0);
            }
            ENDHLSL
        }
    }
}
