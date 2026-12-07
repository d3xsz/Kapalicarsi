// Sahte iç mekân (interior mapping): düz vitrin yüzeyinin arkasında gerçek perspektifli bir oda gösterir.
// Vitrin başına tek oda: u vitrinin tamamı boyunca 0..1; cam alanı _GlassRect ile verilir.
// Oda dokusu, oda içine bakan bir kameradan çekilmiş tek perspektif görüntüdür (WorldBuilder.Interiors):
//   kamera ön düzlemin _Room.w (D) metre önünde, görüş alanı ön açıklığı tam dolduracak şekilde.
// Bakış ışını odanın kutusuyla (yarı genişlik hw, yarı yükseklik hh, derinlik L) kesiştirilir,
// kesişme noktası o kameraya izdüşürülerek dokudan okunur. Aynalı dükkânlarda UV ters verilir.
Shader "GrandBazaar/InteriorMapping"
{
    Properties
    {
        _RoomTex ("Oda görüntüsü", 2D) = "black" {}
        _GlassRect ("Cam alanı (u0, u1, v0, v1)", Vector) = (0.0664, 1, 0.2057, 0.8595)
        _Room ("Oda (yarı genişlik, yarı yükseklik, derinlik, kamera uzaklığı)", Vector) = (1.4004, 1.1442, 2.4, 2.2)
        _Brightness ("Parlaklık", Float) = 0.85
        _GlassTint ("Cam yansıma rengi", Color) = (0.55, 0.58, 0.62, 1)
        _Fresnel ("Yansıma (yan açılarda)", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_RoomTex); SAMPLER(sampler_RoomTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _RoomTex_ST;
                float4 _GlassRect;
                float4 _Room;
                float _Brightness;
                float4 _GlassTint;
                float _Fresnel;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 viewTS : TEXCOORD1; float fog : TEXCOORD2; };

            Varyings vert (Attributes i)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(wp);
                float3 n = normalize(TransformObjectToWorldNormal(i.normalOS));
                float3 t = normalize(TransformObjectToWorldDir(i.tangentOS.xyz));
                float3 b = cross(n, t) * i.tangentOS.w * GetOddNegativeScale();
                float3 v = GetWorldSpaceViewDir(wp);           // yüzeyden kameraya
                o.viewTS = float3(dot(v, t), dot(v, b), dot(v, n));
                o.uv = i.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                // u: vitrinin tamamı boyunca 0..1 (dükkân başına tek oda); aynalama UV yönüyle yapılır
                float2 g = float2((i.uv.x - _GlassRect.x) / (_GlassRect.y - _GlassRect.x),
                                  (i.uv.y - _GlassRect.z) / (_GlassRect.w - _GlassRect.z));
                g = saturate(g);
                float3 tv = normalize(i.viewTS);

                float hw = _Room.x, hh = _Room.y, L = _Room.z, D = _Room.w;
                float3 p0 = float3((g.x * 2.0 - 1.0) * hw, (g.y * 2.0 - 1.0) * hh, 0.0);
                float3 rd = -tv;                                 // odaya doğru
                rd.z = min(rd.z, -1e-4);
                float ex = rd.x >= 0 ? 1e-5 : -1e-5;
                float ey = rd.y >= 0 ? 1e-5 : -1e-5;
                float tx = ((rd.x >= 0 ? hw : -hw) - p0.x) / (rd.x + ex);
                float ty = ((rd.y >= 0 ? hh : -hh) - p0.y) / (rd.y + ey);
                float tz = (-L - p0.z) / rd.z;
                float t = min(tx, min(ty, tz));
                float3 p = p0 + rd * t;
                float s = D / (D - p.z);
                float2 uv = float2(0.5 + p.x * s / (2.0 * hw), 0.5 + p.y * s / (2.0 * hh));

                half3 col = SAMPLE_TEXTURE2D(_RoomTex, sampler_RoomTex, uv).rgb * _Brightness;
                float fres = pow(1.0 - saturate(tv.z), 3.0) * _Fresnel;
                col = lerp(col, _GlassTint.rgb, saturate(fres + 0.05));
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex dvert
            #pragma fragment dfrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _RoomTex_ST;
                float4 _GlassRect;
                float4 _Room;
                float _Brightness;
                float4 _GlassTint;
                float _Fresnel;
            CBUFFER_END
            float4 dvert (float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half dfrag () : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
