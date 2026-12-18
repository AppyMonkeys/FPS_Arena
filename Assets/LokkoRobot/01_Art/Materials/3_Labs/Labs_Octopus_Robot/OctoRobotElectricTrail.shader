// The electricity a swung weapon leaves behind it (OctoRobotHammerElectricity, built by SwingTrailRibbon): a band along
// the path the weapon's head took, lying across the swing, turned to face the camera where it would be seen edge on, and
// faded where its path runs at the camera.
//
// Per vertex (the mesh is in world space, drawn at the origin, unturned):
//   POSITION   the middle of the band
//   TEXCOORD0  x: how old that part is, 0 at the head to 1 at the tail end; y: its side, -1 (the handle's) or 1 (beyond
//              the head); z: when that part was laid down, in the ribbon's own seconds (going round every 256)
//   TEXCOORD1  xyz: the half width, as the band lies across the swing (along the weapon's handle)
//   TEXCOORD2  xyz: the way the path runs there
//   COLOR      its colour along its length, and in alpha how strongly it shows: how fast the head went there, faded in
//              behind the head and out at the tail
//
// Inside it, crooked bolts run along the path (Bolts): each wanders from side to side in straight runs between sharp
// kinks (Kinks), as lightning does, white in the middle (Bolt Width, Bolt Brightness), and jumps to a new shape many
// times a second (New Shape), so the band crackles rather than flows. As it ages each bolt breaks into pieces that go
// out one by one (Tail Breakup). Round them, a soft glow of its colour fills the band, brightest down its middle (Glow
// Strength, Glow Falloff). Lit past 1, it blooms in the camera's bloom.
//
// Blended premultiplied: Additive 1 only adds light, 0 covers what is behind it as a plain see-through colour would; in
// between it glows and still reads against a bright sky.
//
// Plain CG and the built-in library only: no Shader Graph, so that it builds for PS5 (see OctoAlphaBlend.shader).
Shader "Octo/Robot Electric Trail"
{
    Properties
    {
        _Brightness("Glow Brightness (over 1 blooms)", Range(0, 8)) = 1.6
        _CoreBrightness("Bolt Brightness (over 1 blooms)", Range(0, 8)) = 1.5
        _Glow("Glow Strength", Range(0, 2)) = 0.8
        _GlowFalloff("Glow Falloff", Range(0.5, 8)) = 1.4
        _Bolts("Bolts", Range(0, 4)) = 3
        _BoltWidth("Bolt Width", Range(0.01, 0.5)) = 0.07
        _BoltSpread("Bolt Spread", Range(0, 1)) = 0.75
        _Kinks("Kinks (per second of swing)", Range(1, 400)) = 90
        _Flicker("New Shape (times a second)", Range(1, 60)) = 24
        _Breakup("Tail Breakup", Range(0, 2)) = 1
        _Additive("Additive", Range(0, 1)) = 0.6
        _EdgeOnFrom("Face Camera From (0 face on, 1 edge on)", Range(0, 1)) = 0.25
        _HeadOnFade("Fade Head On (path towards the camera)", Range(0.01, 1)) = 0.35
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
            half _Glow;
            half _GlowFalloff;
            half _Bolts;
            half _BoltWidth;
            half _BoltSpread;
            float _Kinks;
            float _Flicker;
            half _Breakup;
            half _Additive;
            half _EdgeOnFrom;
            half _HeadOnFade;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 ageSide : TEXCOORD0;
                float4 halfWidth : TEXCOORD1;
                float4 along : TEXCOORD2;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 ageSide : TEXCOORD0;    // x age, y side, z laid down at, w how much the path runs across the view, 0 to 1
                fixed4 color : COLOR;
                UNITY_FOG_COORDS(1)
            };

            // Each vertex out to its side of the band's middle: across the swing (along the handle) while the band is seen
            // face on, turned to face the camera as it comes edge on (Face Camera From), so it never thins to a line.
            v2f vert(appdata v)
            {
                v2f o;
                float3 middle = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz;
                float width = length(v.halfWidth.xyz);
                float3 across = width > 1e-5 ? v.halfWidth.xyz / width : float3(0, 1, 0);
                float3 along = v.along.xyz;
                float3 toCamera = normalize(_WorldSpaceCameraPos - middle);

                float3 bandNormal = cross(along, across);
                float normalLength = length(bandNormal);
                float edgeOn = normalLength > 1e-4 ? 1 - abs(dot(bandNormal / normalLength, toCamera)) : 0;

                float3 facing = cross(along, toCamera);
                float facingLength = length(facing);
                facing = facingLength > 1e-4 ? facing / facingLength : across;
                facing *= dot(facing, bandNormal) < 0 ? -1 : 1;

                float3 side = normalize(lerp(across, facing, smoothstep(_EdgeOnFrom, 1, edgeOn)));
                float3 world = middle + side * (width * v.ageSide.y);

                o.pos = UnityWorldToClipPos(world);
                o.ageSide = float4(v.ageSide.xyz, facingLength);
                o.color = v.color;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            // 0 to 1, one value for each cell.
            float Hash(float2 cell)
            {
                cell = frac(cell * float2(0.1031, 0.1137) + 0.371);
                cell += dot(cell, cell.yx + 33.33);
                return frac((cell.x + cell.y) * cell.x);
            }

            // -1 to 1: straight runs between random heights at whole numbers, so sharp kinks, as a bolt's.
            float Kinked(float x, float seed)
            {
                float cell = floor(x);
                return lerp(Hash(float2(cell, seed)), Hash(float2(cell + 1, seed)), x - cell) * 2 - 1;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float age = saturate(i.ageSide.x);
                float side = clamp(i.ageSide.y, -1, 1);

                // A new shape for every bolt many times a second (on game time: still through a hit stop).
                float shapeStep = fmod(floor(_Time.y * _Flicker), 1024.0);

                float bolts = 0;
                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    float seed = k * 7.31 + shapeStep * 1.37;
                    float x = i.ageSide.z * _Kinks + k * 13.7;

                    // Wandering from side to side, kinked at two sizes.
                    float wander = Kinked(x, seed) * 0.65 + Kinked(x * 2.7 + 5.1, seed + 3.3) * 0.35;
                    float offBolt = abs(side - wander * _BoltSpread);
                    float onBolt = saturate(1 - offBolt / (_BoltWidth * (1 - 0.5 * age)));

                    // In pieces that go out one by one as it ages, each as bright as its own.
                    float piece = Hash(float2(floor(x * 0.25), seed + 11.1));
                    float lit = step(age * _Breakup, piece) * (0.6 + 0.4 * Hash(float2(k, seed + 5.7)));
                    bolts += onBolt * onBolt * lit * (k < _Bolts ? 1 : 0);
                }

                bolts = saturate(bolts);
                float glow = pow(1 - abs(side), _GlowFalloff) * _Glow;

                // Fades where the path runs at the camera or away from it, rather than folding into a bright knot.
                float fade = i.color.a * smoothstep(0, _HeadOnFade, i.ageSide.w);
                float3 boltColour = lerp(i.color.rgb, float3(1, 1, 1), 0.6);
                float3 rgb = (i.color.rgb * glow * _Brightness + boltColour * bolts * _CoreBrightness) * fade;
                float alpha = saturate((glow + bolts) * fade);
                fixed4 col = fixed4(rgb, alpha * (1 - _Additive));
                UNITY_APPLY_FOG_COLOR(i.fogCoord, col, fixed4(0, 0, 0, 0));
                return col;
            }
            ENDCG
        }
    }
}
