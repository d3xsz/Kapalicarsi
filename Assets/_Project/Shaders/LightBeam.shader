// Tavan penceresinden inen ışık huzmesi (eklemeli, ışıksız).
// Huzme birbirini kesen dikey düzlemlerden oluşur; düzlemlerin üst üste binip uzaktan parlak bir leke
// oluşturmaması için:
// - düzleme yandan bakıldıkça söner (|N·V| ile),
// - kameradan uzaklaştıkça söner (_FadeStart.._FadeEnd metre),
// - kameraya çok yakınken de söner (içinden geçerken ekranı beyazlatmasın).
Shader "GrandBazaar/LightBeam"
{
    Properties
    {
        _BaseMap ("Huzme dokusu", 2D) = "white" {}
        _BaseColor ("Renk (alfa = yoğunluk)", Color) = (1, 0.93, 0.78, 0.12)
        _FadeStart ("Uzakta sönme başlangıcı (m)", Float) = 10
        _FadeEnd ("Uzakta tamamen sönük (m)", Float) = 26
        _NearFade ("Yakında sönme (m)", Float) = 2.5
        _EdgePower ("Yandan bakınca sönme sertliği", Float) = 1.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _FadeStart, _FadeEnd, _NearFade, _EdgePower;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 posWS : TEXCOORD2; };

            Varyings vert (Attributes i)
            {
                Varyings o;
                o.posWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 toCam = _WorldSpaceCameraPos - i.posWS;
                float dist = length(toCam);
                float3 v = toCam / max(dist, 1e-4);
                float facing = pow(saturate(abs(dot(normalize(i.normalWS), v))), _EdgePower);
                float far = 1 - saturate((dist - _FadeStart) / max(_FadeEnd - _FadeStart, 0.01));
                float nearF = saturate(dist / max(_NearFade, 0.01));
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                float a = tex.a * _BaseColor.a * facing * far * nearF;
                return half4(tex.rgb * _BaseColor.rgb, a);
            }
            ENDHLSL
        }
    }
}
