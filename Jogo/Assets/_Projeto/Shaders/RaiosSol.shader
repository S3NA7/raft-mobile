// P2-07: quads/cones com UV.v = 0 na superfície e 1 na ponta submersa.
// Luz aditiva: não recebe neblina e não altera a profundidade da cena.
Shader "Jogo/RaiosSol"
{
    Properties
    {
        _Intensidade ("Intensidade dos raios", Range(0, 2)) = 0.18
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Blend One One
        ZWrite Off
        ZTest LEqual
        Cull Off
        ColorMask RGB

        Pass
        {
            Name "RaiosSol"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VerticeRaio
            #pragma fragment FragmentoRaio
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Intensidade;
            CBUFFER_END

            // Enviadas pelo sistema submerso e pelo CicloDia, nunca pelo material.
            half4 _AguaSubmersaCor;
            float _Submerso;
            float4 _SolDirecao;

            struct EntradaRaio
            {
                float4 posicaoObjeto : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct InterpoladoresRaio
            {
                float4 posicaoTela : SV_POSITION;
                float2 uv : TEXCOORD0;
                float alturaMundo : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            InterpoladoresRaio VerticeRaio(EntradaRaio entrada)
            {
                InterpoladoresRaio saida = (InterpoladoresRaio)0;
                UNITY_SETUP_INSTANCE_ID(entrada);
                UNITY_TRANSFER_INSTANCE_ID(entrada, saida);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(saida);
                float3 posicaoMundo = TransformObjectToWorld(entrada.posicaoObjeto.xyz);
                saida.posicaoTela = TransformWorldToHClip(posicaoMundo);
                saida.alturaMundo = posicaoMundo.y;
                saida.uv = entrada.uv;
                return saida;
            }

            float Aleatorio(float2 ponto)
            {
                // Ruído sem textura e sem seno por célula; interpolado abaixo para não piscar.
                float3 mistura = frac(float3(ponto.x, ponto.y, ponto.x) * 0.1031);
                mistura += dot(mistura, mistura.yzx + 33.33);
                return frac((mistura.x + mistura.y) * mistura.z);
            }

            half RuidoSuave(float2 ponto)
            {
                float2 celula = floor(ponto);
                float2 fracao = frac(ponto);
                fracao = fracao * fracao * (3.0 - 2.0 * fracao);
                float faixaA = lerp(Aleatorio(celula), Aleatorio(celula + float2(1, 0)), fracao.x);
                float faixaB = lerp(Aleatorio(celula + float2(0, 1)), Aleatorio(celula + float2(1, 1)), fracao.x);
                return (half)lerp(faixaA, faixaB, fracao.y);
            }

            half4 FragmentoRaio(InterpoladoresRaio entrada) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(entrada);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(entrada);
                half dia = smoothstep(0.0h, 0.15h, (half)_SolDirecao.y);
                half forca = max(_Intensidade, 0.0h) * (half)saturate(_Submerso) * dia;
                UNITY_BRANCH
                if (forca <= 0.0h)
                    return 0;

                float u = entrada.uv.x;
                float v = saturate(entrada.uv.y);
                float ondulacao = sin(v * 5.5 - _Time.y * 0.35) * 0.045 * (4.0 * v * (1.0 - v));
                float distanciaCentro = abs(u - 0.5 - ondulacao) * 2.0;
                half faixa = (half)(1.0 - smoothstep(0.08, 0.95, distanciaCentro));
                // A máscara fixa garante zero nas bordas, mesmo quando a faixa ondula.
                half bordas = (half)(smoothstep(0.0, 0.12, u) * (1.0 - smoothstep(0.88, 1.0, u)));
                half pontas = (half)(smoothstep(0.0, 0.06, v) * (1.0 - smoothstep(0.45, 1.0, v)));
                half ruido = RuidoSuave(float2(u * 6.0 + _Time.y * 0.045, v * 2.5 - _Time.y * 0.12));
                half filamento = lerp(0.55h, 1.0h, ruido);
                // A câmera pode estar na transição: nenhum trecho do cone acende acima do mar.
                half dentroAgua = (half)smoothstep(0.0, 0.3, -entrada.alturaMundo);

                Light sol = GetMainLight();
                half3 corAgua = lerp(saturate(_AguaSubmersaCor.rgb), half3(0.78h, 0.97h, 1.0h), 0.55h);
                half mascara = faixa * bordas * pontas * filamento * dentroAgua * forca;
                // One One exige multiplicar a COR pela máscara; o alfa não controla a soma.
                return half4(corAgua * sol.color * (mascara * sol.distanceAttenuation), 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
