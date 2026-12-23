// Harbor Isle sea. Planar reflection + scrolling normal map after Unity's Standard Assets FX/Water
// (github.com/Unity-Technologies/UniversalRenderingExamples), rebuilt as a lit surface shader with
// small vertex swells, depth tint and shoreline foam.
Shader "Avalon/IsleWater" {
Properties {
    _ShallowColor ("Shallow colour", Color) = (0.16, 0.56, 0.60, 1)
    _DeepColor ("Deep colour", Color) = (0.05, 0.25, 0.36, 1)
    _FoamColor ("Foam colour", Color) = (0.92, 0.96, 0.95, 1)
    [NoScaleOffset] _BumpMap ("Ripples (normal map)", 2D) = "bump" {}
    [NoScaleOffset] _FoamMask ("Shore distance (R)", 2D) = "black" {}
    [HideInInspector] _ReflectionTex ("Reflection", 2D) = "black" {}
    _RippleScale ("Ripple tiling per board unit", Float) = 30
    _ReflDistort ("Reflection distort", Range(0, 0.1)) = 0.035
    _Reflect ("Reflection strength", Range(0, 1)) = 0.75
    _Amp ("Swell height", Float) = 0.0009
    _WaveK ("Swell wave number", Float) = 80
    _Shininess ("Glint sharpness", Range(0.03, 1)) = 0.85
    _SpecColor ("Glint colour", Color) = (1, 0.97, 0.9, 1)
}
SubShader {
    Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
    CGPROGRAM
    #pragma surface surf BlinnPhong vertex:vert fullforwardshadows addshadow
    #pragma target 3.0

    sampler2D _BumpMap, _FoamMask, _ReflectionTex;
    fixed4 _ShallowColor, _DeepColor, _FoamColor;
    float _RippleScale, _ReflDistort, _Reflect, _Amp, _WaveK, _Shininess;

    struct Input {
        float2 uv_FoamMask;
        float4 screenPos;
        float3 worldPos;
        float3 viewDir;
        float2 lp;
    };

    float Swell(float2 p, float t, out float2 grad)
    {
        float k = _WaveK;
        float2 d1 = float2(0.80, 0.60), d2 = float2(-0.45, 0.89), d3 = float2(0.97, -0.26);
        float a1 = k * dot(d1, p) - t * 1.5, a2 = k * 1.7 * dot(d2, p) - t * 2.1, a3 = k * 2.9 * dot(d3, p) - t * 2.9;
        grad = 0.5 * cos(a1) * k * d1 + 0.3 * cos(a2) * k * 1.7 * d2 + 0.2 * cos(a3) * k * 2.9 * d3;
        return 0.5 * sin(a1) + 0.3 * sin(a2) + 0.2 * sin(a3);
    }

    void vert(inout appdata_full v, out Input o)
    {
        UNITY_INITIALIZE_OUTPUT(Input, o);
        float2 g; float h = Swell(v.vertex.xz, _Time.y, g);
        v.vertex.y += _Amp + _Amp * h;
        v.normal = normalize(float3(-g.x * _Amp, 1, -g.y * _Amp));
        v.tangent = float4(1, 0, 0, -1);
        o.lp = v.vertex.xz;
    }

    void surf(Input IN, inout SurfaceOutput o)
    {
        float t = _Time.y;
        float2 p = IN.lp * _RippleScale;
        float3 n1 = UnpackNormal(tex2D(_BumpMap, p + float2(t * 0.045, t * 0.027)));
        float3 n2 = UnpackNormal(tex2D(_BumpMap, p * 1.37 + float2(-t * 0.036, t * 0.048)));
        float2 bump = (n1.xy + n2.xy) * 0.5;
        o.Normal = normalize(float3(bump * 0.30, 1));

        float shore = tex2D(_FoamMask, IN.uv_FoamMask).r;          // 1 at the coast, 0 out at sea
        float ndv = saturate(dot(normalize(IN.viewDir), o.Normal));
        float fres = lerp(0.30, 1.0, pow(1 - ndv, 3)) * _Reflect;

        float4 sp = IN.screenPos; sp.xy += bump * _ReflDistort * sp.w;
        float3 refl = tex2Dproj(_ReflectionTex, UNITY_PROJ_COORD(sp)).rgb;

        float3 water = lerp(_DeepColor.rgb, _ShallowColor.rgb, smoothstep(0.0, 0.85, shore));

        // foam: a ragged band hugging the coast plus thin lines rolling in towards it
        float rag = (n1.x + n2.y) * 0.22;
        float band = smoothstep(0.70, 0.92, shore + rag);
        float roll = frac(shore * 3.2 - t * 0.22);
        float lines = smoothstep(0.88, 0.97, roll) * smoothstep(0.25, 0.6, shore + rag) * 0.65;
        float foam = saturate(band + lines);

        o.Albedo = lerp(water * (1 - fres * 0.85), _FoamColor.rgb, foam);
        o.Emission = refl * fres * (1 - foam);
        o.Specular = _Shininess;
        o.Gloss = 0.55 * (1 - foam);
        o.Alpha = 1;
    }
    ENDCG
}
FallBack "Legacy Shaders/VertexLit"
}
