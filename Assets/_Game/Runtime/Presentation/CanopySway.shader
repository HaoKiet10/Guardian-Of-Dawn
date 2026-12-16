// Sways the painted tree canopies of a map in the wind. The map's background is one flat picture, so a mask
// (white over the canopies) says where to wobble: inside it the picture is read a hair off to the side, by a slow
// wave that travels across the map with the gusts. Unlit, so it looks the same as the lit sprite under the
// single global light the maps use.
Shader "GuardianOfDawn/CanopySway"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _MaskTex ("Canopy mask", 2D) = "black" {}
        _Color ("Tint", Color) = (1,1,1,1)
        // Map size in world units, so the wave is the same size on every map.
        _MapSize ("Map size", Vector) = (20, 12, 0, 0)
        // Clock in seconds, set by CanopySway (unscaled time).
        _Clock ("Clock", Float) = 0
        // How far the canopies move, as a share of the map width.
        _Sway ("Sway", Float) = 0.0011
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float4 _MapSize;
                float _Clock;
                float _Sway;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color * _Color;
                output.uv = input.uv;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, uv).r;
                float2 p = uv * _MapSize.xy;
                float t = _Clock;
                // A gust rolls across the map every so often; between gusts a light breeze keeps things stirring.
                float gust = 0.35 + 0.65 * (0.5 + 0.5 * sin(t * 0.45 - p.x * 0.22 + p.y * 0.08));
                float wave = sin(t * 1.35 + p.x * 1.9 + p.y * 1.2) * 0.6 + sin(t * 2.2 + p.y * 2.6 - p.x * 1.1) * 0.4;
                float2 offset = float2(wave * gust * _Sway, sin(t * 1.8 + p.x * 2.3 + p.y) * _Sway * 0.35) * mask;
                float4 colour = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + offset);
                return colour * input.color;
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float4 _MapSize;
                float _Clock;
                float _Sway;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color * _Color;
                output.uv = input.uv;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, uv).r;
                float2 p = uv * _MapSize.xy;
                float t = _Clock;
                float gust = 0.35 + 0.65 * (0.5 + 0.5 * sin(t * 0.45 - p.x * 0.22 + p.y * 0.08));
                float wave = sin(t * 1.35 + p.x * 1.9 + p.y * 1.2) * 0.6 + sin(t * 2.2 + p.y * 2.6 - p.x * 1.1) * 0.4;
                float2 offset = float2(wave * gust * _Sway, sin(t * 1.8 + p.x * 2.3 + p.y) * _Sway * 0.35) * mask;
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + offset) * input.color;
            }
            ENDHLSL
        }
    }
}
