// Harbor Isle pieces and tiles. Unity's Standard family writes NaN pixels on some faces of these models in this
// project (black piers, road ends, cottage walls), while the legacy Blinn-Phong path stays clean, so the board uses this.
Shader "Avalon/IsleLit" {
    Properties {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.25
        _SpecColor ("Specular colour", Color) = (0.5,0.5,0.5,1)
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.5
        _EmissionColor ("Emission", Color) = (0,0,0,1)
        _EmissionMap ("Emission map", 2D) = "white" {}
    }
    SubShader {
        Tags { "RenderType"="Opaque" }
        LOD 300
        CGPROGRAM
        #pragma surface surf BlinnPhong fullforwardshadows addshadow
        #pragma multi_compile_local __ _ALPHATEST_ON
        #pragma target 3.0
        sampler2D _MainTex; sampler2D _EmissionMap;
        fixed4 _Color; half _Glossiness; half _Cutoff; half4 _EmissionColor;
        struct Input { float2 uv_MainTex; };
        void surf (Input IN, inout SurfaceOutput o) {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            #ifdef _ALPHATEST_ON
            clip(c.a - _Cutoff);
            #endif
            o.Albedo = c.rgb;
            o.Specular = lerp(0.06, 0.6, _Glossiness);
            o.Gloss = _Glossiness * 0.7;
            o.Emission = _EmissionColor.rgb * tex2D(_EmissionMap, IN.uv_MainTex).rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
}
