// M1-12: Fundo submerso no plano distante (Queue Geometry+490, ZTest LEqual, ZWrite On).
// Desenhado no fim dos opacos, ANTES do Skybox e ANTES do CopyColorPass (_CameraOpaqueTexture):
//  - onde há qualquer objeto opaco (jangada, flutuadores, peixes, tubarão, ilhas): rejeitado pelo Z-buffer;
//  - acima do horizonte e acima da linha d'água: descartado (o Skybox desenha céu, nuvens, sol e lua intactos);
//  - abaixo do horizonte (mar aberto vazio) ou abaixo da linha d'água na tela: preenche o azul-petróleo profundo,
//    impedindo que o Skybox claro vaze através da água semitransparente (tanto no Blend quanto na refração do Alto).
// Zero textura de profundidade, zero variante extra, compatível com SRP Batcher.
Shader "Jogo/FundoSubmerso"
{
    Properties
    {
        _Forca ("Força do fundo submerso", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+490" }
        Cull Off
        ZWrite On
        ZTest LEqual

        Pass
        {
            Name "FundoSubmerso"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "OndasComum.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Forca;
            CBUFFER_END

            // Globais do CicloDia e do EmbaixoDagua (nunca declarar em Properties).
            half4 _AguaRasa;
            half4 _AguaFunda;
            half4 _HorizonteCor;
            float _Submerso;
            float _CameraProfundidadeAgua;
            float _FundoFatorProximo;
            float _LinhaDaguaAlturaNear;

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS        : SV_POSITION;
                float3 positionWS        : TEXCOORD0;
                float3 posPlanoProximoWS : TEXCOORD1;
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
                float fator = max(_FundoFatorProximo, 0.0001);
                OUT.posPlanoProximoWS = _WorldSpaceCameraPos.xyz + (posWS - _WorldSpaceCameraPos.xyz) * fator;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                if (_Forca <= 0.001h)
                    discard;

                float3 dir = normalize(IN.positionWS - _WorldSpaceCameraPos.xyz);
                half paraBaixo = saturate((half)(-dir.y));

                half3 corPetroleo = CorAguaPetroleo(_AguaFunda.rgb, _AguaRasa.rgb);
                half3 corSubmersa = CorDispersaoSubmersa(_AguaFunda.rgb, _AguaRasa.rgb);

                // Totalmente submerso: emenda suavemente com a neblina submersa do CicloDia na horizontal
                // e aprofunda para o azul-petróleo escuro olhando para baixo.
                UNITY_BRANCH
                if (_Submerso > 0.5)
                {
                    half escuroProf = saturate((half)(max(_CameraProfundidadeAgua, 0.0) * 0.04));
                    half3 corHorizSub = lerp(corSubmersa * lerp(1.0h, 0.55h, escuroProf), unity_FogColor.rgb, 0.75h);
                    half3 corFundoSub = lerp(corHorizSub, corSubmersa * lerp(0.42h, 0.25h, escuroProf), sqrt(paraBaixo));
                    return half4(corFundoSub, 1.0h);
                }

                // Câmera perto ou na linha d'água: divide o plano próximo exatamente pela altura da onda.
                half pesoAbaixoLinha = 0.0h;
                UNITY_BRANCH
                if (_CameraProfundidadeAgua > -1.35)
                {
                    float2 posAbs = IN.posPlanoProximoWS.xz + _OrigemMundo.xz;
                    float altNear = max(_LinhaDaguaAlturaNear, 0.04);
                    // Mesma micro-ondulação usada em Jogo/LinhaDagua para a divisão coincidir ao pixel.
                    float microOnda = (sin(posAbs.x * 7.5 + _OndaTempo * 2.1) * 0.6
                                     + sin(posAbs.y * 9.2 - _OndaTempo * 1.7) * 0.4) * (altNear * 0.010);
                    float alturaOnda = AlturaOndaEm(IN.posPlanoProximoWS.xz) + microOnda;
                    float abaixo = alturaOnda - IN.posPlanoProximoWS.y;
                    pesoAbaixoLinha = (half)smoothstep(-altNear * 0.003, altNear * 0.003, abaixo);
                }

                // Acima do horizonte e acima da linha d'água: descarta para o Skybox aparecer intacto.
                if (dir.y >= -0.002 && pesoAbaixoLinha <= 0.5h)
                    discard;

                half3 corAbismo = corPetroleo * lerp(0.88h, 0.40h, sqrt(paraBaixo));
                // Emenda exatamente na cor do horizonte em dir.y = -0.002 (sem degrau contra o céu).
                // Além da borda da malha do mar (meio lado de 200 m) só este fundo aparece: tem que ser a cor do
                // horizonte/neblina (a mesma do mar distante), senão vira uma faixa escura entre o fim do mar e o céu
                // (vista 06). A borda desce na tela com a altura da câmera: o limite acompanha essa altura.
                half limiteBorda = (half)(max(_WorldSpaceCameraPos.y, 0.5) / 170.0);
                half pertoHorizonte = 1.0h - smoothstep(limiteBorda, limiteBorda * 1.8h + 0.02h, paraBaixo);
                corAbismo = lerp(corAbismo, _HorizonteCor.rgb, pertoHorizonte);

                half3 corSub = corSubmersa * lerp(0.95h, 0.36h, sqrt(paraBaixo));
                half3 corFinal = lerp(corAbismo, corSub, pesoAbaixoLinha);
                return half4(corFinal, 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
