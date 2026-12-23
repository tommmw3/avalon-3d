// Held map: old paper with torn edges (alpha cut), lit matte (Lambert), with a little self-light so the ink stays readable
// in the dim hall, both sides drawn.
Shader "Avalon/MapPaper"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Map", 2D) = "white" {}
        _Cutoff ("Cutoff", Range(0,1)) = 0.5
        _Glow ("Self light", Range(0,1)) = 0.35
        _Glossiness ("Smoothness", Range(0,1)) = 0.12
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        LOD 200
        Cull Off
        CGPROGRAM
        #pragma surface surf Lambert alphatest:_Cutoff addshadow
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Color; half _Glossiness, _Glow;
        struct Input { float2 uv_MainTex; fixed facing : VFACE; };
        void surf (Input IN, inout SurfaceOutput o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            fixed3 a = c.rgb;   // the printed map on both faces (the facing sign is not reliable here, and the back is rarely seen)
            o.Albedo = a; o.Emission = a * _Glow;
            o.Normal = float3(0, 0, IN.facing > 0 ? 1 : -1);
            o.Alpha = c.a;   // matte paper: no sheen, so it never washes out to grey at a glancing angle
        }
        ENDCG
    }
    FallBack "Legacy Shaders/Transparent/Cutout/Diffuse"
}
