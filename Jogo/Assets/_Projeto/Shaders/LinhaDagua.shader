// M1-12: Linha d'água na tela ao nadar (quad no plano próximo da câmera, Queue Transparent+100).
// Compara cada pixel do plano próximo com a altura exata da onda (OndasComum.hlsl):
//  - acima da onda: 100% transparente (ar, céu, superfície do mar);
//  - na linha d'água: menisco ondulante (borda refratada escura + fio luminoso);
//  - abaixo da onda: tinta submersa azul-petróleo suave + manchas leves de luz da superfície + vinheta.
// Funciona nos perfis Alto, Médio e Baixo (não depende do Volume de pós-processamento nem de textura de profundidade).
Shader "Jogo/LinhaDagua"
{
    Properties
    {
        _ForcaMenisco ("Força do menisco", Range(0, 1.5)) = 1.0
        _ForcaTinta ("Força da tinta submersa", Range(0, 1)) = 0.22
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+100" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "LinhaDagua"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "OndasComum.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _ForcaMenisco;
                half _ForcaTinta;
            CBUFFER_END

            // Globais do CicloDia e do EmbaixoDagua.
            half4  _AguaRasa;
            half4  _AguaFunda;
            half4  _HorizonteCor;
            float4 _SolDirecao;
            float  _CameraProfundidadeAgua;
            float  _LinhaDaguaAlturaNear;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv         : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float altNear = max(_LinhaDaguaAlturaNear, 0.04);
                float2 posAbs = IN.positionWS.xz + _OrigemMundo.xz;

                // Micro-ondulação suave para dar vida à linha na tela, coincidindo com Jogo/FundoSubmerso.
                float microOnda = (sin(posAbs.x * 7.5 + _OndaTempo * 2.1) * 0.6
                                 + sin(posAbs.y * 9.2 - _OndaTempo * 1.7) * 0.4) * (altNear * 0.010);

                float alturaOnda = AlturaOndaEm(IN.positionWS.xz) + microOnda;
                float abaixo = alturaOnda - IN.positionWS.y;

                // Largura do menisco proporcional à altura do plano próximo (~2,4% da tela).
                float larguraMenisco = altNear * 0.024;
                if (abaixo < -larguraMenisco * 1.35)
                    discard;

                half3 corSub = CorDispersaoSubmersa(_AguaFunda.rgb, _AguaRasa.rgb);
                half3 corPetroleo = CorAguaPetroleo(_AguaFunda.rgb, _AguaRasa.rgb);
                half dia = smoothstep(-0.08h, 0.25h, (half)_SolDirecao.y);

                // 1. Menisco na interface ar/água: faixa escura de espessura + fio claro de luz refratada.
                float distLinha = abs(abaixo);
                half corpoMenisco = (1.0h - (half)smoothstep(larguraMenisco * 0.15, larguraMenisco * 1.15, distLinha)) * _ForcaMenisco;
                // Fio fino luminoso logo abaixo da crista do menisco (brilho da tensão superficial).
                half fioClaro = (1.0h - (half)smoothstep(0.0, larguraMenisco * 0.42, abs(abaixo - larguraMenisco * 0.18))) * _ForcaMenisco;

                // Variação orgânica ao longo da linha (reflexos quebrados nas marolinhas).
                half brilhoMarola = 0.65h + 0.35h * (half)sin(posAbs.x * 18.0 + posAbs.y * 14.0 - _OndaTempo * 3.4);
                half3 corEscuraMenisco = corPetroleo * 0.42h;
                half3 corClaraMenisco = lerp(corSub * 1.65h, max(_HorizonteCor.rgb, half3(0.45h, 0.78h, 0.82h)), 0.55h)
                                      * lerp(0.35h, 1.0h, dia) * brilhoMarola;
                half3 corMenisco = lerp(corEscuraMenisco, corClaraMenisco, saturate(fioClaro * 0.92h));
                half alphaMenisco = saturate(corpoMenisco * 0.76h + fioClaro * 0.35h);

                // 2. Metade submersa da tela: tinta suave + vinheta discreta nas bordas + manchas leves perto da linha.
                half dentroAgua = (half)smoothstep(-larguraMenisco * 0.15, larguraMenisco * 0.55, abaixo);

                // Quando totalmente mergulhado, reduz a tinta central para manter nitidez nos objetos/raios de sol.
                half mergulhoTotal = (half)smoothstep(0.08, 0.55, _CameraProfundidadeAgua);
                float2 centrado = (IN.uv - 0.5) * 2.0;
                half vinheta = smoothstep(0.35h, 1.35h, (half)length(centrado));

                // Manchas suaves de luz da superfície logo abaixo da linha d'água (referência quadro-03).
                half faixaLuz = (1.0h - (half)smoothstep(larguraMenisco, altNear * 0.24, max(abaixo, 0.0)))
                              * dentroAgua * (1.0h - mergulhoTotal) * dia;
                float padraoLuz = sin(posAbs.x * 11.0 + _OndaTempo * 1.9) * cos(posAbs.y * 13.0 - _OndaTempo * 1.4);
                half manchasLuz = smoothstep(0.15h, 0.85h, (half)(padraoLuz * 0.5 + 0.5)) * faixaLuz * 0.24h;

                half3 corLente = lerp(corSub, corPetroleo * 0.55h, vinheta * 0.75h);
                corLente += corClaraMenisco * manchasLuz;

                half alphaLenteBase = lerp(_ForcaTinta, _ForcaTinta * 0.32h, mergulhoTotal);
                half alphaLente = saturate(alphaLenteBase + vinheta * lerp(0.12h, 0.18h, mergulhoTotal)) * dentroAgua;

                // Combina lente submersa + menisco na divisa.
                half alphaFinal = saturate(max(alphaLente, alphaMenisco));
                half pesoMenisco = alphaMenisco / max(alphaFinal, 0.001h);
                half3 corFinal = lerp(corLente, corMenisco, saturate(pesoMenisco));

                return half4(corFinal, alphaFinal);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
