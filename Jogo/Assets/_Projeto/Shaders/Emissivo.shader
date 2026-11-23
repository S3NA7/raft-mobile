// E1c: shader emissivo leve (lava, cristais e detalhes luminosos), sem luz dinâmica,
// bonito nos perfis Baixo e Médio (sem bloom) e realçado suavemente no Alto (bloom > 1,5).
Shader "Jogo/Emissivo"
{
    Properties
    {
        [MainTexture] _BaseMap ("Textura (opcional)", 2D) = "white" {}
        [MainColor] _CorBase ("Cor base", Color) = (0.10, 0.68, 0.86, 1)
        _CorBrilho ("Cor do brilho", Color) = (0.58, 0.96, 1.0, 1)
        _Intensidade ("Intensidade do brilho", Range(0.5, 4.0)) = 1.8
        _RolagemUV ("Rolagem UV (XY vel, ZW escala)", Vector) = (0.08, 0.14, 2.0, 2.0)
        _RuidoForca ("Força do ruído", Range(0, 1)) = 0.55
        _RuidoEscala ("Escala do ruído", Range(0.5, 16)) = 3.5
        _PulsoVelocidade ("Velocidade do pulso", Range(0, 6)) = 1.5
        _PulsoAmplitude ("Amplitude do pulso", Range(0, 0.4)) = 0.10
        _BordaForca ("Brilho de borda", Range(0, 1.5)) = 0.35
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
            half4 _CorBase;
            half4 _CorBrilho;
            float4 _RolagemUV;
            half _Intensidade;
            half _RuidoForca;
            half _RuidoEscala;
            half _PulsoVelocidade;
            half _PulsoAmplitude;
            half _BordaForca;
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
            #pragma vertex VerticeEmissivo
            #pragma fragment FragmentoEmissivo
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct EntradaEmissivo
            {
                float4 posicaoObjeto : POSITION;
                float3 normalObjeto : NORMAL;
                float2 uv : TEXCOORD0;
                half4 cor : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct InterpoladoresEmissivo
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

            InterpoladoresEmissivo VerticeEmissivo(EntradaEmissivo entrada)
            {
                InterpoladoresEmissivo saida = (InterpoladoresEmissivo)0;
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

            half4 FragmentoEmissivo(InterpoladoresEmissivo entrada) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(entrada);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(entrada);

                float2 uvBase = entrada.uv * _RolagemUV.zw;
                float2 deslocamento = _Time.y * _RolagemUV.xy;
                half3 textura = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvBase + frac(deslocamento)).rgb;

                // Duas camadas leves de ruído em sentidos opostos dão movimento orgânico (lava/cristal).
                half ruidoA = RuidoSuave(uvBase * _RuidoEscala + deslocamento);
                half ruidoB = RuidoSuave(uvBase * (_RuidoEscala * 1.65) - deslocamento * 0.65 + float2(3.7, 5.1));
                half padrao = saturate(lerp(0.5h, ruidoA * 0.65h + ruidoB * 0.35h, _RuidoForca));
                padrao = smoothstep(0.18h, 0.88h, padrao);

                half3 normal = NormalizeNormalPerPixel(entrada.normalMundo);
                half3 paraCamera = GetWorldSpaceNormalizeViewDir(entrada.posicaoMundo);
                half borda = 1.0h - saturate(abs(dot(normal, paraCamera)));
                borda = borda * borda * _BordaForca;

                // Leitura de facetas sem custo de luz: topo um pouco mais claro, mantendo volume no SDR.
                half faceta = 0.86h + 0.14h * saturate(normal.y * 0.5h + 0.5h);
                half mistura = saturate(padrao + borda * 0.55h);
                half pulso = 1.0h + (half)sin(_Time.y * _PulsoVelocidade) * _PulsoAmplitude;

                // Núcleo e veios chegam a ~_Intensidade (1,6-2,0); base fica mais saturada abaixo de 1.
                half3 corViva = lerp(_CorBase.rgb, _CorBrilho.rgb, mistura) * textura * entrada.cor.rgb;
                half brilho = lerp(0.75h, _Intensidade, mistura) * pulso * faceta;
                half3 cor = corViva * brilho;

                return half4(MixFog(cor, entrada.neblina), 1.0h);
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
