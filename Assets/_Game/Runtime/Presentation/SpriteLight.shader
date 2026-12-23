// Draws a sprite as light of one colour (_Tint; its alpha says how much of the sprite's own colours it covers),
// at _Fade strength, up to the world height _Top, with fine lines across it (_Lines a unit, 0 for none). Used for
// the plan of a tower going up (Dựng khẩn cấp) and the outline of a strengthened one.
Shader "GuardianOfDawn/SpriteLight"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Colour", Color) = (1,1,1,1)
        _Tint ("Light", Color) = (1,1,1,1)
        _Fade ("Strength", Float) = 1
        _Top ("Shown up to", Float) = 100000
        _Lines ("Lines a unit", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _Tint;
                float _Fade;
                float _Top;
                float _Lines;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float height : TEXCOORD1; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                SetUpSpriteInstanceProperties();
                float3 position = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                float3 world = TransformObjectToWorld(position);
                output.positionCS = TransformWorldToHClip(world);
                output.color = input.color * _Color * unity_SpriteColor;
                output.uv = input.uv;
                output.height = world.y;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                clip(_Top - input.height);
                half4 colour = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;
                colour.rgb = lerp(colour.rgb, _Tint.rgb, _Tint.a);
                half shine = _Lines > 0 ? step(frac(input.height * _Lines), 0.25) * 0.35 : 0;
                // The edge it is being drawn at is white-hot.
                shine = max(shine, saturate(1 - (_Top - input.height) / 0.04));
                colour.rgb = lerp(colour.rgb, half3(0.95, 1, 0.98), shine);
                colour.a *= _Fade;
                return colour;
            }
            ENDHLSL
        }
    }
}
