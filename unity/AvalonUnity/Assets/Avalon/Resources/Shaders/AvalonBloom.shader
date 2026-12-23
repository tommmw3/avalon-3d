// Dual-filter bloom (after Marius Bjorge's "Bandwidth-efficient rendering", SIGGRAPH 2015) with a soft-knee threshold,
// as in Unity's PostProcessing v2 bloom, plus a vignette and a gentle filmic grade in the combine pass.
Shader "Hidden/AvalonBloom"
{
    Properties { _MainTex ("", 2D) = "black" {} _Bloom ("", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _Bloom; float4 _MainTex_TexelSize;
    float4 _Threshold;   // x threshold, y knee, z intensity, w vignette
    float4 _Tint;
    half3 Box(float2 uv, float d) {
        float4 o = _MainTex_TexelSize.xyxy * float2(-d, d).xxyy;
        return (tex2D(_MainTex, uv + o.xy).rgb + tex2D(_MainTex, uv + o.zy).rgb + tex2D(_MainTex, uv + o.xw).rgb + tex2D(_MainTex, uv + o.zw).rgb) * 0.25;
    }
    half3 Prefilter(half3 c) {
        half br = max(c.r, max(c.g, c.b));
        half soft = clamp(br - _Threshold.x + _Threshold.y, 0, 2 * _Threshold.y);
        soft = soft * soft / (4 * _Threshold.y + 1e-4);
        return c * max(soft, br - _Threshold.x) / max(br, 1e-4);
    }
    half4 FragPre(v2f_img i) : SV_Target { half3 b = Box(i.uv, 1); b = any(isnan(b)) ? 0 : min(b, 3); return half4(Prefilter(b), 1); }
    half4 FragDown(v2f_img i) : SV_Target { return half4(Box(i.uv, 1), 1); }
    half4 FragUp(v2f_img i) : SV_Target { return half4(Box(i.uv, 0.5), 1); }
    half4 FragCombine(v2f_img i) : SV_Target {
        half3 c = tex2D(_MainTex, i.uv).rgb + tex2D(_Bloom, i.uv).rgb * _Threshold.z * _Tint.rgb;
        float2 v = i.uv - 0.5; c *= 1 - _Threshold.w * dot(v, v) * 1.6;
        c = lerp(c, c * c * (3 - 2 * saturate(c)), 0.12);   // a touch of contrast
        return half4(c, 1);
    }
    ENDCG
    SubShader {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragPre
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragDown
            ENDCG }
        Pass { Blend One One
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragUp
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragCombine
            ENDCG }
    }
}
