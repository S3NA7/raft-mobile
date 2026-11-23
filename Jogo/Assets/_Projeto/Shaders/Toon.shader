// P3-01: material comum dos objetos; P2-07: luz da água projetada nas faces submersas.
Shader "Jogo/Toon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Textura e transparência", 2D) = "white" {}
        [MainColor] _BaseColor ("Cor base", Color) = (1, 1, 1, 1)
        [Toggle(_NORMALMAP)] _UsarNormal ("Usar normal da madeira", Float) = 0
        [Normal] [NoScaleOffset] _BumpMap ("Normal da madeira", 2D) = "bump" {}
        _BumpScale ("Força da normal", Range(0, 2)) = 1
        _Suavidade ("Suavidade do brilho", Range(0, 1)) = 0.1
        _CorSombra ("Cor das sombras", Color) = (0.62, 0.62, 0.85, 1)
        _Faixas ("Quantidade de faixas", Range(2, 4)) = 3
        _SuavidadeFaixas ("Suavidade entre faixas", Range(0.01, 1)) = 0.45
        _BordaCor ("Cor da borda iluminada", Color) = (0.82, 0.94, 1, 1)
        _BordaForca ("Força da borda iluminada", Range(0, 1)) = 0.12
        [Toggle(_ALPHATEST_ON)] _UsarRecorte ("Recortar transparência", Float) = 0
        _Recorte ("Limite do recorte", Range(0, 1)) = 0.5
        [Toggle(_ONDULAR)] _UsarOndulacao ("Ondular tubarão", Float) = 0
        _OndulacaoForca ("Força da ondulação (m)", Range(0, 0.4)) = 0.12
        _OndulacaoFrequencia ("Frequência da ondulação (rad/m)", Float) = 3
        [HideInInspector] _OndulacaoVelocidade ("Velocidade antiga (compatibilidade)", Float) = 4
        _OndulacaoFase ("Fase acumulada do nado (rad)", Float) = 0
        _OndulacaoIntensidade ("Intensidade do nado pela velocidade", Range(0, 2)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Faces descartadas", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);
        SAMPLER(sampler_BumpMap);

        // Mesmo bloco em TODOS os passes, inclusive nas variantes sem normal/recorte.
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _CorSombra;
            half4 _BordaCor;
            half _BumpScale;
            half _Suavidade;
            half _Faixas;
            half _SuavidadeFaixas;
            half _BordaForca;
            half _Recorte;
            half _UsarNormal;
            half _UsarRecorte;
            half _Cull;
            float _UsarOndulacao;
            float _OndulacaoForca;
            float _OndulacaoFrequencia;
            float _OndulacaoVelocidade;
            float _OndulacaoFase;
            float _OndulacaoIntensidade;
        CBUFFER_END

        // P4-05: comprimento autoral de 2,8 m, focinho +1,2 e cauda -1,6 em Z.
        // Função única para a malha, a sombra, a profundidade e suas normais.
        void OndularObjeto(inout float3 posicao, inout float3 normal, inout float3 tangente)
        {
            #if defined(_ONDULAR)
                float pesoLinear = saturate((1.2 - posicao.z) / 2.8);
                float peso = pesoLinear * pesoLinear;
                float derivadaPeso = (posicao.z > -1.6 && posicao.z < 1.2)
                    ? -2.0 * pesoLinear / 2.8 : 0.0;
                // C# integra a distância nadada; parar não faz a fase saltar nem continuar sozinha.
                float fase = posicao.z * _OndulacaoFrequencia + _OndulacaoFase;
                float forca = _OndulacaoForca * _OndulacaoIntensidade;
                float seno, cosseno;
                sincos(fase, seno, cosseno);
                float inclinacao = forca *
                    (cosseno * _OndulacaoFrequencia * peso + seno * derivadaPeso);
                posicao.x += seno * forca * peso;
                // Inversa transposta da deformação: mantém a luz e o viés da sombra coerentes.
                normal = normalize(float3(normal.xy, normal.z - inclinacao * normal.x));
                tangente.x += inclinacao * tangente.z;
            #endif
        }

        // Globais: não declarar em Properties, para não esconder Shader.SetGlobal*.
        TEXTURE2D(_TexturaCausticas);
        SAMPLER(sampler_TexturaCausticas);
        float _CausticasForca;
        float4 _OrigemMundo;
        float4 _SolDirecao; // CicloDia: direção para o SOL, mesmo quando a luz principal é a lua.
        float4 _TochaPosicaoRaio; // LuzTocha: xyz = posição no mundo, w = raio (<= 0 desliga).
        half4 _TochaCor;          // LuzTocha: rgb = cor linear * intensidade.

        struct EntradaObjeto
        {
            float4 posicaoObjeto : POSITION;
            float3 normalObjeto : NORMAL;
            float4 tangenteObjeto : TANGENT;
            float2 uv : TEXCOORD0;
            half4 cor : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct InterpoladoresObjeto
        {
            float4 posicaoTela : SV_POSITION;
            float3 posicaoMundo : TEXCOORD0;
            float2 uv : TEXCOORD1;
            half3 normalMundo : TEXCOORD2;
            #if defined(_NORMALMAP)
                half4 tangenteMundo : TEXCOORD3;
            #endif
            half neblina : TEXCOORD4;
            half4 cor : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        InterpoladoresObjeto VerticeObjeto(EntradaObjeto entrada)
        {
            InterpoladoresObjeto saida = (InterpoladoresObjeto)0;
            UNITY_SETUP_INSTANCE_ID(entrada);
            UNITY_TRANSFER_INSTANCE_ID(entrada, saida);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(saida);
            OndularObjeto(entrada.posicaoObjeto.xyz, entrada.normalObjeto, entrada.tangenteObjeto.xyz);
            saida.posicaoMundo = TransformObjectToWorld(entrada.posicaoObjeto.xyz);
            saida.posicaoTela = TransformWorldToHClip(saida.posicaoMundo);
            saida.uv = TRANSFORM_TEX(entrada.uv, _BaseMap);
            saida.cor = entrada.cor;
            saida.normalMundo = TransformObjectToWorldNormal(entrada.normalObjeto);
            #if defined(_NORMALMAP)
                saida.tangenteMundo = half4(TransformObjectToWorldDir(entrada.tangenteObjeto.xyz),
                    entrada.tangenteObjeto.w * GetOddNegativeScale());
            #endif
            saida.neblina = ComputeFogFactor(saida.posicaoTela.z);
            return saida;
        }

        void AplicarRecorte(half alfa)
        {
            #if defined(_ALPHATEST_ON)
                clip(alfa - _Recorte);
            #endif
        }

        half3 NormalObjeto(InterpoladoresObjeto entrada)
        {
            half3 normal = entrada.normalMundo;
            #if defined(_NORMALMAP)
                // Compartilha o UV da textura base. Só a variante da madeira faz esta leitura.
                half3 normalTangente = UnpackNormalScale(
                    SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, entrada.uv), _BumpScale);
                half3 bitangente = cross(normal, entrada.tangenteMundo.xyz) * entrada.tangenteMundo.w;
                normal = TransformTangentToWorld(normalTangente,
                    half3x3(entrada.tangenteMundo.xyz, bitangente, normal));
            #endif
            return NormalizeNormalPerPixel(normal);
        }

        // Profundidade e sombra não carregam tangentes nem leem texturas sem recorte.
        struct EntradaProfundidade
        {
            float4 posicaoObjeto : POSITION;
            float3 normalObjeto : NORMAL;
            #if defined(_ALPHATEST_ON)
                float2 uv : TEXCOORD0;
                half4 cor : COLOR;
            #endif
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct InterpoladoresProfundidade
        {
            float4 posicaoTela : SV_POSITION;
            #if defined(_ALPHATEST_ON)
                float2 uv : TEXCOORD0;
                half alfa : TEXCOORD1;
            #endif
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        InterpoladoresProfundidade VerticeProfundidade(EntradaProfundidade entrada)
        {
            InterpoladoresProfundidade saida = (InterpoladoresProfundidade)0;
            UNITY_SETUP_INSTANCE_ID(entrada);
            UNITY_TRANSFER_INSTANCE_ID(entrada, saida);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(saida);
            float3 tangenteIgnorada = float3(1, 0, 0);
            OndularObjeto(entrada.posicaoObjeto.xyz, entrada.normalObjeto, tangenteIgnorada);
            saida.posicaoTela = TransformObjectToHClip(entrada.posicaoObjeto.xyz);
            #if defined(_ALPHATEST_ON)
                saida.uv = TRANSFORM_TEX(entrada.uv, _BaseMap);
                saida.alfa = entrada.cor.a * _BaseColor.a;
            #endif
            return saida;
        }

        half4 FragmentoProfundidade(InterpoladoresProfundidade entrada) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(entrada);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(entrada);
            #if defined(_ALPHATEST_ON)
                AplicarRecorte(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, entrada.uv).a * entrada.alfa);
            #endif
            return entrada.posicaoTela.z;
        }
        ENDHLSL

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VerticeObjeto
            #pragma shader_feature_local_vertex _ONDULAR
            #pragma fragment FragmentoObjeto
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            half LuzEmFaixas(half incidencia)
            {
                half intervalos = clamp(floor(_Faixas + 0.5h), 2.0h, 4.0h) - 1.0h;
                half valor = saturate(incidencia) * intervalos;
                // Derivadas suavizam também a borda distante, sem textura de rampa.
                half largura = min(0.5h, max(_SuavidadeFaixas * 0.5h, fwidth(valor)));
                largura = max(largura, 0.005h);
                half transicao = smoothstep(0.5h - largura, 0.5h + largura, frac(valor));
                return (floor(valor) + transicao) / intervalos;
            }

            half4 FragmentoObjeto(InterpoladoresObjeto entrada,
                FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(entrada);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(entrada);
                half4 corBase = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, entrada.uv) * _BaseColor * entrada.cor;
                AplicarRecorte(corBase.a);
                half3 normal = NormalObjeto(entrada) * IS_FRONT_VFACE(face, 1.0h, -1.0h);
                half3 paraCamera = GetWorldSpaceNormalizeViewDir(entrada.posicaoMundo);

                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 coordenadaSombra = ComputeScreenPos(TransformWorldToHClip(entrada.posicaoMundo));
                #else
                    // Calculada por pixel para não interpolar entre cascatas diferentes.
                    float4 coordenadaSombra = TransformWorldToShadowCoord(entrada.posicaoMundo);
                #endif
                Light luz = GetMainLight(coordenadaSombra, entrada.posicaoMundo, half4(1, 1, 1, 1));
                half incidencia = saturate(dot(normal, luz.direction));
                half visibilidade = saturate(luz.distanceAttenuation * luz.shadowAttenuation);
                half difusa = LuzEmFaixas(incidencia) * visibilidade;
                half3 ambiente = max(SampleSH(normal), half3(0, 0, 0));
                half3 tinta = lerp(_CorSombra.rgb, half3(1, 1, 1), difusa);
                // Sem Additional Lights do URP: custo fixo por objeto, sem laço por pixel no celular.
                half3 cor = corBase.rgb * tinta * (ambiente + luz.color * difusa);

                half3 meioVetor = SafeNormalize(luz.direction + paraCamera);
                half suavidade = saturate(_Suavidade);
                half brilho = pow(saturate(dot(normal, meioVetor)), lerp(8.0h, 32.0h, suavidade));
                brilho *= lerp(0.025h, 0.12h, suavidade) * incidencia * visibilidade;
                half borda = 1.0h - saturate(dot(normal, paraCamera));
                borda = borda * borda * borda * _BordaForca * incidencia * visibilidade;
                cor += luz.color * (brilho + _BordaCor.rgb * borda);

                // E1c: uma luz pontual global (tocha), igual nos perfis Baixo, Médio e Alto.
                // Condição uniforme (global): raio <= 0 pula o bloco sem afetar fwidth nem custar GPU.
                UNITY_BRANCH
                if (_TochaPosicaoRaio.w > 0.0)
                {
                    float3 paraTocha = _TochaPosicaoRaio.xyz - entrada.posicaoMundo;
                    float distQuad = dot(paraTocha, paraTocha);
                    float invRaio = rcp(_TochaPosicaoRaio.w);
                    half distNormQuad = saturate((half)(distQuad * (invRaio * invRaio)));
                    half atenuacao = 1.0h - distNormQuad;
                    atenuacao *= atenuacao;
                    half3 dirTocha = (half3)(paraTocha * rsqrt(max(distQuad, 0.0001)));
                    half incTocha = saturate(dot(normal, dirTocha));
                    half difusaTocha = LuzEmFaixas(incTocha) * atenuacao;
                    cor += corBase.rgb * _TochaCor.rgb * difusaTocha;
                }

                // Derivadas FORA do branch: GRAD mantém mipmaps corretos em Vulkan/GLES3.
                float2 posicaoAbsoluta = entrada.posicaoMundo.xz + _OrigemMundo.xz;
                float2 derivadaX = ddx(entrada.posicaoMundo.xz);
                float2 derivadaY = ddy(entrada.posicaoMundo.xz);
                half dia = smoothstep(0.0h, 0.15h, (half)_SolDirecao.y);
                UNITY_BRANCH
                if (_CausticasForca > 0.0 && entrada.posicaoMundo.y < 0.0
                    && entrada.posicaoMundo.y > -8.0 && dia > 0.0h)
                {
                    float2 uvA = posicaoAbsoluta * 0.18 + frac(_Time.y * float2(0.018, 0.011));
                    float2 uvB = posicaoAbsoluta * 0.27 + frac(_Time.y * float2(-0.013, 0.016)) + float2(0.37, 0.61);
                    half desenhoA = SAMPLE_TEXTURE2D_GRAD(_TexturaCausticas, sampler_TexturaCausticas,
                        uvA, derivadaX * 0.18, derivadaY * 0.18).r;
                    half desenhoB = SAMPLE_TEXTURE2D_GRAD(_TexturaCausticas, sampler_TexturaCausticas,
                        uvB, derivadaX * 0.27, derivadaY * 0.27).r;
                    float profundidade = -entrada.posicaoMundo.y;
                    half alcance = (half)(saturate(1.0 - profundidade / 8.0) * smoothstep(0.0, 0.3, profundidade));
                    half desenho = min(desenhoA, desenhoB) * alcance * (half)_CausticasForca * dia;
                    // Luz espalhada pela água: não usar N.L nem sombra direta, inclusive sob a jangada.
                    cor += corBase.rgb * luz.color * (desenho * luz.distanceAttenuation);
                }

                return half4(MixFog(cor, entrada.neblina), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VerticeSombra
            #pragma shader_feature_local_vertex _ONDULAR
            #pragma fragment FragmentoProfundidade
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            float3 _LightDirection;
            float3 _LightPosition;

            InterpoladoresProfundidade VerticeSombra(EntradaProfundidade entrada)
            {
                UNITY_SETUP_INSTANCE_ID(entrada);
                InterpoladoresProfundidade saida = VerticeProfundidade(entrada);
                // VerticeProfundidade recebe uma cópia: deformar esta entrada uma única vez.
                float3 tangenteIgnorada = float3(1, 0, 0);
                OndularObjeto(entrada.posicaoObjeto.xyz, entrada.normalObjeto, tangenteIgnorada);
                float3 posicaoMundo = TransformObjectToWorld(entrada.posicaoObjeto.xyz);
                float3 normalMundo = TransformObjectToWorldNormal(entrada.normalObjeto);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 direcaoLuz = normalize(_LightPosition - posicaoMundo);
                #else
                    float3 direcaoLuz = _LightDirection;
                #endif
                saida.posicaoTela = TransformWorldToHClip(ApplyShadowBias(posicaoMundo, normalMundo, direcaoLuz));
                saida.posicaoTela = ApplyShadowClamping(saida.posicaoTela);
                return saida;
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
            #pragma shader_feature_local_vertex _ONDULAR
            #pragma fragment FragmentoProfundidade
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VerticeObjeto
            #pragma shader_feature_local_vertex _ONDULAR
            #pragma fragment FragmentoNormais
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            half4 FragmentoNormais(InterpoladoresObjeto entrada,
                FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(entrada);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(entrada);
                #if defined(_ALPHATEST_ON)
                    AplicarRecorte(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, entrada.uv).a
                        * _BaseColor.a * entrada.cor.a);
                #endif
                half3 normal = NormalObjeto(entrada) * IS_FRONT_VFACE(face, 1.0h, -1.0h);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 normalOctogonal = PackNormalOctQuadEncode((float3)normal);
                    half3 normalCompactada = PackFloat2To888(saturate(normalOctogonal * 0.5 + 0.5));
                    return half4(normalCompactada, 0);
                #else
                    return half4(normal, 0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
