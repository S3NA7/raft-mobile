// Fantasma da construção (P3-06): a peça translúcida com contorno brilhante (fresnel) e um pulso
// suave, verde quando pode construir e vermelha quando não pode. Leve: sem textura, sem luz.
Shader "Jogo/Fantasma"
{
    Properties
    {
        _Cor ("Cor", Color) = (0.35, 1, 0.5, 1)
        _Transparencia ("Transparência do miolo", Range(0, 1)) = 0.22
        _Contorno ("Força do contorno", Range(0, 3)) = 1.4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Fantasma"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Cor;
                half _Transparencia;
                half _Contorno;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half borda = 1.0h - saturate((half)abs(dot(n, v)));
                borda = borda * borda;
                half pulso = 0.85h + 0.15h * (half)sin(_Time.y * 4.0);
                half alfa = saturate(_Transparencia + borda * _Contorno * 0.6h) * pulso;
                half3 cor = _Cor.rgb * (1.0h + borda * _Contorno);
                return half4(cor, alfa);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
