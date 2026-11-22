// Água do mar em estilo cartoon, para URP.
// As ondas são calculadas aqui (no movimento dos vértices) com os valores
// enviados pelo script Ondas.cs, que faz a MESMA conta no C#.
Shader "Jogo/Oceano"
{
    Properties
    {
        _CorEspuma ("Cor da espuma", Color) = (0.95, 0.98, 1, 1)
        _InicioEspuma ("Início da espuma (0 a 1)", Range(0, 1)) = 0.82
        _Brilho ("Brilho do sol", Range(0, 1)) = 0.7
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _CorEspuma;
            half _InicioEspuma;
            half _Brilho;
        CBUFFER_END

        // Cores da água da hora do dia, enviadas pelo CicloDia (paleta do P1-02).
        half4 _AguaRasa; // cristas
        half4 _AguaFunda; // vales

        // Valores globais enviados pelo Ondas.cs.
        float4 _Onda0; // x,y = direção | z = amplitude | w = comprimento
        float4 _Onda1;
        float4 _Onda2;
        float4 _OndaVelocidades; // x,y,z = velocidade de cada onda
        float _OndaTempo;
        float _OndaAmplitudeTotal;
        // Origem acumulada enviada pelo OrigemFlutuante. Float tem resolução de ~1 mm a
        // 10 km; viagens de milhões de metros exigirão fases reduzidas por onda em double no C#.
        float4 _OrigemMundo;

        void SomarOnda(float4 onda, float velocidade, float2 xz, inout float altura, inout float2 inclinacao)
        {
            float k = 6.2831853 / max(onda.w, 0.1);
            float fase = dot(onda.xy, xz) * k - _OndaTempo * velocidade * k;
            altura += onda.z * sin(fase);
            inclinacao += onda.z * k * cos(fase) * onda.xy;
        }

        void CalcularOndas(float3 posicaoMundo, out float altura, out float3 normal)
        {
            posicaoMundo.xz += _OrigemMundo.xz;
            altura = 0.0;
            float2 inclinacao = float2(0.0, 0.0);
            SomarOnda(_Onda0, _OndaVelocidades.x, posicaoMundo.xz, altura, inclinacao);
            SomarOnda(_Onda1, _OndaVelocidades.y, posicaoMundo.xz, altura, inclinacao);
            SomarOnda(_Onda2, _OndaVelocidades.z, posicaoMundo.xz, altura, inclinacao);
            normal = normalize(float3(-inclinacao.x, 1.0, -inclinacao.y));
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float altura : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posicao = TransformObjectToWorld(IN.positionOS.xyz);
                float altura;
                float3 normal;
                CalcularOndas(posicao, altura, normal);
                posicao.y += altura;

                OUT.positionWS = posicao;
                OUT.normalWS = normal;
                OUT.altura = altura;
                OUT.positionCS = TransformWorldToHClip(posicao);
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(IN.positionWS));
                Light sol = GetMainLight();

                // 0 = fundo do vale, 1 = topo da crista
                half t = saturate(IN.altura / max(_OndaAmplitudeTotal, 0.01) * 0.5 + 0.5);
                half3 cor = lerp(_AguaFunda.rgb, _AguaRasa.rgb, t);

                // Borda mais clara quando olhamos a água de lado (fresnel)
                half bordaFresnel = 1.0h - saturate((half)dot(n, v));
                bordaFresnel *= bordaFresnel;
                half fresnel = bordaFresnel * bordaFresnel; // = (1 - n·v)^4, sem pow(0, y) (NaN em alguns celulares)
                cor = lerp(cor, _AguaRasa.rgb * 1.15, fresnel * 0.5);

                // Luz suave, sem sombras duras (estilo cartoon). A cor e o claro/escuro de cada hora
                // já vêm da paleta (_AguaRasa/_AguaFunda): a luz só sombreia as encostas das ondas,
                // sem tingir (multiplicar pela luz laranja do pôr do sol deixava o mar marrom).
                half luz = dot(n, sol.direction) * 0.5 + 0.5;
                cor *= lerp(0.8, 1.05, luz);

                // Reflexo do sol em "manchas" bem definidas
                float3 meio = normalize(sol.direction + v);
                half reflexo = smoothstep(0.985, 0.995, dot(n, meio)) * _Brilho;
                cor += reflexo * sol.color;

                // Espuma no topo das cristas
                half espuma = smoothstep(_InicioEspuma, _InicioEspuma + 0.08, t);
                cor = lerp(cor, _CorEspuma.rgb, espuma * 0.85);

                cor = MixFog(cor, IN.fogFactor);
                return half4(cor, 1.0);
            }
            ENDHLSL
        }

        // Passo de profundidade: necessário para a água aparecer certo quando o
        // URP desenha a profundidade antes das cores.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vertProfundidade
            #pragma fragment fragProfundidade

            struct AttributesProfundidade
            {
                float4 positionOS : POSITION;
            };

            struct VaryingsProfundidade
            {
                float4 positionCS : SV_POSITION;
            };

            VaryingsProfundidade vertProfundidade(AttributesProfundidade IN)
            {
                VaryingsProfundidade OUT;
                float3 posicao = TransformObjectToWorld(IN.positionOS.xyz);
                float altura;
                float3 normal;
                CalcularOndas(posicao, altura, normal);
                posicao.y += altura;
                OUT.positionCS = TransformWorldToHClip(posicao);
                return OUT;
            }

            half fragProfundidade(VaryingsProfundidade IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
