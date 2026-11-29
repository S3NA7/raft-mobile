// E12 (Ilha Vulcão): shader emissivo de lava animado por UV e ruído procedural barato no celular.
// Sem transparência, sem luzes extras, compatível com SRP Batcher, com neblina (MixFog) e bonito
// nos 3 perfis de qualidade (Baixo/Médio sem bloom e Alto com bloom suave acima de 1,5).
Shader "Jogo/Lava"
{
    Properties
    {
        [MainTexture] _BaseMap ("Textura (opcional)", 2D) = "white" {}
        _CorCrosta ("Cor da crosta resfriada", Color) = (0.18, 0.025, 0.01, 1)
        _CorLava ("Cor da lava fluida", Color) = (1.00, 0.42, 0.04, 1)
        _CorNucleo ("Cor dos veios quentes", Color) = (1.00, 0.95, 0.62, 1)
        _Intensidade ("Intensidade emissiva", Range(0.5, 4.0)) = 2.65
        _FluxoUV ("Fluxo UV (XY vel, ZW escala)", Vector) = (0.02, -0.18, 1.35, 1.35)
        _RuidoEscala ("Escala das placas de crosta", Range(0.5, 16.0)) = 3.2
        _Distorcao ("Distorção do fluxo", Range(0.0, 1.2)) = 0.42
        _LimiarCrosta ("Limiar da crosta", Range(0.0, 0.8)) = 0.26
        _PulsoVelocidade ("Velocidade do pulso", Range(0.0, 6.0)) = 1.65
        _PulsoAmplitude ("Amplitude do pulso", Range(0.0, 0.35)) = 0.11
        _BordaForca ("Brilho de borda quente", Range(0.0, 1.5)) = 0.48
        _PesoCorVertice ("Influência da cor de vértice", Range(0.0, 1.0)) = 0.72
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Faces descartadas", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        // Mesmo bloco em todos os passes para manter compatibilidade com o SRP Batcher.
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _CorCrosta;
            half4 _CorLava;
            half4 _CorNucleo;
            float4 _FluxoUV;
            half _Intensidade;
            half _RuidoEscala;
            half _Distorcao;
            half _LimiarCrosta;
            half _PulsoVelocidade;
            half _PulsoAmplitude;
            half _BordaForca;
            half _PesoCorVertice;
            half _Cull;
        CBUFFER_END

        struct EntradaProfundidade
        {
            float4 posicaoObjeto : POSITION;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct InterpoladoresProfundidade
        {
            float4 posicaoTela : SV_POSITION;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        InterpoladoresProfundidade VerticeProfundidade(EntradaProfundidade entrada)
        {
            InterpoladoresProfundidade saida = (InterpoladoresProfundidade)0;
            UNITY_SETUP_INSTANCE_ID(entrada);
            UNITY_TRANSFER_INSTANCE_ID(entrada, saida);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(saida);
            saida.posicaoTela = TransformObjectToHClip(entrada.posicaoObjeto.xyz);
            return saida;
        }

        half4 FragmentoProfundidade(InterpoladoresProfundidade entrada) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(entrada);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(entrada);
            return entrada.posicaoTela.z;
        }
        ENDHLSL

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VerticeLava
            #pragma fragment FragmentoLava
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct EntradaLava
            {
                float4 posicaoObjeto : POSITION;
                float3 normalObjeto : NORMAL;
                float2 uv : TEXCOORD0;
                half4 cor : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct InterpoladoresLava
            {
                float4 posicaoTela : SV_POSITION;
                float3 posicaoMundo : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half3 normalMundo : TEXCOORD2;
                half neblina : TEXCOORD3;
                half4 cor : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            InterpoladoresLava VerticeLava(EntradaLava entrada)
            {
                InterpoladoresLava saida = (InterpoladoresLava)0;
                UNITY_SETUP_INSTANCE_ID(entrada);
                UNITY_TRANSFER_INSTANCE_ID(entrada, saida);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(saida);
                saida.posicaoMundo = TransformObjectToWorld(entrada.posicaoObjeto.xyz);
                saida.posicaoTela = TransformWorldToHClip(saida.posicaoMundo);
                saida.uv = TRANSFORM_TEX(entrada.uv, _BaseMap);
                saida.normalMundo = TransformObjectToWorldNormal(entrada.normalObjeto);
                saida.neblina = ComputeFogFactor(saida.posicaoTela.z);
                saida.cor = entrada.cor;
                return saida;
            }

            float Hash2D(float2 ponto)
            {
                float3 mistura = frac(float3(ponto.x, ponto.y, ponto.x) * 0.1031);
                mistura += dot(mistura, mistura.yzx + 33.33);
                return frac((mistura.x + mistura.y) * mistura.z);
            }

            half RuidoSuave(float2 ponto)
            {
                float2 celula = floor(ponto);
                float2 fracao = frac(ponto);
                fracao = fracao * fracao * (3.0 - 2.0 * fracao);
                float a = lerp(Hash2D(celula), Hash2D(celula + float2(1.0, 0.0)), fracao.x);
                float b = lerp(Hash2D(celula + float2(0.0, 1.0)), Hash2D(celula + float2(1.0, 1.0)), fracao.x);
                return (half)lerp(a, b, fracao.y);
            }

            half4 FragmentoLava(InterpoladoresLava entrada) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(entrada);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(entrada);

                float2 uvBase = entrada.uv * _FluxoUV.zw;
                float2 deslocamento = _Time.y * _FluxoUV.xy;
                half3 textura = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvBase + frac(deslocamento)).rgb;

                // Duas camadas baratas de ruído com 1 passo de distorção: placas de crosta + veios incandescentes.
                float2 uvA = uvBase * _RuidoEscala + deslocamento;
                half ruidoA = RuidoSuave(uvA);
                float2 dist = float2(ruidoA - 0.5h, 0.5h - ruidoA) * _Distorcao;
                float2 uvB = uvBase * (_RuidoEscala * 1.55) - deslocamento * 0.48 + dist + float2(4.3, 7.1);
                half ruidoB = RuidoSuave(uvB);

                // Fendas/veios estilizados onde o ruído cruza o meio (linhas contínuas de magma entre placas de crosta).
                half fluxo = ruidoA * 0.52h + ruidoB * 0.48h;
                half veioA = 1.0h - abs(ruidoA * 2.0h - 1.0h);
                half veioB = 1.0h - abs(ruidoB * 2.0h - 1.0h);
                half cristaA = veioA * veioA;
                half cristaB = veioB * veioB;
                half veio = max(cristaA, cristaB * 0.88h);
                half placa = saturate(fluxo * 0.72h + (1.0h - veio) * 0.28h);

                // Cor de vértice pintada no Blender define margens mais frias (crosta) e miolo mais quente.
                half calorVertice = saturate(dot(entrada.cor.rgb, half3(0.32h, 0.58h, 0.10h)) * 1.55h);
                half calorBase = lerp(0.55h, calorVertice, _PesoCorVertice);
                half calor = saturate(veio * 0.56h + fluxo * 0.34h + (calorBase - 0.44h) * 0.62h - (1.0h - placa) * 0.10h);

                // A5: contraste cartoon nítido em 3 degraus suaves (crosta basáltica -> magma laranja -> veios ouro-creme),
                // preservando saturação e leitura tanto no perfil Baixo (LDR, sem bloom) quanto no Alto (HDR + bloom).
                half tLava = smoothstep(_LimiarCrosta, _LimiarCrosta + 0.18h, calor);
                half tNucleo = smoothstep(_LimiarCrosta + 0.28h, 0.80h, calor + veio * 0.14h);
                half tFenda = smoothstep(0.76h, 0.96h, calor * 0.65h + veio * 0.42h);

                half3 normal = NormalizeNormalPerPixel(entrada.normalMundo);
                half3 paraCamera = GetWorldSpaceNormalizeViewDir(entrada.posicaoMundo);
                half borda = 1.0h - saturate(abs(dot(normal, paraCamera)));
                borda = borda * borda * _BordaForca;

                // Faixa intermediária vermelho-fogo evita que a lava estoure direto para branco em LDR.
                half3 corRubro = lerp(_CorCrosta.rgb, _CorLava.rgb, 0.48h) * half3(1.15h, 0.78h, 0.55h);
                half tRubro = smoothstep(_LimiarCrosta * 0.55h, _LimiarCrosta + 0.08h, calor);
                half3 corLava = lerp(_CorCrosta.rgb, corRubro, tRubro);
                corLava = lerp(corLava, _CorLava.rgb, tLava);
                corLava = lerp(corLava, _CorNucleo.rgb, saturate(tNucleo * 0.88h + borda * 0.28h));
                corLava = lerp(corLava, half3(1.0h, 0.96h, 0.76h), tFenda * 0.65h);
                corLava *= textura;

                // Pulso térmico lento variando levemente ao longo da superfície.
                half fasePulso = (half)(_Time.y * _PulsoVelocidade + (uvBase.x + uvBase.y) * 0.85);
                half pulso = 1.0h + (half)sin(fasePulso) * _PulsoAmplitude;
                // Crosta fica escura/contrastada; emissão acima de 1,0 concentra-se no magma vivo e nas fendas (sem lavar o laranja em LDR).
                half fatorEmissao = saturate(tLava * 0.42h + tNucleo * 0.44h + tFenda * 0.34h);
                half brilho = lerp(0.55h, _Intensidade, fatorEmissao * fatorEmissao) * pulso;

                half3 corFinal = corLava * brilho;
                return half4(MixFog(corFinal, entrada.neblina), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VerticeProfundidade
            #pragma fragment FragmentoProfundidade
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }

    FallBack Off
}
