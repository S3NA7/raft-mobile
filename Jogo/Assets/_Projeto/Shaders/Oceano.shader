// Água do mar em estilo cartoon pintado para URP 17 (Android Vulkan e OpenGL ES 3).
// M1-12: azul-petróleo profundo na média/longa distância, turquesa só no raso (M1-05) e bem perto,
// transparência perto da câmera SEM textura de profundidade (com Z-prepass para zero sobreposição),
// refração opcional no perfil Alto (meia resolução via _CameraOpaqueTexture), reflexos do céu +
// sonda de reflexo (cubemap), espuma de contato (jangada, ilhas, entulhos, rastro) e superfície vista de baixo.
//
// A conta das ondas (OndasComum.hlsl: SomarOnda / CalcularOndas) é INTOCÁVEL e idêntica à do script Ondas.cs.
Shader "Jogo/Oceano"
{
    Properties
    {
        _TexturaNormais ("Normais das marolas", 2D) = "bump" {}
        _TexturaEspuma ("Ruído da espuma", 2D) = "black" {}
        _CorEspuma ("Cor da espuma", Color) = (0.957, 1.0, 1.0, 1.0)
        _InicioEspuma ("Início da espuma nas cristas (0 a 1)", Range(0, 1)) = 0.68
        _ForcaEspumaCrista ("Força da espuma nas cristas", Range(0, 1)) = 0.78
        _ForcaEspumaContato ("Força da espuma de contato", Range(0, 1)) = 0.92
        _ForcaDetalhe ("Força das marolas", Range(0, 1.5)) = 0.42
        _EscalaDetalhe ("Escala das marolas (ciclos/m)", Float) = 0.12
        _VelocidadeDetalhe ("Velocidade das marolas", Float) = 0.045
        _DistanciaDetalhe ("Distância em que marolas somem (m)", Float) = 75.0
        _EscalaEspuma ("Escala da espuma (ciclos/m)", Float) = 0.16
        _VelocidadeEspuma ("Velocidade da espuma", Float) = 0.035
        _Brilho ("Força dos pontos cintilantes", Range(0, 2)) = 0.95
    }

    SubShader
    {
        // Transparent-100 (2900): desenha depois de todos os opacos (flutuadores, peixes, tubarão, ilhas)
        // e do Jogo/FundoSubmerso (2490), e antes de raios de sol, respingos e partículas (3000+).
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "OndasComum.hlsl"

        TEXTURE2D(_TexturaNormais);
        SAMPLER(sampler_TexturaNormais);
        TEXTURE2D(_TexturaEspuma);
        SAMPLER(sampler_TexturaEspuma);

        // Máscara dinâmica da jangada enviada pelo C# (R = dentro da jangada, G = aura borrada ~1,5 m).
        TEXTURE2D(_JangadaMascara);
        SAMPLER(sampler_JangadaMascara);

        // Máscara da costa da ilha mais próxima (M1-05, enviada pelo AguaGlobais).
        // R = altura do terreno em [-4, +2] m mapeada para [0, 1] (nível do mar y = 0 -> 4/6; mar aberto = 0).
        TEXTURE2D(_MascaraIlhaTex);
        SAMPLER(sampler_MascaraIlhaTex);

        // Mesmo CBUFFER em todos os passes: mantém SRP Batcher 100% ativo.
        CBUFFER_START(UnityPerMaterial)
            half4 _CorEspuma;
            half  _InicioEspuma;
            half  _ForcaEspumaCrista;
            half  _ForcaEspumaContato;
            half  _ForcaDetalhe;
            float _EscalaDetalhe;
            float _VelocidadeDetalhe;
            float _DistanciaDetalhe;
            float _EscalaEspuma;
            float _VelocidadeEspuma;
            half  _Brilho;
        CBUFFER_END

        // Cores da hora do dia enviadas pelo CicloDia e pelo sistema submerso (nunca declarar em Properties).
        half4 _AguaRasa;         // cristas / raso da paleta
        half4 _AguaFunda;        // vales / mar fundo da paleta
        half4 _HorizonteCor;     // horizonte e neblina do céu
        half4 _AguaSubmersaCor;  // cor submersa da superfície vista de baixo
        half4 _CeuTopo;          // topo do céu para reflexos analíticos
        half4 _CeuMeio;          // meio do céu para reflexos analíticos
        half4 _NuvemClara;       // nuvens para reflexo sutil
        float _NuvemCobertura;
        float _AguaUsarRefracao; // 1 só quando o perfil URP tem Opaque Texture ligado (Alto); 0 no Médio/Baixo
        float4 _AguaPlanoContato; // A3: mesma interface da lente em LinhaDagua e FundoSubmerso
        float _CameraProfundidadeAgua;
        float _GotasLenteForca;

        // Ilha mais próxima no espaço atual da cena: xyz = centro no mundo, w = raio da praia (0 = sem ilha).
        float4 _IlhaPosicaoRaio;
        // Máscara da costa da ilha mais próxima (M1-05): xy = centro (cx, cz), z = 1/(2*meioLado), w = 1 se ativa.
        float4 _MascaraIlhaBounds;

        // Jangada e entulhos no espaço atual da cena (P2-05).
        float4x4 _JangadaMundoParaMascara;
        float    _JangadaAtiva;
        float4   _JangadaVelocidade; // xz = velocidade (m/s), w = módulo
        float4   _JangadaCentro;     // xz = centro no mundo, w = meio comprimento da jangada (m)
        half4    _SolBrilhoCor;      // cor do brilho do sol (CicloDia): dourada no pôr do sol
        float    _SolBrilho;         // força do brilho do sol (CicloDia): 0 na tempestade e à noite
        float4   _SolDirecao;        // direção PARA o sol (CicloDia), mesmo abaixo do horizonte
        float4   _LuaDirecao;        // direção PARA a lua (CicloDia)
        half4    _LuaCor;            // cor da lua (CicloDia)
        float4   _Entulhos[12];      // xyz = posição no mundo, w = raio (0 = vazio)
        float    _EntulhosQuantidade;

        struct Attributes
        {
            float4 positionOS : POSITION;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float  fogFactor  : TEXCOORD1;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        // Vertex shader único compartilhado entre DepthPrepass e ForwardLit (profundidade idêntica).
        Varyings vert(Attributes IN)
        {
            Varyings OUT;
            UNITY_SETUP_INSTANCE_ID(IN);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

            float3 posicao = TransformObjectToWorld(IN.positionOS.xyz);
            float altura;
            float3 normal;
            CalcularOndas(posicao, altura, normal);
            posicao.y += altura;

            OUT.positionWS = posicao;
            OUT.positionCS = TransformWorldToHClip(posicao);
            OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
            return OUT;
        }

        // Amostra a máscara da jangada no LOD 0 (seguro dentro de desvios em Vulkan e GLES3).
        // Retorna (0, 0) fora da jangada ou quando ela está inativa.
        half2 AmostrarMascaraJangada(float3 posicaoMundo)
        {
            if (_JangadaAtiva < 0.5)
                return half2(0.0h, 0.0h);

            float2 uv = mul(_JangadaMundoParaMascara, float4(posicaoMundo, 1.0)).xy;
            if (uv.x <= 0.0 || uv.x >= 1.0 || uv.y <= 0.0 || uv.y >= 1.0)
                return half2(0.0h, 0.0h);

            return SAMPLE_TEXTURE2D_LOD(_JangadaMascara, sampler_JangadaMascara, uv, 0).rg;
        }
        // A3: a face superior rasante encobria os raios já submersos com alpha 0,96.
        // Recorta só essa face; a face inferior continua sendo a saída da água.
        // Mesmo recorte nos dois passes: não deixa profundidade invisível contra partículas.
        void RecortarSuperficieNaLente(float3 posicaoMundo, bool frente)
        {
            UNITY_BRANCH
            if (frente && _CameraProfundidadeAgua > -1.35 && _AguaPlanoContato.w > 0.0)
            {
                float3 raio = posicaoMundo - _WorldSpaceCameraPos;
                float3 contato = _WorldSpaceCameraPos + raio *
                    (_AguaPlanoContato.w / max(dot(raio, _AguaPlanoContato.xyz), 0.0001));
                clip(contato.y - AlturaOndaEm(contato.xz));
            }
        }
        ENDHLSL

        // Passe 1: pre-pass de profundidade só na superfície do mar (sem cor, sem texturas de marola/espuma).
        // Evita sobreposição de ondas atrás de cristas e elimina overdraw do passe de cor no celular.
        Pass
        {
            Name "DepthPrepass"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment fragPrepass

            half4 fragPrepass(Varyings IN, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                RecortarSuperficieNaLente(IN.positionWS, IS_FRONT_VFACE(face, true, false));
                half2 mascaraJangada = AmostrarMascaraJangada(IN.positionWS);
                clip(0.5h - mascaraJangada.r);
                return 0;
            }
            ENDHLSL
        }

        // Passe 2: superfície da água com transparência perto da câmera, azul-petróleo fundo,
        // reflexos (céu + sonda cubemap), espuma de contato e refração opcional no perfil Alto.
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            // Calcula a normal fina das marolas em 2 camadas deslizando e mistura (whiteout) sobre a normal da onda.
            // Custo: 2 leituras de textura (_TexturaNormais).
            half3 CalcularNormalComDetalhe(float3 normalOnda, float2 posMundoAbs, half fadeDetalhe)
            {
                half forca = _ForcaDetalhe * fadeDetalhe;
                float deslocTempo = _OndaTempo * _VelocidadeDetalhe;

                float2 uv1 = posMundoAbs * _EscalaDetalhe + frac(float2(0.85, 0.52) * deslocTempo);
                float2 uv2 = posMundoAbs * (_EscalaDetalhe * 1.63) + frac(float2(-0.48, 0.88) * (deslocTempo * 1.25)) + float2(0.37, 0.61);

                half3 nDet1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_TexturaNormais, sampler_TexturaNormais, uv1), forca);
                half3 nDet2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_TexturaNormais, sampler_TexturaNormais, uv2), forca * 0.75h);

                // Whiteout blend das duas camadas de detalhe (Z para cima no espaço tangente)
                half3 nDetalhe = normalize(half3(nDet1.xy + nDet2.xy, nDet1.z * nDet2.z));

                // Whiteout blend sobre a normal analítica das ondas (Y para cima no mundo)
                half3 nBase = (half3)normalOnda;
                return normalize(half3(nBase.x + nDetalhe.x, nBase.y * nDetalhe.z, nBase.z + nDetalhe.y));
            }

            half4 frag(Varyings IN, FRONT_FACE_TYPE faceFrente : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                RecortarSuperficieNaLente(IN.positionWS, IS_FRONT_VFACE(faceFrente, true, false));

                // -----------------------------------------------------------------
                // 1. Recorte interno da jangada (P2-05): impede ondas no convés
                // -----------------------------------------------------------------
                half2 mascaraJangada = AmostrarMascaraJangada(IN.positionWS);
                clip(0.5h - mascaraJangada.r);

                // -----------------------------------------------------------------
                // 2. Onda exata por pixel + marolas em 2 camadas
                // -----------------------------------------------------------------
                float alturaOnda;
                float3 normalOnda;
                CalcularOndas(IN.positionWS, alturaOnda, normalOnda);

                float3 vetorCamera = _WorldSpaceCameraPos.xyz - IN.positionWS;
                float distCamera = length(vetorCamera);
                float3 v = vetorCamera / max(distCamera, 1e-4);

                float2 posMundoAbs = IN.positionWS.xz + _OrigemMundo.xz;
                // Derivadas calculadas antes do desvio de face para amostrar espuma com GRAD sem aviso em GLES3/Vulkan.
                float2 dPosX = ddx(posMundoAbs);
                float2 dPosY = ddy(posMundoAbs);
                float distDetalhe = max(_DistanciaDetalhe, 1.0);
                half fadeDetalhe = 1.0h - (half)smoothstep(distDetalhe * 0.35, distDetalhe, distCamera);

                half3 n = CalcularNormalComDetalhe(normalOnda, posMundoAbs, fadeDetalhe);
                Light sol = GetMainLight();

                bool vendoPorCima = IS_FRONT_VFACE(faceFrente, true, false);

                // -----------------------------------------------------------------
                // 3. Superfície vista de baixo (P2-07 + M1-12): janela de Snell azul-petróleo + manchas de luz + sol
                // -----------------------------------------------------------------
                if (!vendoPorCima)
                {
                    half3 corSubBase = CorDispersaoSubmersa(_AguaFunda.rgb, _AguaRasa.rgb);
                    half3 corPetroleoBaixo = CorAguaPetroleo(_AguaFunda.rgb, _AguaRasa.rgb);

                    // Ângulo do raio olhando para cima contra a normal ondulada da superfície
                    float3 dirRaio = -v;
                    half cosAngulo = saturate((half)dot((float3)n, dirRaio));

                    // Dentro da janela de Snell o céu refrata e clareia; em ângulo raso ocorre reflexão interna escura
                    half janelaCeu = smoothstep(0.30h, 0.78h, cosAngulo);
                    half3 corInterna = corPetroleoBaixo * 0.58h;

                    half temCeuBaixo = step(0.001h, dot(_CeuMeio.rgb, half3(1.0h, 1.0h, 1.0h)));
                    half3 corCeuJanela = lerp(_HorizonteCor.rgb, _CeuMeio.rgb, temCeuBaixo * 0.55h);
                    half3 ceuFiltrado = corCeuJanela * half3(0.56h, 0.92h, 0.96h);
                    half3 corJanela = lerp(corSubBase * 1.15h, max(corSubBase * 1.28h, ceuFiltrado), 0.48h);
                    half3 corBaixo = lerp(corInterna, corJanela, janelaCeu);

                    // Manchas suaves de luz refratada pelas marolas na superfície vista por baixo
                    half brilhoMarolaBaixo = saturate(dot(n.xz, n.xz) * 5.0h) * janelaCeu;
                    corBaixo += ceuFiltrado * (brilhoMarolaBaixo * 0.16h);

                    // Janela do sol: brilho claro e ondulado pela normal com detalhe
                    float3 dirRefratado = normalize(dirRaio + float3(n.x, 0.0, n.z) * 0.45);
                    half alinhamentoSol = saturate((half)dot(dirRefratado, sol.direction));
                    half s2  = alinhamentoSol * alinhamentoSol;
                    half s4  = s2 * s2;
                    half s8  = s4 * s4;
                    half s16 = s8 * s8;
                    half s32 = s16 * s16;

                    half intensidadeLuzBaixo = saturate(dot(sol.color, half3(0.2126h, 0.7152h, 0.0722h)));
                    half haloSolBaixo = (s4 * 0.32h + s16 * 0.72h + s32 * 1.18h) * (0.25h + 0.75h * janelaCeu);
                    half3 corSolBaixo = lerp(half3(0.72h, 0.98h, 0.96h), min(sol.color, half3(1.4h, 1.4h, 1.4h)), 0.45h);
                    corBaixo += corSolBaixo * (haloSolBaixo * intensidadeLuzBaixo * 1.12h);

                    // Névoa submersa coerente (~15-25 m de visibilidade) + MixFog do CicloDia
                    half fatorNevoaBaixo = 1.0h - (half)exp(-distCamera * 0.075);
                    corBaixo = lerp(corBaixo, corSubBase * 0.85h, fatorNevoaBaixo * 0.75h);
                    corBaixo = MixFog(corBaixo, IN.fogFactor);
                    return half4(corBaixo, 1.0h);
                }

                // -----------------------------------------------------------------
                // 4. Textura de espuma em 2 camadas (P2-01)
                // -----------------------------------------------------------------
                float deslocEspuma = _OndaTempo * _VelocidadeEspuma;
                float2 uvEsp1 = posMundoAbs * _EscalaEspuma + frac(float2(0.72, 0.38) * deslocEspuma);
                float2 uvEsp2 = posMundoAbs * (_EscalaEspuma * 1.57) + frac(float2(-0.55, 0.79) * (deslocEspuma * 1.18)) + float2(0.41, 0.23);

                half2 espA = SAMPLE_TEXTURE2D_GRAD(_TexturaEspuma, sampler_TexturaEspuma, uvEsp1, dPosX * _EscalaEspuma, dPosY * _EscalaEspuma).rg;
                half2 espB = SAMPLE_TEXTURE2D_GRAD(_TexturaEspuma, sampler_TexturaEspuma, uvEsp2, dPosX * (_EscalaEspuma * 1.57), dPosY * (_EscalaEspuma * 1.57)).rg;

                // R = manchas arredondadas cartoon, G = ruído fino (bordas e pontos cintilantes)
                half espumaMancha = espA.r * 0.60h + espB.r * 0.40h;
                half espumaRuidoFino = espA.g * 0.55h + espB.g * 0.45h;

                // -----------------------------------------------------------------
                // 5. Cor da água (M1-12): azul-petróleo profundo na média/longa distância;
                //    turquesa só no raso (máscara M1-05) e bem perto nas cristas iluminadas
                // -----------------------------------------------------------------
                half tOnda = saturate((half)(alturaOnda / max(_OndaAmplitudeTotal, 0.01) * 0.5 + 0.5));
                half ndotv = saturate((half)dot((float3)n, v));
                half diaPeloSol = smoothstep(-0.08h, 0.25h, (half)_SolDirecao.y);

                half3 corPetroleo = CorAguaPetroleo(_AguaFunda.rgb, _AguaRasa.rgb);
                half3 corCrista = CorAguaCrista(_AguaFunda.rgb, _AguaRasa.rgb);

                // Base azul-petróleo profunda; as cristas abrem um pouco para azul-petróleo iluminado
                half fatorCor = saturate(tOnda * 0.52h + (1.0h - ndotv) * 0.06h);
                half3 cor = lerp(corPetroleo, corCrista, fatorCor);

                // Turquesa sutil BEM PERTO da câmera (translucidez nas cristas com sol; sem "piscina" em volta da jangada)
                half pertoCamera = 1.0h - (half)smoothstep(2.0, 14.0, distCamera);
                half3 corTurquesaPerto = lerp(corCrista, _AguaRasa.rgb * half3(0.42h, 0.72h, 0.68h), 0.55h);
                half sssCrista = saturate(tOnda * 0.75h + 0.15h) * diaPeloSol;
                cor = lerp(cor, corTurquesaPerto, pertoCamera * sssCrista * 0.30h);

                // Média e longa distância (14 a 160 m): puxa ainda mais para o azul-petróleo fundo
                half mediaDistancia = (half)smoothstep(12.0, 38.0, distCamera);
                cor = lerp(cor, corPetroleo * 0.88h, mediaDistancia * 0.52h);

                // Água rasa e espuma na costa da ilha (M1-05: máscara real em 1 leitura; fallback por raio se w = 0)
                half espumaIlha = 0.0h;
                half pesoRasoIlha = 0.0h;
                if (_MascaraIlhaBounds.w > 0.5)
                {
                    float2 uvCosta = (IN.positionWS.xz - _MascaraIlhaBounds.xy) * _MascaraIlhaBounds.z + 0.5;
                    if (uvCosta.x > 0.0 && uvCosta.x < 1.0 && uvCosta.y > 0.0 && uvCosta.y < 1.0)
                    {
                        half mascaraCosta = SAMPLE_TEXTURE2D_LOD(_MascaraIlhaTex, sampler_MascaraIlhaTex, uvCosta, 0).r;
                        if (mascaraCosta > 0.002h)
                        {
                            // Altura do terreno em [-4, +2] m e profundidade real da água sob a superfície da onda.
                            half alturaTerreno = mascaraCosta * 6.0h - 4.0h;
                            half profundidade = (half)alturaOnda - alturaTerreno;

                            // Água rasa turquesa -> mar azul-petróleo guiada pela profundidade real.
                            half profCor = max(profundidade, 0.0h);
                            half pesoRaso = (1.0h - smoothstep(0.05h, 3.4h, profCor)) * smoothstep(0.0h, 0.14h, mascaraCosta);
                            pesoRaso *= (0.60h + 0.40h * pesoRaso);
                            pesoRasoIlha = pesoRaso;

                            half claridadePaleta = saturate(max(_AguaRasa.r, max(_AguaRasa.g, _AguaRasa.b)) * 1.4h);
                            half3 cianoRaso = half3(0.32h, 0.78h, 0.74h) * lerp(0.28h, 1.0h, claridadePaleta);
                            half3 corRasaIlha = lerp(_AguaRasa.rgb * 0.78h, cianoRaso, lerp(0.25h, 0.55h, diaPeloSol));
                            cor = lerp(cor, corRasaIlha, pesoRaso * 0.82h);

                            // Espuma seguindo o contorno real da praia (só na faixa costeira imediata).
                            if (profundidade < 1.45h)
                            {
                                half vaivem = (half)sin(_OndaTempo * 1.55 + (float)espumaRuidoFino * 3.2) * 0.08h;
                                half profEspuma = profundidade + vaivem;

                                // Colar colado na linha d'água (profundidade ~ 0; Z-buffer recorta atrás da areia).
                                half margemBeira = 0.42h + (espumaMancha - 0.5h) * 0.30h;
                                half perfilBeira = (1.0h - smoothstep(0.02h, margemBeira, profEspuma))
                                                 * smoothstep(-0.35h, -0.05h, profundidade);
                                half espumaBeira = perfilBeira * smoothstep(0.14h, 0.52h, espumaMancha * 0.65h + espumaRuidoFino * 0.35h + 0.36h);

                                // Marola de arrebentação correndo no raso em direção à areia.
                                half cristaOnda = 0.5h + 0.5h * (half)sin((float)profundidade * 6.8 + _OndaTempo * 1.85 + (float)espumaRuidoFino * 2.4);
                                half envelopeRaso = smoothstep(0.08h, 0.30h, profundidade)
                                                  * (1.0h - smoothstep(0.65h, 1.35h, profundidade));
                                half ruidoQuebra = espumaMancha * 0.60h + espumaRuidoFino * 0.40h;
                                half faixaOnda = envelopeRaso * smoothstep(0.58h, 0.88h, cristaOnda * (0.45h + ruidoQuebra * 0.75h));

                                espumaIlha = saturate(max(espumaBeira, faixaOnda * 0.72h));
                            }
                        }
                    }
                }
                else if (_IlhaPosicaoRaio.w > 0.01)
                {
                    float distCentroIlha = length(IN.positionWS.xz - _IlhaPosicaoRaio.xz);
                    float distPraia = distCentroIlha - _IlhaPosicaoRaio.w;

                    if (distPraia < 26.0)
                    {
                        half pesoRaso = 1.0h - (half)smoothstep(0.0, 25.0, max(distPraia, 0.0));
                        pesoRaso *= (0.65h + 0.35h * pesoRaso);
                        pesoRasoIlha = pesoRaso * 0.8h;

                        half claridadePaleta = saturate(max(_AguaRasa.r, max(_AguaRasa.g, _AguaRasa.b)) * 1.4h);
                        half3 cianoRaso = half3(0.32h, 0.78h, 0.74h) * lerp(0.28h, 1.0h, claridadePaleta);
                        half3 corRasaIlha = lerp(_AguaRasa.rgb * 0.78h, cianoRaso, lerp(0.25h, 0.55h, diaPeloSol));
                        cor = lerp(cor, corRasaIlha, pesoRaso * 0.82h);

                        if (distPraia < 4.5)
                        {
                            float distPraiaClamp = max(distPraia, -1.5);
                            half bordaAreia = (1.0h - (half)smoothstep(-0.25, 2.5, distPraiaClamp + (espumaMancha - 0.5h) * 1.4h))
                                            * (half)smoothstep(-1.5, -0.15, distPraia);
                            half espumaBeira = bordaAreia * smoothstep(0.15h, 0.55h, espumaMancha + 0.35h);

                            half ondaPraia = 0.5h + 0.5h * (half)sin(_OndaTempo * 1.4 - distPraiaClamp * 1.35 + espumaRuidoFino * 2.5h);
                            half faixaExterna = (1.0h - (half)smoothstep(0.8, 4.0, distPraiaClamp))
                                              * (half)smoothstep(0.1, 1.0, distPraiaClamp)
                                              * smoothstep(0.55h, 0.85h, ondaPraia * espumaMancha);

                            espumaIlha = saturate(espumaBeira + faixaExterna * 0.65h);
                        }
                    }
                }

                // Sombreamento suave das encostas das ondas
                half luz = (half)dot((float3)n, sol.direction) * 0.5h + 0.5h;
                cor *= lerp(0.76h, 1.08h, luz);

                // -----------------------------------------------------------------
                // 5b. Reflexos (M1-12): céu analítico + sonda de reflexo (cubemap) via Fresnel
                // -----------------------------------------------------------------
                float3 refletido = reflect(-v, (float3)n);
                half ry = saturate((half)max(refletido.y, 0.0));

                half temCeuGlobal = step(0.001h, dot(_CeuTopo.rgb + _CeuMeio.rgb, half3(1.0h, 1.0h, 1.0h)));
                half3 ceuMeio = lerp(_HorizonteCor.rgb, _CeuMeio.rgb, temCeuGlobal);
                half3 ceuTopo = lerp(_HorizonteCor.rgb, _CeuTopo.rgb, temCeuGlobal);
                half3 corCeuRefletido = lerp(_HorizonteCor.rgb, ceuMeio, smoothstep(0.0h, 0.28h, ry));
                corCeuRefletido = lerp(corCeuRefletido, ceuTopo, smoothstep(0.18h, 0.88h, ry));

                // Nuances suaves de nuvem refletida nas marolas
                half coberturaNuvem = saturate((half)_NuvemCobertura);
                half nuvemRefl = smoothstep(0.45h, 0.82h, espumaMancha) * coberturaNuvem * smoothstep(0.04h, 0.35h, ry) * 0.32h;
                corCeuRefletido = lerp(corCeuRefletido, _NuvemClara.rgb, nuvemRefl * temCeuGlobal);

                // Sonda de reflexo (cubemap): se houver ReflectionProbe ativa na cena, entra nos reflexos;
                // se não houver sonda (preto), cai limpo no céu analítico sem sujar a cor.
                half4 probeEncoded = SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, refletido, 1.2h);
                half3 corProbe = DecodeHDREnvironment(probeEncoded, unity_SpecCube0_HDR);
                half temProbe = saturate(max(corProbe.r, max(corProbe.g, corProbe.b)) * 8.0h);
                half3 corReflexo = lerp(corCeuRefletido, corProbe, temProbe * 0.85h);

                // Fresnel (Schlick sem pow): baixo olhando de cima (mostra profundidade/transparência),
                // alto em ângulo raso (reflexos nítidos das marolas e emenda no horizonte).
                half invNdotV = 1.0h - ndotv;
                half fresnel2 = invNdotV * invNdotV;
                half fresnel4 = fresnel2 * fresnel2;
                half fresnel = saturate(0.03h + 0.78h * fresnel4);
                cor = lerp(cor, corReflexo, fresnel * 0.82h);

                // -----------------------------------------------------------------
                // 6. Espuma (P2-01 + P2-05 + M1-12): cristas discretas, jangada, entulhos, ilha e rastro
                // -----------------------------------------------------------------

                // 6a. Espuma em renda nas cristas das ondas (discreta: mar azul-petróleo com pouco branco)
                half iniCrista = max(_InicioEspuma - 0.10h, 0.0h);
                half fimCrista = max(min(_InicioEspuma + 0.22h, 1.0h), iniCrista + 0.05h);
                half mascaraCrista = smoothstep(iniCrista, fimCrista, tOnda)
                                   * smoothstep(0.02h, 0.12h, (half)_OndaAmplitudeTotal);
                half ruidoRenda = espumaMancha * 0.4h + espumaRuidoFino * 0.6h;
                half nivelRenda = lerp(0.58h, 0.48h, mascaraCrista);
                half larguraRenda = max((half)fwidth(ruidoRenda) * (1.0h + mascaraCrista), 0.008h);
                half renda = 1.0h - smoothstep(larguraRenda * 0.5h, larguraRenda * 1.6h, abs(ruidoRenda - nivelRenda));
                renda *= 1.0h - (half)smoothstep(18.0, 55.0, distCamera);
                renda *= smoothstep(0.38h, 0.76h, espB.g + mascaraCrista * 0.2h);
                half espumaCrista = saturate(renda * mascaraCrista) * _ForcaEspumaCrista * 0.55h;

                // 6b. Anel de espuma em volta da jangada (fora dela, usando canal G borrado)
                half espumaJangada = 0.0h;
                if (mascaraJangada.g > 0.01h)
                {
                    half aura = mascaraJangada.g;
                    half envelopeJangada = smoothstep(0.28h, 0.54h, aura);
                    half ruidoJangada = espumaMancha * 0.62h + espumaRuidoFino * 0.38h;
                    half pulsoJangada = 0.5h + 0.5h * (half)sin(_OndaTempo * 2.1 + ruidoJangada * 3.0h);

                    half limiarJangada = lerp(0.96h, 0.50h, smoothstep(0.28h, 0.72h, aura));
                    half faixaAnimada = smoothstep(limiarJangada - 0.15h, limiarJangada + 0.15h, ruidoJangada + pulsoJangada * 0.09h);
                    half renteTabuas = smoothstep(0.54h, 0.78h, aura) * smoothstep(0.26h, 0.58h, ruidoJangada + 0.28h);

                    espumaJangada = saturate(max(faixaAnimada * envelopeJangada, renteTabuas)) * 0.85h;
                }

                // 6c. Anel de espuma em volta dos entulhos (máx. 12)
                half espumaEntulho = 0.0h;
                int qtdEntulhos = min((int)(_EntulhosQuantidade + 0.5), 12);
                for (int i = 0; i < 12; i++)
                {
                    if (i >= qtdEntulhos) break;

                    float4 ent = _Entulhos[i];
                    float raio = ent.w;
                    if (raio <= 0.001) continue;

                    float2 delta = IN.positionWS.xz - ent.xz;
                    float raioExterno = raio + 0.48;
                    float dist2 = dot(delta, delta);
                    if (dist2 >= raioExterno * raioExterno) continue;

                    float dist = sqrt(dist2);
                    float distBorda = dist - raio * 0.82;
                    half perfil = (1.0h - (half)smoothstep(0.0, 0.42, distBorda))
                                * (half)smoothstep(-raio * 0.45, 0.05, distBorda);
                    half ruidoAnel = espumaMancha * 0.55h + espumaRuidoFino * 0.45h;
                    half anel = smoothstep(0.42h, 0.78h, perfil * (0.32h + ruidoAnel * 1.0h));
                    half pulsoEntulho = 0.5h + 0.5h * (half)sin(_OndaTempo * 1.6 + dot(ent.xz, float2(0.37, 0.29)) * 3.0);
                    anel *= smoothstep(0.15h, 0.85h, pulsoEntulho);
                    espumaEntulho = max(espumaEntulho, anel * 0.55h);
                }

                // 6d. Rastro em V atrás da jangada quando ela anda
                half espumaRastro = 0.0h;
                if (_JangadaAtiva > 0.5 && _JangadaVelocidade.w > 0.4)
                {
                    float vel2 = dot(_JangadaVelocidade.xz, _JangadaVelocidade.xz);
                    if (vel2 > 1e-5)
                    {
                        float2 dirAtras = -(_JangadaVelocidade.xz * rsqrt(vel2));
                        float2 dirLado = float2(-dirAtras.y, dirAtras.x);
                        float2 rel = IN.positionWS.xz - _JangadaCentro.xz;

                        float atras = dot(rel, dirAtras);
                        float meioComp = max(_JangadaCentro.w, 1.0);
                        float compRastro = meioComp * 4.0;

                        if (atras > meioComp * 0.2 && atras < compRastro)
                        {
                            float lado = abs(dot(rel, dirLado));
                            float meiaLargura = meioComp * 0.85 + atras * 0.40;

                            if (lado < meiaLargura * 1.35)
                            {
                                float tRastro = saturate((atras - meioComp * 0.4) / max(compRastro - meioComp * 0.4, 1.0));
                                float ladoNorm = lado / max(meiaLargura, 0.5);

                                half bracosV = 1.0h - (half)smoothstep(0.05, 0.42, abs(ladoNorm - 0.82));
                                half miolo = (1.0h - (half)smoothstep(0.0, 0.85, ladoNorm))
                                           * (1.0h - (half)smoothstep(0.0, 0.70, tRastro)) * 0.35h;

                                half fadeEntrada = (half)smoothstep(meioComp * 0.25, meioComp * 1.05, atras);
                                half fadeSaida = 1.0h - (half)smoothstep(0.15, 1.0, tRastro);
                                fadeSaida *= fadeSaida;

                                half formaRastro = max(bracosV, miolo) * fadeEntrada * fadeSaida;
                                half nivelRastro = lerp(0.62h, 0.50h, saturate(formaRastro));
                                half rendaRastro = 1.0h - smoothstep(larguraRenda * 0.5h, larguraRenda * 1.8h, abs(ruidoRenda - nivelRastro));
                                rendaRastro *= smoothstep(0.30h, 0.70h, espB.g + formaRastro * 0.25h);
                                rendaRastro *= 1.0h - (half)smoothstep(25.0, 70.0, distCamera);
                                half mascaraRastro = rendaRastro * smoothstep(0.12h, 0.50h, formaRastro);

                                half forcaVel = saturate((half)((_JangadaVelocidade.w - 0.4) / 1.6));
                                espumaRastro = mascaraRastro * forcaVel * 0.85h;
                            }
                        }
                    }
                }

                // Combina espumas e adapta a claridade à hora do dia
                half claridadeLuz = max(smoothstep(0.30h, 0.90h, dot(sol.color, half3(0.2126h, 0.7152h, 0.0722h))), diaPeloSol * 0.8h);
                half espumaContato = max(max(espumaJangada, espumaEntulho), max(espumaIlha, espumaRastro))
                                   * _ForcaEspumaContato * lerp(0.55h, 1.0h, claridadeLuz);
                half espumaTotal = saturate(max(espumaCrista, espumaContato));

                half3 corEspumaNoite = corCrista * 1.5h + half3(0.03h, 0.05h, 0.09h);
                half3 corEspumaHora = lerp(corEspumaNoite, _CorEspuma.rgb * lerp(0.85h, 1.0h, claridadeLuz), claridadeLuz);
                cor = lerp(cor, corEspumaHora, espumaTotal * lerp(0.7h, 1.0h, claridadeLuz));

                // -----------------------------------------------------------------
                // 7. Brilho do sol em pequenos pontos cintilantes estilizados (P2-01)
                // -----------------------------------------------------------------
                half intensidadeLuz = dot(sol.color, half3(0.2126h, 0.7152h, 0.0722h));
                half fatorSolDia = smoothstep(0.28h, 0.65h, intensidadeLuz);

                if (fatorSolDia > 0.005h && _Brilho > 0.005h)
                {
                    float3 meio = normalize(sol.direction + v);
                    half ndoth = saturate((half)dot((float3)n, meio));

                    half s2   = ndoth * ndoth;
                    half s4   = s2 * s2;
                    half s8   = s4 * s4;
                    half s16  = s8 * s8;
                    half s32  = s16 * s16;
                    half s64  = s32 * s32;
                    half s128 = s64 * s64;

                    half produtoCintilacao = espA.g * espB.g;
                    half limiarPonto = lerp(0.62h, 0.48h, s64);
                    half pontos = smoothstep(limiarPonto, limiarPonto + 0.08h, produtoCintilacao);

                    half faixaSol = smoothstep(0.15h, 0.85h, s32);
                    half brilho = (pontos * faixaSol * 1.25h + s128 * smoothstep(0.28h, 0.48h, produtoCintilacao) * 0.60h);

                    half fadeCintilacao = 1.0h - (half)smoothstep(distDetalhe * 0.5, distDetalhe * 1.4, distCamera);
                    half3 corBrilho = min(sol.color, half3(1.3h, 1.3h, 1.3h));
                    half solAparente = smoothstep(0.05h, 0.25h, (half)_SolBrilho);
                    cor += corBrilho * (brilho * _Brilho * fatorSolDia * solAparente * fadeCintilacao * (1.0h - espumaTotal * 0.85h));
                }

                // -----------------------------------------------------------------
                // 8. Caminho de brilho na água: sol baixo (pôr do sol / manhã) e luar
                // -----------------------------------------------------------------
                {
                    half fadeCaminho = (1.0h - (half)smoothstep(140.0, 185.0, distCamera)) * (1.0h - espumaTotal * 0.7h);

                    float3 paraSol = normalize(_SolDirecao.xyz + float3(0.0, 1e-4, 0.0));
                    half solBaixo = (1.0h - smoothstep(0.12h, 0.40h, (half)paraSol.y)) * smoothstep(-0.03h, 0.02h, (half)paraSol.y);
                    if (solBaixo > 0.001h)
                    {
                        half s = saturate((half)dot(refletido, paraSol));
                        half s2 = s * s; half s4 = s2 * s2; half s8 = s4 * s4; half s16 = s8 * s8; half s32 = s16 * s16;
                        half pontos = smoothstep(0.20h, 0.38h, espA.g * espB.g + s8 * 0.18h);
                        half caminhoSol = s8 * 0.10h + s16 * pontos * 0.55h + s32 * 0.45h;
                        cor += _SolBrilhoCor.rgb * (caminhoSol * solBaixo * fadeCaminho);
                    }

                    float3 paraLua = normalize(_LuaDirecao.xyz + float3(0.0, 1e-4, 0.0));
                    half luaNoCeu = smoothstep(0.02h, 0.15h, (half)paraLua.y) * (1.0h - smoothstep(-0.10h, 0.05h, (half)paraSol.y));
                    if (luaNoCeu > 0.001h)
                    {
                        half l = saturate((half)dot(refletido, paraLua));
                        half l2 = l * l; half l4 = l2 * l2; half l8 = l4 * l4; half l16 = l8 * l8; half l32 = l16 * l16;
                        half pontosLua = smoothstep(0.24h, 0.40h, espA.g * espB.g + l16 * 0.2h);
                        half caminhoLua = l32 * 0.5h + l16 * pontosLua * 0.75h;
                        cor += _LuaCor.rgb * (caminhoLua * luaNoCeu * 0.6h * fadeCaminho);
                    }
                }

                // -----------------------------------------------------------------
                // 9. Transparência perto da câmera (SEM textura de profundidade) +
                //    Refração opcional no perfil Alto (meia resolução via _CameraOpaqueTexture)
                // -----------------------------------------------------------------
                half fatorDistOpaco = (half)smoothstep(3.0, 20.0, distCamera);
                // Em ângulo rasante (crista perto/acima do horizonte), fecha opacidade para não vazar céu atrás.
                half fatorHorizonte = 1.0h - (half)smoothstep(0.05, 0.28, v.y);
                // Ao nadar, abre a crista próxima; a distância continua fechando o mar.
                half pertoDaLinha = 1.0h - (half)smoothstep(0.15, 0.75, abs(_CameraProfundidadeAgua));
                half alphaBase = lerp(0.32h, 0.96h, max(fatorDistOpaco,
                    fatorHorizonte * (1.0h - pertoDaLinha * 0.65h)));
                // No raso da ilha (M1-05), a água fica mais transparente perto da areia molhada.
                alphaBase *= lerp(1.0h, 0.42h, pesoRasoIlha);
                half alpha = saturate(max(alphaBase,
                    fresnel * 1.12h * (1.0h - pertoDaLinha * (1.0h - fatorDistOpaco) * 0.35h)));
                alpha = saturate(lerp(alpha, 1.0h, espumaTotal));

                cor = MixFog(cor, IN.fogFactor);

                UNITY_BRANCH
                if (_AguaUsarRefracao > 0.5 && alpha < 0.985h)
                {
                    float2 uvTela = GetNormalizedScreenSpaceUV(IN.positionCS.xy);
                    half fadeRefr = (1.0h - fatorDistOpaco) * (1.0h - espumaTotal) * (1.0h - mascaraJangada.g * 0.85h);
                    float2 desloc = float2(n.x, n.z) * (0.012 * (float)fadeRefr * (float)(1.0h - alpha));
                    // Filme de água ao sair: reutiliza esta refração, sem cópia de tela adicional.
                    desloc += float2(sin(uvTela.y * 24.0 + _OndaTempo * 2.0),
                        cos(uvTela.x * 21.0 - _OndaTempo)) * (0.0012 * _GotasLenteForca);
                    float2 margemBorda = saturate(min(uvTela, 1.0 - uvTela) * 14.0);
                    desloc *= min(margemBorda.x, margemBorda.y);
                    half3 corFundoRefr = SampleSceneColor(saturate(uvTela + desloc));
                    cor = lerp(corFundoRefr, cor, alpha);
                    return half4(cor, 1.0h);
                }

                return half4(cor, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
