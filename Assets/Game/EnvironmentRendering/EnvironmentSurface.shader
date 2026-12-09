Shader "Abnormality/Environment/Surface V03"
{
    Properties
    {
        [PerRendererData] _MainTex ("Albedo", 2D) = "white" {}
        [PerRendererData] _RendererColor ("Sprite Tint", Color) = (1,1,1,1)
        _SurfaceTex ("Depth and Material", 2D) = "black" {}
        _EmissionTex ("Emission", 2D) = "black" {}
        _SliceMasks ("Key Slices", 2DArray) = "" {}
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 0
        [HideInInspector] _PaintedBand ("Painted Band", Float) = 0
        [HideInInspector] _PaintedBleed ("Painted Edge Bleed", Float) = 0
        _Depth ("Room Depth", Float) = 12
        [PerRendererData] _FeedbackColor ("Feedback Tint", Color) = (0,0,0,0)
        [PerRendererData] _FeedbackEmission ("Feedback Emission", Float) = 0
        _AlbedoTint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="TransparentCutout" }
        Cull Off
        ZWrite On
        ZTest LEqual
        Blend [_SrcBlend] [_DstBlend]
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ ENV_BAKED
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_SurfaceTex);
            TEXTURE2D(_EmissionTex);
            TEXTURE2D_ARRAY(_SliceMasks);
            TEXTURE2D(_EnvOccupancy);
            TEXTURE2D(_EnvShadows);
            float4 _EnvGrid; // origin xy, samples per world unit, width
            float _EnvGridHeight;
            float4 _EnvLamp; // world xy, light depth, radius
            float4 _EnvLampColor; // linear color and strength
            float4 _EnvFog;
            float _EnvDarkness, _EnvView, _EnvLighting, _EnvNeutralAlbedo, _EnvPaintedDarkBrightness;
            float _PaintedBand, _PaintedBleed;
            float4 _AlbedoTint, _RendererColor, _FeedbackColor;
            float _FeedbackEmission;
            float4 _SourceSize; // pixel size xy, art pixel pitch, surface depth map enabled
            float2 _ParallaxOffset;
            float _Depth, _Slice, _LocalDepth, _UsesSlices, _UsesEmission;

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 roomXY : TEXCOORD1; float4 tint : COLOR; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS);
                output.roomXY = world.xy - _ParallaxOffset;
                world.z = _Depth * 0.08;
                output.positionCS = TransformWorldToHClip(world);
                output.uv = float2(input.uv.x * (1.0 + 2.0 * _PaintedBleed) - _PaintedBleed, input.uv.y);
                output.tint = input.color * _RendererColor * _AlbedoTint;
                return output;
            }

            uint Unpack(float4 rgba)
            {
                uint4 bytes = (uint4)round(rgba * 255.0);
                return bytes.x | (bytes.y << 8u) | (bytes.z << 16u) | (bytes.w << 24u);
            }

            int2 RoomPixel(float2 xy) { return (int2)floor((xy - _EnvGrid.xy) * _EnvGrid.z); }

            bool GridContains(int2 pixel)
            {
                return all(pixel >= int2(0, 0)) && pixel.x < (int)_EnvGrid.w && pixel.y < (int)_EnvGridHeight;
            }

            bool HasDepth(uint mask, int depth)
            {
                return depth >= 0 && depth < 30 && ((mask >> (uint)clamp(depth, 0, 29)) & 1u) != 0u;
            }

            bool KeyVisible(int2 pixel)
            {
                return _SliceMasks.Load(int4(pixel, (int)_Slice, 0)).a >= .5;
            }

            float NeighborDepth(int2 p, float4 center)
            {
                if (any(p < 0) || any(p >= (int2)_SourceSize.xy) || !KeyVisible(p)) return center.r;
                float4 neighbor = _SurfaceTex.Load(int3(p, 0));
                if (neighbor.a < .5 || abs(neighbor.g - center.g) > 0.002
                    || abs(neighbor.r - center.r) > 2.1 / 255.0) return center.r;
                return neighbor.r;
            }

            float3 SurfaceNormal(int2 pixel, float4 center)
            {
                if (_SourceSize.w < .5) return float3(0, 0, -1);
                float x = NeighborDepth(pixel + int2(1, 0), center) - NeighborDepth(pixel - int2(1, 0), center);
                float y = NeighborDepth(pixel + int2(0, 1), center) - NeighborDepth(pixel - int2(0, 1), center);
                float2 gradient = clamp(float2(x, y) * 255.0 * 0.08 / max(0.0001, 2.0 * _SourceSize.z), -1.0, 1.0);
                return normalize(float3(gradient, -1));
            }

            float VisibleToLamp(float2 position, int depth)
            {
                int lightDepth = (int)round(_EnvLamp.z);
                int first = min(lightDepth, depth) + 1;
                int last = max(lightDepth, depth);
                [loop]
                for (int z = first; z < last; z++)
                {
                    float t = (float)(z - depth) / (lightDepth - depth);
                    int2 pixel = RoomPixel(lerp(position, _EnvLamp.xy, t));
                    if (GridContains(pixel) && HasDepth(Unpack(_EnvOccupancy.Load(int3(pixel, 0))), z)) return 0.0;
                }
                return 1.0;
            }

            float4 Shade(Varyings input, out int depth)
            {
                float4 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                int2 pixel = (int2)floor(input.uv * _SourceSize.xy);
                pixel = clamp(pixel, int2(0, 0), max(int2(0, 0), (int2)_SourceSize.xy - 1));
                float4 surface = 0;
                depth = (int)round(_Depth);
                #if defined(ENV_BAKED)
                    surface = _SurfaceTex.Load(int3(pixel, 0));
                    depth = (int)round(surface.r * 255.0);
                    clip(29.5 - depth);
                    albedo.a = 1;
                #else
                if (_UsesSlices > 0.5)
                {
                    clip(KeyVisible(pixel) ? 1 : -1);
                    surface = _SurfaceTex.Load(int3(pixel, 0));
                    // For extrusion from a single mask, the authored map sets each pixel's first layer.
                    if (_UsesSlices > 1.5) clip(_LocalDepth + 0.01 - round(surface.r * 255.0));
                    // The occupancy mask owns the silhouette, Color owns the surface color.
                    albedo.a = 1;
                }
                #endif
                float4 color = albedo * input.tint;
                clip(color.a - (_PaintedBand > .5 ? 0.003 : .5));
                float brightness = dot(color.rgb, float3(.2126, .7152, .0722));
                color.rgb = lerp(color.rgb, brightness * _FeedbackColor.rgb, _FeedbackColor.a);
                int2 roomPixel = RoomPixel(input.roomXY);
                bool shadow = GridContains(roomPixel) && HasDepth(Unpack(_EnvShadows.Load(int3(roomPixel, 0))), depth);
                #if defined(ENV_BAKED)
                    float3 normal = normalize(float3(surface.ba * 2.0 - 1.0, -1.0));
                #else
                    float3 normal = SurfaceNormal(pixel, surface);
                #endif
                if (_EnvView == 1.0) return float4(1.0 - depth / 29.0, 0.24, depth / 29.0, 1.0);
                if (_EnvView == 2.0) return float4(shadow ? 0.15 : 0.90, shadow ? 0.15 : 0.90, shadow ? 0.15 : 0.90, 1.0);
                if (_EnvView == 3.0) return float4(normal.xy * .5 + .5, -normal.z, 1.0);
                if (_EnvView == 4.0) return float4(depth / 29.0, round(surface.g * 255.0) / 3.0, shadow ? 0.0 : 1.0, 1.0);
                if (_EnvView == 5.0) return float4(color.rgb, _PaintedBand > .5 ? color.a : 1.0);

                float neutral = lerp(shadow ? .70 : .94, 1.0, _EnvNeutralAlbedo);
                float darkAmbient = lerp(shadow ? .23 : .34, _EnvPaintedDarkBrightness, _EnvNeutralAlbedo);
                float ambient = lerp(neutral, darkAmbient, _EnvDarkness);
                float lamp = 0;
                if (_EnvLighting > .5 && _EnvLampColor.a > 0.0)
                {
                    float3 toLight = float3(_EnvLamp.xy - input.roomXY, (_EnvLamp.z - depth) * 0.08);
                    float distanceToLamp = length(toLight);
                    float falloff = saturate(1.0 - distanceToLamp / max(.001, _EnvLamp.w));
                    if (falloff > 0)
                    {
                        float response = saturate(dot(normal, toLight / max(.001, distanceToLamp)));
                        if (_PaintedBand > .5) response = max(response, .35);
                        float material = round(surface.g * 255.0);
                        float gain = material == 1.0 ? 1.1 : material == 2.0 ? .80 : 1.0;
                        lamp = response * falloff * falloff * gain * VisibleToLamp(input.roomXY, depth);
                    }
                }
                if (_EnvView == 6.0) return float4(lamp.xxx, 1.0);
                float3 light = ambient + _EnvLampColor.rgb * _EnvLampColor.a * lamp;
                float3 finalColor = color.rgb * (light + _FeedbackEmission * _FeedbackColor.a);
                if (_UsesEmission > .5)
                {
                    float4 emission = _EmissionTex.Load(int3(pixel, 0));
                    float intensity = dot(emission.rgb, float3(.2126, .7152, .0722));
                    finalColor += lerp(emission.rgb, intensity * _FeedbackColor.rgb, _FeedbackColor.a) * emission.a * .48;
                }
                float fog = saturate((depth - 12.0) / 17.0) * _EnvFog.a;
                return float4(lerp(finalColor, _EnvFog.rgb, fog), _PaintedBand > .5 ? color.a : 1.0);
            }
            #if defined(ENV_BAKED)
            float4 Frag(Varyings input, out float z : SV_Depth) : SV_Target
            {
                int depth;
                float4 color = Shade(input, depth);
                float4 position = TransformWorldToHClip(float3(input.roomXY + _ParallaxOffset, depth * .08));
                z = position.z / position.w;
                return color;
            }
            #else
            float4 Frag(Varyings input) : SV_Target
            {
                int depth;
                return Shade(input, depth);
            }
            #endif
            ENDHLSL
        }
    }
}
