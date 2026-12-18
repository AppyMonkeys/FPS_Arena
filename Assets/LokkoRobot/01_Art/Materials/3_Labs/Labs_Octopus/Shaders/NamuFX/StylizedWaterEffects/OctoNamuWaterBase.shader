// Stand-in for SH_Water_Base.shadergraph (NamuFX water sheets: M_Water_02, the water ring of Water_Splash_A): the same
// maths, samplers and render state, written as plain CG.
//
// Shader Graph's Built-in target includes the SRP Core shader library, and on PS5 its Common.hlsl pulls in
// Packages/com.unity.render-pipelines.ps5/ShaderLibrary/API/PSSL.hlsl. Lokko has no such package, so the graph fails
// to compile for PS5 and draws pink there. This uses only the built-in CG library.
//
// Property names are the graph's, so the material keeps its values, including the render state its Built-in target
// hands to the material (_BUILTIN_*).
//
// Particle custom data, as the graph reads it: uv1.x dissolve amount, uv1.y dissolve falloff, uv1.zw a UV offset for
// the main and mask textures; uv2.xyz a second colour and uv2.w how much of it.
Shader "Octo/NamuFX Water Base"
{
    Properties
    {
        [NoScaleOffset] _MainTex("MainTex", 2D) = "white" {}
        [NoScaleOffset] _DistortionTex("DistortionTex", 2D) = "white" {}
        [NoScaleOffset] _MaskTex("MaskTex", 2D) = "white" {}
        _MainTiling("MainTiling", Vector) = (1, 1, 0, 0)
        _DistortionStr("DistortionStr", Float) = 0.05
        _MaskTexScroll("MaskTexScroll", Vector) = (0, 0, 0, 0)
        _DIstortionScroll("DIstortionScroll", Vector) = (0, 0, 0, 0)
        _MaskTiling("MaskTiling", Vector) = (1, 1, 0, 0)
        _MainTexScroll("MainTexScroll", Vector) = (0, 0, 0, 0)
        _Intensity("Intensity", Float) = 1
        _MaskTexRotation("MaskTexRotation", Float) = 0
        _MainTexRotation("MainTexRotation", Float) = 0
        [ToggleUI] _ClampTextureY("ClampTextureY?", Float) = 1
        [ToggleUI] _ClampTextureX("ClampTextureX?", Float) = 1
        [ToggleUI] _UseSoftParticle("UseSoftParticle?", Float) = 0
        _SoftParticleFactor("SoftParticleFactor", Float) = 0
        _GradientMask_UV("GradientMask_UV", Vector) = (0, 0, 0, 0)

        [HideInInspector] _BUILTIN_SrcBlend("Src Blend", Float) = 5
        [HideInInspector] _BUILTIN_DstBlend("Dst Blend", Float) = 10
        [HideInInspector] _BUILTIN_ZWrite("ZWrite", Float) = 0
        [HideInInspector] _BUILTIN_ZTest("ZTest", Float) = 4
        [HideInInspector] _BUILTIN_CullMode("Cull", Float) = 0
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

            Texture2D _MainTex;
            Texture2D _MaskTex;
            Texture2D _DistortionTex;
            SamplerState sampler_DistortionTex;

            // The graph reads MainTex and MaskTex through a Sampler State node set to linear filtering and repeat.
            SamplerState sampler_linear_repeat;

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            float4 _MainTiling;
            float _DistortionStr;
            float4 _MaskTexScroll;
            float4 _DIstortionScroll;
            float4 _MaskTiling;
            float4 _MainTexScroll;
            float _Intensity;
            float _MaskTexRotation;
            float _MainTexRotation;
            float _ClampTextureY;
            float _ClampTextureX;
            float _UseSoftParticle;
            float _SoftParticleFactor;
            float4 _GradientMask_UV;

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

            // The graph's Rotate node, in degrees, about the middle of the texture.
            float2 RotateDegrees(float2 uv, float degrees)
            {
                float s, c;
                sincos(radians(degrees), s, c);
                uv -= 0.5;
                return float2(uv.x * c + uv.y * s, uv.y * c - uv.x * s) + 0.5;
            }

            // The graph's "Dissolve Function" sub-graph: amount remapped from 0..1 to -falloff..1, then a smoothstep
            // over the falloff width from there.
            float Dissolve(float input, float falloff, float amount)
            {
                float edge = -falloff + amount * (1 + falloff);
                return smoothstep(edge, edge + falloff, input);
            }

            // One axis of the gradient mask: 0 at the quad's edge, rising towards the middle, sharper with a larger
            // amount.
            float EdgeFade(float uv, float amount)
            {
                float fromEdge = 1 - abs(uv - 0.5);
                return pow((fromEdge - 0.5) / 0.3, amount + 1);
            }

            float4 frag(v2f i) : SV_Target
            {
                // Scrolling noise that pushes the main and mask UVs about.
                float2 noiseUV = RotateDegrees(i.uv0.xy + _Time.y * _DIstortionScroll.xy, _MainTexRotation);
                float distortion = _DistortionStr * _DistortionTex.Sample(sampler_DistortionTex, noiseUV).r;

                float2 mainUV = RotateDegrees(
                    distortion + i.uv0.xy * _MainTiling.xy + i.uv1.zw + _Time.y * _MainTexScroll.xy, _MainTexRotation);
                float2 maskUV = RotateDegrees(
                    distortion + i.uv0.xy * _MaskTiling.xy + i.uv1.zw + _Time.y * _MaskTexScroll.xy, _MaskTexRotation);

                float4 main = _MainTex.Sample(sampler_linear_repeat, mainUV);
                float4 mask = _MaskTex.Sample(sampler_linear_repeat, maskUV);

                // Clamping cuts everything outside the mask's 0..1 square instead of letting the textures repeat.
                float inside = 1;
                if (_ClampTextureX != 0)
                    inside *= saturate(ceil(1 - maskUV.x) * ceil(maskUV.x));
                if (_ClampTextureY != 0)
                    inside *= saturate(ceil(1 - maskUV.y) * ceil(maskUV.y));

                float coverage = main.a * mask.a * inside;
                float4 tex = main * coverage * (coverage * mask.r);

                float3 color = lerp(_Intensity * (i.color.rgb * tex.r), tex.b * i.uv2.xyz, tex.b * i.uv2.w);

                float alpha = i.color.a * tex.a * Dissolve(tex.g, i.uv1.y, i.uv1.x);

                // Fade towards the quad's edges, per axis, when a gradient mask is set.
                if (_GradientMask_UV.x + _GradientMask_UV.y != 0)
                {
                    float2 amount = abs(_GradientMask_UV.xy);
                    float2 weight = normalize(amount);
                    alpha *= saturate(weight.x * EdgeFade(i.uv0.x, amount.x) + weight.y * EdgeFade(i.uv0.y, amount.y));
                }

                // Soft particles: fade out where the particle nears the scene behind it.
                if (_UseSoftParticle != 0)
                {
                    float sceneDepth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.screenPos.xy / i.screenPos.w));
                    alpha *= saturate((sceneDepth - i.screenPos.w) / _SoftParticleFactor);
                }

                return float4(color, saturate(alpha));
            }
            ENDCG
        }
    }
}
