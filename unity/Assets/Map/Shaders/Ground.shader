// Painted land, world-axis relief and biome masks.
Shader "Map/Ground"
{
    Properties
    {
        _Ground ("Painted ground", 2D) = "white" {}
        _Relief ("Normal map, in the world's axes", 2D) = "white" {}
        _Kinds ("Rock, plants, snow", 2D) = "black" {}
        [NoScaleOffset] _Peaks ("Mountains, seen from the game camera", 2D) = "black" {}
        _Contrast ("Contrast of the land", Range(0, 0.6)) = 0.30
        _CoastGrass ("Coastal grass", Color) = (0.350, 0.525, 0.165, 1)
        _Beach ("Beach sand", Color) = (0.75, 0.62, 0.39, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "MapNoise.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _CoastGrass;
            half4 _Beach;
            half _Contrast;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Ground"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _MAP_LIGHT
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            TEXTURE2D(_Ground); SAMPLER(sampler_Ground);
            TEXTURE2D(_Relief); SAMPLER(sampler_Relief);
            TEXTURE2D(_Kinds); SAMPLER(sampler_Kinds);
            TEXTURE2D(_Peaks); SAMPLER(sampler_Peaks);

            // The mountains are sculpted in Blender (art/map/fantasy/3d/peaks) and drawn once from the game camera's angle, 51 degrees
            // down. The camera never turns, so the picture is laid over the simple mesh along the camera's axes, light included.
            float2 PeaksUV(float3 p)
            {
                return float2(p.x + 7.2, dot(p.yz, float2(0.62932, 0.77715)) + 2.6) / float2(18.0, 9.0);
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = half3(TransformObjectToWorldNormal(v.normalOS));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWS;
                float2 uv = MapGroundUV(p.xz);
                half3 col = half3(SAMPLE_TEXTURE2D(_Ground, sampler_Ground, uv).rgb);
                half3 paintedNormal = half3(SAMPLE_TEXTURE2D(_Relief, sampler_Relief, uv).rgb) * 2.0h - 1.0h;
                half3 kind = half3(SAMPLE_TEXTURE2D(_Kinds, sampler_Kinds, uv).rgb);
                half3 biome = half3(SAMPLE_TEXTURE2D(_MapBiomes, sampler_MapBiomes, uv).rgb);
                half4 shade = half4(SAMPLE_TEXTURE2D(_MapShade, sampler_MapShade, uv));
                half4 peaks = half4(SAMPLE_TEXTURE2D(_Peaks, sampler_Peaks, PeaksUV(p)));

                // Where a town stands the trees are gone, and so is their shade: alpha holds the sunlight without them. The mountains, which are
                // only a picture, end there too.
                float2 clear = SAMPLE_TEXTURE2D(_MapClear, sampler_MapClear, uv).rg;
                half bare = half(_MapSettled * smoothstep(0.40, 0.58, clear.r)), sunny = half(_MapSettled * smoothstep(0.34, 0.50, clear.g));
                shade.rb = lerp(shade.rb, half2(shade.a, 1.0h), sunny);
                shade.gb = max(shade.gb, bare);
                peaks.a *= 1.0h - bare;
                UNITY_BRANCH
                if (bare > 0.0h)
                {
                    // Trodden ground: no rocks and ridges painted under the houses.
                    half even = bare * 0.85h;
                    col = lerp(col, half3(SAMPLE_TEXTURE2D_LOD(_Ground, sampler_Ground, uv, 5.0).rgb), even);
                    kind = lerp(kind, half3(SAMPLE_TEXTURE2D_LOD(_Kinds, sampler_Kinds, uv, 5.0).rgb), even);
                    paintedNormal = lerp(paintedNormal, half3(0, 1, 0), even);
                }

                half3 landNormal = normalize(lerp(i.normalWS, half3(0, 1, 0), bare * 0.8h));   // and no little steps between the houses
                half3 n = normalize(lerp(paintedNormal, landNormal, 0.27h + 0.42h * kind.r));
                half crag = saturate(kind.r + 1.8h * (1.0h - landNormal.y));
                half snow = smoothstep(0.26h, 0.78h, kind.b);
                half paintedTone = dot(col, half3(0.32h, 0.57h, 0.11h));

                // Take tonal marks from the painted ground into the new grass and sand.
                half dryTurf = 1.0h - smoothstep(0.64h, 0.88h, biome.g);
                half3 grassTint = lerp(_CoastGrass.rgb, half3(0.232h, 0.209h, 0.073h), dryTurf * 0.60h);
                half3 coast = grassTint * (0.47h + 1.56h * paintedTone);
                half turf = smoothstep(0.025h, 0.66h, biome.g) * (1.0h - max(snow, smoothstep(0.33h, 0.80h, crag)));
                col = lerp(col, coast, turf);
                half beach = biome.b * (1.0h - snow) * smoothstep(0.78h, 0.97h, landNormal.y);
                col = lerp(col, _Beach.rgb * (0.67h + 0.69h * paintedTone), beach);

                // The high end of swamp R marks still pools inside the wetland.
                half wetland = smoothstep(0.05h, 0.64h, biome.r) * (1.0h - snow);
                half flat = smoothstep(0.86h, 0.97h, landNormal.y);
                half pool = smoothstep(0.78h, 0.91h, biome.r) * flat * wetland * (1.0h - bare);   // a town stands on dry ground
                half moss = smoothstep(0.11h, 0.27h, paintedTone) * (1.0h - pool);
                half3 mire = lerp(half3(0.047h, 0.051h, 0.018h), half3(0.082h, 0.124h, 0.034h), moss);
                col = lerp(col, mire, wetland * (1.0h - 0.70h * crag));

                // The painted style (art/map/fantasy/war-map-style.jpg) is calmer: olive meadows and dusty sand, not fresh green.
                half fresh = saturate((col.g - max(col.r, col.b)) * 13.0h);
                col = lerp(dot(col, half3(0.30h, 0.59h, 0.11h)).xxx, col, 0.88h);
                col *= lerp(half3(0.86h, 0.82h, 0.80h), half3(0.86h, 0.64h, 0.78h), fresh);
                half hot = saturate((col.r - 2.3h * col.g) * 5.0h);      // the red desert: rust, not orange
                col *= lerp(half3(1, 1, 1), half3(0.74h, 1.06h, 1.02h), hot);

                Light sun = GetMainLight();
                half cloud = MapCloudShadow(p, sun.direction);
                #if defined(_MAP_LIGHT)
                    half direct = shade.r;
                #else
                    half3 snowNormal = n;
                    float pixel = length(fwidth(p));
                    float2 rockUV = p.xz * float2(0.83, 1.19) + p.y * float2(0.37, 0.76);
                    half crease = smoothstep(0.04h, 0.35h, abs(MapNoise(rockUV).r - 0.5h));
                    half rockFade = half(1.0 - smoothstep(0.007, 0.032, pixel));
                    half cracked = crag * (1.0h - bare);         // no cracks in the ground that the town has levelled
                    half rockHeight = cracked * crease * 0.018h * rockFade * (1.0h - 0.72h * snow);

                    // Fine isotropic grain resolves underfoot and fades before it aliases.
                    half grain = MapNoise(p.xz * 4.7).b - 0.5h;
                    half grainFade = half(1.0 - smoothstep(0.0035, 0.012, pixel));
                    grain *= grainFade * (1.0h - snow) * (1.0h - 0.78h * crag);
                    half grass = saturate(max(kind.g, turf)) * (1.0h - beach);
                    n = MapBump(n, p, rockHeight + grain * lerp(0.00022h, 0.00038h, grass));
                    col *= 1.0h + (crease - 0.55h) * 0.18h * cracked + grain * lerp(0.19h, 0.31h, grass);
                    half direct = lerp(min(MapSunVisibility(p), shade.r), shade.r, bare);
                #endif

                half3 lit = col * MapLighting(n, sun, 0.05h + 0.25h * kind.b, direct * cloud, shade.g);
                #if defined(_MAP_LIGHT)
                    half sunFacing = saturate(dot(n, sun.direction) * 0.9h + 0.14h);
                    half3 ice = half3(0.044h, 0.135h, 0.34h) + lit * half3(0.22h, 0.42h, 0.79h);
                    half3 snowColor = lerp(ice, lit * half3(0.64h, 0.77h, 0.97h), smoothstep(0.15h, 0.74h, sunFacing));
                #else
                    half sunFacing = saturate(dot(snowNormal, sun.direction) * 0.9h + 0.14h);
                    half peak = max(lit.r, max(lit.g, lit.b));
                    half3 snowLit = lit / (1.0h + 0.55h * max(0.0h, peak - 0.38h));
                    half3 ice = half3(0.045h, 0.103h, 0.212h) + snowLit * half3(0.28h, 0.46h, 0.72h);
                    half sunlitSnow = smoothstep(0.23h, 0.77h, sunFacing) * lerp(0.66h, 1.0h, direct);
                    half3 snowColor = lerp(ice, snowLit * half3(0.73h, 0.84h, 0.99h), sunlitSnow);
                #endif
                lit = lerp(lit, snowColor, snow) * lerp(0.76h, 1.0h, shade.g);

                // Stronger light and dark, richer colour; the middle tones stay where they are.
                half tone = dot(lit, half3(0.30h, 0.59h, 0.11h));
                lit = max(lerp(tone.xxx, lit, 1.0h + _Contrast * (0.5h - 0.75h * smoothstep(0.16h, 0.42h, tone))), 0.0h) * clamp(pow(max(tone, 0.004h) * 6.7h, _Contrast), 0.5h, 1.2h);

                // Blue holds the shade of the trees alone: the mountains' own is in their picture.
                lit = lerp(lit, peaks.rgb * ((1.30h - 0.20h * peaks.g) * cloud * lerp(half3(0.46h, 0.50h, 0.60h), half3(1, 1, 1), shade.b)), peaks.a);

                if (pool > 0.0h)
                {
                    half viewY = half(GetWorldSpaceNormalizeViewDir(p).y);
                    half skyReflection = 0.13h + 0.22h * shade.g + 0.18h * (1.0h - saturate(viewY));
                    half3 stillWater = half3(0.012h, 0.029h, 0.031h) * (0.81h + 0.19h * direct);
                    stillWater += half3(0.08h, 0.17h, 0.245h) * skyReflection;
                    lit = lerp(lit, stillWater, pool);
                }
                return half4(MapAir(lit, p), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MapStaticShadowVertex
            #pragma fragment MapDepthFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MapStaticDepthVertex
            #pragma fragment MapDepthFragment
            ENDHLSL
        }
    }
}
