// The eight steel blades of the war-room iris (IrisTransition), drawn on one full-screen UI image laid out on the
// 1920x1080 art reference. _Radius is the aperture (reference px from the centre), _Phi the blades' twist.
// Port of iris_layer() in Tools/LoadingVideo/make_campaign_transition.py: blade i covers the half-plane beyond
// the line at _Radius along n(i * 45deg + _Phi + 22.5deg); in sector s, blade s is on top, then s-1 ... s-4 (each
// tail tucks under the next blade) and s+1 under them all. Inner edge: outline, bevel, hazard band, outline, then
// painted teal with a rivet row, scratches and a plate seam. Uncovered pixels get the blades' soft shadow.
Shader "GuardianOfDawn/UI/IrisBlades"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        _Radius ("Aperture (reference px)", Float) = 1200
        _Phi ("Twist (radians)", Float) = 0.77

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Radius;
            float _Phi;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            #define TAU 6.2831853
            #define SPAN 0.78539816

            static const float3 OUTLINE = float3(44, 34, 64) / 255.0;
            static const float3 HAZARD = float3(234, 184, 58) / 255.0;
            static const float3 TEAL_LIGHT = float3(96, 160, 160) / 255.0;
            static const float3 TEAL_SHADE = float3(34, 74, 86) / 255.0;
            static const float3 STEEL_BASE = float3(112, 128, 150) / 255.0;
            static const float3 STEEL_LIGHT = float3(166, 182, 202) / 255.0;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float2 Normal(int i)
            {
                float a = i * SPAN + _Phi + SPAN * 0.5;
                return float2(cos(a), sin(a));
            }

            float3 Blade(int i, float d, float t)
            {
                // lit by how far the blade's face tips toward the top-left light (screen y down)
                float2 n = Normal(i);
                float k = 0.5 + 0.5 * dot(n, float2(-0.62, -0.78));
                float3 col = lerp(TEAL_SHADE, TEAL_LIGHT, 0.25 + 0.6 * k);
                col *= 0.88 + 0.12 * saturate(d / 260.0);

                // crisp scratches, one chance a 110 px cell
                const float cell = 110.0;
                float cu = floor(t / cell);
                float cv = floor(d / cell);
                float h = frac(sin(cu * 12.9898 + cv * 78.233 + i * 3.1) * 43758.5453);
                float u = t - cu * cell;
                float v = d - cv * cell;
                float along = saturate((u - 20.0) / 34.0);
                float dist = abs(v - (25.0 + h * 60.0 - along * 12.0)) + ((u < 20.0 || u > 54.0) ? 99.0 : 0.0);
                if (h < 0.45 && d > 120.0 && dist < 1.4) col = TEAL_LIGHT;

                // plate seam
                if (d >= 236.0 && d < 241.0) col = OUTLINE;
                else if (d >= 241.0 && d < 245.0) col = TEAL_LIGHT;

                // rivet row riding on the blade
                if (d > 78.0 && d < 100.0)
                {
                    float ru = (t + 2000.0) - 64.0 * floor((t + 2000.0) / 64.0) - 32.0;
                    float rv = d - 89.0;
                    float r2 = ru * ru + rv * rv;
                    if (r2 < 121.0) col = OUTLINE;
                    if (r2 < 64.0) col = STEEL_BASE;
                    if ((ru + 2.5) * (ru + 2.5) + (rv + 2.5) * (rv + 2.5) < 10.24) col = STEEL_LIGHT;
                }

                // the inner edge: outline, bevel, hazard stripes, outline, highlight
                float s = floor((t + d) / 30.0);
                bool stripe = (s - 2.0 * floor(s / 2.0)) < 0.5;
                if (d < 7.0) col = OUTLINE;
                else if (d < 13.0) col = STEEL_LIGHT;
                else if (d < 52.0) col = stripe ? HAZARD : OUTLINE;
                else if (d < 58.0) col = OUTLINE;
                else if (d < 64.0) col = TEAL_LIGHT;
                return col;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = float2((i.uv.x - 0.5) * 1920.0, (0.5 - i.uv.y) * 1080.0);
                float ang = atan2(p.y, p.x);
                if (ang < 0.0) ang += TAU;
                uint sector = ((uint)floor(ang / SPAN)) & 7u;

                float shadow = 0.0;
                bool hit = false;
                fixed4 result = fixed4(0, 0, 0, 0);
                [unroll]
                for (uint k = 0; k < 6; k++)
                {
                    if (!hit)
                    {
                        // blade s on top, then s-1 ... s-4, then s+1 under them all
                        uint b = (sector + 8u - (k < 5u ? k : 7u)) & 7u;
                        float2 n = Normal((int)b);
                        float d = dot(p, n) - _Radius;
                        if (d >= 0.0)
                        {
                            float t = -p.x * n.y + p.y * n.x;
                            float3 col = Blade((int)b, d, t) * (1.0 - shadow);
                            // the palette is sRGB, like the art's PNGs; a linear project needs it converted
                            #ifndef UNITY_COLORSPACE_GAMMA
                            col = GammaToLinearSpace(col);
                            #endif
                            result = fixed4(col, i.color.a);
                            hit = true;
                        }
                        else if (d > -26.0) shadow = max(shadow, (1.0 + d / 26.0) * 0.45);
                    }
                }
                if (!hit)
                {
                    // the scene shows through the aperture, shaded near the blades' edges
                    float ao = saturate(1.0 - (_Radius - length(p)) / 140.0) * 0.35;
                    float a = 1.0 - (1.0 - shadow * 0.8) * (1.0 - ao);
                    result = fixed4(0, 0, 0, a * i.color.a);
                }
                return result;
            }
            ENDCG
        }
    }
}
