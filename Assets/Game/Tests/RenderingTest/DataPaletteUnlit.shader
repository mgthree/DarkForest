Shader "Abnormality/RenderingTest/DataPaletteUnlit"
{
    Properties
    {
        [PerRendererData] _MainTex ("Data Texture", 2D) = "white" {}
        _PaletteTex ("Palette Texture", 2D) = "white" {}
        _DarkPaletteTex ("Dark Palette", 2D) = "white" {}
        _Atmosphere ("Atmosphere", Range(0,1)) = 0
        _LanternPosition ("Lantern Position", Vector) = (0,0,0,0)
        _LanternColor ("Lantern Color", Color) = (1,0.7,0.4,1)
        _LanternRadius ("Lantern Radius", Float) = 1
        _LanternStrength ("Lantern Strength", Float) = 0
        _PreviewMode ("Preview Mode", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

        Pass
        {
            Name "DataPalette"
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_PaletteTex);
            SAMPLER(sampler_PaletteTex);
            TEXTURE2D(_DarkPaletteTex);
            SAMPLER(sampler_DarkPaletteTex);

            CBUFFER_START(UnityPerMaterial)
                float _PreviewMode;
                float _Atmosphere;
                float4 _LanternPosition;
                float4 _LanternColor;
                float _LanternRadius;
                float _LanternStrength;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.positionWS = TransformObjectToWorld(input.positionOS).xy;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float4 data = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                float depth = round(data.r * 255.0);
                float material = round(data.g * 255.0);
                float lit = round(data.b * 255.0);
                float row = material * 2.0 + lit;
                float2 paletteUV = float2((depth + 0.5) / 30.0, (row + 0.5) / 8.0);

                if (_PreviewMode == 0.0)
                    return data;

                if (_PreviewMode == 1.0)
                {
                    float gray = 1.0 - depth / 29.0;
                    return float4(gray, gray, gray, data.a);
                }

                float3 color = SAMPLE_TEXTURE2D(_PaletteTex, sampler_PaletteTex, paletteUV).rgb;
                if (_Atmosphere > 0.0)
                {
                    float3 dark = SAMPLE_TEXTURE2D(_DarkPaletteTex, sampler_DarkPaletteTex, paletteUV).rgb;
                    color = lerp(color, dark, _Atmosphere);
                }
                if (_LanternStrength > 0.0)
                {
                    float falloff = saturate(1.0 - distance(input.positionWS, _LanternPosition.xy) / max(0.001, _LanternRadius));
                    float depthWeight = lerp(1.0, 0.25, depth / 29.0);
                    color += _LanternColor.rgb * falloff * falloff * _LanternStrength * depthWeight;
                }
                return float4(color, data.a);
            }
            ENDHLSL
        }
    }
}
