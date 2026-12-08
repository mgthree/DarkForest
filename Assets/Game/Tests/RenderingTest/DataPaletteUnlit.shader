Shader "Abnormality/RenderingTest/DataPaletteUnlit"
{
    Properties
    {
        [PerRendererData] _MainTex ("Data Texture", 2D) = "white" {}
        _PaletteTex ("Palette Texture", 2D) = "white" {}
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

            CBUFFER_START(UnityPerMaterial)
                float _PreviewMode;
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
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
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
                return float4(color, data.a);
            }
            ENDHLSL
        }
    }
}
