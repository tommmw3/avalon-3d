// Card face: the painted art (_MainTex) with a per-language text layer (_TextTex, alpha) laid on top, lit like Standard.
Shader "Avalon/CardFace"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Art", 2D) = "white" {}
        _TextTex ("Text", 2D) = "black" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.42
        _Metallic ("Metallic", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex, _TextTex;
        fixed4 _Color; half _Glossiness, _Metallic;
        struct Input { float2 uv_MainTex; };
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            fixed4 t = tex2D(_TextTex, IN.uv_MainTex);
            o.Albedo = lerp(c.rgb, t.rgb, t.a);
            o.Metallic = _Metallic; o.Smoothness = _Glossiness; o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
