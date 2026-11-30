// Exclusivo dos testes EditMode. Exercita as funções HLSL reais, não uma cópia C#.
Shader "Hidden/Jogo/ProvaAguaSubmersa"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AguaSubmersaComum.hlsl"
            float4 _PontoProva, _CameraProva, _PlanoProva, _DadosProva;
            float _ModoProva;
            float4x4 _MatrizProva;
            float4 vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            float4 frag() : SV_Target
            {
                float3 ponto = mul(_MatrizProva, float4(_PontoProva.xyz, 1)).xyz;
                if (_ModoProva < 0.5)
                {
                    float3 contato = ContatoLenteAgua(ponto, _CameraProva.xyz, _PlanoProva);
                    return float4(ProfundidadeVisivelAgua(ponto, _CameraProva.xyz, _PlanoProva, _CameraProva.w),
                        AlturaOndaEm(contato.xz) - contato.y, AlturaOndaEm(ponto.xz) - ponto.y, 1);
                }
                if (_ModoProva < 1.5)
                    return float4(TransmitanciaAgua(CaminhoAbsorcaoAgua(_DadosProva.x, _DadosProva.y, _DadosProva.z, _DadosProva.w)), 1);
                if (_ModoProva < 2.5)
                    return float4(GradienteFundoAgua(_DadosProva.x, _DadosProva.y,
                        half3(0.05, 0.25, 0.3), half3(0.005, 0.04, 0.07)), 1);
                // Coordenadas efetivamente usadas pelas cáusticas, contínuas entre pivôs/setores.
                float2 absoluta = ponto.xz + _OrigemMundo.xz;
                return float4(frac(absoluta * 0.18), frac(absoluta * 0.27));
            }
            ENDHLSL
        }
    }
}
