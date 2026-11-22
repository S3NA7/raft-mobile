// Água do mar em estilo cartoon pintado para URP 17 (Android Vulkan e OpenGL ES 3).
// Cobre P2-01 (espuma e brilho cintilante por pixel), P2-02 (marolas em 2 camadas),
// P2-03 (cor por altura, ângulo, fresnel pro horizonte e água rasa na ilha),
// P2-05 (recorte da jangada, espuma de contato na jangada/entulhos e rastro em V)
// e P2-07 (superfície vista de baixo com janela de Snell e brilho refratado do sol).
//
// A conta das ondas (SomarOnda / CalcularOndas) é idêntica à do script Ondas.cs.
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
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_TexturaNormais);
        SAMPLER(sampler_TexturaNormais);
        TEXTURE2D(_TexturaEspuma);
        SAMPLER(sampler_TexturaEspuma);

        // Máscara dinâmica da jangada enviada pelo C# (R = dentro da jangada, G = aura borrada ~1,5 m).
        TEXTURE2D(_JangadaMascara);
        SAMPLER(sampler_JangadaMascara);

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

        // Cores da hora do dia enviadas pelo CicloDia (paleta P1-02) e pelo sistema submerso (P2-07).
        half4 _AguaRasa;         // cristas
        half4 _AguaFunda;        // vales
        half4 _HorizonteCor;     // horizonte e neblina do céu
        half4 _AguaSubmersaCor;  // turquesa da superfície vista de baixo

        // Valores globais das ondas enviados pelo Ondas.cs (NÃO alterar a conta).
        float4 _Onda0; // x,y = direção | z = amplitude | w = comprimento
        float4 _Onda1;
        float4 _Onda2;
        float4 _OndaVelocidades; // x,y,z = velocidade de cada onda
        float  _OndaTempo;
        float  _OndaAmplitudeTotal;
        // Origem acumulada enviada pelo OrigemFlutuante. Float tem resolução de ~1 mm a
        // 10 km; viagens de milhões de metros exigirão fases reduzidas por onda em double no C#.
        float4 _OrigemMundo;

        // Ilha mais próxima no espaço atual da cena: xyz = centro no mundo, w = raio da praia (0 = sem ilha).
        float4 _IlhaPosicaoRaio;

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
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
                // -----------------------------------------------------------------
                // 1. Recorte interno da jangada (P2-05): impede ondas no convés
                //    Leitura 1 (só executa dentro do retângulo da jangada).
                // -----------------------------------------------------------------
                half2 mascaraJangada = AmostrarMascaraJangada(IN.positionWS);
                clip(0.5h - mascaraJangada.r);

                // -----------------------------------------------------------------
                // 2. Onda exata por pixel (P2-01) + marolas em 2 camadas (P2-02)
                //    Leituras 2 e 3 (_TexturaNormais).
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
                // 3. Superfície vista de baixo (P2-07): janela de Snell + sol
                // -----------------------------------------------------------------
                if (!vendoPorCima)
                {
                    // Cor turquesa submersa (com reserva da paleta se a global vier zerada)
                    half3 corSubBase = dot(_AguaSubmersaCor.rgb, half3(1.0h, 1.0h, 1.0h)) > 0.001h
                        ? _AguaSubmersaCor.rgb
                        : lerp(_AguaFunda.rgb, _AguaRasa.rgb, 0.6h);

                    // Ângulo do raio olhando para cima contra a normal ondulada da superfície
                    float3 dirRaio = -v;
                    half cosAngulo = saturate((half)dot((float3)n, dirRaio));

                    // Dentro da janela de Snell o céu refrata e clareia; em ângulo raso ocorre reflexão interna escura
                    half janelaCeu = smoothstep(0.32h, 0.78h, cosAngulo);
                    half3 corInterna = corSubBase * 0.42h;
                    half3 ceuFiltrado = _HorizonteCor.rgb * half3(0.68h, 0.96h, 1.0h);
                    half3 corJanela = lerp(corSubBase * 1.18h, max(corSubBase * 1.32h, ceuFiltrado), 0.42h);
                    half3 corBaixo = lerp(corInterna, corJanela, janelaCeu);

                    // Janela do sol: brilho claro e ondulado pela normal com detalhe
                    float3 dirRefratado = normalize(dirRaio + float3(n.x, 0.0, n.z) * 0.45);
                    half alinhamentoSol = saturate((half)dot(dirRefratado, sol.direction));
                    half s2  = alinhamentoSol * alinhamentoSol;
                    half s4  = s2 * s2;
                    half s8  = s4 * s4;
                    half s16 = s8 * s8;
                    half s32 = s16 * s16;

                    half intensidadeLuzBaixo = saturate(dot(sol.color, half3(0.2126h, 0.7152h, 0.0722h)));
                    half haloSolBaixo = (s4 * 0.35h + s16 * 0.75h + s32 * 1.20h) * (0.25h + 0.75h * janelaCeu);
                    half3 corSolBaixo = lerp(half3(0.76h, 1.0h, 0.98h), min(sol.color, half3(1.4h, 1.4h, 1.4h)), 0.45h);
                    corBaixo += corSolBaixo * (haloSolBaixo * intensidadeLuzBaixo * 1.15h);

                    // Sem neblina do céu aqui: MixFog aplica a neblina submersa do RenderSettings
                    corBaixo = MixFog(corBaixo, IN.fogFactor);
                    return half4(corBaixo, 1.0h);
                }

                // -----------------------------------------------------------------
                // 4. Textura de espuma em 2 camadas (P2-01)
                //    Leituras 4 e 5 (_TexturaEspuma). Total máximo: 5 leituras/pixel.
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
                // 5. Cor da água (P2-03): altura, ângulo de visão, ilha rasa, luz e fresnel
                // -----------------------------------------------------------------
                half tOnda = saturate((half)(alturaOnda / max(_OndaAmplitudeTotal, 0.01) * 0.5 + 0.5));
                half ndotv = saturate((half)dot((float3)n, v));

                // Degradê por altura da onda (vales -> _AguaFunda, cristas -> _AguaRasa) e ângulo
                // Ajuste do Arthur (22/11): mais contraste de profundidade. A base é a água funda, as cristas
                // clareiam um pouco, e o turquesa claro fica só perto da jangada (e na água rasa da ilha).
                half fatorCor = saturate(tOnda * 0.45h + (1.0h - ndotv) * 0.06h);
                half3 cor = lerp(_AguaFunda.rgb, _AguaRasa.rgb, fatorCor);

                half pertoJangada = 0.0h;
                if (_JangadaAtiva > 0.5)
                {
                    float distJangada = length(IN.positionWS.xz - _JangadaCentro.xz) - max(_JangadaCentro.w, 1.0);
                    pertoJangada = 1.0h - (half)smoothstep(0.0, 9.0, distJangada);
                }
                half diaPeloSol = smoothstep(-0.08h, 0.25h, (half)_SolDirecao.y);
                cor = lerp(cor, _AguaRasa.rgb * 1.08h, pertoJangada * 0.55h * diaPeloSol);

                // Média distância (15 a 110 m): azul mais fundo, antes da neblina emendar no horizonte.
                half mediaDistancia = (half)(smoothstep(12.0, 40.0, distCamera) * (1.0 - smoothstep(90.0, 160.0, distCamera)));
                cor = lerp(cor, _AguaFunda.rgb * 0.82h, mediaDistancia * (1.0h - pertoJangada) * 0.55h);

                // Água rasa e anel de espuma perto da ilha (P2-03 + P5-03)
                half espumaIlha = 0.0h;
                if (_IlhaPosicaoRaio.w > 0.01)
                {
                    float distCentroIlha = length(IN.positionWS.xz - _IlhaPosicaoRaio.xz);
                    float distPraia = distCentroIlha - _IlhaPosicaoRaio.w;

                    if (distPraia < 26.0)
                    {
                        // Até ~25 m além da praia a água fica um turquesa mais claro,
                        // modulado pela claridade da hora para não virar neon à noite.
                        half pesoRaso = 1.0h - (half)smoothstep(0.0, 25.0, max(distPraia, 0.0));
                        pesoRaso *= (0.65h + 0.35h * pesoRaso);

                        half claridadePaleta = saturate(max(_AguaRasa.r, max(_AguaRasa.g, _AguaRasa.b)) * 1.4h);
                        half3 cianoRaso = half3(0.45h, 0.95h, 0.90h) * lerp(0.28h, 1.0h, claridadePaleta);
                        half3 corRasaIlha = lerp(_AguaRasa.rgb, cianoRaso, 0.58h);
                        cor = lerp(cor, corRasaIlha, pesoRaso * 0.85h);

                        // Anel de espuma macio na beira da praia + marolinha de arrebentação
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

                // A cor e o claro/escuro de cada hora já vêm da paleta: a luz só sombreia levemente as encostas.
                half luz = (half)dot((float3)n, sol.direction) * 0.5h + 0.5h;
                cor *= lerp(0.80h, 1.05h, luz);

                // Fresnel sem pow(0, y): olhando de lado a água puxa para a cor do horizonte e emenda no céu
                half invNdotV = 1.0h - ndotv;
                half fresnel2 = invNdotV * invNdotV;
                half fresnel4 = fresnel2 * fresnel2;
                cor = lerp(cor, _HorizonteCor.rgb, fresnel4 * fresnel2 * 0.3h); // (1-n·v)^6: só bem de lado (a neblina faz o resto)

                // -----------------------------------------------------------------
                // 6. Espuma (P2-01 + P2-05): cristas, jangada, entulhos e rastro
                // -----------------------------------------------------------------

                // 6a. Espuma nas cristas das ondas (por pixel, manchas suaves)
                half iniCrista = max(_InicioEspuma - 0.10h, 0.0h);
                half fimCrista = max(min(_InicioEspuma + 0.22h, 1.0h), iniCrista + 0.05h);
                half mascaraCrista = smoothstep(iniCrista, fimCrista, tOnda)
                                   * smoothstep(0.02h, 0.12h, (half)_OndaAmplitudeTotal);
                // Espuma em RENDA (ajuste do Arthur): em vez de manchas cheias, uma rede fina ao longo da
                // linha de nível do ruído, mais grossa no alto da crista e quebrada pelo ruído fino.
                half ruidoRenda = espumaMancha * 0.4h + espumaRuidoFino * 0.6h; // células + fino: sem contorno de bolha
                // Linha fina de largura quase constante na tela (fwidth): com o ruído suave, uma faixa de
                // largura fixa no ruído virava manchas largas e deixava o mar inteiro esbranquiçado.
                half nivelRenda = lerp(0.58h, 0.48h, mascaraCrista);
                half larguraRenda = max((half)fwidth(ruidoRenda) * (1.0h + mascaraCrista), 0.008h);
                half renda = 1.0h - smoothstep(larguraRenda * 0.5h, larguraRenda * 1.6h, abs(ruidoRenda - nivelRenda));
                renda *= 1.0h - (half)smoothstep(20.0, 60.0, distCamera); // longe, a renda vira névoa: some
                renda *= smoothstep(0.35h, 0.75h, espB.g + mascaraCrista * 0.2h); // quebra a rede
                // Só a renda (sem mancha cheia no topo da crista: ela virava bolhas redondas no primeiro plano)
                half espumaCrista = saturate(renda * mascaraCrista) * _ForcaEspumaCrista * 0.75h; // menos contraste

                // 6b. Anel de espuma em volta da jangada (fora dela, usando canal G borrado)
                half espumaJangada = 0.0h;
                if (mascaraJangada.g > 0.01h)
                {
                    half aura = mascaraJangada.g;
                    // Zera suavemente antes da borda da textura para nunca formar corte quadrado
                    half envelopeJangada = smoothstep(0.30h, 0.55h, aura);
                    half ruidoJangada = espumaMancha * 0.65h + espumaRuidoFino * 0.35h;
                    half pulsoJangada = 0.5h + 0.5h * (half)sin(_OndaTempo * 2.1 + ruidoJangada * 3.0h);

                    half limiarJangada = lerp(0.97h, 0.55h, smoothstep(0.30h, 0.72h, aura));
                    half faixaAnimada = smoothstep(limiarJangada - 0.16h, limiarJangada + 0.16h, ruidoJangada + pulsoJangada * 0.08h);
                    half renteTabuas = smoothstep(0.58h, 0.80h, aura) * smoothstep(0.30h, 0.60h, ruidoJangada + 0.25h);

                    espumaJangada = saturate(max(faixaAnimada * envelopeJangada, renteTabuas)) * 0.7h;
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
                    float raioExterno = raio + 0.45;
                    float dist2 = dot(delta, delta);
                    if (dist2 >= raioExterno * raioExterno) continue;

                    float dist = sqrt(dist2);
                    float distBorda = dist - raio * 0.85;
                    half perfil = (1.0h - (half)smoothstep(0.0, 0.40, distBorda))
                                * (half)smoothstep(-raio * 0.45, 0.05, distBorda);
                    half ruidoAnel = espumaMancha * 0.55h + espumaRuidoFino * 0.45h;
                    half anel = smoothstep(0.45h, 0.80h, perfil * (0.30h + ruidoAnel * 1.0h));
                    // Aparece e some com a onda (fase própria de cada entulho)
                    half pulsoEntulho = 0.5h + 0.5h * (half)sin(_OndaTempo * 1.6 + dot(ent.xz, float2(0.37, 0.29)) * 3.0);
                    anel *= smoothstep(0.15h, 0.85h, pulsoEntulho);
                    espumaEntulho = max(espumaEntulho, anel * 0.38h);
                }

                // 6d. Rastro em V atrás da jangada quando ela anda
                half espumaRastro = 0.0h;
                // Só com a jangada andando de verdade (vela). A deriva da correnteza (~0,3 m/s) não deixa rastro.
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
                        // ~3,25 comprimentos da jangada (2 * meioComp = 1 comprimento)
                        float compRastro = meioComp * 4.0;

                        if (atras > meioComp * 0.2 && atras < compRastro)
                        {
                            float lado = abs(dot(rel, dirLado));
                            float meiaLargura = meioComp * 0.85 + atras * 0.40;

                            if (lado < meiaLargura * 1.35)
                            {
                                float tRastro = saturate((atras - meioComp * 0.4) / max(compRastro - meioComp * 0.4, 1.0));
                                float ladoNorm = lado / max(meiaLargura, 0.5);

                                // Dois braços em V abrindo para trás + esteira suave no centro
                                half bracosV = 1.0h - (half)smoothstep(0.05, 0.42, abs(ladoNorm - 0.82));
                                half miolo = (1.0h - (half)smoothstep(0.0, 0.85, ladoNorm))
                                           * (1.0h - (half)smoothstep(0.0, 0.70, tRastro)) * 0.35h;

                                half fadeEntrada = (half)smoothstep(meioComp * 0.25, meioComp * 1.05, atras);
                                half fadeSaida = 1.0h - (half)smoothstep(0.15, 1.0, tRastro);
                                fadeSaida *= fadeSaida;

                                half formaRastro = max(bracosV, miolo) * fadeEntrada * fadeSaida;
                                // Frente 2-B5: em RENDA, como a espuma das cristas (linhas finas quebradas dentro do V).
                                // O preenchimento liso de antes virava, de longe, duas manchas brancas leitosas
                                // atrás dos cantos da jangada (vista 06).
                                half nivelRastro = lerp(0.62h, 0.50h, saturate(formaRastro));
                                half rendaRastro = 1.0h - smoothstep(larguraRenda * 0.5h, larguraRenda * 1.8h, abs(ruidoRenda - nivelRastro));
                                rendaRastro *= smoothstep(0.30h, 0.70h, espB.g + formaRastro * 0.25h);
                                rendaRastro *= 1.0h - (half)smoothstep(25.0, 70.0, distCamera); // longe some, sem virar névoa
                                half mascaraRastro = rendaRastro * smoothstep(0.12h, 0.50h, formaRastro);

                                half forcaVel = saturate((half)((_JangadaVelocidade.w - 0.4) / 1.6));
                                espumaRastro = mascaraRastro * forcaVel * 0.85h;
                            }
                        }
                    }
                }

                // Combina todas as espumas e adapta a claridade à hora do dia (não brilha artificial à noite)
                // Dia (1) ou noite (0) pela luz principal (sol de dia, luar de noite)
                half claridadeLuz = max(smoothstep(0.30h, 0.90h, dot(sol.color, half3(0.2126h, 0.7152h, 0.0722h))), diaPeloSol * 0.8h);
                half espumaContato = max(max(espumaJangada, espumaEntulho), max(espumaIlha, espumaRastro))
                                   * _ForcaEspumaContato * lerp(0.55h, 1.0h, claridadeLuz);
                half espumaTotal = saturate(max(espumaCrista, espumaContato));

                // De noite a espuma é um azul-claro apagado (antes brilhava como neve na borda da jangada)
                half3 corEspumaNoite = _AguaRasa.rgb * 1.6h + half3(0.03h, 0.05h, 0.09h);
                half3 corEspumaHora = lerp(corEspumaNoite, _CorEspuma.rgb * lerp(0.85h, 1.0h, claridadeLuz), claridadeLuz);
                cor = lerp(cor, corEspumaHora, espumaTotal * lerp(0.7h, 1.0h, claridadeLuz));

                // -----------------------------------------------------------------
                // 7. Brilho do sol em pequenos pontos cintilantes estilizados (P2-01)
                // -----------------------------------------------------------------
                half intensidadeLuz = dot(sol.color, half3(0.2126h, 0.7152h, 0.0722h));
                // À noite (luar, luminância ~0,24) zera; durante o dia e pôr do sol brilha com força
                half fatorSolDia = smoothstep(0.28h, 0.65h, intensidadeLuz);

                if (fatorSolDia > 0.005h && _Brilho > 0.005h)
                {
                    float3 meio = normalize(sol.direction + v);
                    half ndoth = saturate((half)dot((float3)n, meio));

                    // Especular estreito sem pow
                    half s2   = ndoth * ndoth;
                    half s4   = s2 * s2;
                    half s8   = s4 * s4;
                    half s16  = s8 * s8;
                    half s32  = s16 * s16;
                    half s64  = s32 * s32;
                    half s128 = s64 * s64;

                    // Duas camadas cruzadas de ruído fino só coincidem em pequenos pontinhos móveis
                    half produtoCintilacao = espA.g * espB.g;
                    half limiarPonto = lerp(0.62h, 0.48h, s64); // pontos pequenos (não manchas)
                    half pontos = smoothstep(limiarPonto, limiarPonto + 0.08h, produtoCintilacao);

                    half faixaSol = smoothstep(0.15h, 0.85h, s32);
                    half brilho = (pontos * faixaSol * 1.35h + s128 * smoothstep(0.28h, 0.48h, produtoCintilacao) * 0.65h);

                    half fadeCintilacao = 1.0h - (half)smoothstep(distDetalhe * 0.5, distDetalhe * 1.4, distCamera);
                    half3 corBrilho = min(sol.color, half3(1.3h, 1.3h, 1.3h));
                    // Sem sol aparente (tempestade, noite) não há cintilação
                    half solAparente = smoothstep(0.05h, 0.25h, (half)_SolBrilho);
                    cor += corBrilho * (brilho * _Brilho * fatorSolDia * solAparente * fadeCintilacao * (1.0h - espumaTotal * 0.85h));
                }

                // -----------------------------------------------------------------
                // 8. Caminho de brilho na água: dourado com o sol baixo (pôr do sol / manhã) e prateado
                //    com a lua (ajustes do Arthur). Reflexo da direção da luz, largo e quebrado em pontinhos.
                // -----------------------------------------------------------------
                {
                    float3 refletido = reflect(-v, (float3)n);
                    half fadeCaminho = (1.0h - (half)smoothstep(140.0, 185.0, distCamera)) * (1.0h - espumaTotal * 0.7h);

                    // Sol baixo (pôr do sol e manhã): faixa dourada larga, quebrada em pontinhos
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

                    // Luar: faixa prateada estreita quando a lua está no céu e o sol não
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

                cor = MixFog(cor, IN.fogFactor);
                return half4(cor, 1.0h);
            }
            ENDHLSL
        }

        // Passo de profundidade: necessário para o URP desenhar a profundidade antes das cores.
        // Mantém Cull Off e o mesmo descarte da máscara da jangada do passe ForwardLit.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vertProfundidade
            #pragma fragment fragProfundidade

            struct AttributesProfundidade
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsProfundidade
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsProfundidade vertProfundidade(AttributesProfundidade IN)
            {
                VaryingsProfundidade OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posicao = TransformObjectToWorld(IN.positionOS.xyz);
                float altura;
                float3 normal;
                CalcularOndas(posicao, altura, normal);
                posicao.y += altura;

                OUT.positionWS = posicao;
                OUT.positionCS = TransformWorldToHClip(posicao);
                return OUT;
            }

            half fragProfundidade(VaryingsProfundidade IN) : SV_Target
            {
                half2 mascaraJangada = AmostrarMascaraJangada(IN.positionWS);
                clip(0.5h - mascaraJangada.r);
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
