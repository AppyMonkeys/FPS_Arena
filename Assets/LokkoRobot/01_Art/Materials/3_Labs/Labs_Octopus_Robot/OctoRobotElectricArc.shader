// Bolts of electricity (built by ElectricArcs, for OctoRobotHammerElectricity and OctoRobotHammerHitEffects): crooked
// lines of light, and bright spots where they touch something. The mesh holds only the middle of each, and this lays
// it out to face the camera, so a bolt reads the same from any side.
//
// Per vertex (the mesh is in world space, drawn at the origin, unturned):
//   POSITION   a point down a bolt's middle, or a spot's middle
//   TEXCOORD0  a bolt: x how far along it, 0 to 1; y its side, -1 or 1; z its half width; w 0
//              a spot: x and y its corner, -1 or 1; z its size; w 1, or 2 for a glow with no white middle
//   TEXCOORD1  xyz: the way a bolt runs there (none for a spot)
//   COLOR      the glow's colour, and in alpha how strongly it shows
//
// Each is a white middle (White Core Width, White Core Brightness) in a glow of its colour falling away to its edges
// (Glow Brightness, Glow Falloff). Lit past 1, both bloom in the camera's bloom: the middle white, the glow its colour.
// Core Colour is the middle's colour, white for most; a light blue in a dark glow, mostly covering what is behind it
// (low Additive), makes a darker electricity that reads on both the level's blue walls and its orange floor and that
// its bloom does not turn white (the hammer blow's wave).
//
// Blended premultiplied: Additive 1 only adds light, which a bright sky drowns and which turns pink over the hammer's
// red; lower, the glow also covers some of what is behind it, so its blue still shows against white clouds and red.
//
// Plain CG and the built-in library only: no Shader Graph, so that it builds for PS5 (see OctoAlphaBlend.shader).
Shader "Octo/Robot Electric Arc"
{
    Properties
    {
        _Brightness("Glow Brightness (over 1 blooms)", Range(0, 8)) = 2.6
        _CoreBrightness("White Core Brightness (over 1 blooms)", Range(0, 8)) = 1.8
        _Core("White Core Width", Range(0.02, 1)) = 0.15
        _CoreColour("Core Colour", Color) = (1, 1, 1, 1)
        _GlowFalloff("Glow Falloff", Range(0.5, 8)) = 1.4
        _SpotCore("Spot White Core Width", Range(0.02, 1)) = 0.25
        _Additive("Additive", Range(0, 1)) = 0.55
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" "PreviewType" = "Plane" }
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

            half _Brightness;
            half _CoreBrightness;
            half _Core;
            half4 _CoreColour;
            half _GlowFalloff;
            half _SpotCore;
            half _Additive;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 shape : TEXCOORD0;
                float4 along : TEXCOORD1;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 shape : TEXCOORD0;    // a bolt: x across it, -1 to 1; a spot: xy across it; z 0 a bolt, 1 a spot, 2 a glow
                fixed4 color : COLOR;
                UNITY_FOG_COORDS(1)
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz;
                float3 cameraUp = UNITY_MATRIX_V[1].xyz;

                if (v.shape.w < 0.5)
                {
                    // Out to its side, square to the way it runs and to the camera: it faces the camera along its length.
                    float3 toCamera = normalize(_WorldSpaceCameraPos - world);
                    float3 side = cross(v.along.xyz, toCamera);
                    float sideLength = length(side);
                    side = sideLength > 1e-4 ? side / sideLength : cameraUp;
                    world += side * (v.shape.y * v.shape.z);
                    o.shape = float3(v.shape.y, 0, 0);
                }
                else
                {
                    // A square facing the camera.
                    world += (UNITY_MATRIX_V[0].xyz * v.shape.x + cameraUp * v.shape.y) * v.shape.z;
                    o.shape = float3(v.shape.xy, v.shape.w);
                }

                o.pos = UnityWorldToClipPos(world);
                o.color = v.color;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                bool spot = i.shape.z > 0.5;
                float out01 = spot ? length(i.shape.xy) : abs(i.shape.x);
                float glow = pow(saturate(1 - out01), _GlowFalloff);

                float core = saturate(1 - out01 / (spot ? _SpotCore : _Core));
                core = core * core * (3 - 2 * core);
                core *= i.shape.z < 1.5 ? 1 : 0;

                float fade = i.color.a;
                float3 rgb = (i.color.rgb * glow * _Brightness + _CoreColour.rgb * core * _CoreBrightness) * fade;
                float alpha = saturate((glow * 0.8 + core) * fade);
                fixed4 col = fixed4(rgb, alpha * (1 - _Additive));
                UNITY_APPLY_FOG_COLOR(i.fogCoord, col, fixed4(0, 0, 0, 0));
                return col;
            }
            ENDCG
        }
    }
}
