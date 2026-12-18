// Stand-in for SH_Particles.shadergraph (NamuFX water particles: Water_OctopusMove, Water_PiranhaMove,
// Water_PiranhaBloodBubble 1, Water_Splash_A): the same maths, samplers and render state, written as plain CG.
//
// Shader Graph's Built-in target includes the SRP Core shader library, and on PS5 its Common.hlsl pulls in
// Packages/com.unity.render-pipelines.ps5/ShaderLibrary/API/PSSL.hlsl. Lokko has no such package, so the graph fails
// to compile for PS5 and draws pink there. This uses only the built-in CG library.
//
// Property names are the graph's, so the material keeps its values, including the render state its Built-in target
// hands to the material (_BUILTIN_*) and the texture of the graph's unconnected Sample Texture 2D slot, which Shader
// Graph exposes under the generated name below.
//
// Particle custom data, as the graph reads it: uv1.x brightness, uv1.y dissolve amount, uv1.z dissolve falloff,
// uv1.w soft-particle fade distance; uv2.xyz a second colour and uv2.w how much of it.
Shader "Octo/NamuFX Particles"
{
    Properties
    {
        [NoScaleOffset] _Main_Tex("Main Tex", 2D) = "white" {}
        [ToggleUI] _Use_Soft_Particle("Use Soft Particle?", Float) = 1
        _OutlineColor("OutlineColor", Color) = (0, 0, 0, 1)
        _OutlineThickness("OutlineThickness", Float) = 1
        [NoScaleOffset] _DIstortionNoiseTex("DIstortionNoiseTex", 2D) = "white" {}
        _DistortionScroll("DistortionScroll", Vector) = (0, 0, 0, 0)
        _DIstortion_Str("DIstortion Str", Float) = 1
        [NoScaleOffset] _SampleTexture2D_3de62fab7d954514881bd003b35d1c16_Texture_1_Texture2D("Distortion Mask", 2D) = "white" {}

        [HideInInspector] _BUILTIN_SrcBlend("Src Blend", Float) = 5
        [HideInInspector] _BUILTIN_DstBlend("Dst Blend", Float) = 10
        [HideInInspector] _BUILTIN_ZWrite("ZWrite", Float) = 0
        [HideInInspector] _BUILTIN_ZTest("ZTest", Float) = 4
        [HideInInspector] _BUILTIN_CullMode("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend [_BUILTIN_SrcBlend] [_BUILTIN_DstBlend]
        ZWrite [_BUILTIN_ZWrite]
        ZTest [_BUILTIN_ZTest]
        Cull [_BUILTIN_CullMode]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"

            Texture2D _Main_Tex;
            Texture2D _DIstortionNoiseTex;
            SamplerState sampler_DIstortionNoiseTex;
            Texture2D _SampleTexture2D_3de62fab7d954514881bd003b35d1c16_Texture_1_Texture2D;
            SamplerState sampler_SampleTexture2D_3de62fab7d954514881bd003b35d1c16_Texture_1_Texture2D;

            // The graph reads Main Tex through a Sampler State node set to linear filtering and clamp.
            SamplerState sampler_linear_clamp;

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            float _Use_Soft_Particle;
            float4 _OutlineColor;
            float _OutlineThickness;
            float4 _DistortionScroll;
            float _DIstortion_Str;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 uv2 : TEXCOORD2;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 uv2 : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv0 = v.uv0;
                o.uv1 = v.uv1;
                o.uv2 = v.uv2;
                o.screenPos = ComputeScreenPos(o.pos);
                return o;
            }

            // The graph's "Dissolve Function" sub-graph: amount remapped from 0..1 to -falloff..1, then a smoothstep
            // over the falloff width from there.
            float Dissolve(float input, float falloff, float amount)
            {
                float edge = -falloff + amount * (1 + falloff);
                return smoothstep(edge, edge + falloff, input);
            }

            float4 frag(v2f i) : SV_Target
            {
                // UV pushed about by scrolling noise, as much as the distortion mask's red allows.
                float2 noiseUV = i.uv0.xy + _Time.y * _DistortionScroll.xy;
                float noise = _DIstortionNoiseTex.Sample(sampler_DIstortionNoiseTex, noiseUV).r;
                float mask = _SampleTexture2D_3de62fab7d954514881bd003b35d1c16_Texture_1_Texture2D.Sample(
                    sampler_SampleTexture2D_3de62fab7d954514881bd003b35d1c16_Texture_1_Texture2D, i.uv0.xy).r;
                float offset = noise * (_DIstortion_Str * 0.1);
                float2 uv = i.uv0.xy + mask * float2(offset, offset);

                float4 tex = _Main_Tex.Sample(sampler_linear_clamp, uv);
                float thickness = _OutlineThickness * 0.1;

                float inner = Dissolve(tex.g - thickness, i.uv1.z, i.uv1.y);
                float outer = Dissolve(tex.g, i.uv1.z, saturate(i.uv1.y));

                float3 color = lerp(i.color.rgb * tex.r, i.uv2.xyz, tex.b * i.uv2.w);
                float3 baseColor = _OutlineColor.rgb * (tex.a - step(thickness, tex.g))
                                 + (i.uv1.x * color * inner + _OutlineColor.rgb * (outer - inner));

                // Soft particles: fade out where the particle nears the scene behind it.
                float soft = 1;
                if (_Use_Soft_Particle != 0)
                {
                    float sceneDepth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.screenPos.xy / i.screenPos.w));
                    soft = saturate((sceneDepth - i.screenPos.w) / i.uv1.w);
                }

                float alpha = saturate(outer * tex.a * soft * i.color.a);
                return float4(baseColor, alpha);
            }
            ENDCG
        }
    }
}
