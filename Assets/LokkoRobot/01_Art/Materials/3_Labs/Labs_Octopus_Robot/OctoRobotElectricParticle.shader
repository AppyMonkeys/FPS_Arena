// The particles of the hammer's electricity (OctoRobotHammerHitEffects' impact, OctoRobotHammerElectricity's sparks):
// sparks, the flash where a blow lands, and the bubble of force that bursts out from it. Each is drawn from nothing but
// its corner coordinates, so it needs no texture:
//   Spark   a soft round spot, white-hot in its middle: sparks when the particle is stretched along its flight (a
//           stretched billboard), a glow when it is big and faint.
//   Flare   the spot with thin rays round it (Flare Rays): the flash where a blow lands.
//   Bubble  a see-through ball with a bright rim, as a thin shell of light looks: faint across its middle, brightest
//           just inside its edge, where the eye looks through the most of it (Bubble Shell, Bubble Fill), its rim
//           whiter (White-Hot Middle). Grown fast and faded out, it is the blow's shock bursting out.
// Its colour and fade are the particle's own (its system's colour over its lifetime), lit past 1 by Brightness for the
// camera's bloom to catch.
//
// Blended premultiplied: Additive 1 only adds light, 0 covers what is behind it as a plain see-through colour would.
//
// Plain CG and the built-in library only: no Shader Graph, so that it builds for PS5 (see OctoAlphaBlend.shader).
Shader "Octo/Robot Electric Particle"
{
    Properties
    {
        [Enum(Spark, 0, Flare, 1, Bubble, 2)] _Shape("Shape", Float) = 0
        _Brightness("Brightness (over 1 glows)", Range(0, 16)) = 1.8
        _HotCore("White-Hot Middle", Range(0, 4)) = 0.8
        _Softness("Softness", Range(0.3, 8)) = 1.6
        _Rays("Flare Rays", Range(2, 16)) = 8
        _RayStrength("Flare Ray Strength", Range(0, 4)) = 1
        _RayThinness("Flare Ray Thinness", Range(1, 64)) = 30
        _Shell("Bubble Shell", Range(0.01, 0.5)) = 0.1
        _Fill("Bubble Fill", Range(0, 1)) = 0.1
        _Additive("Additive", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            half _Shape;
            half _Brightness;
            half _HotCore;
            half _Softness;
            half _Rays;
            half _RayStrength;
            half _RayThinness;
            half _Shell;
            half _Fill;
            half _Additive;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 centred = i.uv * 2 - 1;
                float radius = length(centred);
                float fall = saturate(1 - radius);
                float shape;
                float hot;

                if (_Shape < 0.5)
                {
                    shape = pow(fall, _Softness);
                    hot = pow(fall, 6) * _HotCore;
                }
                else if (_Shape < 1.5)
                {
                    // Rays: as many as Flare Rays round it, thinning with Flare Ray Thinness, dying away outwards.
                    float angle = atan2(centred.y, centred.x);
                    float rays = pow(abs(cos(angle * _Rays * 0.5)), _RayThinness) * pow(fall, 1.5) * _RayStrength;
                    shape = saturate(pow(fall, _Softness) + rays);
                    hot = pow(fall, 6) * _HotCore;
                }
                else
                {
                    // How far the eye looks through a shell between radius 1 - Shell and 1, seen from far off, against
                    // the most it looks through (just inside the edge): about a quarter of that across the middle.
                    float inner = 1 - _Shell;
                    float r2 = radius * radius;
                    float through = sqrt(saturate(1 - r2)) - sqrt(saturate(inner * inner - r2));
                    float rim = saturate(through / sqrt(saturate(1 - inner * inner)));
                    shape = saturate(rim + _Fill * fall) * smoothstep(1, 0.985, radius);
                    hot = pow(rim, 4) * _HotCore;
                }

                float alpha = saturate(shape * i.color.a);
                float3 rgb = (i.color.rgb + hot) * _Brightness;
                fixed4 col = fixed4(rgb * alpha, alpha * (1 - _Additive));
                UNITY_APPLY_FOG_COLOR(i.fogCoord, col, fixed4(0, 0, 0, 0));
                return col;
            }
            ENDCG
        }
    }
}
