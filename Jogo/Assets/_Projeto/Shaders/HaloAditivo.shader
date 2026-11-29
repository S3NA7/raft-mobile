// A2: halo aditivo suave analítico para tochas, braseiros, velas e lanternas.
// Zero textura obrigatória (sem artefatos de compressão ASTC no escuro), zero Point Light,
// 100% compatível com SRP Batcher e GPU Instancing, legível no URP Alto, Médio e Baixo,
// e desvanece para preto na neblina para não criar quadrados cinzentos à distância.
Shader "Jogo/HaloAditivo"
{
    Properties
    {
        [MainColor] _CorBase ("Cor da aura", Color) = (1.0, 0.52, 0.14, 0.44)
        _CorNucleo ("Cor do núcleo", Color) = (1.0, 0.90, 0.56, 1.0)
        _Intensidade ("Intensidade", Range(0.0, 3.0)) = 1.0
        _Queda ("Suavidade da borda", Range(1.2, 5.0)) = 2.5
        _PesoNucleo ("Peso do núcleo", Range(0.0, 1.0)) = 0.45
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VerticeHalo
            #pragma fragment FragmentoHalo
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CorBase;
                half4 _CorNucleo;
                half _Intensidade;
                half _Queda;
                half _PesoNucleo;
            CBUFFER_END

            struct EntradaHalo
            {
                float4 posicaoObjeto : POSITION;
                float2 uv : TEXCOORD0;
                half4 cor : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct InterpoladoresHalo
            {
                float4 posicaoTela : SV_POSITION;
                float2 uv : TEXCOORD0;
                half neblina : TEXCOORD1;
                half4 cor : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            InterpoladoresHalo VerticeHalo(EntradaHalo entrada)
            {
                InterpoladoresHalo saida = (InterpoladoresHalo)0;
                UNITY_SETUP_INSTANCE_ID(entrada);
                UNITY_TRANSFER_INSTANCE_ID(entrada, saida);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(saida);

                float3 posicaoMundo = TransformObjectToWorld(entrada.posicaoObjeto.xyz);
                saida.posicaoTela = TransformWorldToHClip(posicaoMundo);
                saida.uv = entrada.uv;
                saida.neblina = ComputeFogFactor(saida.posicaoTela.z);
                saida.cor = entrada.cor;
                return saida;
            }

            half4 FragmentoHalo(InterpoladoresHalo entrada) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(entrada);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(entrada);

                // Coordenada radial em [0..1] zerando totalmente antes da borda do quad.
                float2 centrado = entrada.uv * 2.0 - 1.0;
                half distQuad = (half)dot(centrado, centrado);
                half borda = saturate(1.0h - sqrt(distQuad));

                half nucleo = exp(-distQuad * 10.0h) * borda;
                half aura = pow(max(borda, 0.0001h), _Queda);
                half mascara = saturate(lerp(aura, max(aura, nucleo), _PesoNucleo));

                half3 cor = lerp(_CorBase.rgb, _CorNucleo.rgb, saturate(nucleo * 1.15h));
                cor *= _Intensidade * entrada.cor.rgb;

                // Em blending aditivo, a neblina deve puxar a cor para preto (zero contribuição).
                cor = MixFogColor(cor, half3(0.0h, 0.0h, 0.0h), entrada.neblina);

                half alfa = mascara * _CorBase.a * entrada.cor.a;
                return half4(cor, alfa);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
