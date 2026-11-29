// A3: só oito pequenos retângulos; sem amostra da tela (não apaga mar/partículas transparentes).
Shader "Jogo/GotasLente"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+110" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Name "GotasLente"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _GotasLenteForca, _GotasLenteTempo, _GotasLenteQuantidade;
            half4 _HorizonteCor;
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 dados : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float indice : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                IN.positionOS.y -= _GotasLenteTempo * _GotasLenteTempo * 0.055 * IN.dados.y;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.indice = IN.dados.x;
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                clip(_GotasLenteQuantidade - IN.indice - 0.5);
                float2 p = IN.uv;
                p.x *= 1.0 + p.y * 0.22;
                float raio = length(p);
                float aa = max(fwidth(raio), 0.015);
                half cobertura = 1.0h - (half)smoothstep(0.90 - aa, 0.90 + aa, raio);
                clip(cobertura - 0.001h);
                half borda = (half)smoothstep(0.50, 0.85, raio);
                half brilho = (1.0h - (half)smoothstep(0.08, 0.30, length(p - float2(-0.26, 0.38))));
                half3 cor = lerp(half3(0.02h, 0.055h, 0.06h), _HorizonteCor.rgb, brilho);
                half alpha = (0.025h + borda * 0.13h + brilho * 0.30h) * cobertura * (half)_GotasLenteForca;
                return half4(cor, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
