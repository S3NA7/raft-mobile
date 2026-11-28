// Céu (skybox) cartoon pintado para URP, otimizado para celular (Vulkan e OpenGL ES 3).
// As cores, posições de sol/lua, estrelas, nuvens e relâmpago vêm de variáveis globais
// enviadas pelo CicloDia.cs (não declaradas em Properties para o material não sobrepor).
Shader "Jogo/Ceu"
{
    Properties
    {
        _TexturaNuvens ("Textura das nuvens", 2D) = "gray" {}
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            Name "Skybox"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_TexturaNuvens);
            SAMPLER(sampler_TexturaNuvens);

            CBUFFER_START(UnityPerMaterial)
                float4 _TexturaNuvens_ST;
            CBUFFER_END

            // Variáveis globais preenchidas todo quadro pelo CicloDia.cs
            half4  _CeuTopo;
            half4  _CeuMeio;
            half4  _CeuHorizonte;
            float4 _SolDirecao;
            half4  _SolCor;
            half4  _SolBrilhoCor;
            float  _SolTamanho;
            float  _SolBrilho;
            float4 _LuaDirecao;
            half4  _LuaCor;
            float  _LuaVisivel;
            float  _EstrelasIntensidade;
            half4  _NuvemClara;
            half4  _NuvemSombra;
            float  _NuvemCobertura;
            float4 _NuvemDeslocamento; // xy = camada grande, zw = camada pequena (somado no CicloDia)
            float  _Relampago;
            float  _Submerso;          // 1 = câmera embaixo d'água (EmbaixoDagua.cs)
            half4  _AguaSubmersaCor;   // cor da água vista por dentro (CicloDia.cs)

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direcao    : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Normalização segura para evitar NaN se a global vier zerada antes do primeiro frame.
            float3 NormalizarSeguro(float3 v, float3 padrao)
            {
                float comp2 = dot(v, v);
                return comp2 > 1e-5 ? v * rsqrt(comp2) : padrao;
            }

            // Hash 3D -> 3 valores em [0, 1] sem trigonometria (consistente em Vulkan e GLES3).
            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            // Hash 3D -> 1 valor em [0, 1] independente da posição dentro da célula.
            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            // Estrelas procedurais baratas numa grade 3D (1 avaliação por pixel, sem laço).
            half3 CalcularEstrelas(float3 dir, half y)
            {
                // Grade sobre a esfera: ~10 px por célula no S24 FE, permitindo bolinhas suaves.
                const float escalaGrade = 95.0;
                float3 p = dir * escalaGrade;
                float3 celula = floor(p);
                float3 fracao = p - celula;

                float selecao = Hash31(celula);
                // Cerca de 8% das células candidatas; com a fatia radial da esfera ficam ~300-400 visíveis.
                if (selecao < 0.92)
                    return half3(0.0h, 0.0h, 0.0h);

                float3 h = Hash33(celula);
                // Centro afastado das bordas da célula para a estrela nunca cortar no limite.
                float3 centro = 0.26 + h * 0.48;
                float dist = length(fracao - centro);

                // Intensidade e tamanho variados por estrela
                float nivel = saturate((selecao - 0.92) / 0.08);
                float raio = lerp(0.10, 0.23, nivel);

                // Borda macia (sempre menor -> maior no smoothstep por compatibilidade GLES3/Vulkan)
                half ponto = 1.0h - (half)smoothstep(raio * 0.25, raio, dist);
                ponto *= ponto;

                // Piscar suave e devagar, mais perceptível em algumas estrelas
                float velocidade = 1.1 + h.z * 2.4;
                float fase = h.x * 6.2831853;
                half ondaPiscar = 0.5h + 0.5h * (half)sin(_Time.y * velocidade + fase);
                half piscar = lerp(lerp(0.85h, 0.50h, (half)h.y), 1.0h, ondaPiscar);

                // Leve variação entre branco-azulado e branco-dourado suave
                half3 corEstrela = lerp(half3(0.80h, 0.90h, 1.0h), half3(1.0h, 0.95h, 0.84h), (half)h.y);

                // Só acima do horizonte e mais fracas perto dele
                half fadeHorizonte = smoothstep(0.02h, 0.28h, y);
                half brilho = lerp(0.45h, 1.25h, (half)nivel);
                return corEstrela * (ponto * piscar * brilho * fadeHorizonte * (half)_EstrelasIntensidade);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.direcao = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.direcao);

                // Embaixo d'água o "céu" é a própria água. Na horizontal e para cima é exatamente a cor
                // da neblina submersa (unity_FogColor, do CicloDia), para emendar sem linha com o mar
                // e o fundo da jangada; para baixo escurece até ~40% (o fundo do mar).
                if (_Submerso > 0.5)
                {
                    half paraBaixo = (half)saturate(-dir.y);
                    half3 fundo = unity_FogColor.rgb * lerp(1.0h, 0.4h, sqrt(paraBaixo));
                    return half4(fundo, 1.0h);
                }

                half y = (half)max(dir.y, 0.0);

                // ---------------------------------------------------------
                // 1. Degradê de 3 cores do céu
                // Em y <= 0 ambos os fatores são 0 -> retorna _CeuHorizonte exato
                // para emendar sem linha com a neblina do mar.
                // ---------------------------------------------------------
                half cobertura = saturate((half)_NuvemCobertura);
                half pesoTempestade = smoothstep(0.60h, 1.0h, cobertura);
                // M1-11: a neblina se espalha mais alto na tempestade, sem degrau escuro.
                half tHorizonteMeio = smoothstep(0.0h, lerp(0.24h, 0.46h, pesoTempestade), y);
                half tMeioTopo      = smoothstep(lerp(0.16h, 0.36h, pesoTempestade), 0.92h, y);
                half3 cor = lerp(_CeuHorizonte.rgb, _CeuMeio.rgb, tHorizonteMeio);
                cor = lerp(cor, _CeuTopo.rgb, tMeioTopo);

                // Direções normalizadas de sol e lua
                float3 dirSol = NormalizarSeguro(_SolDirecao.xyz, float3(0.0, 1.0, 0.0));
                float3 dirLua = NormalizarSeguro(_LuaDirecao.xyz, float3(0.0, -1.0, 0.0));

                // ---------------------------------------------------------
                // 2. Nuvens em 2 camadas (calculamos antes do compose final para
                //    poder esconder estrelas, sol e lua na proporção da densidade)
                //    Custo: 3 leituras de textura no total.
                // ---------------------------------------------------------
                half opacidadeNuvem = 0.0h;
                half3 corNuvem = _NuvemClara.rgb;
                half fatorSombraNuvem = 0.0h;

                half cosSol = (half)saturate(dot(dir, dirSol));
                half cosSol2 = cosSol * cosSol;
                half cosSol3 = cosSol2 * cosSol;
                half cosSol5 = cosSol3 * cosSol2;
                half cosSol10 = cosSol5 * cosSol5;

                // Branch uniforme: pula leituras se não houver nenhuma nuvem configurada.
                if (_NuvemCobertura > 0.001)
                {
                    // Projeção em domo: nuvens grandes no alto, encolhendo rumo ao horizonte.
                    float2 uvDomo = dir.xz / (max(dir.y, 0.0) + 0.14);

                    // Camada grande (lenta) e camada pequena (mais rápida, deslocada para não alinhar em t=0)
                    float2 uvGrande  = uvDomo * 0.22 + _NuvemDeslocamento.xy;
                    float2 uvPequena = uvDomo * 0.44 + _NuvemDeslocamento.zw + float2(0.37, 0.61);

                    // Deslocamento suave na direção do astro dominante para auto-sombra volumétrica
                    half pesoLuzSol = saturate((half)(dirSol.y * 5.0 + 0.5));
                    float2 dirLuzXZ = lerp(dirLua.xz, dirSol.xz, pesoLuzSol);
                    float2 uvLuzGrande = uvGrande + dirLuzXZ * 0.028;

                    // 3 leituras de textura (R = forma fofa, G = detalhe fino)
                    half2 amostraGrande  = SAMPLE_TEXTURE2D(_TexturaNuvens, sampler_TexturaNuvens, uvGrande).rg;
                    half2 amostraPequena = SAMPLE_TEXTURE2D(_TexturaNuvens, sampler_TexturaNuvens, uvPequena).rg;
                    half  amostraLuz     = SAMPLE_TEXTURE2D(_TexturaNuvens, sampler_TexturaNuvens, uvLuzGrande).r;

                    half formaGrande  = amostraGrande.r * 0.78h + amostraGrande.g * 0.22h;
                    half formaPequena = amostraPequena.r * 0.65h + amostraPequena.g * 0.35h;

                    // Bordas fofas com smoothstep largo controlado por _NuvemCobertura
                    half limiarGrande  = lerp(0.95h, 0.14h, cobertura);
                    half meiaLargura   = lerp(0.12h, 0.16h, cobertura);
                    half densGrande    = smoothstep(limiarGrande - meiaLargura, limiarGrande + meiaLargura, formaGrande);
                    densGrande        *= smoothstep(0.0h, 0.08h, cobertura);

                    half limiarPequena = lerp(0.98h, 0.22h, cobertura);
                    half densPequena   = smoothstep(limiarPequena - 0.15h, limiarPequena + 0.15h, formaPequena);
                    densPequena       *= smoothstep(0.0h, 0.12h, cobertura) * 0.72h;

                    half densidade = saturate(densGrande + densPequena * (1.0h - densGrande * 0.65h));
                    // Em tempestade fechada reforça o preenchimento das frestas
                    densidade = lerp(densidade, saturate(densidade * 1.15h + 0.25h), smoothstep(0.75h, 1.0h, cobertura));

                    // Somem suavemente perto do horizonte (zero exato em y <= 0.015)
                    half fimFadeHorizonte = lerp(0.20h, 0.38h, pesoTempestade);
                    half fadeHorizonteNuvem = smoothstep(0.015h, fimFadeHorizonte, y);
                    opacidadeNuvem = densidade * fadeHorizonteNuvem;

                    // Sombra cartoon em 2 tons suaves (barriga mais densa + lado oposto ao sol)
                    half espessura = saturate((formaGrande - (limiarGrande - 0.10h)) * 1.6h);
                    half sombraDirecional = saturate((amostraLuz - amostraGrande.r) * 3.5h + 0.5h);
                    fatorSombraNuvem = saturate(espessura * 0.55h + sombraDirecional * 0.45h + pesoTempestade * 0.35h);

                    half luzNuvem = 1.0h - smoothstep(0.28h, 0.72h, fatorSombraNuvem);
                    // Camada pequena (mais fina) tende a ficar um pouco mais iluminada
                    luzNuvem = saturate(luzNuvem + densPequena * (1.0h - densGrande) * 0.25h);

                    corNuvem = lerp(_NuvemSombra.rgb, _NuvemClara.rgb, luzNuvem);

                    // Borda clara/prateada (silver lining) quando a nuvem passa perto do sol
                    half bordaFina = saturate(densidade * (1.25h - densidade * 0.95h));
                    half visSolNuvem = (half)smoothstep(-0.12, 0.08, dirSol.y) * saturate((half)_SolBrilho);
                    half prataSol = bordaFina * (cosSol3 * 0.35h + cosSol10 * 0.95h) * visSolNuvem;
                    corNuvem += _SolBrilhoCor.rgb * (prataSol * 0.85h);

                    // Toque suave de contorno prateado perto da lua à noite
                    if (_LuaVisivel > 0.005)
                    {
                        half cosLua = (half)saturate(dot(dir, dirLua));
                        half cosLua2 = cosLua * cosLua;
                        half cosLua4 = cosLua2 * cosLua2;
                        half cosLua12 = cosLua4 * cosLua4 * cosLua4;
                        corNuvem += _LuaCor.rgb * (bordaFina * cosLua12 * (half)_LuaVisivel * 0.45h);
                    }

                    // Nuvens distantes recebem a mesma neblina do horizonte (já em espaço linear).
                    // A transição larga preserva volume no alto sem formar uma faixa na base.
                    half neblinaNuvem = pesoTempestade * (1.0h - smoothstep(0.0h, 0.55h, y));
                    corNuvem = lerp(corNuvem, _CeuHorizonte.rgb, neblinaNuvem);
                }

                // ---------------------------------------------------------
                // 3. Estrelas (branch uniforme: custo zero durante o dia)
                // ---------------------------------------------------------
                if (_EstrelasIntensidade > 0.005)
                {
                    half3 estrelas = CalcularEstrelas(dir, y);
                    // Escondidas rapidamente até por bordas finas de nuvem
                    cor += estrelas * saturate(1.0h - opacidadeNuvem * 1.35h);
                }

                // ---------------------------------------------------------
                // 4. Sol (disco com borda macia + brilho em 2 termos)
                // ---------------------------------------------------------
                half mascaraHorizonteDisco  = smoothstep(0.0h, 0.015h, y);
                half mascaraHorizonteBrilho = smoothstep(0.0h, 0.06h, y);

                half visDiscoSol  = (half)smoothstep(-0.04, 0.04, dirSol.y);
                half visBrilhoSol = (half)smoothstep(-0.18, 0.08, dirSol.y);

                // Distância em corda ≈ ângulo em radianos (estável perto de 0, sem acos)
                float distSol = length(dir - dirSol);
                float raioSol = max(_SolTamanho, 0.001);

                half discoSol = (1.0h - (half)smoothstep(raioSol * 0.82, raioSol * 1.18, distSol))
                              * visDiscoSol * mascaraHorizonteDisco;

                // Brilho em 2 termos: justo e forte (acompanha o disco) + largo e fraco (atmosfera)
                half brilhoJusto = (half)exp(-distSol / max(raioSol * 2.8, 0.05));
                half brilhoLargo = cosSol5;
                half forcaBrilhoSol = (brilhoJusto * 0.55h + brilhoLargo * 0.28h)
                                    * saturate((half)_SolBrilho) * visBrilhoSol * mascaraHorizonteBrilho;

                cor += _SolBrilhoCor.rgb * forcaBrilhoSol;
                // O disco substitui suavemente o fundo sem escurecer o brilho em volta nem dobrar o HDR
                cor = lerp(cor, max(cor, _SolCor.rgb), discoSol);

                // ---------------------------------------------------------
                // 5. Lua (disco macio com leve fase azulada + halo)
                //    Branch uniforme: custo zero quando invisível.
                // ---------------------------------------------------------
                if (_LuaVisivel > 0.005)
                {
                    const float raioLua = 0.034;
                    float3 deltaLua = dir - dirLua;
                    float distLua = length(deltaLua);

                    half visLua = saturate((half)_LuaVisivel) * (half)smoothstep(-0.05, 0.06, dirLua.y);

                    // Halo suave em volta da lua
                    half haloLua = ((half)exp(-distLua / (raioLua * 4.2)) * 0.35h
                                 +  (half)exp(-distLua / (raioLua * 11.0)) * 0.12h)
                                 * visLua * mascaraHorizonteBrilho;
                    cor += _LuaCor.rgb * haloLua;

                    // Disco da lua com leve sombreado de fase (lado escuro azulado, nunca preto)
                    half discoLua = (1.0h - (half)smoothstep(raioLua * 0.85, raioLua * 1.15, distLua))
                                  * visLua * mascaraHorizonteDisco;
                    if (discoLua > 0.001h)
                    {
                        float3 cimaRef = abs(dirLua.y) < 0.99 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
                        float3 direitaLua = normalize(cross(cimaRef, dirLua));
                        float3 cimaLua = cross(dirLua, direitaLua);
                        float2 uvLua = float2(dot(deltaLua, direitaLua), dot(deltaLua, cimaLua)) / raioLua;
                        float zLua = sqrt(saturate(1.0 - dot(uvLua, uvLua)));
                        float3 normalLua = float3(uvLua, zLua);

                        // Luz inclinada cria um crescente de sombra suave na borda inferior esquerda
                        half faseLua = smoothstep(-0.15h, 0.55h, (half)dot(normalLua, float3(0.5547, 0.3530, 0.7544)));
                        half3 ladoEscuro = lerp(cor, _LuaCor.rgb * half3(0.34h, 0.46h, 0.74h), 0.70h);
                        half3 ladoClaro  = _LuaCor.rgb * 1.15h;
                        half3 corDiscoLua = lerp(ladoEscuro, ladoClaro, faseLua);
                        cor = lerp(cor, corDiscoLua, discoLua);
                    }
                }

                // ---------------------------------------------------------
                // 6. Composição das nuvens sobre céu, sol, lua e estrelas
                // ---------------------------------------------------------
                cor = lerp(cor, corNuvem, opacidadeNuvem);

                // ---------------------------------------------------------
                // 7. Relâmpago (soma luz branco-azulada no céu e nas nuvens)
                // ---------------------------------------------------------
                half relampago = saturate((half)_Relampago);
                if (relampago > 0.001h)
                {
                    const half3 corRelampago = half3(0.75h, 0.88h, 1.0h);
                    half mascaraRelampago = smoothstep(0.0h, lerp(0.10h, 0.38h, pesoTempestade), y);
                    // As nuvens acendem mais forte que o fundo, destacando o volume na tempestade
                    half ganhoNuvem = 0.45h + opacidadeNuvem * (0.65h + (1.0h - fatorSombraNuvem) * 0.45h);
                    cor += corRelampago * (relampago * mascaraRelampago * ganhoNuvem);
                }

                return half4(cor, 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
