using System.IO;
using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Gera as texturas pintadas à mão da madeira da jangada e da corda (P3-02).
    /// Funciona tanto pelo menu do editor quanto em batchmode (sem diálogos).
    ///
    /// Arquivos gerados em Assets/_Projeto/Texturas:
    ///   - MadeiraCor.png    (512x512, sRGB, 4 faixas horizontais de tábua, periódica em U, Android=ASTC 6x6)
    ///   - MadeiraNormal.png (512x512, NormalMap casado 1:1 com MadeiraCor, periódica em U, Android=ASTC 6x6)
    ///   - Corda.png         (128x128, sRGB, fios trançados em diagonal, periódica em U e V, Android=ASTC 6x6)
    /// </summary>
    public static class GerarTexturasMadeira
    {
        private const int TamanhoMadeira = 512;
        private const int QuantidadeFaixas = 4;
        private const int AlturaFaixa = TamanhoMadeira / QuantidadeFaixas; // 128 px por tábua
        private const int TamanhoCorda = 128;

        private const string PastaPai = "Assets/_Projeto";
        private const string NomePastaTexturas = "Texturas";
        private const string CaminhoPastaAsset = PastaPai + "/" + NomePastaTexturas;

        private const string CaminhoAssetMadeiraCor = CaminhoPastaAsset + "/MadeiraCor.png";
        private const string CaminhoAssetMadeiraNormal = CaminhoPastaAsset + "/MadeiraNormal.png";
        private const string CaminhoAssetCorda = CaminhoPastaAsset + "/Corda.png";

        // Calibrado para relevo cartoon suave: sem acentuar listras à distância.
        private const float ForcaRelevoMadeira = 3.0f;

        private readonly struct NoMadeira
        {
            public readonly float U;
            public readonly float V;
            public readonly float RaioU;
            public readonly float RaioV;

            public NoMadeira(float u, float v, float raioU, float raioV)
            {
                U = u;
                V = v;
                RaioU = raioU;
                RaioV = raioV;
            }
        }

        private readonly struct Pincelada
        {
            public readonly float U;
            public readonly float V;
            public readonly float MeiaLarguraU;
            public readonly float MeiaAlturaV;
            public readonly float SinalTom; // > 0 clara, < 0 escura
            public readonly float Forca;

            public Pincelada(float u, float v, float meiaLarguraU, float meiaAlturaV, float sinalTom, float forca)
            {
                U = u;
                V = v;
                MeiaLarguraU = meiaLarguraU;
                MeiaAlturaV = meiaAlturaV;
                SinalTom = sinalTom;
                Forca = forca;
            }
        }

        private readonly struct SulcoMadeira
        {
            public readonly float VBase;
            public readonly float MeiaLarguraV;
            public readonly float UCentro;
            public readonly float MeiaExtensaoU;
            public readonly float Profundidade;

            public SulcoMadeira(float vBase, float meiaLarguraV, float uCentro, float meiaExtensaoU, float profundidade)
            {
                VBase = vBase;
                MeiaLarguraV = meiaLarguraV;
                UCentro = uCentro;
                MeiaExtensaoU = meiaExtensaoU;
                Profundidade = profundidade;
            }
        }

        private readonly struct EstiloTabua
        {
            public readonly Color CorBase;
            public readonly Color CorEscura;
            public readonly Color CorClara;
            public readonly Color CorSulco;
            public readonly Color CorDesgaste;
            public readonly float FrequenciaFibra;
            public readonly float FaseFibra;
            public readonly uint Semente;
            public readonly NoMadeira[] Nos;

            public EstiloTabua(
                Color corBase,
                Color corEscura,
                Color corClara,
                Color corSulco,
                Color corDesgaste,
                float frequenciaFibra,
                float faseFibra,
                uint semente,
                NoMadeira[] nos)
            {
                CorBase = corBase;
                CorEscura = corEscura;
                CorClara = corClara;
                CorSulco = corSulco;
                CorDesgaste = corDesgaste;
                FrequenciaFibra = frequenciaFibra;
                FaseFibra = faseFibra;
                Semente = semente;
                Nos = nos;
            }
        }

        [MenuItem("Jogo/Gerar texturas da madeira", priority = 43)]
        public static void Gerar()
        {
            if (!AssetDatabase.IsValidFolder(CaminhoPastaAsset))
            {
                AssetDatabase.CreateFolder(PastaPai, NomePastaTexturas);
            }

            string caminhoPastaDisco = Path.Combine(Application.dataPath, "_Projeto", NomePastaTexturas);
            Directory.CreateDirectory(caminhoPastaDisco);

            GerarAtlasMadeira(
                Path.Combine(caminhoPastaDisco, "MadeiraCor.png"),
                Path.Combine(caminhoPastaDisco, "MadeiraNormal.png"));

            GerarCorda(Path.Combine(caminhoPastaDisco, "Corda.png"));

            Debug.Log("[GerarTexturasMadeira] Texturas geradas e configuradas em "
                + CaminhoAssetMadeiraCor + " (512x512, sRGB, 4 faixas, U=Repeat/V=Clamp, mipmaps, Android=ASTC_6x6), "
                + CaminhoAssetMadeiraNormal + " (512x512, NormalMap, U=Repeat/V=Clamp, mipmaps, Android=ASTC_6x6) e "
                + CaminhoAssetCorda + " (128x128, sRGB, periódica, mipmaps, Android=ASTC_6x6).");
        }

        // ---------- 1. Atlas de madeira pintada (cor + normal map casados) ----------

        private static void GerarAtlasMadeira(string caminhoCorDisco, string caminhoNormalDisco)
        {
            // B2: menos contraste entre as 4 faixas (todas na família de madeira quente curtida pelo sol,
            // sem faixa muito clara/escura nem avermelhada forte) e veios em escala maior para quebrar
            // o efeito de xadrez/listras visto de longe e à noite.
            EstiloTabua[] estilos = new EstiloTabua[]
            {
                // Faixa 0 (v = 0.00..0.25): Tábua clara suave (mel ensolarado)
                new EstiloTabua(
                    corBase:     CorHex(0xC9, 0x9A, 0x69),
                    corEscura:   CorHex(0xB4, 0x85, 0x56),
                    corClara:    CorHex(0xD6, 0xAC, 0x7C),
                    corSulco:    CorHex(0x84, 0x5D, 0x44),
                    corDesgaste: CorHex(0xDF, 0xC1, 0x95),
                    frequenciaFibra: 1.8f,
                    faseFibra: 0.40f,
                    semente: 1031u,
                    nos: new NoMadeira[]
                    {
                        new NoMadeira(0.31f, 0.56f, 0.044f, 0.115f)
                    }),

                // Faixa 1 (v = 0.25..0.50): Tábua média quente (sem nó para não repetir "olhos")
                new EstiloTabua(
                    corBase:     CorHex(0xBF, 0x8E, 0x5D),
                    corEscura:   CorHex(0xA9, 0x7A, 0x4D),
                    corClara:    CorHex(0xCE, 0x9F, 0x70),
                    corSulco:    CorHex(0x7C, 0x56, 0x40),
                    corDesgaste: CorHex(0xD6, 0xB6, 0x8B),
                    frequenciaFibra: 2.0f,
                    faseFibra: 2.15f,
                    semente: 2087u,
                    nos: new NoMadeira[0]),

                // Faixa 2 (v = 0.50..0.75): Tábua curtida suave pelo mar (próxima da média)
                new EstiloTabua(
                    corBase:     CorHex(0xB4, 0x84, 0x56),
                    corEscura:   CorHex(0x9F, 0x71, 0x48),
                    corClara:    CorHex(0xC4, 0x95, 0x68),
                    corSulco:    CorHex(0x73, 0x4F, 0x3C),
                    corDesgaste: CorHex(0xCC, 0xA9, 0x80),
                    frequenciaFibra: 1.9f,
                    faseFibra: 4.30f,
                    semente: 3181u,
                    nos: new NoMadeira[]
                    {
                        new NoMadeira(0.68f, 0.44f, 0.042f, 0.110f)
                    }),

                // Faixa 3 (v = 0.75..1.00): Tábua dourada levemente lavada pelo sal (sem puxar para vermelho)
                new EstiloTabua(
                    corBase:     CorHex(0xBC, 0x8C, 0x5F),
                    corEscura:   CorHex(0xA6, 0x78, 0x4F),
                    corClara:    CorHex(0xCB, 0x9E, 0x72),
                    corSulco:    CorHex(0x78, 0x53, 0x3F),
                    corDesgaste: CorHex(0xD3, 0xB2, 0x88),
                    frequenciaFibra: 2.1f,
                    faseFibra: 5.55f,
                    semente: 4273u,
                    nos: new NoMadeira[0])
            };

            int totalPixels = TamanhoMadeira * TamanhoMadeira;
            Color32[] pixelsCor = new Color32[totalPixels];
            float[] altura = new float[totalPixels];

            for (int faixa = 0; faixa < QuantidadeFaixas; faixa++)
            {
                EstiloTabua estilo = estilos[faixa];
                Pincelada[] pinceladas = CriarPinceladasTabua(estilo.Semente + 701u);
                SulcoMadeira[] sulcos = CriarSulcosTabua(estilo.Semente + 907u);

                int yInicio = faixa * AlturaFaixa;

                for (int ly = 0; ly < AlturaFaixa; ly++)
                {
                    // Centro do texel na faixa [0, 1]
                    float vLocal = (ly + 0.5f) / AlturaFaixa;
                    int linha = (yInicio + ly) * TamanhoMadeira;

                    for (int x = 0; x < TamanhoMadeira; x++)
                    {
                        float u = (float)x / TamanhoMadeira;

                        AvaliarPixelTabua(
                            u,
                            vLocal,
                            estilo,
                            pinceladas,
                            sulcos,
                            out Color corPixel,
                            out float alturaPixel);

                        int indice = linha + x;
                        pixelsCor[indice] = ParaColor32(corPixel);
                        altura[indice] = alturaPixel;
                    }
                }
            }

            // Salva e importa MadeiraCor.png
            SalvarPng(caminhoCorDisco, TamanhoMadeira, TamanhoMadeira, pixelsCor, linear: false);
            ConfigurarImportacaoMadeiraCor();

            // Suavização leve por faixa (periódica em X, confinada na faixa em Y) para normal map limpo
            float[] alturaSuave = SuavizarAlturaPorFaixa(altura, TamanhoMadeira, AlturaFaixa);
            Color32[] pixelsNormal = GerarNormalMapPorFaixa(alturaSuave, TamanhoMadeira, AlturaFaixa, ForcaRelevoMadeira);

            // Salva e importa MadeiraNormal.png
            SalvarPng(caminhoNormalDisco, TamanhoMadeira, TamanhoMadeira, pixelsNormal, linear: true);
            ConfigurarImportacaoMadeiraNormal();
        }

        private static void AvaliarPixelTabua(
            float u,
            float vLocal,
            in EstiloTabua estilo,
            Pincelada[] pinceladas,
            SulcoMadeira[] sulcos,
            out Color corFinal,
            out float alturaFinal)
        {
            uint s = estilo.Semente;

            // 1. Fluxo das fibras: ondulação bem longa e calma periódica em U + desvio suave ao redor dos nós.
            float ondaLonga = (PerlinPeriodicoU(u, vLocal * 1.1f, 1, s + 11u) - 0.5f) * 0.09f
                            + (PerlinPeriodicoU(u, vLocal * 2.2f, 2, s + 23u) - 0.5f) * 0.035f;

            float vFluxo = vLocal + ondaLonga;

            for (int i = 0; i < estilo.Nos.Length; i++)
            {
                NoMadeira no = estilo.Nos[i];
                float du = DiferencaPeriodica(u, no.U);
                float dv = vLocal - no.V;

                float ex = du / (no.RaioU * 2.7f);
                float ey = dv / (no.RaioV * 2.4f);
                float d2 = ex * ex + ey * ey;
                if (d2 < 1f)
                {
                    float peso = Suavizar(1f - Mathf.Sqrt(d2));
                    // Subtrair dv faz as linhas de nível contornarem o nó para fora.
                    vFluxo -= dv * peso * 0.55f;
                }
            }

            // 2. Veios pintados como faixas longas e largas com contraste suave (escala maior, sem listras miúdas).
            float fibraSenoidal = 0.5f + 0.5f * Mathf.Sin(vFluxo * estilo.FrequenciaFibra * Mathf.PI * 2f + estilo.FaseFibra);
            float faixaPincel = PerlinPeriodicoU(u, vFluxo * 1.6f, 2, s + 41u);
            float detalhePincel = PerlinPeriodicoU(u, vFluxo * 3.0f, 3, s + 67u);

            float sinalBruto = fibraSenoidal * 0.42f + faixaPincel * 0.40f + detalhePincel * 0.18f;
            float sinalExpandido = Mathf.Clamp01((sinalBruto - 0.22f) / 0.56f);
            float sinalPintado = QuantizarSuave(sinalExpandido, degraus: 4, maciez: 0.46f);

            // Mapeia o sinal pintado para a paleta curta da tábua (escura -> base -> clara).
            Color cor;
            if (sinalPintado < 0.5f)
            {
                cor = Color.Lerp(estilo.CorEscura, estilo.CorBase, sinalPintado * 2f);
            }
            else
            {
                cor = Color.Lerp(estilo.CorBase, estilo.CorClara, (sinalPintado - 0.5f) * 2f);
            }

            // Variação bem larga e discreta ao longo da tábua para quebrar monotonia sem criar manchas.
            float variacaoMacro = (PerlinPeriodicoU(u, vLocal * 0.7f, 1, s + 89u) - 0.5f) * 0.08f;
            cor = variacaoMacro >= 0f
                ? Color.Lerp(cor, estilo.CorClara, variacaoMacro)
                : Color.Lerp(cor, estilo.CorEscura, -variacaoMacro);

            // Relevo suave acompanhando as faixas largas de fibra.
            float relevoVeio = (sinalBruto - 0.5f) * 0.06f;

            // 3. Pinceladas longas individuais seguindo o fluxo das fibras.
            float relevoPincel = 0f;
            for (int i = 0; i < pinceladas.Length; i++)
            {
                Pincelada p = pinceladas[i];
                float du = DiferencaPeriodica(u, p.U) / p.MeiaLarguraU;
                if (du < -1.1f || du > 1.1f) continue;

                float dv = (vFluxo - p.V) / p.MeiaAlturaV;
                if (dv < -1.1f || dv > 1.1f) continue;

                // Ponta levemente afilada (típico de pincel chato erguido no final do traço).
                float afilamento = 1f - 0.35f * Mathf.Abs(du);
                float dvAjustado = dv / Mathf.Max(0.25f, afilamento);
                float dist2 = du * du + dvAjustado * dvAjustado;
                if (dist2 >= 1f) continue;

                float mascara = Suavizar(1f - Mathf.Sqrt(dist2)) * p.Forca;
                Color alvoPincel = p.SinalTom >= 0f ? estilo.CorClara : estilo.CorEscura;
                cor = Color.Lerp(cor, alvoPincel, mascara);
                relevoPincel += p.SinalTom * mascara * 0.018f;
            }

            // 4. Sulcos rasos acompanhando o veio (bem discretos para não listrar de longe).
            float depressaoSulco = 0f;
            for (int i = 0; i < sulcos.Length; i++)
            {
                SulcoMadeira sulco = sulcos[i];
                float duNorm = Mathf.Abs(DiferencaPeriodica(u, sulco.UCentro)) / sulco.MeiaExtensaoU;
                if (duNorm >= 1f) continue;

                float envU = Suavizar(1f - duNorm);
                float dv = vFluxo - sulco.VBase;
                float distV = Mathf.Abs(dv);

                if (distV < sulco.MeiaLarguraV)
                {
                    float perfil = Suavizar(1f - distV / sulco.MeiaLarguraV) * envU;
                    cor = Color.Lerp(cor, estilo.CorSulco, perfil * sulco.Profundidade * 0.42f);
                    depressaoSulco += perfil * sulco.Profundidade * 0.11f;
                }
                else if (dv > 0f && dv < sulco.MeiaLarguraV * 2.1f)
                {
                    // Filete sutil de brilho na borda superior do sulco (acabamento pintado à mão).
                    float tBorda = 1f - (dv - sulco.MeiaLarguraV) / (sulco.MeiaLarguraV * 1.1f);
                    float brilho = Suavizar(Mathf.Clamp01(tBorda)) * envU * sulco.Profundidade * 0.15f;
                    cor = Color.Lerp(cor, estilo.CorClara, brilho);
                }
            }

            // 5. Nós de madeira estilizados e discretos (sem "olhos escuros" repetidos no convés).
            float depressaoNo = 0f;
            for (int i = 0; i < estilo.Nos.Length; i++)
            {
                NoMadeira no = estilo.Nos[i];
                float du = DiferencaPeriodica(u, no.U) / no.RaioU;
                float dv = (vLocal - no.V) / no.RaioV;
                float r2 = du * du + dv * dv;
                if (r2 >= 1.85f) continue;

                // Pequena irregularidade orgânica no contorno do nó.
                float ang = Mathf.Atan2(dv, du);
                float r = Mathf.Sqrt(r2) * (1f + 0.08f * Mathf.Sin(ang * 3f + i * 1.7f) + 0.05f * Mathf.Cos(ang * 2f - i));

                if (r < 1.28f)
                {
                    if (r < 0.36f)
                    {
                        float tMiolo = Suavizar(1f - r / 0.36f);
                        cor = Color.Lerp(cor, estilo.CorSulco, 0.36f + tMiolo * 0.18f);
                        depressaoNo += (0.45f + tMiolo * 0.35f) * 0.12f;
                    }
                    else if (r < 1.0f)
                    {
                        float anel = 0.5f + 0.5f * Mathf.Cos((r - 0.36f) * 12.5f);
                        float anelPintado = QuantizarSuave(anel, degraus: 2, maciez: 0.36f);
                        Color corAnel = Color.Lerp(estilo.CorEscura, estilo.CorSulco, anelPintado * 0.45f);
                        float bordaExterna = Suavizar(1f - Mathf.Clamp01((r - 0.72f) / 0.28f));
                        cor = Color.Lerp(cor, corAnel, bordaExterna * 0.50f);
                        depressaoNo += bordaExterna * (0.04f + anel * 0.05f);
                    }
                    else
                    {
                        // Halo claro bem suave ao redor do nó.
                        float tHalo = 1f - (r - 1.0f) / 0.28f;
                        float halo = Suavizar(Mathf.Clamp01(tHalo)) * 0.14f;
                        cor = Color.Lerp(cor, estilo.CorClara, halo);
                    }
                }
            }

            // 6. Sem mancha marcada em u=0/1: com UV em escala maior, u=0 pode cair no meio de uma tábua.
            float depressaoPonta = 0f;

            // 7. Bordas chanfradas e desgaste suave (mantém acabamento pintado sem listrar o piso de longe).
            bool bordaSuperior = vLocal >= 0.5f;
            float distBorda = bordaSuperior ? (1f - vLocal) : vLocal;
            float idBorda = bordaSuperior ? 3.7f : 1.3f;

            // Irregularidade pintada ao longo da quina (nunca uma faixa reta perfeita).
            float irregBorda = PerlinPeriodicoU(u, idBorda, 4, s + 311u) * 0.65f
                             + PerlinPeriodicoU(u, idBorda * 2.1f, 8, s + 353u) * 0.35f;
            // Pequenas lascas/gastos ocasionais na quina da tábua.
            float lasca = Mathf.Clamp01((PerlinPeriodicoU(u, idBorda + 5.1f, 6, s + 401u) - 0.62f) * 2.6f);

            float larguraChanfro = 0.068f + irregBorda * 0.032f + lasca * 0.020f;
            float larguraVinco = 0.018f + irregBorda * 0.007f;

            // Perfil de altura do chanfro: desce suavemente até a fresta na extrema borda.
            float perfilTabua;
            if (distBorda < larguraVinco)
            {
                float tVinco = distBorda / larguraVinco;
                perfilTabua = Mathf.Lerp(0.16f, 0.30f, Suavizar(tVinco));
            }
            else if (distBorda < larguraChanfro)
            {
                float tChanfro = (distBorda - larguraVinco) / (larguraChanfro - larguraVinco);
                perfilTabua = Mathf.Lerp(0.30f, 0.86f, Suavizar(tChanfro));
            }
            else
            {
                perfilTabua = 0.86f;
            }

            // Cor de desgaste claro na quina chanfrada (sutil, sem virar listra branca de longe).
            float centroDesgaste = larguraVinco + (larguraChanfro - larguraVinco) * 0.52f;
            float meiaFaixaDesgaste = (larguraChanfro - larguraVinco) * 0.68f + 0.012f;
            float dDesgaste = Mathf.Abs(distBorda - centroDesgaste) / Mathf.Max(0.01f, meiaFaixaDesgaste);
            if (dDesgaste < 1f)
            {
                float forcaDesgaste = Suavizar(1f - dDesgaste) * (0.22f + irregBorda * 0.14f + lasca * 0.12f);
                cor = Color.Lerp(cor, estilo.CorDesgaste, Mathf.Clamp01(forcaDesgaste));
            }

            // Fresta/vinco fino na extrema borda da faixa (esconde emendas sem criar linhas pretas fortes).
            if (distBorda < larguraVinco * 1.35f)
            {
                float tEscuro = 1f - distBorda / (larguraVinco * 1.35f);
                cor = Color.Lerp(cor, estilo.CorSulco, Suavizar(tEscuro) * 0.38f);
            }

            // Altura final consolidada no intervalo [0, 1].
            float interior = Mathf.Clamp01((distBorda - larguraVinco) / Mathf.Max(0.01f, larguraChanfro - larguraVinco));
            alturaFinal = Mathf.Clamp01(
                perfilTabua
                + (relevoVeio + relevoPincel - depressaoSulco - depressaoNo - depressaoPonta) * (0.35f + 0.65f * interior));

            corFinal = cor;
        }

        private static Pincelada[] CriarPinceladasTabua(uint semente)
        {
            const int Total = 12;
            Pincelada[] lista = new Pincelada[Total];

            for (int i = 0; i < Total; i++)
            {
                float u = Hash01(i, 1, semente);
                float v = 0.14f + Hash01(i, 2, semente) * 0.72f;
                float meiaLarguraU = 0.16f + Hash01(i, 3, semente) * 0.18f;
                float meiaAlturaV = 0.045f + Hash01(i, 4, semente) * 0.048f;
                float sinalTom = Hash01(i, 5, semente) >= 0.48f ? 1f : -1f;
                float forca = 0.10f + Hash01(i, 6, semente) * 0.11f;

                lista[i] = new Pincelada(u, v, meiaLarguraU, meiaAlturaV, sinalTom, forca);
            }

            return lista;
        }

        private static SulcoMadeira[] CriarSulcosTabua(uint semente)
        {
            // 2 sulcos longos e bem suaves por faixa para preservar textura sem listrar à distância.
            SulcoMadeira[] lista = new SulcoMadeira[2];
            float[] faixasV = { 0.34f, 0.67f };

            for (int i = 0; i < lista.Length; i++)
            {
                float vBase = faixasV[i] + (Hash01(i, 11, semente) - 0.5f) * 0.10f;
                float meiaLarguraV = 0.013f + Hash01(i, 12, semente) * 0.007f;
                float uCentro = Hash01(i, 13, semente);
                float meiaExtensaoU = 0.30f + Hash01(i, 14, semente) * 0.16f;
                float profundidade = 0.50f + Hash01(i, 15, semente) * 0.25f;

                lista[i] = new SulcoMadeira(vBase, meiaLarguraV, uCentro, meiaExtensaoU, profundidade);
            }

            return lista;
        }

        private static float[] SuavizarAlturaPorFaixa(float[] origem, int tamanho, int alturaFaixa)
        {
            float[] destino = new float[tamanho * tamanho];

            for (int y = 0; y < tamanho; y++)
            {
                int faixa = y / alturaFaixa;
                int yMin = faixa * alturaFaixa;
                int yMax = yMin + alturaFaixa - 1;

                int ym = Mathf.Clamp(y - 1, yMin, yMax) * tamanho;
                int y0 = y * tamanho;
                int yp = Mathf.Clamp(y + 1, yMin, yMax) * tamanho;

                for (int x = 0; x < tamanho; x++)
                {
                    int xm = Envolver(x - 1, tamanho);
                    int xp = Envolver(x + 1, tamanho);

                    float soma = origem[ym + xm] + 2f * origem[ym + x] + origem[ym + xp]
                               + 2f * origem[y0 + xm] + 4f * origem[y0 + x] + 2f * origem[y0 + xp]
                               + origem[yp + xm] + 2f * origem[yp + x] + origem[yp + xp];
                    destino[y0 + x] = soma * 0.0625f;
                }
            }

            return destino;
        }

        private static Color32[] GerarNormalMapPorFaixa(float[] altura, int tamanho, int alturaFaixa, float forca)
        {
            Color32[] pixels = new Color32[tamanho * tamanho];

            for (int y = 0; y < tamanho; y++)
            {
                int faixa = y / alturaFaixa;
                int yMin = faixa * alturaFaixa;
                int yMax = yMin + alturaFaixa - 1;

                int ym = Mathf.Clamp(y - 1, yMin, yMax) * tamanho;
                int y0 = y * tamanho;
                int yp = Mathf.Clamp(y + 1, yMin, yMax) * tamanho;

                for (int x = 0; x < tamanho; x++)
                {
                    int xm = Envolver(x - 1, tamanho);
                    int x0 = x;
                    int xp = Envolver(x + 1, tamanho);

                    // Operador de Sobel 3x3: periódico em X (comprimento da tábua) e confinado à faixa em Y.
                    float dhdx = (altura[ym + xp] + 2f * altura[y0 + xp] + altura[yp + xp]
                                - altura[ym + xm] - 2f * altura[y0 + xm] - altura[yp + xm]) * 0.125f;

                    float dhdy = (altura[yp + xm] + 2f * altura[yp + x0] + altura[yp + xp]
                                - altura[ym + xm] - 2f * altura[ym + x0] - altura[ym + xp]) * 0.125f;

                    Vector3 normal = new Vector3(-dhdx * forca, -dhdy * forca, 1f).normalized;
                    pixels[y0 + x] = ParaColor32(new Color(
                        normal.x * 0.5f + 0.5f,
                        normal.y * 0.5f + 0.5f,
                        normal.z * 0.5f + 0.5f,
                        1f));
                }
            }

            return pixels;
        }

        private static void ConfigurarImportacaoMadeiraCor()
        {
            TextureImporter importador = ImportarEObterImportador(CaminhoAssetMadeiraCor);
            if (importador == null) return;

            importador.textureType = TextureImporterType.Default;
            importador.textureShape = TextureImporterShape.Texture2D;
            importador.sRGBTexture = true;
            importador.wrapModeU = TextureWrapMode.Repeat;
            importador.wrapModeV = TextureWrapMode.Clamp;
            importador.mipmapEnabled = true;
            importador.filterMode = FilterMode.Bilinear;
            // Aniso 2 evita borrão nas tábuas do convés vistas em ângulo raso sem pesar no S24 FE.
            importador.anisoLevel = 2;
            importador.alphaSource = TextureImporterAlphaSource.None;
            importador.npotScale = TextureImporterNPOTScale.None;
            importador.maxTextureSize = TamanhoMadeira;
            importador.textureCompression = TextureImporterCompression.Compressed;

            // Android: ASTC 6x6 (padrão da direção de arte, ~122 KB com mipmaps em 512x512).
            TextureImporterPlatformSettings android = importador.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = TamanhoMadeira;
            android.format = TextureImporterFormat.ASTC_6x6;
            android.textureCompression = TextureImporterCompression.Compressed;
            importador.SetPlatformTextureSettings(android);

            importador.SaveAndReimport();
        }

        private static void ConfigurarImportacaoMadeiraNormal()
        {
            TextureImporter importador = ImportarEObterImportador(CaminhoAssetMadeiraNormal);
            if (importador == null) return;

            importador.textureType = TextureImporterType.NormalMap;
            importador.convertToNormalmap = false;
            importador.textureShape = TextureImporterShape.Texture2D;
            importador.sRGBTexture = false;
            importador.wrapModeU = TextureWrapMode.Repeat;
            importador.wrapModeV = TextureWrapMode.Clamp;
            importador.mipmapEnabled = true;
            importador.filterMode = FilterMode.Bilinear;
            importador.anisoLevel = 2;
            importador.alphaSource = TextureImporterAlphaSource.None;
            importador.npotScale = TextureImporterNPOTScale.None;
            importador.maxTextureSize = TamanhoMadeira;
            importador.textureCompression = TextureImporterCompression.Compressed;

            // Android: ASTC 6x6 para NormalMap. Como o relevo cartoon da madeira é suave
            // (chanfros largos e sulcos macios sem micro-ruído), o ASTC 6x6 preserva as normais
            // limpas em Vulkan e OpenGL ES 3 com apenas ~122 KB (mesma decisão do AguaNormais).
            TextureImporterPlatformSettings android = importador.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = TamanhoMadeira;
            android.format = TextureImporterFormat.ASTC_6x6;
            android.textureCompression = TextureImporterCompression.Compressed;
            importador.SetPlatformTextureSettings(android);

            importador.SaveAndReimport();
        }

        // ---------- 2. Textura de corda pintada (128x128, periódica em U e V) ----------

        private static void GerarCorda(string caminhoArquivoDisco)
        {
            // Paleta da corda (B2): sisal/palha natural mais quente, sem brilhar branco à noite.
            Color corVinco = CorHex(0x5C, 0x44, 0x37);
            Color corSombra = CorHex(0x96, 0x7B, 0x52);
            Color corBase = CorHex(0xC9, 0xB1, 0x7F);
            Color corLuz = CorHex(0xDD, 0xC7, 0x9A);

            const uint SementeCorda = 5501u;

            Color32[] pixels = new Color32[TamanhoCorda * TamanhoCorda];

            for (int y = 0; y < TamanhoCorda; y++)
            {
                float v = (float)y / TamanhoCorda;
                int linha = y * TamanhoCorda;

                for (int x = 0; x < TamanhoCorda; x++)
                {
                    float u = (float)x / TamanhoCorda;

                    // Base ortogonal com coeficientes inteiros -> 100% periódica em U e em V.
                    // 4 cordões diagonais no comprimento (U) por 2 na volta (V), gordinhos e legíveis.
                    float ondulacao = (PerlinPeriodico2D(u, v, 4, SementeCorda) - 0.5f) * 0.10f;
                    float coordCordao = u * 4f + v * 2f + ondulacao;
                    float coordFio = u * 2f - v * 4f;

                    // Módulo 2 divide tanto 4 (U) quanto 2 (V), preservando periodicidade nos dois eixos.
                    int indiceCordao = Envolver(Mathf.FloorToInt(coordCordao), 2);
                    float frac = coordCordao - Mathf.Floor(coordCordao); // [0, 1) dentro de um cordão

                    // Perfil abaulado do cordão (0 nos vincos, 1 na crista).
                    float abaulamento = Mathf.Sin(frac * Mathf.PI);
                    float volume = Mathf.Pow(Mathf.Clamp01(abaulamento), 0.65f);

                    // Iluminação direcional pintada (pico ligeiramente deslocado para dar relevo 3D).
                    float luzDirecional = Mathf.Sin(Mathf.Clamp01(frac * 1.15f) * Mathf.PI);
                    float sombreamento = Mathf.Clamp01(volume * 0.60f + luzDirecional * 0.40f);
                    float sombreamentoPintado = QuantizarSuave(sombreamento, degraus: 4, maciez: 0.38f);

                    // Fibras finas pintadas correndo ao longo de cada cordão (coordFio * PI é múltiplo de 2*PI em U e V).
                    float ruidoFio = PerlinPeriodico2D(u, v, 8, SementeCorda + 137u);
                    float fibras = 0.5f + 0.5f * Mathf.Sin(frac * Mathf.PI * 6f + coordFio * Mathf.PI + ruidoFio * 2.2f);
                    float pesoFibras = Mathf.Clamp01((volume - 0.25f) / 0.75f);

                    // Leve variação entre cordões vizinhos para quebrar repetição mecânica.
                    float variacaoCordao = indiceCordao == 0 ? 0.045f : -0.045f;
                    float tom = Mathf.Clamp01(sombreamentoPintado + (fibras - 0.5f) * 0.18f * pesoFibras + variacaoCordao);

                    Color cor;
                    if (tom < 0.28f)
                    {
                        cor = Color.Lerp(corVinco, corSombra, tom / 0.28f);
                    }
                    else if (tom < 0.68f)
                    {
                        cor = Color.Lerp(corSombra, corBase, (tom - 0.28f) / 0.40f);
                    }
                    else
                    {
                        cor = Color.Lerp(corBase, corLuz, (tom - 0.68f) / 0.32f);
                    }

                    // Aprofunda o vinco bem estreito entre os gomos da corda.
                    float distVinco = Mathf.Min(frac, 1f - frac);
                    if (distVinco < 0.11f)
                    {
                        float tVinco = Suavizar(1f - distVinco / 0.11f);
                        cor = Color.Lerp(cor, corVinco, tVinco * 0.85f);
                    }

                    pixels[linha + x] = ParaColor32(cor);
                }
            }

            SalvarPng(caminhoArquivoDisco, TamanhoCorda, TamanhoCorda, pixels, linear: false);

            TextureImporter importador = ImportarEObterImportador(CaminhoAssetCorda);
            if (importador == null) return;

            importador.textureType = TextureImporterType.Default;
            importador.textureShape = TextureImporterShape.Texture2D;
            importador.sRGBTexture = true;
            importador.wrapMode = TextureWrapMode.Repeat;
            importador.mipmapEnabled = true;
            importador.filterMode = FilterMode.Bilinear;
            importador.anisoLevel = 1;
            importador.alphaSource = TextureImporterAlphaSource.None;
            importador.npotScale = TextureImporterNPOTScale.None;
            importador.maxTextureSize = TamanhoCorda;
            importador.textureCompression = TextureImporterCompression.Compressed;

            TextureImporterPlatformSettings android = importador.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = TamanhoCorda;
            android.format = TextureImporterFormat.ASTC_6x6;
            android.textureCompression = TextureImporterCompression.Compressed;
            importador.SetPlatformTextureSettings(android);

            importador.SaveAndReimport();
        }

        // ---------- Auxiliares de cor, arquivo e importação ----------

        private static Color CorHex(byte r, byte g, byte b)
        {
            return new Color(r / 255f, g / 255f, b / 255f, 1f);
        }

        private static Color32 ParaColor32(Color cor)
        {
            return new Color32(
                (byte)Mathf.RoundToInt(Mathf.Clamp01(cor.r) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(cor.g) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(cor.b) * 255f),
                255);
        }

        private static void SalvarPng(string caminhoArquivoDisco, int largura, int altura, Color32[] pixels, bool linear)
        {
            Texture2D textura = new Texture2D(largura, altura, TextureFormat.RGBA32, false, linear);
            try
            {
                textura.SetPixels32(pixels);
                textura.Apply(false, false);
                byte[] bytesPng = textura.EncodeToPNG();
                File.WriteAllBytes(caminhoArquivoDisco, bytesPng);
            }
            finally
            {
                Object.DestroyImmediate(textura);
            }
        }

        private static TextureImporter ImportarEObterImportador(string caminhoAsset)
        {
            AssetDatabase.ImportAsset(caminhoAsset, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);

            TextureImporter importador = AssetImporter.GetAtPath(caminhoAsset) as TextureImporter;
            if (importador == null)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                importador = AssetImporter.GetAtPath(caminhoAsset) as TextureImporter;
            }

            if (importador == null)
            {
                Debug.LogError("[GerarTexturasMadeira] Não consegui abrir o importador de " + caminhoAsset);
            }

            return importador;
        }

        // ---------- Funções matemáticas e de ruído periódico determinístico ----------

        private static int Envolver(int valor, int periodo)
        {
            int resto = valor % periodo;
            return resto < 0 ? resto + periodo : resto;
        }

        private static float DiferencaPeriodica(float a, float b)
        {
            float d = a - b;
            if (d > 0.5f) d -= 1f;
            else if (d < -0.5f) d += 1f;
            return d;
        }

        /// <summary>
        /// Quebra um gradiente contínuo [0, 1] em poucas faixas tonais com bordas macias de pincel,
        /// evitando aparência de ruído realista sem criar serrilhado.
        /// </summary>
        private static float QuantizarSuave(float valor, int degraus, float maciez)
        {
            float v = Mathf.Clamp01(valor) * degraus;
            float baseDegrau = Mathf.Floor(v);
            float frac = v - baseDegrau;

            float inicio = 0.5f - maciez * 0.5f;
            float fim = 0.5f + maciez * 0.5f;
            float transicao = Suavizar(Mathf.Clamp01((frac - inicio) / Mathf.Max(0.001f, fim - inicio)));

            return Mathf.Clamp01((baseDegrau + transicao) / degraus);
        }

        private static uint Hash(int x, int y, uint semente)
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u + semente * 1442695041u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }

        private static float Hash01(int x, int y, uint semente)
        {
            return (Hash(x, y, semente) & 0x00FFFFFFu) / 16777216f;
        }

        /// <summary>
        /// Perlin 2D periódico apenas em U (comprimento da tábua) e contínuo em Y.
        /// </summary>
        private static float PerlinPeriodicoU(float u, float yContinuo, int periodoU, uint semente)
        {
            float px = u * periodoU;
            int x0 = Mathf.FloorToInt(px);
            int y0 = Mathf.FloorToInt(yContinuo);
            float fx = px - x0;
            float fy = yContinuo - y0;

            int ix0 = Envolver(x0, periodoU);
            int ix1 = Envolver(x0 + 1, periodoU);
            int iy0 = y0;
            int iy1 = y0 + 1;

            float sx = Suavizar(fx);
            float sy = Suavizar(fy);

            float n00 = ProdutoGradiente(ix0, iy0, fx,      fy,      semente);
            float n10 = ProdutoGradiente(ix1, iy0, fx - 1f, fy,      semente);
            float n01 = ProdutoGradiente(ix0, iy1, fx,      fy - 1f, semente);
            float n11 = ProdutoGradiente(ix1, iy1, fx - 1f, fy - 1f, semente);

            float nx0 = Mathf.Lerp(n00, n10, sx);
            float nx1 = Mathf.Lerp(n01, n11, sx);
            float valor = Mathf.Lerp(nx0, nx1, sy);

            return Mathf.Clamp01(0.5f + valor * 0.70710678f);
        }

        /// <summary>
        /// Perlin 2D periódico nos dois eixos (usado na corda).
        /// </summary>
        private static float PerlinPeriodico2D(float u, float v, int periodo, uint semente)
        {
            float px = u * periodo;
            float py = v * periodo;
            int x0 = Mathf.FloorToInt(px);
            int y0 = Mathf.FloorToInt(py);
            float fx = px - x0;
            float fy = py - y0;

            int ix0 = Envolver(x0, periodo);
            int iy0 = Envolver(y0, periodo);
            int ix1 = Envolver(x0 + 1, periodo);
            int iy1 = Envolver(y0 + 1, periodo);

            float sx = Suavizar(fx);
            float sy = Suavizar(fy);

            float n00 = ProdutoGradiente(ix0, iy0, fx,      fy,      semente);
            float n10 = ProdutoGradiente(ix1, iy0, fx - 1f, fy,      semente);
            float n01 = ProdutoGradiente(ix0, iy1, fx,      fy - 1f, semente);
            float n11 = ProdutoGradiente(ix1, iy1, fx - 1f, fy - 1f, semente);

            float nx0 = Mathf.Lerp(n00, n10, sx);
            float nx1 = Mathf.Lerp(n01, n11, sx);
            float valor = Mathf.Lerp(nx0, nx1, sy);

            return Mathf.Clamp01(0.5f + valor * 0.70710678f);
        }

        private static float ProdutoGradiente(int ix, int iy, float dx, float dy, uint semente)
        {
            float angulo = Hash01(ix, iy, semente) * (Mathf.PI * 2f);
            return Mathf.Cos(angulo) * dx + Mathf.Sin(angulo) * dy;
        }

        private static float Suavizar(float t)
        {
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }
    }
}
