// The Standard features the Octopus lab's materials use - colour and albedo texture, metallic, smoothness, emission, and
// the Opaque/Fade/Transparent modes set by the Standard material inspector - lit with StandardLinear so the lab looks
// the way it did in its Linear-space source project (see OctoLinearLighting.cginc). Property names match Standard's,
// so a material keeps its values, keywords and blend settings when switched to this shader.
Shader "Octo/Standard (Linear)"
{
    Properties
    {
        _Color("Color", Color) = (1,1,1,1)
        _MainTex("Albedo", 2D) = "white" {}
        _Glossiness("Smoothness", Range(0.0, 1.0)) = 0.5
        [Gamma] _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        [HDR] _EmissionColor("Emission Color", Color) = (0,0,0)

        // Written by the Standard inspector for the rendering mode; kept so switched materials render the same way.
        [HideInInspector] _Mode("__mode", Float) = 0.0
        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "PerformanceChecks" = "False" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite [_ZWrite]

        CGPROGRAM
        #pragma surface surf StandardLinear fullforwardshadows keepalpha
        #pragma shader_feature_local _EMISSION
        #pragma shader_feature_local _ _ALPHABLEND_ON _ALPHAPREMULTIPLY_ON
        #pragma target 3.0
        #include "OctoLinearLighting.cginc"

        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness;
        half _Metallic;
        half4 _EmissionColor;

        struct Input
        {
            float2 uv_MainTex;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = c.a;
#ifdef _EMISSION
            o.Emission = _EmissionColor.rgb;
#endif
        }
        ENDCG
    }

    // Shadow casting (including the dithered shadows of Fade/Transparent materials) comes from Standard itself.
    FallBack "Standard"
}
