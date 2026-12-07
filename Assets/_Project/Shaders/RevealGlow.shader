// Verici açıkken rakibin duvar arkasından görünen silueti (ışıksız, derinliğe bakmaz).
// Aynı shader üç malzemeyle çizilir: dolgu (genişlik 0), kenar, dış hale (sıra malzemenin render queue'sundan).
// Stencil sayesinde her piksel bir kez boyanır: gövde kendi üstüne binip parlamaz, kenar dolgunun içine girmez.
Shader "GrandBazaar/RevealGlow"
{
    Properties
    {
        [HDR] _BaseColor ("Renk (alfa = yoğunluk)", Color) = (1, 0.2, 0.12, 0.5)
        _Width ("Kenar genişliği (1080p piksel)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+900" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest Always
            ZWrite Off
            Cull Off
            Stencil { Ref 64 ReadMask 64 WriteMask 64 Comp NotEqual Pass Replace }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Width;
            CBUFFER_END
            float _RevealFade;   // RevealGlow.cs: 0..1

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };

            float4 vert (Attributes i) : SV_POSITION
            {
                float4 cs = TransformObjectToHClip(i.positionOS.xyz);
                float2 n = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(i.normalOS)).xy * _ScreenParams.xy;
                n /= max(length(n), 1e-4);
                cs.xy += n * _Width * (_ScreenParams.y / 1080.0) * 2.0 / _ScreenParams.xy * cs.w;
                return cs;
            }

            half4 frag () : SV_Target
            {
                return half4(_BaseColor.rgb, _BaseColor.a * _RevealFade);
            }
            ENDHLSL
        }
    }
}
