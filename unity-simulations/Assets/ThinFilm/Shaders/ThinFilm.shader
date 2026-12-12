// The films of Seifenhaut und Newtonsche Ringe (thin_films_plan.md §4.2–4.4), computed per pixel:
//   the thickness: the soap film's drainage model with its Plateau border and the burst's hole (_Mode 0), the Newton
//   glass's gap with Hertz's contact (1), the wedge (2); the same formulas as Drainage, NewtonGlass and Wedge in C#;
//   the colour: in white light from the colour table (ColourLut: the thickness along u, the angle along v; the GPU's
//   mipmaps average a pixel's range of thicknesses, so fine fringes don't shimmer); in sodium or filtered light by
//   Airy's formula per line, each line's cos δ averaged over the pixel's range of δ (× sinc), with the glass's outer
//   faces summed incoherently;
//   what the film reflects: the light box, traced along the reflected view ray (an analytic rectangle with soft
//   edges), nothing else (the room is dark); what lies behind is seen through it, times the transmitted colour.
// Two passes: the scene behind × T (multiply, drawn first: SRPDefaultUnlit), then R × the box (additive). Every
// division, sqrt and acos is guarded (design notes §9: a NaN becomes a white blob in the bloom).
Shader "Noir/ThinFilm" {
    Properties {
        _Lut ("Colour table (white light)", 2D) = "black" {}
        _Arrival ("Burst arrival times (ms)", 2D) = "white" {}
        _Mode ("Mode: 0 soap, 1 Newton, 2 wedge", Float) = 0
        _Water ("Gap filled with water (0/1)", Float) = 0
        _LutMaxNm ("Table's last thickness (nm)", Float) = 6000
        _FilmAge ("Soap film's age (s)", Float) = 0
        _FilmPresent ("Film present (0/1)", Float) = 1
        _BurstOn ("Bursting (0/1)", Float) = 0
        _BurstElapsedMs ("Burst time (ms)", Float) = 0
        _Drain ("H0 nm, v m/s, y0 m, radius m", Vector) = (5000, 0.0023, 0.025, 0.04)
        _Black ("jump nm, black nm, rim width m, rim nm", Vector) = (60, 30, 0.003, 4000)
        _Contact ("contact x, y (m), a (m), gap at the centre (nm)", Vector) = (0, 0, 0, 500)
        _Curvature ("Newton: R (m)", Float) = 5
        _Wedge ("wedge: touching edge x (m), L (m), spacer (nm)", Vector) = (-0.038, 0.07, 70000, 0)
        _Gain ("Gain", Float) = 1
    }
    SubShader {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_Lut);
        SAMPLER(sampler_Lut);
        TEXTURE2D(_Arrival);
        SAMPLER(sampler_Arrival);

        CBUFFER_START(UnityPerMaterial)
            float4 _Lut_ST;
            float4 _Arrival_ST;
            float _Mode, _Water, _LutMaxNm;
            float _FilmAge, _FilmPresent, _BurstOn, _BurstElapsedMs;
            float4 _Drain, _Black, _Contact, _Wedge;
            float _Curvature, _Gain;
        CBUFFER_END

        // the light and the box (ThinFilmController, globals)
        float4 _TfBoxCentre, _TfBoxNormal, _TfBoxU, _TfBoxV;                   // U, V: unit axes, w = half size (m)
        float4 _TfBoxRadiance;                                                  // rgb: the light's colour × radiance; w: soft edge (m)
        float4 _TfLightColour;                                                  // rgb: the light's colour (R = 1); w: 1 = lines
        float _TfLineCount;
        float4 _TfLineN[8];                                                     // n soap, n water, n glass, λ (nm)
        float4 _TfLineColour[8];                                                // rgb: the line's share of the light

        static const float PI_F = 3.14159265;
        static const float LUT_STEPS = 2048.0;
        static const float LUT_ROWS = 16.0;
        static const float LUT_MIN_COS = 0.25;

        struct Attributes {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
        };

        struct Varyings {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float2 local : TEXCOORD2;                                           // the film's own x, y (m)
        };

        Varyings Vert(Attributes input) {
            Varyings o;
            o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(input.normalOS);
            o.local = input.positionOS.xy;
            return o;
        }

        // the thickness (nm) at the film's point and its gradient's size (nm per m along the film, from the same closed
        // forms); false where there is no film (outside, or the burst's hole). No early returns: the compiler for the Web
        // (FXC → GLES3) rejected them around the sampling loops ("temp not initialized")
        bool Thickness(float2 p, out float d, out float grad, out float edge) {
            edge = 0;
            d = 0;
            grad = 0;
            bool valid = true;
            if (_Mode < 0.5) {
                float R = _Drain.w;
                float r = length(p);
                valid = r <= R && _FilmPresent > 0.5;
                float h = _Drain.x;
                if (_FilmAge > 0) {
                    float u = (max(0, R - p.y) + _Drain.z) / max(1e-6, _Drain.y * _FilmAge);
                    h = min(_Drain.x, _Drain.x * u * u);
                    grad = h < _Drain.x ? 2 * _Drain.x * u / max(1e-6, _Drain.y * _FilmAge) : 0;
                    if (h < _Black.x) { h = _Black.y; grad = 0; }
                }
                float e = saturate(1 - (R - r) / max(1e-5, _Black.z));
                h += _Black.w * e * e;
                grad += 2 * _Black.w * e / max(1e-5, _Black.z);
                float2 uv = saturate(p / (2 * R) + 0.5);
                float arrival = SAMPLE_TEXTURE2D_LOD(_Arrival, sampler_Arrival, uv, 0).r;
                if (_BurstOn > 0.5) {
                    valid = valid && arrival >= _BurstElapsedMs;
                    // the hole's rim, gathering the film it has run through: a faint bright edge just ahead of the hole
                    edge = saturate(1 - (arrival - _BurstElapsedMs) / 0.06);
                }
                d = h;
            } else if (_Mode < 1.5) {
                float2 rel = p - _Contact.xy;
                float rho = length(rel);
                float a = _Contact.z;
                float q = rho / max(1e-9, a);
                float root = sqrt(max(0, q * q - 1)), arc = acos(clamp(1 / max(1, q), -1, 1));
                if (a <= 0) {
                    d = _Contact.w + rho * rho / (2 * _Curvature) * 1e9;
                    grad = rho / _Curvature * 1e9;
                } else if (rho > a) {
                    d = max(0, a * a / (PI_F * _Curvature) * (root - (2 - q * q) * arc) * 1e9);
                    // dh/dr = (a / πR) (2 √(q² − 1) / q + 2 q arccos(1/q)), → r/R far out
                    grad = a / (PI_F * _Curvature) * (2 * root / q + 2 * q * arc) * 1e9;
                }
            } else {
                d = max(0, p.x - _Wedge.x) * _Wedge.z / max(1e-6, _Wedge.y);
                grad = _Wedge.z / max(1e-6, _Wedge.y);
            }
            return valid;
        }

        // the table at one thickness, at a mip level (white light); beyond its range the incoherent value (alpha)
        float3 Table(float d, float v, float lod) {
            float u = clamp(d / _LutMaxNm, 0, 1) * (LUT_STEPS - 1) / LUT_STEPS + 0.5 / LUT_STEPS;
            float4 t = SAMPLE_TEXTURE2D_LOD(_Lut, sampler_Lut, float2(u, v), lod);
            float far = saturate((d - 0.85 * _LutMaxNm) / (0.15 * _LutMaxNm));
            return max(0, lerp(t.rgb, t.aaa, far));
        }

        // the reflected and transmitted colour (the light's white = 1), averaged over the pixel's range of thicknesses fd.
        // fd comes from the closed forms' gradient and the pixel's size on the film, not from the GPU's derivatives: those
        // are taken per 2 × 2 pixels and showed as steps where the thickness changes fast (Carlo, 2026-12-12)
        void FilmColour(float d, float fd, float cos0, out float3 R, out float3 T) {
            R = 0;
            T = 1;
            cos0 = clamp(cos0, 0.02, 1);
            if (_TfLightColour.w < 0.5) {
                // white: six samples across the range, each at the mip level of its share of it
                float row = saturate((1 - cos0) / (1 - LUT_MIN_COS)) * (LUT_ROWS - 1);
                float v = (row + 0.5) / LUT_ROWS;
                float stepNm = _LutMaxNm / (LUT_STEPS - 1);
                float lod = log2(max(1, fd / (6 * stepNm)));
                float3 sum = 0;
                [unroll]
                for (int i = 0; i < 6; i++) sum += Table(max(0, d + ((i + 0.5) / 6 - 0.5) * fd), v, lod);
                R = sum / 6;
                T = saturate(1 - R);
            } else {
                float sin0 = sqrt(saturate(1 - cos0 * cos0));
                bool gap = _Mode > 0.5;
                [loop]
                for (int k = 0; k < 8; k++) {
                    if (k >= (int)_TfLineCount) break;
                    float4 n = _TfLineN[k];
                    float nl = gap ? lerp(1.0, n.y, _Water) : n.x;
                    float no = gap ? n.z : 1.0;
                    float co = sqrt(saturate(1 - (sin0 / no) * (sin0 / no)));
                    float c1 = sqrt(saturate(1 - (sin0 / nl) * (sin0 / nl)));
                    float rs = (no * co - nl * c1) / max(1e-6, no * co + nl * c1);
                    float rp = (nl * co - no * c1) / max(1e-6, nl * co + no * c1);
                    float k1 = 4 * PI_F * nl * c1 / n.w;
                    float half_ = 0.5 * k1 * fd;                                    // half the pixel's range of δ
                    float sinc = half_ < 1e-3 ? 1 : sin(half_) / half_;
                    float cd = cos(k1 * d) * sinc;
                    float s2 = rs * rs, p2 = rp * rp;
                    float Rs = 2 * s2 * (1 - cd) / max(1e-6, 1 + s2 * s2 - 2 * s2 * cd);
                    float Rp = 2 * p2 * (1 - cd) / max(1e-6, 1 + p2 * p2 - 2 * p2 * cd);
                    if (gap) {
                        // the glass's outer faces (air → glass), summed incoherently with the gap
                        float fs = (cos0 - no * co) / max(1e-6, cos0 + no * co);
                        float fp = (no * cos0 - co) / max(1e-6, no * cos0 + co);
                        fs *= fs; fp *= fp;
                        float bs = Rs + (1 - Rs) * (1 - Rs) * fs / max(1e-6, 1 - Rs * fs);
                        float bp = Rp + (1 - Rp) * (1 - Rp) * fp / max(1e-6, 1 - Rp * fp);
                        Rs = fs + (1 - fs) * (1 - fs) * bs / max(1e-6, 1 - fs * bs);
                        Rp = fp + (1 - fp) * (1 - fp) * bp / max(1e-6, 1 - fp * bp);
                    }
                    R += 0.5 * (Rs + Rp) * _TfLineColour[k].rgb;
                }
                R = max(0, R);
                float3 light = max(1e-4, _TfLightColour.rgb);
                T = saturate(1 - R / light);
            }
        }

        // the light box's radiance along a ray (0 if it misses), soft at the box's edges
        float3 Box(float3 p, float3 dir) {
            float3 nb = _TfBoxNormal.xyz;
            float denom = dot(dir, nb);
            if (denom > -1e-4) return 0;
            float t = dot(_TfBoxCentre.xyz - p, nb) / denom;
            if (t <= 0) return 0;
            float3 q = p + t * dir - _TfBoxCentre.xyz;
            float u = abs(dot(q, _TfBoxU.xyz)), v = abs(dot(q, _TfBoxV.xyz));
            float soft = max(1e-4, _TfBoxRadiance.w);
            float w = saturate((_TfBoxU.w - u) / soft) * saturate((_TfBoxV.w - v) / soft);
            return _TfBoxRadiance.rgb * w * w * (3 - 2 * w);
        }

        bool Shade(Varyings input, out float3 R, out float3 T, out float3 reflected) {
            float d = 0, edge = 0;
            R = 0; T = 1; reflected = 0;
            float grad = 0;
            bool valid = Thickness(input.local, d, grad, edge);
            float3 toCamera = _WorldSpaceCameraPos - input.positionWS;
            float3 v = normalize(toCamera);
            float3 n = normalize(input.normalWS);
            if (dot(n, v) < 0) n = -n;                                          // seen from behind
            float cos0 = saturate(dot(n, v));
            // a pixel's size on the film (m): its angle times the distance, stretched by the slant
            float pixel = length(toCamera) * 2 / max(1e-4, abs(UNITY_MATRIX_P._m11) * _ScreenParams.y) / max(0.25, cos0);
            FilmColour(d, grad * pixel, cos0, R, T);
            float3 dir = reflect(-v, n);
            reflected = R * Box(input.positionWS, dir) * _Gain + edge * 0.06 * _TfLightColour.rgb;
            return valid;
        }
        ENDHLSL

        // 1: what lies behind, seen through the film: × T
        Pass {
            Name "Transmit"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend DstColor Zero
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target {
                float3 R, T, reflected;
                if (!Shade(input, R, T, reflected)) discard;
                return half4(T, 1);
            }
            ENDHLSL
        }

        // 2: the light box, reflected: + R × L
        Pass {
            Name "Reflect"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target {
                float3 R, T, reflected;
                if (!Shade(input, R, T, reflected)) discard;
                return half4(max(0, reflected), 1);
            }
            ENDHLSL
        }
    }
}
