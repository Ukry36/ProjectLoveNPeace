Shader "LoveAndPeace/StageOcean"
{
    SubShader
    {
        // Paint the water behind coastal cliffs, hulls and navigation markers.
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"

            float4 _Heights[25], _PreviousHeights[25];
            float4 _Layout, _PreviousLayout, _Waves[6], _Groups[6];
            float _FieldBlend;
            half4 _SeaColor;
            half _VoyageNight;

            float3 SampleHeights(float2 xz, float4 layout, float4 field[25])
            {
                float2 p = clamp((xz - layout.xy) * layout.z, 0.0, 4.0);
                int2 cell = min((int2)p, 3);
                float2 t = p - cell;
                int i = cell.x + 5 * cell.y;
                return lerp(lerp(field[i].xyz, field[i+1].xyz, t.x),
                            lerp(field[i+5].xyz, field[i+6].xyz, t.x), t.y);
            }

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 relief : TEXCOORD0; // Two slope components and elevation.
                half foam : TEXCOORD1;
                float2 waterXZ : TEXCOORD2;
            };

            Varyings vert(float3 positionOS : POSITION)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS);
                float3 heights = lerp(SampleHeights(world.xz, _PreviousLayout, _PreviousHeights),
                                      SampleHeights(world.xz, _Layout, _Heights), _FieldBlend);
                float carrier = 0;
                float2 gradient = 0, drift = 0;
                // Scale spatial frequency only. Observed heights and periods stay in their original units.
                const float crestDensity = 1.25;
                [unroll] for (int n = 0; n < 6; n++)
                {
                    float4 wave = _Waves[n], group = _Groups[n];
                    float2 k = wave.xy * crestDensity, groupK = group.xy * crestDensity;
                    float sg, cg, s, c;
                    sincos(dot(groupK, world.xz) + group.z, sg, cg);
                    sincos(dot(k, world.xz) + wave.z, s, c);
                    // A bound second harmonic narrows the crest and broadens the trough.
                    // The crossing envelope varies the length of the ridge along its front.
                    float profile = s + 0.20 * (2.0 * s * s - 1.0);
                    float modulation = 0.18 + 0.10 * group.w;
                    float strength = wave.w * (1.0 - modulation * (1.0 - cg));
                    carrier += strength * profile;
                    gradient += strength * c * (1.0 + 0.8 * s) * k
                        - wave.w * modulation * profile * sg * groupK;
                    drift += strength * c * normalize(k);
                }
                float invRange = rsqrt(0.62 + carrier * carrier);
                float crest = carrier * invRange;
                float derivative = 0.62 * invRange * invRange * invRange;
                float c2 = crest * crest, c6 = c2 * c2 * c2;
                float strong = heights.y - heights.x, extreme = heights.z - heights.y;
                world.y += 0.5 * crest * (heights.x + strong * c2 + extreme * c6);
                float2 slope = 0.5 * derivative * (heights.x + 3 * strong * c2 + 7 * extreme * c6) * gradient;
                world.xz += min(0.32 * heights.y, 0.8) * drift;
                o.positionCS = TransformWorldToHClip(world);
                // Only shade uncovered background pixels. Preserve the map's coastal silhouette.
                o.positionCS.z = UNITY_RAW_FAR_CLIP_VALUE * o.positionCS.w;
                o.relief = half3(slope, world.y);
                o.foam = smoothstep(0.43, 0.86, crest) * smoothstep(0.25, 2.5, heights.y);
                o.waterXZ = world.xz;
                return o;
            }

            float Hash(float2 cell)
            {
                float3 h = frac(cell.xyx * float3(0.1031, 0.11369, 0.13787));
                h += dot(h, h.yzx + 19.19);
                return frac((h.x + h.y) * h.z);
            }

            // Noise value and its two analytic derivatives, from the same four samples.
            float3 NoiseGradient(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash(cell), b = Hash(cell + float2(1,0));
                float c = Hash(cell + float2(0,1)), d = Hash(cell + 1);
                float crossTerm = a - b - c + d;
                float2 gradient = 6.0 * f * (1.0 - f) * (float2(b - a, c - a) + crossTerm * u.yx);
                return float3(a + (b-a)*u.x + (c-a)*u.y + crossTerm*u.x*u.y, gradient);
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Two skewed scales of short wind ripples break reflections into irregular facets.
                float2 u = float2(0.39, 0.20), v = float2(-0.56, 1.09);
                float2 uv = float2(dot(i.waterXZ, u), dot(i.waterXZ, v));
                float3 chop = NoiseGradient(uv + _Time.y * float2(0.13, -0.49));
                float2 u2 = float2(1.08, -0.51), v2 = float2(1.20, 2.55);
                float2 uv2 = float2(dot(i.waterXZ, u2), dot(i.waterXZ, v2)) + 0.75 * chop.x;
                float3 fine = NoiseGradient(uv2 + _Time.y * float2(-0.23, -0.64));
                float2 footprint = fwidth(uv2);
                float resolved = 1.0 - smoothstep(0.32, 0.95, max(footprint.x, footprint.y));
                float2 slope = i.relief.xy + 0.14 * (chop.y * u + chop.z * v)
                    + 0.055 * resolved * (fine.y * u2 + fine.z * v2);
                half3 normal = normalize(half3(-slope.x, 1, -slope.y));
                float3 position = float3(i.waterXZ.x, i.relief.z, i.waterXZ.y);
                half3 view = GetWorldSpaceNormalizeViewDir(position);
                Light sun = GetMainLight();
                half3 reflection = reflect(-view, normal);
                half fresnel = 0.045h + 0.86h * pow(1.0h - saturate(dot(view, normal)), 3.0h);
                half3 sky = lerp(half3(0.66h,0.76h,0.79h), half3(0.19h,0.36h,0.52h),
                    smoothstep(0.0h, 0.78h, reflection.y));
                half3 nightTint = lerp(half3(1, 1, 1), half3(.18h, .25h, .40h), _VoyageNight);
                sky *= nightTint;
                half relief = clamp(i.relief.z * 0.32h + 1.28h * (dot(normal, sun.direction) - 0.78h), -0.66h, 0.78h);
                half3 body = _SeaColor.rgb * (0.90h + relief);
                body += saturate(i.relief.z * 0.70h) * half3(0.002h, 0.036h, 0.030h);
                half3 sea = lerp(body, sky, fresnel);
                half sunFacing = saturate(dot(reflection, sun.direction));
                sea += sun.color * (0.09h * pow(sunFacing, 12.0h) + 0.60h * pow(sunFacing, 80.0h));
                half flecks = smoothstep(0.30h, 0.82h, fine.x + 0.36h * (chop.x - 0.5h));
                half froth = smoothstep(0.58h, 0.97h, i.foam + 0.24h * chop.x) * i.foam * flecks;
                return half4(lerp(sea, half3(0.64h, 0.81h, 0.82h) * nightTint, froth * 0.70h), 1);
            }
            ENDHLSL
        }
    }
}
