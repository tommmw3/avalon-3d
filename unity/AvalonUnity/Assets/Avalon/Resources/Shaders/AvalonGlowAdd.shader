// Additive vertex-colour glow for the night sky haze, horizon glow and street light pools outside the window.
Shader "Avalon/GlowAdd"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct a2v { float4 v : POSITION; float4 c : COLOR; };
            struct v2f { float4 p : SV_POSITION; float4 c : COLOR; };
            v2f vert(a2v i) { v2f o; o.p = UnityObjectToClipPos(i.v); o.c = i.c; return o; }
            half4 frag(v2f i) : SV_Target { return half4(i.c.rgb * i.c.a, 0); }
            ENDCG
        }
    }
}
