// A3: menisco fino. A absorção fica nos objetos (Jogo/Toon), sem tinta sobre a tela.
Shader "Jogo/LinhaDagua"
{
    Properties
    {
        _ForcaMenisco ("Força do menisco", Range(0, 1.5)) = 0.8
        _LarguraPixels ("Meia largura da borda em pixels", Range(0.5, 3)) = 1.25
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "OndasComum.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _ForcaMenisco;
                float _LarguraPixels;
            CBUFFER_END
            half4 _AguaRasa, _AguaFunda, _HorizonteCor;
            float4 _SolDirecao;
            // xyz = frente da câmera; w = distância do plano de contato da lente.
            float4 _AguaPlanoContato;
            float _AguaUsarRefracao;

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 contatoWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                float3 pos = TransformObjectToWorld(IN.positionOS.xyz);
                float3 raio = pos - _WorldSpaceCameraPos;
                OUT.contatoWS = _WorldSpaceCameraPos + raio *
                    (_AguaPlanoContato.w / max(dot(raio, _AguaPlanoContato.xyz), 0.0001));
                OUT.positionCS = TransformWorldToHClip(pos);
                return OUT;
            }
            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                // Sem seno inventado para a borda: exatamente a mesma altura do oceano.
                float abaixo = AlturaOndaEm(IN.contatoWS.xz) - IN.contatoWS.y;
                float2 gradiente = float2(ddx(abaixo), ddy(abaixo));
                float pixel = max(length(gradiente), 0.00001);
                float distancia = abaixo / pixel;
                clip(_LarguraPixels + 1.0 - abs(distancia));
                half corpo = 1.0h - (half)smoothstep(_LarguraPixels, _LarguraPixels + 1.0, abs(distancia));
                half fio = 1.0h - (half)smoothstep(0.15, 0.9, abs(distancia + 0.55));
                half dia = smoothstep(-0.08h, 0.25h, (half)_SolDirecao.y);
                half3 escura = CorAguaPetroleo(_AguaFunda.rgb, _AguaRasa.rgb) * 0.6h;
                half3 clara = max(_HorizonteCor.rgb * 0.7h,
                    CorDispersaoSubmersa(_AguaFunda.rgb, _AguaRasa.rgb)) * lerp(0.35h, 1.0h, dia);
                half3 cor = lerp(escura, clara, fio);
                // Só na borda: refração discreta usando a cópia já existente no Alto.
                // Não substitui a metade submersa pela imagem opaca.
                UNITY_BRANCH
                if (_AguaUsarRefracao > 0.5)
                {
                    float2 uv = GetNormalizedScreenSpaceUV(IN.positionCS.xy);
                    float2 desloc = (gradiente / pixel) * (1.5 / _ScaledScreenParams.xy);
                    cor = lerp(cor, SampleSceneColor(saturate(uv + desloc)), 0.18h);
                }
                return half4(cor, saturate(corpo * _ForcaMenisco * 0.6h));
            }
            ENDHLSL
        }
    }
    FallBack Off
}