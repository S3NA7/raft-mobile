using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Gera as malhas esculpidas da Ilha Caverna (E8):
    /// 1. <c>TerrenoCaverna.asset</c>: ilha com praia de areia cinza-bege clara (mais escura e molhada na linha d'água),
    ///    rocha escura nos costões próximos à água, cascalho no pátio da entrada, manchas de musgo verde-escuro e
    ///    capim ralo nas partes altas e piso frio de rocha dentro da caverna (cor de vértice com ruído, como no
    ///    <see cref="GerarTerrenoSavana"/>).
    /// 2. <c>AbobadaCaverna.asset</c>: morro rochoso esculpido (10–16 m de altura, facetado, irregular, com degraus,
    ///    saliências e manchas de musgo/capim nos platôs) + casca interna orgânica 100% fechada sem fendas de céu,
    ///    com abertura exata na face Sul para encaixe da <c>EntradaCaverna</c> e divisória do <c>Portao_Moldura</c>.
    /// </summary>
    public static class GerarTerrenoCaverna
    {
        private const string PastaRaiz = "Assets/_Projeto";
        private const string PastaModelos = PastaRaiz + "/Modelos";
        private const string PastaCaverna = PastaModelos + "/Caverna";

        public const string CaminhoAssetTerreno = PastaCaverna + "/TerrenoCaverna.asset";
        public const string CaminhoAssetMorro = PastaCaverna + "/AbobadaCaverna.asset";

        /// <summary>Raio médio da linha d'água (m), usado no BiomaDefinicao.raioPraia.</summary>
        public const float RaioPraiaMedio = 24f;
        public const float AlturaPisoSalao = 1.65f;

        private const float RaioBordaExterna = 40f;
        private const float MargemBaseInterpolacao = 8.5f;

        // Sementes determinísticas do terreno e do morro.
        private const uint SementeCosta = 8107u;
        private const uint SementeDegrau = 8209u;
        private const uint SementeRelevo = 8317u;
        private const uint SementeCor = 8623u;
        private const uint SementeJitter = 8419u;
        private const uint SementeMorro = 8831u;
        private const uint SementeMorroCor = 8951u;

        // ==================== Paleta do Terreno (sRGB -> Linear) ====================
        // Praia cinza-bege clara + areia molhada escura na linha d'água (M1-05)
        private static readonly Color CorFundoAgua = CorHex(0x55, 0x5B, 0x56);
        private static readonly Color CorAreiaMolhada = CorHex(0x63, 0x5B, 0x4C);
        private static readonly Color CorAreiaPraia = CorHex(0xC6, 0xBD, 0xA6);
        private static readonly Color CorAreiaPraiaClara = CorHex(0xD8, 0xD0, 0xBA);

        // Rocha costeira cinza-ardósia média perto da água e afloramentos costeiros (A8-05: família ardósia, sem pedra preta)
        private static readonly Color CorRochaAguaEscura = CorHex(0x5A, 0x66, 0x6A);
        private static readonly Color CorRochaAguaMedia = CorHex(0x6E, 0x7C, 0x7F);

        // Cascalho e terra batida perto da entrada da caverna (A1: aquece o acesso à mina)
        private static readonly Color CorCascalhoClaro = CorHex(0xAC, 0x9E, 0x89);
        private static readonly Color CorCascalhoMedio = CorHex(0x84, 0x7A, 0x6C);
        private static readonly Color CorCascalhoEscuro = CorHex(0x5E, 0x5A, 0x56);
        private static readonly Color CorTerraMina = CorHex(0x6D, 0x56, 0x3E);

        // Partes altas: rocha cinza-ardósia média combinando com Rocha_Caverna (sRGB ~0,46/0,53/0,54) + musgo escuro A8-04
        private static readonly Color CorRochaAlta = CorHex(0x78, 0x87, 0x89);
        private static readonly Color CorRochaAltaLuz = CorHex(0x8A, 0x98, 0x9A);
        private static readonly Color CorRochaAltaSombra = CorHex(0x66, 0x74, 0x77);
        private static readonly Color CorMusgoEscuro = CorHex(0x2E, 0x42, 0x29);
        private static readonly Color CorMusgoMedio = CorHex(0x45, 0x5D, 0x38);
        private static readonly Color CorCapimRalo = CorHex(0x52, 0x66, 0x3B);
        private static readonly Color CorCapimSeco = CorHex(0x6A, 0x75, 0x48);

        // Piso interno da caverna (A8-05: escuro por falta de luz na ZonaEscuridaoCaverna, não por pedra preta)
        private static readonly Color CorPisoSalao = CorHex(0x64, 0x67, 0x6A);
        private static readonly Color CorPisoSalaoEscuro = CorHex(0x50, 0x55, 0x5A);
        private static readonly Color CorPisoTerraInterna = CorHex(0x6E, 0x5A, 0x46);
        private static readonly Color CorPisoMusgoInterno = CorHex(0x36, 0x4D, 0x34);

        // ==================== Paleta do Morro Rochoso (sRGB -> Linear) ====================
        // A8-05: cinza-ardósia médio levemente azul-esverdeado (mesma família de Rocha_Caverna, legível a 150 m)
        private static readonly Color CorMorroBase = CorHex(0x64, 0x72, 0x75);
        private static readonly Color CorMorroMeio = CorHex(0x78, 0x87, 0x89);
        private static readonly Color CorMorroEstrato = CorHex(0x6C, 0x7A, 0x7D);
        private static readonly Color CorMorroCume = CorHex(0x88, 0x97, 0x99);
        private static readonly Color CorMorroTopoClaro = CorHex(0x96, 0xA3, 0xA4);
        private static readonly Color CorInternoParede = CorHex(0x5C, 0x68, 0x6C);
        private static readonly Color CorInternoParedeTerra = CorHex(0x66, 0x56, 0x48);
        private static readonly Color CorInternoParedeMusgo = CorHex(0x34, 0x49, 0x34);
        private static readonly Color CorInternoTeto = CorHex(0x4C, 0x57, 0x5C);

        // Centro e dimensões do morro rochoso (espaço local da ilha)
        private const float CentroMorroZ = 10.6f;

        private enum ModoRaioAnel
        {
            FracaoCosta,
            MargemExterna,
            InterpolacaoBorda
        }

        private readonly struct DefinicaoAnel
        {
            public readonly int Setores;
            public readonly ModoRaioAnel Modo;
            public readonly float Valor;
            public readonly float FatorJitter;

            public DefinicaoAnel(int setores, ModoRaioAnel modo, float valor, float fatorJitter)
            {
                Setores = setores;
                Modo = modo;
                Valor = valor;
                FatorJitter = fatorJitter;
            }
        }

        // 28 anéis radiais adaptativos (~3.800 triângulos) com maior densidade na praia e no pátio da entrada.
        private static readonly DefinicaoAnel[] AneisTerreno =
        {
            new DefinicaoAnel(16, ModoRaioAnel.FracaoCosta, 0.065f, 0.35f),
            new DefinicaoAnel(16, ModoRaioAnel.FracaoCosta, 0.130f, 0.55f),

            new DefinicaoAnel(32, ModoRaioAnel.FracaoCosta, 0.200f, 0.65f),
            new DefinicaoAnel(32, ModoRaioAnel.FracaoCosta, 0.270f, 0.72f),
            new DefinicaoAnel(32, ModoRaioAnel.FracaoCosta, 0.340f, 0.78f),

            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.405f, 0.80f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.465f, 0.80f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.525f, 0.78f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.585f, 0.75f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.640f, 0.72f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.695f, 0.66f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.748f, 0.58f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.798f, 0.48f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.844f, 0.32f),

            // Transição 64 -> 128: faixa da praia molhada, linha d'água e raso imediato (128 setores, sem bicos)
            new DefinicaoAnel(128, ModoRaioAnel.FracaoCosta, 0.886f, 0.08f),
            new DefinicaoAnel(128, ModoRaioAnel.FracaoCosta, 0.924f, 0.00f),
            new DefinicaoAnel(128, ModoRaioAnel.FracaoCosta, 0.958f, 0.00f),
            new DefinicaoAnel(128, ModoRaioAnel.FracaoCosta, 0.982f, 0.00f),
            new DefinicaoAnel(128, ModoRaioAnel.FracaoCosta, 1.000f, 0.00f), // linha d'água (y = 0)

            new DefinicaoAnel(128, ModoRaioAnel.MargemExterna, 0.75f, 0.00f),
            new DefinicaoAnel(128, ModoRaioAnel.MargemExterna, 1.85f, 0.00f),
            new DefinicaoAnel(128, ModoRaioAnel.MargemExterna, 3.40f, 0.08f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 5.60f, 0.22f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 8.50f, 0.18f),

            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.28f, 0.16f),
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.56f, 0.12f),
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.80f, 0.06f),
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 1.00f, 0.00f),
        };

        // ==================== 1. Terreno da Ilha Caverna ====================

        /// <summary>Cria ou atualiza a malha do terreno da Caverna preservando o GUID do asset.</summary>
        public static Mesh GerarTerreno(string caminhoAsset = CaminhoAssetTerreno)
        {
            GarantirPasta(PastaRaiz, "Modelos");
            GarantirPasta(PastaModelos, "Caverna");

            ConstruirGeometriaTerreno(out Vector3[] posicoesBase, out int[] indicesBase);
            Vector3[] normaisSuaves = CalcularNormaisSuaves(posicoesBase, indicesBase);

            ConstruirMalhaFinalTerreno(
                posicoesBase,
                indicesBase,
                normaisSuaves,
                out Vector3[] verticesFinais,
                out Vector3[] normaisFinais,
                out Color[] coresFinais,
                out int[] triangulosFinais);

            Mesh malha = SalvarAssetMalha(caminhoAsset, "TerrenoCaverna",
                verticesFinais, normaisFinais, null, coresFinais, triangulosFinais);

            // M1-05: assa a máscara da costa ("caverna") com a mesma função de altura da malha.
            GerarTerrenoIlha.AssarMascaraCosta("caverna", RaioBordaExterna, Altura);

            Debug.Log($"[GerarTerrenoCaverna] Terreno salvo em {caminhoAsset}: " +
                      $"{triangulosFinais.Length / 3} triângulos, {verticesFinais.Length} vértices.");
            return malha;
        }

        /// <summary>Altura exata (m, espaço local da ilha) da superfície do terreno da Caverna em (x, z).</summary>
        public static float Altura(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float dirX = r > 1e-5f ? x / r : 1f;
            float dirZ = r > 1e-5f ? z / r : 0f;

            float rCosta = RaioCosta(dirX, dirZ);
            float distCosta = r - rCosta;

            if (distCosta >= 0f)
            {
                // Rampa submersa inicial firme (M1-05): evita "dedos" quando o vale da onda passa na praia.
                float tFundo = Mathf.Clamp01(distCosta / 16f);
                float quedaInicial = -0.50f * (1f - Mathf.Exp(-distCosta / 2.4f));
                float hAgua = quedaInicial - 3.20f * (0.70f * tFundo + 0.30f * SuavizarQuintica(tFundo));
                float pesoBanco = SuavizarQuintica(Mathf.Clamp01((distCosta - 2.5f) / 5.0f));
                float banco = (Perlin2D(x * 0.08f + 5.3f, z * 0.08f + 9.1f, SementeRelevo + 31u) - 0.5f) * 0.20f;
                return hAgua + banco * pesoBanco;
            }

            float dentro = -distCosta;

            // 1. Praia larga e suave na borda da ilha (0 até ~0,65 m), destacando areia molhada e areia seca clara.
            float tPraia = Mathf.Clamp01(dentro / 4.8f);
            float hPraia = 0.65f * Mathf.Sin(tPraia * (Mathf.PI * 0.5f));

            // 2. Subida natural para o patamar rochoso (~1,65 m).
            float ruidoDegrau = (Perlin2D(x * 0.09f + 11.2f, z * 0.09f + 6.4f, SementeDegrau) - 0.5f) * 1.6f;
            float inicioDegrau = 3.5f + ruidoDegrau;
            float fatorPatamar = SuavizarQuintica(Mathf.Clamp01((dentro - inicioDegrau) / 3.8f));
            float hPatamar = (AlturaPisoSalao - 0.65f) * fatorPatamar;

            // 3. Ondulação rochosa nas áreas externas.
            float ond = (Perlin2D(x * 0.075f + 4.1f, z * 0.075f + 9.2f, SementeRelevo) - 0.5f) * 0.52f
                      + (Perlin2D(x * 0.17f + 19.4f, z * 0.17f + 3.8f, SementeRelevo + 97u) - 0.5f) * 0.18f;
            float pesoOnd = SuavizarQuintica(Mathf.Clamp01(dentro / 3.6f)) * (0.25f + 0.75f * fatorPatamar);
            float hExterno = hPraia + hPatamar + ond * pesoOnd;

            // 4. Costões levemente elevados nos flancos Leste/Oeste/Norte para ancorar a base do morro.
            float distLateral = Mathf.Abs(x) - 14.5f;
            if (distLateral > 0f && z > -5f)
            {
                float pesoBorda = SuavizarCubica(Mathf.Clamp01(distLateral / 5.5f))
                                * SuavizarCubica(Mathf.Clamp01(dentro / 4.2f));
                hExterno += 1.45f * pesoBorda;
            }

            // 5. Nivelamento firme do Pátio da Entrada + Salão + Alcovas + Galeria + Câmara do Tesouro em y = 1.65 m.
            float pesoPatio = PesoRetanguloSuave(x, z, -5.6f, 5.6f, -6.6f, 0.6f, 2.8f);
            float pesoSalao = PesoRetanguloSuave(x, z, -13.6f, 13.6f, -0.8f, 11.2f, 2.2f);
            float pesoGaleria = PesoRetanguloSuave(x, z, -7.5f, 7.5f, 10.6f, 23.6f, 1.8f);
            float pesoPlano = Mathf.Max(pesoPatio, Mathf.Max(pesoSalao, pesoGaleria));
            float h = Mathf.Lerp(hExterno, AlturaPisoSalao, pesoPlano);

            // 6. Depressão rasa da Poça do Reflexo em (0, 4.5), descendo suavemente até 1.46 m.
            float distPoca = Mathf.Sqrt(x * x + (z - 4.5f) * (z - 4.5f));
            float pesoPoca = 1f - SuavizarCubica(Mathf.Clamp01((distPoca - 1.15f) / 1.25f));
            h = Mathf.Lerp(h, 1.46f, pesoPoca);

            // 7. Fenda subterrânea sob a PonteLevadica (z in [15.2, 19.0], x in [-4.5, +4.5]), descendo até -0.35 m.
            float pesoFenda = PesoRetanguloSuave(x, z, -4.4f, 4.4f, 15.35f, 18.85f, 0.55f);
            h = Mathf.Lerp(h, -0.35f, pesoFenda);

            return h;
        }

        /// <summary>Raio da linha d'água (y = 0): média ~24 m, enseada arenosa ao Sul (-Z) e península Norte (+Z), suavizado (M1-05).</summary>
        public static float RaioCosta(float dirX, float dirZ)
        {
            return GerarTerrenoIlha.SuavizarRaioCircular(dirX, dirZ, RaioCostaBruto);
        }

        private static float RaioCostaBruto(float dirX, float dirZ)
        {
            float raio = 23.6f;
            raio += 5.8f * PesoDirecao(dirX, dirZ, 0f, 1f, 0.20f);       // península rochosa Norte
            raio += 2.2f * PesoDirecao(dirX, dirZ, 0.96f, 0.25f, 0.35f); // flanco Leste
            raio += 2.2f * PesoDirecao(dirX, dirZ, -0.96f, 0.25f, 0.35f);// flanco Oeste
            raio -= 3.6f * PesoDirecao(dirX, dirZ, 0f, -1f, 0.50f);      // enseada de desembarque Sul

            float irreg = (Perlin2D(dirX * 0.95f + 3.2f, dirZ * 0.95f + 7.4f, SementeCosta) - 0.5f) * 1.00f;
            return raio + irreg;
        }

        /// <summary>Altura aproximada do teto interno da caverna em (x, z), útil para assentar estalactites sem flutuar.</summary>
        public static float AlturaTetoInterno(float x, float z)
        {
            if (z < 10.65f)
            {
                float nx = Mathf.Clamp(x / 13.8f, -0.98f, 0.98f);
                float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - nx * nx));
                float tEntrada = SuavizarCubica(Mathf.Clamp01(z / 2.6f));
                float yTopo = Mathf.Lerp(6.15f, 7.65f, tEntrada);
                return 0.85f + Mathf.Pow(sinA, 0.78f) * (yTopo - 0.85f);
            }
            else
            {
                float nx = Mathf.Clamp(x / 7.45f, -0.98f, 0.98f);
                float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - nx * nx));
                float tFundo = SuavizarCubica(Mathf.Clamp01((23.6f - z) / 2.6f));
                float yTopo = Mathf.Lerp(5.85f, 6.80f, tFundo);
                return -0.75f + Mathf.Pow(sinA, 0.78f) * (yTopo + 0.75f);
            }
        }

        private static void ConstruirGeometriaTerreno(out Vector3[] posicoes, out int[] indices)
        {
            var listaPosicoes = new List<Vector3>(1900);
            var listaIndices = new List<int>(11600);

            listaPosicoes.Add(new Vector3(0f, Altura(0f, 0f), 0f));

            int[] inicioAnel = new int[AneisTerreno.Length];
            for (int a = 0; a < AneisTerreno.Length; a++)
            {
                DefinicaoAnel def = AneisTerreno[a];
                inicioAnel[a] = listaPosicoes.Count;
                int setores = def.Setores;
                float passoAng = (Mathf.PI * 2f) / setores;

                for (int s = 0; s < setores; s++)
                {
                    float ang = s * passoAng;
                    float dirX = Mathf.Cos(ang);
                    float dirZ = Mathf.Sin(ang);
                    float rCosta = RaioCosta(dirX, dirZ);

                    float raio = def.Modo switch
                    {
                        ModoRaioAnel.FracaoCosta => rCosta * def.Valor,
                        ModoRaioAnel.MargemExterna => rCosta + def.Valor,
                        _ => Mathf.Lerp(rCosta + MargemBaseInterpolacao, RaioBordaExterna, def.Valor),
                    };

                    float vx = dirX * raio;
                    float vz = dirZ * raio;

                    if (def.FatorJitter > 0f)
                    {
                        float amp = Mathf.Min(0.22f, passoAng * raio * 0.14f) * def.FatorJitter;
                        vx += (Hash01(a * 131 + s, 19, SementeJitter) - 0.5f) * 2f * amp;
                        vz += (Hash01(a * 131 + s, 47, SementeJitter) - 0.5f) * 2f * amp;
                    }

                    listaPosicoes.Add(new Vector3(vx, Altura(vx, vz), vz));
                }
            }

            posicoes = listaPosicoes.ToArray();

            int setoresMiolo = AneisTerreno[0].Setores;
            int baseAnel0 = inicioAnel[0];
            for (int s = 0; s < setoresMiolo; s++)
            {
                int prox = (s + 1) % setoresMiolo;
                AdicionarTrianguloCima(listaIndices, posicoes, 0, baseAnel0 + prox, baseAnel0 + s);
            }

            for (int a = 0; a < AneisTerreno.Length - 1; a++)
            {
                int sInt = AneisTerreno[a].Setores;
                int sExt = AneisTerreno[a + 1].Setores;
                int bInt = inicioAnel[a];
                int bExt = inicioAnel[a + 1];

                if (sInt == sExt)
                {
                    for (int s = 0; s < sInt; s++)
                    {
                        int prox = (s + 1) % sInt;
                        int i0 = bInt + s;
                        int i1 = bInt + prox;
                        int e0 = bExt + s;
                        int e1 = bExt + prox;

                        float dA = (posicoes[i1] - posicoes[e0]).sqrMagnitude;
                        float dB = (posicoes[i0] - posicoes[e1]).sqrMagnitude;
                        bool usarDiagA = Mathf.Abs(dA - dB) > 1e-4f ? (dA < dB) : (((a + s) & 1) == 0);

                        if (usarDiagA)
                        {
                            AdicionarTrianguloCima(listaIndices, posicoes, i0, i1, e0);
                            AdicionarTrianguloCima(listaIndices, posicoes, i1, e1, e0);
                        }
                        else
                        {
                            AdicionarTrianguloCima(listaIndices, posicoes, i0, i1, e1);
                            AdicionarTrianguloCima(listaIndices, posicoes, i0, e1, e0);
                        }
                    }
                }
                else if (sExt == sInt * 2)
                {
                    for (int s = 0; s < sInt; s++)
                    {
                        int i0 = bInt + s;
                        int i1 = bInt + (s + 1) % sInt;
                        int e0 = bExt + (s * 2);
                        int eM = bExt + (s * 2 + 1);
                        int e1 = bExt + ((s * 2 + 2) % sExt);

                        AdicionarTrianguloCima(listaIndices, posicoes, i0, eM, e0);
                        AdicionarTrianguloCima(listaIndices, posicoes, i0, i1, eM);
                        AdicionarTrianguloCima(listaIndices, posicoes, i1, e1, eM);
                    }
                }
                else if (sInt == sExt * 2)
                {
                    for (int s = 0; s < sExt; s++)
                    {
                        int i0 = bInt + (s * 2);
                        int iM = bInt + (s * 2 + 1);
                        int i1 = bInt + ((s * 2 + 2) % sInt);
                        int e0 = bExt + s;
                        int e1 = bExt + (s + 1) % sExt;

                        AdicionarTrianguloCima(listaIndices, posicoes, i0, iM, e0);
                        AdicionarTrianguloCima(listaIndices, posicoes, iM, e1, e0);
                        AdicionarTrianguloCima(listaIndices, posicoes, iM, i1, e1);
                    }
                }
            }

            indices = listaIndices.ToArray();
        }

        private static void ConstruirMalhaFinalTerreno(
            Vector3[] posicoesBase,
            int[] indicesBase,
            Vector3[] normaisSuaves,
            out Vector3[] verticesFinais,
            out Vector3[] normaisFinais,
            out Color[] coresFinais,
            out int[] triangulosFinais)
        {
            bool converterLinear = PlayerSettings.colorSpace == ColorSpace.Linear;
            int qtdBase = posicoesBase.Length;
            // A1: normais suaves em todo o terreno (sem facetas com cara de papel amassado).
            verticesFinais = new Vector3[qtdBase];
            normaisFinais = new Vector3[qtdBase];
            coresFinais = new Color[qtdBase];
            for (int i = 0; i < qtdBase; i++)
            {
                verticesFinais[i] = posicoesBase[i];
                normaisFinais[i] = normaisSuaves[i];
                coresFinais[i] = CalcularCorVerticeTerreno(posicoesBase[i], normaisSuaves[i], normaisSuaves[i], converterLinear);
            }
            triangulosFinais = new int[indicesBase.Length];
            System.Array.Copy(indicesBase, triangulosFinais, indicesBase.Length);
        }

        private static Color CalcularCorVerticeTerreno(Vector3 pos, Vector3 normalSuave, Vector3 normalFinal, bool converterLinear)
        {
            float x = pos.x;
            float y = pos.y;
            float z = pos.z;

            float ruidoBorda = Perlin2D(x * 0.13f + 4.2f, z * 0.13f + 11.7f, SementeCor);
            float ruidoGrande = Perlin2D(x * 0.085f + 18.1f, z * 0.085f + 6.3f, SementeCor + 101u);
            float ruidoMedio = Perlin2D(x * 0.21f + 2.9f, z * 0.21f + 24.5f, SementeCor + 211u);
            float ruidoFino = Perlin2D(x * 0.42f + 33.1f, z * 0.42f + 14.2f, SementeCor + 307u);
            float ruidoMusgo = Perlin2D(x * 0.11f + 51.3f, z * 0.11f + 7.9f, SementeCor + 409u);
            float ruidoCapim = Perlin2D(x * 0.15f + 12.6f, z * 0.15f + 43.8f, SementeCor + 521u);

            // 1. Fundo submerso -> faixa de areia molhada escura (y de -0,3 a +0,6 m, M1-05) -> areia cinza-bege clara.
            float tFundo = SuavizarCubica(Mathf.Clamp01((y + 2.6f) / 2.3f));
            Color corPraia = Color.Lerp(CorFundoAgua, CorAreiaMolhada, tFundo);

            float centroUmido = SuavizarCubica(Mathf.Clamp01((y + 0.45f) / 0.30f))
                              * (1f - SuavizarCubica(Mathf.Clamp01((y - 0.20f) / 0.36f)));
            corPraia = Color.Lerp(corPraia, corPraia * 0.86f, centroUmido);
            corPraia.a = 1f;

            float linhaSeca = 0.58f + (ruidoBorda - 0.5f) * 0.14f;
            float tSeca = SuavizarCubica(Mathf.Clamp01((y - (linhaSeca - 0.30f)) / 0.34f));
            Color areiaSeca = Color.Lerp(CorAreiaPraia, CorAreiaPraiaClara, ruidoGrande * 0.55f + ruidoMedio * 0.20f);
            corPraia = Color.Lerp(corPraia, areiaSeca, tSeca);

            // 2. Rocha escura perto da água nos costões (fora da enseada arenosa central ao Sul).
            float enseadaSul = PesoRetanguloSuave(x, z, -9.5f, 9.5f, -25.0f, -8.5f, 5.5f);
            float faixaCosteira = (1f - SuavizarCubica(Mathf.Clamp01((y - 1.35f) / 0.75f)))
                                * SuavizarCubica(Mathf.Clamp01((y + 1.10f) / 0.90f));
            float manchasRochaAgua = SuavizarCubica(Mathf.Clamp01((ruidoGrande * 0.70f + ruidoMedio * 0.30f - 0.42f) / 0.24f));
            float normalYRef = normalSuave.y * 0.75f + normalFinal.y * 0.25f;
            float inclinacaoRocha = SuavizarCubica(Mathf.Clamp01((0.93f - normalYRef) / 0.12f));
            float pesoRochaAgua = Mathf.Clamp01((manchasRochaAgua * 0.78f + inclinacaoRocha * 0.55f)
                                * faixaCosteira * (1f - enseadaSul * 0.82f));
            Color corRochaAgua = Color.Lerp(CorRochaAguaEscura, CorRochaAguaMedia, ruidoMedio);
            // Escurece suavemente a rocha costeira molhada na faixa [-0,3, +0,6 m] sem virar preto.
            float pesoRochaMolhada = SuavizarCubica(Mathf.Clamp01((y + 0.45f) / 0.30f))
                                   * (1f - SuavizarCubica(Mathf.Clamp01((y - 0.32f) / 0.34f)));
            corRochaAgua = Color.Lerp(corRochaAgua, corRochaAgua * 0.86f, pesoRochaMolhada);
            corRochaAgua.a = 1f;
            Color cor = Color.Lerp(corPraia, corRochaAgua, pesoRochaAgua);

            // 3. Parte alta externa: rocha cinza-ardósia variada + manchas de musgo verde-escuro + capim ralo.
            float alturaAlta = 0.98f + (ruidoBorda - 0.5f) * 0.34f;
            float pesoAlta = SuavizarCubica(Mathf.Clamp01((y - (alturaAlta - 0.26f)) / 0.58f));

            Color corAlta = ruidoGrande < 0.5f
                ? Color.Lerp(CorRochaAltaSombra, CorRochaAlta, ruidoGrande * 2f)
                : Color.Lerp(CorRochaAlta, CorRochaAltaLuz, (ruidoGrande - 0.5f) * 2f);

            // Manchas expressivas de musgo verde-escuro nas partes altas.
            float pesoMusgo = SuavizarCubica(Mathf.Clamp01((ruidoMusgo - 0.44f) / 0.24f))
                            * SuavizarCubica(Mathf.Clamp01((normalYRef - 0.72f) / 0.18f));
            Color tomMusgo = Color.Lerp(CorMusgoEscuro, CorMusgoMedio, ruidoMedio);
            corAlta = Color.Lerp(corAlta, tomMusgo, pesoMusgo * 0.86f);

            // Manchas de capim ralo verde-oliva/seco nas bordas altas iluminadas.
            float pesoCapim = SuavizarCubica(Mathf.Clamp01((ruidoCapim - 0.52f) / 0.22f))
                            * SuavizarCubica(Mathf.Clamp01((normalYRef - 0.80f) / 0.14f));
            Color tomCapim = Color.Lerp(CorCapimRalo, CorCapimSeco, ruidoFino);
            corAlta = Color.Lerp(corAlta, tomCapim, pesoCapim * 0.78f);

            cor = Color.Lerp(cor, corAlta, pesoAlta);

            // 4. Cascalho e terra batida perto da entrada e trilha descendo até a praia Sul (A1: aquece o acesso).
            float pesoPatio = PesoRetanguloSuave(x, z, -6.2f, 6.2f, -10.8f, 0.4f, 4.4f);
            float pesoTrilha = PesoRetanguloSuave(x, z, -2.8f, 2.8f, -15.5f, -5.0f, 3.4f) * 0.78f;
            float pesoCascalho = Mathf.Clamp01(Mathf.Max(pesoPatio, pesoTrilha)
                               * SuavizarCubica(Mathf.Clamp01((y - 0.42f) / 0.45f)));
            if (pesoCascalho > 0.001f)
            {
                float sinalPedra = ruidoMedio * 0.55f + ruidoFino * 0.45f;
                Color corCascalho = sinalPedra < 0.5f
                    ? Color.Lerp(CorCascalhoEscuro, CorCascalhoMedio, sinalPedra * 2f)
                    : Color.Lerp(CorCascalhoMedio, CorCascalhoClaro, (sinalPedra - 0.5f) * 2f);
                // Miolo da trilha e pátio em frente à mina tem terra batida quente de mineração.
                float pesoTerraCentro = PesoRetanguloSuave(x, z, -3.4f, 3.4f, -12.0f, 0.2f, 3.2f)
                                      * (0.45f + 0.55f * ruidoGrande);
                corCascalho = Color.Lerp(corCascalho, CorTerraMina, pesoTerraCentro * 0.58f);
                cor = Color.Lerp(cor, corCascalho, pesoCascalho * 0.88f);
            }

            // 5. Interior da caverna (A1): ardósia neutra escura + trilha de terra de mina + musgo úmido (sem azul chapado).
            float dentroSalao = PesoRetanguloSuave(x, z, -13.6f, 13.6f, 0.2f, 11.2f, 1.8f);
            float dentroGaleria = PesoRetanguloSuave(x, z, -7.5f, 7.5f, 10.6f, 23.6f, 1.5f);
            float dentroCaverna = Mathf.Max(dentroSalao, dentroGaleria);
            if (dentroCaverna > 0.001f)
            {
                Color pisoInterno = Color.Lerp(CorPisoSalaoEscuro, CorPisoSalao, ruidoMedio * 0.65f + ruidoFino * 0.35f);

                // Trilha central de terra pisada da entrada até o Portão e na galeria do mecanismo.
                float trilhaMinaSalao = PesoRetanguloSuave(x, z, -2.6f, 2.6f, -0.5f, 10.6f, 2.4f);
                float trilhaMinaGaleria = PesoRetanguloSuave(x, z, -3.0f, 3.0f, 10.6f, 15.2f, 1.8f);
                float pesoTerraInt = Mathf.Max(trilhaMinaSalao, trilhaMinaGaleria) * (0.48f + 0.52f * ruidoGrande);
                pisoInterno = Color.Lerp(pisoInterno, CorPisoTerraInterna, pesoTerraInt * 0.68f);

                // Manchas discretas de musgo úmido nas bordas das alcovas e perto da Poça do Reflexo.
                float distPoca = Mathf.Sqrt(x * x + (z - 4.5f) * (z - 4.5f));
                float bordaPoca = SuavizarCubica(Mathf.Clamp01(1f - Mathf.Abs(distPoca - 2.3f) / 1.6f));
                float pesoMusgoInt = Mathf.Clamp01(
                    SuavizarCubica(Mathf.Clamp01((ruidoMusgo - 0.52f) / 0.24f)) * 0.55f + bordaPoca * 0.65f);
                pisoInterno = Color.Lerp(pisoInterno, CorPisoMusgoInterno, pesoMusgoInt * 0.62f);

                cor = Color.Lerp(cor, pisoInterno, dentroCaverna * 0.92f);
            }

            // Micro-variação de grão/pedra (como no GerarTerrenoSavana) para nunca ficar chapado.
            float grao = 0.90f + ruidoFino * 0.20f;
            cor = new Color(cor.r * grao, cor.g * grao, cor.b * grao, 1f);

            Color finalCor = converterLinear ? cor.linear : cor;
            finalCor.a = 1f;
            return finalCor;
        }

        // ==================== 2. Morro Rochoso Esculpido + Casca Interna Estanque ====================

        /// <summary>
        /// Cria ou atualiza a malha <c>AbobadaCaverna.asset</c>:
        /// - Exterior: morro rochoso esculpido com ruído, degraus, saliências e 2 picos assimétricos (10–16 m),
        ///   facetado low-poly e com manchas de musgo/capim nos platôs, sem paredes planas verticais nem fendas;
        /// - Interior: salão, divisória do portão, galeria e colarinho da entrada 100% soldados e encapsulados
        ///   dentro do morro (o jogador nunca vê o céu lá dentro).
        /// </summary>
        public static Mesh GerarMorroCaverna(string caminhoAsset = CaminhoAssetMorro)
        {
            GarantirPasta(PastaRaiz, "Modelos");
            GarantirPasta(PastaModelos, "Caverna");

            bool converterLinear = PlayerSettings.colorSpace == ColorSpace.Linear;
            var construtor = new ConstrutorMalhaFacetada();

            ConstruirCascaExternaMorro(construtor, converterLinear);
            ConstruirCascaInternaEstanque(construtor, converterLinear);

            // A1 (Bloco A): normais suavizadas por ângulo (52°) no morro inteiro, tirando o aspecto de papel
            // amassado sem mudar posições, triângulos nem colisor; só dobras agudas continuam marcadas.
            Vector3[] verticesMorro = construtor.Vertices.ToArray();
            int[] indicesMorro = construtor.Indices.ToArray();
            Vector3[] normaisMorro = GerarTerrenoIlha.SuavizarNormaisMalhaDesindexada(
                verticesMorro, indicesMorro, GerarTerrenoIlha.AnguloSuavizacaoTerrenoPadrao);

            Mesh malha = SalvarAssetMalha(
                caminhoAsset,
                "AbobadaCaverna",
                verticesMorro,
                normaisMorro,
                construtor.Uvs.ToArray(),
                construtor.Cores.ToArray(),
                construtor.Indices.ToArray());

            Debug.Log($"[GerarTerrenoCaverna] Morro/Abóbada salvo em {caminhoAsset}: " +
                      $"{construtor.Indices.Count / 3} triângulos, {construtor.Vertices.Count} vértices.");
            return malha;
        }

        private static void ConstruirCascaExternaMorro(ConstrutorMalhaFacetada m, bool converterLinear)
        {
            const int setores = 64;
            const int aneis = 18;
            float passoAng = (Mathf.PI * 2f) / setores;

            // A1: vértices compartilhados + normais suavizadas para tirar a cara de papel amassado do morro.
            int totalVerts = 1 + aneis * setores;
            var posicoes = new Vector3[totalVerts];
            posicoes[0] = AvaliarVerticeMorroExterno(0f, -1f, 0f);

            for (int a = 0; a < aneis; a++)
            {
                float u = (a + 1) / (float)aneis; // 1/18 até 1.0 (base enterrada em y = -0.65)
                int baseAnel = 1 + a * setores;
                for (int s = 0; s < setores; s++)
                {
                    float ang = s * passoAng;
                    float dirX = Mathf.Cos(ang);
                    float dirZ = Mathf.Sin(ang);
                    posicoes[baseAnel + s] = AvaliarVerticeMorroExterno(dirX, dirZ, u);
                }
            }

            var tris = new List<int>(aneis * setores * 6);

            // Coroa do topo (triângulos ao redor do pico central)
            for (int s = 0; s < setores; s++)
            {
                int prox = (s + 1) % setores;
                AdicionarIndiceTrianguloExternoMorro(tris, posicoes, 0, 1 + prox, 1 + s);
            }

            // Faixas do topo até a saia enterrada
            for (int a = 0; a < aneis - 1; a++)
            {
                int bAtual = 1 + a * setores;
                int bProx = 1 + (a + 1) * setores;
                for (int s = 0; s < setores; s++)
                {
                    int prox = (s + 1) % setores;
                    int i0 = bAtual + s;
                    int i1 = bAtual + prox;
                    int e0 = bProx + s;
                    int e1 = bProx + prox;

                    bool diagA = ((a + s) & 1) == 0;
                    if (diagA)
                    {
                        AdicionarIndiceTrianguloExternoMorro(tris, posicoes, i0, i1, e0);
                        AdicionarIndiceTrianguloExternoMorro(tris, posicoes, i1, e1, e0);
                    }
                    else
                    {
                        AdicionarIndiceTrianguloExternoMorro(tris, posicoes, i0, i1, e1);
                        AdicionarIndiceTrianguloExternoMorro(tris, posicoes, i0, e1, e0);
                    }
                }
            }

            int[] indicesArr = tris.ToArray();
            Vector3[] normaisSuaves = CalcularNormaisSuaves(posicoes, indicesArr);
            var cores = new Color[totalVerts];
            for (int i = 0; i < totalVerts; i++)
                cores[i] = CalcularCorFaceMorroExterno(posicoes[i], normaisSuaves[i], converterLinear);

            m.AdicionarSubMalhaSuave(posicoes, normaisSuaves, cores, indicesArr);
        }

        private static void AdicionarIndiceTrianguloExternoMorro(List<int> tris, Vector3[] posicoes, int ia, int ib, int ic)
        {
            Vector3 a = posicoes[ia];
            Vector3 b = posicoes[ib];
            Vector3 c = posicoes[ic];

            // Descarta apenas os triângulos que cruzam a boca da EntradaCaverna na face Sul.
            if (CruzaAberturaEntrada(a, b, c)) return;

            // Garante orientação voltada para FORA/CIMA do morro (winding consistente sem faces invertidas).
            Vector3 centro = (a + b + c) * (1f / 3f);
            Vector3 refFora = new Vector3(centro.x, Mathf.Max(2.0f, centro.y) + 4.0f, centro.z - CentroMorroZ);
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-8f) return;

            if (Vector3.Dot(n, refFora) < 0f)
            {
                tris.Add(ia);
                tris.Add(ic);
                tris.Add(ib);
            }
            else
            {
                tris.Add(ia);
                tris.Add(ib);
                tris.Add(ic);
            }
        }

        private static bool CruzaAberturaEntrada(Vector3 a, Vector3 b, Vector3 c)
        {
            // Só considera triângulos na face sul próxima à entrada (z < 1.2).
            if (a.z > 1.6f && b.z > 1.6f && c.z > 1.6f) return false;

            Vector3 centro = (a + b + c) * (1f / 3f);
            if (centro.z < 1.1f && Mathf.Abs(centro.x) < 2.15f && centro.y < 5.05f)
                return true;

            // Também remove qualquer triângulo que tenha vértice invadindo o vão transitável livre.
            if (PontoNoVaoEntrada(a) || PontoNoVaoEntrada(b) || PontoNoVaoEntrada(c))
                return true;

            return false;
        }

        private static bool PontoNoVaoEntrada(Vector3 p)
        {
            return p.z < 0.9f && Mathf.Abs(p.x) < 1.98f && p.y < 4.92f;
        }

        /// <summary>
        /// Calcula o raio da saia externa do morro a partir de (0, CentroMorroZ), cobrindo 100% do salão
        /// e da galeria sem invadir o mar nem tapar a câmera sul da entrada.
        /// </summary>
        private static float RaioBaseMorro(float dirX, float dirZ)
        {
            // Base elíptica que envolve Salão ([-13.8..13.8, -0.4..10.8]) e Galeria ([-7.4..7.4, 10.8..23.6]).
            // No Sul (dirZ = -1): rBase ~ 12.1 m -> z ≈ -1.5 (encaixa bem no meio da EntradaCaverna em z = -1.0).
            // Nos flancos Leste/Oeste (|dirX| = 1): rBase ~ 19.6 m -> cobre o salão de 13.8 m com encosta inclinada natural.
            // No Norte (dirZ = +1): rBase ~ 16.5 m -> z ≈ 27.1 (cobre a Câmara do Tesouro em z = 23.6 e cabe na ilha).
            float raio = 15.6f;

            // Alarga nos flancos do Salão Principal (Leste-Sul e Oeste-Sul)
            raio += 4.4f * PesoDirecao(dirX, dirZ, 0.97f, -0.24f, 0.22f);
            raio += 4.4f * PesoDirecao(dirX, dirZ, -0.97f, -0.24f, 0.22f);

            // Ombros suaves para emoldurar a boca da entrada sem invadir o pátio sul (4, -6)
            raio += 1.8f * PesoDirecao(dirX, dirZ, 0.62f, -0.78f, 0.58f);
            raio += 1.9f * PesoDirecao(dirX, dirZ, -0.62f, -0.78f, 0.58f);

            // Recuo controlado bem na face da entrada Sul para a EntradaCaverna emergir limpa da encosta
            // (rBase ~ 12.6 m no eixo Sul -> z ~ -2.0 m, encaixando perfeitamente no meio da EntradaCaverna).
            raio -= 3.0f * PesoDirecao(dirX, dirZ, 0f, -1f, 0.68f);

            // Afinamento suave nas diagonais Norte (onde só há a Galeria, mais estreita que o Salão)
            raio -= 1.6f * PesoDirecao(dirX, dirZ, 0.72f, 0.69f, 0.55f);
            raio -= 1.8f * PesoDirecao(dirX, dirZ, -0.72f, 0.69f, 0.55f);

            // Extensão rochosa cobrindo a Câmara do Tesouro ao Norte
            raio += 1.1f * PesoDirecao(dirX, dirZ, 0f, 1f, 0.45f);

            // Irregularidade orgânica do contorno (zerada na boca da entrada para encaixe exato)
            float mascaraEntrada = 1f - PesoDirecao(dirX, dirZ, 0f, -1f, 0.84f);
            float irreg = (Perlin2D(dirX * 1.8f + 5.2f, dirZ * 1.8f + 9.4f, SementeMorro) - 0.5f) * 2.1f;
            return raio + irreg * mascaraEntrada;
        }

        private static Vector3 AvaliarVerticeMorroExterno(float dirX, float dirZ, float u)
        {
            float rBase = RaioBaseMorro(dirX, dirZ);
            float uRad = Mathf.Pow(u, 0.92f);
            float r = rBase * uRad;

            float x = dirX * r;
            float z = CentroMorroZ + dirZ * r;

            // Máscara para não perturbar a saia enterrada (u = 1) nem a boca da entrada.
            float mascaraInterna = Mathf.Sin(u * Mathf.PI); // 0 no ápice e na base, 1 na encosta
            float mascaraEntrada = 1f - PesoRetanguloSuave(x, z, -3.2f, 3.2f, -2.8f, 0.8f, 2.4f);

            // Perfil vertical com 2 picos assimétricos + contrafortes laterais (A1: ombros cheios, menos cara de cone).
            float perfilBase = 1f - SuavizarCubica(Mathf.Pow(u, 1.56f));

            // Pico principal sobre o Salão (deslocado a Oeste-Sul para silhueta natural, ~13.8 m)
            float hPicoSul = 13.8f * Gaussiana2D(x + 2.6f, z - 7.4f, 14.2f, 11.2f);
            // Pico secundário sobre a Galeria Norte (deslocado a Leste, ~12.0 m)
            float hPicoNorte = 12.0f * Gaussiana2D(x - 2.4f, z - 17.6f, 10.8f, 9.6f);
            // Contraforte Oeste (~10.8 m) e Contraforte Leste (~10.2 m)
            float hOmbroOeste = 10.8f * Gaussiana2D(x + 11.4f, z - 5.2f, 8.8f, 8.0f);
            float hOmbroLeste = 10.2f * Gaussiana2D(x - 11.2f, z - 4.4f, 8.8f, 7.8f);

            float hMassa = Mathf.Max(Mathf.Max(hPicoSul, hPicoNorte), Mathf.Max(hOmbroOeste, hOmbroLeste));
            // Mistura a massa dos picos com uma base firme de 11.0 m para o morro ter corpo contínuo.
            float hBruta = Mathf.Lerp(11.0f, hMassa, 0.72f) * perfilBase;
            // Sobe suavemente a crista sem criar ponta cônica dura.
            hBruta += Mathf.Max(0f, hMassa - 10.2f) * 0.36f * Mathf.Clamp01(1.12f - u);

            // Ruído suave multi-oitava (A1: relevo orgânico de rocha sem aspecto de papel amassado).
            float ruidoGrande = (Perlin2D(x * 0.085f + 7.4f, z * 0.085f + 13.8f, SementeMorro + 37u) - 0.5f) * 1.80f;
            float ruidoMedio = (Perlin2D(x * 0.19f + 23.1f, z * 0.19f + 5.7f, SementeMorro + 109u) - 0.5f) * 0.42f;
            float h = hBruta + (ruidoGrande + ruidoMedio) * (0.35f + 0.65f * mascaraInterna) * (1f - u * 0.75f);

            // Estratos rochosos horizontais sutis.
            float faseEstrato = h * 0.82f + (Perlin2D(x * 0.11f + 41.0f, z * 0.11f + 19.0f, SementeMorro + 211u) - 0.5f) * 2.2f;
            float ondaEstrato = Mathf.Sin(faseEstrato);
            h += ondaEstrato * 0.24f * mascaraInterna * mascaraEntrada;

            // Saliências radiais contidas acompanhando os estratos.
            float deslRadial = (ondaEstrato * 0.34f + ruidoMedio * 0.36f) * mascaraInterna * mascaraEntrada;
            x += dirX * deslRadial;
            z += dirZ * deslRadial;

            // Desce a saia final (u = 1) abaixo do nível do chão para assentar sem fresta alguma.
            float ySaia = -0.65f;
            float tSaia = SuavizarCubica(Mathf.Clamp01((u - 0.88f) / 0.12f));
            h = Mathf.Lerp(h, ySaia, tSaia);

            // Garantia matemática de envoltória: o exterior NUNCA fica abaixo do teto interno da caverna!
            float yMin = AlturaMinimaEnvoltoriaExterna(x, z);
            if (h < yMin) h = yMin;

            return new Vector3(x, h, z);
        }

        /// <summary>
        /// Altura mínima da casca externa para encapsular 100% da casca interna (com folga >= 1,15 m),
        /// exceto na faixa da boca da EntradaCaverna onde o arco se abre para o pátio Sul.
        /// </summary>
        private static float AlturaMinimaEnvoltoriaExterna(float x, float z)
        {
            float yMin = -2.0f;

            // Envoltória do Salão Principal (x in [-14.4..14.4], z in [-0.2..11.2])
            if (z >= -0.30f && z <= 11.4f && Mathf.Abs(x) <= 14.4f)
            {
                float nx = Mathf.Abs(x) / 14.4f;
                float perfilArco = Mathf.Pow(Mathf.Sqrt(Mathf.Max(0f, 1f - nx * nx)), 0.78f);
                float tEntrada = SuavizarCubica(Mathf.Clamp01(z / 2.6f));
                float yTopoInt = Mathf.Lerp(6.15f, 7.65f, tEntrada);
                float yInt = 0.85f + perfilArco * (yTopoInt - 0.85f);
                float pesoZ = SuavizarCubica(Mathf.Clamp01((z + 0.30f) / 0.55f))
                            * SuavizarCubica(Mathf.Clamp01((11.4f - z) / 0.70f));
                // Na frente da boca central (|x| < 2.05, z < 0.15), deixa o arco da EntradaCaverna livre.
                if (z < 0.15f && Mathf.Abs(x) < 2.05f)
                    yMin = Mathf.Max(yMin, Mathf.Lerp(0.2f, yInt + 0.90f, SuavizarCubica(Mathf.Clamp01((z + 0.15f) / 0.45f))));
                else
                    yMin = Mathf.Max(yMin, Mathf.Lerp(0.4f, yInt + 1.05f, pesoZ));
            }

            // Envoltória da Galeria Norte + Fenda + Câmara do Tesouro (x in [-8.0..8.0], z in [10.4..24.1])
            if (z >= 10.4f && z <= 24.2f && Mathf.Abs(x) <= 8.0f)
            {
                float nx = Mathf.Abs(x) / 8.0f;
                float perfilArco = Mathf.Pow(Mathf.Sqrt(Mathf.Max(0f, 1f - nx * nx)), 0.78f);
                float tFundo = SuavizarCubica(Mathf.Clamp01((23.6f - z) / 2.6f));
                float yTopoInt = Mathf.Lerp(5.85f, 6.80f, tFundo);
                float yInt = -0.75f + perfilArco * (yTopoInt + 0.75f);
                float pesoZ = SuavizarCubica(Mathf.Clamp01((24.2f - z) / 0.75f));
                yMin = Mathf.Max(yMin, Mathf.Lerp(0.2f, yInt + 1.10f, pesoZ));
            }

            return yMin;
        }

        private static Color CalcularCorFaceMorroExterno(Vector3 pos, Vector3 normal, bool converterLinear)
        {
            float ruidoGrande = Perlin2D(pos.x * 0.10f + 9.2f, pos.z * 0.10f + 17.5f, SementeMorroCor);
            float ruidoEstrato = Perlin2D(pos.x * 0.18f + pos.y * 0.32f, pos.z * 0.18f - pos.y * 0.25f, SementeMorroCor + 83u);
            float ruidoMusgo = Perlin2D(pos.x * 0.14f + 31.4f, pos.z * 0.14f + 6.1f, SementeMorroCor + 197u);
            float ruidoCapim = Perlin2D(pos.x * 0.20f + 5.8f, pos.z * 0.20f + 44.2f, SementeMorroCor + 311u);

            // Gradiente de altura: base escura (AO falso) -> encosta cinza-ardósia -> crista clara.
            float hNorm = Mathf.Clamp01((pos.y - 0.6f) / 13.5f);
            Color cor;
            if (hNorm < 0.35f)
            {
                cor = Color.Lerp(CorMorroBase, CorMorroMeio, SuavizarCubica(hNorm / 0.35f));
            }
            else if (hNorm < 0.78f)
            {
                cor = Color.Lerp(CorMorroMeio, CorMorroCume, SuavizarCubica((hNorm - 0.35f) / 0.43f));
            }
            else
            {
                cor = Color.Lerp(CorMorroCume, CorMorroTopoClaro, SuavizarCubica((hNorm - 0.78f) / 0.22f));
            }

            // Faixas horizontais sutis de estratos de rocha (A8-05: sem escurecimento excessivo).
            float faixaEstrato = 0.5f + 0.5f * Mathf.Sin(pos.y * 1.15f + ruidoGrande * 3.2f);
            cor = Color.Lerp(cor, CorMorroEstrato, faixaEstrato * 0.24f);

            // Manchas de musgo verde-musgo escuro e capim ralo nos platôs/degraus voltados para cima.
            if (normal.y > 0.54f && pos.y > 1.8f)
            {
                float plano = SuavizarCubica(Mathf.Clamp01((normal.y - 0.54f) / 0.28f));
                float pesoMusgo = SuavizarCubica(Mathf.Clamp01((ruidoMusgo - 0.36f) / 0.28f)) * plano;
                Color tomMusgo = Color.Lerp(CorMusgoEscuro, CorMusgoMedio, ruidoEstrato);
                cor = Color.Lerp(cor, tomMusgo, pesoMusgo * 0.76f);

                float pesoCapim = SuavizarCubica(Mathf.Clamp01((ruidoCapim - 0.54f) / 0.24f)) * plano;
                Color tomCapim = Color.Lerp(CorCapimRalo, CorCapimSeco, ruidoGrande);
                cor = Color.Lerp(cor, tomCapim, pesoCapim * 0.50f);
            }

            // Variação suave por orientação (normal) e ruído de rocha: lado claro e escuro vêm do toon, não de preto.
            float varNormal = Mathf.Lerp(0.95f, 1.05f, Mathf.Clamp01(normal.y));
            float varSuave = (0.95f + ruidoEstrato * 0.10f) * varNormal;
            cor = new Color(Mathf.Clamp01(cor.r * varSuave), Mathf.Clamp01(cor.g * varSuave), Mathf.Clamp01(cor.b * varSuave), 1f);

            Color finalCor = converterLinear ? cor.linear : cor;
            finalCor.a = 1f;
            return finalCor;
        }

        // ==================== Casca Interna Estanque (Salão + Divisória + Galeria) ====================

        private static void ConstruirCascaInternaEstanque(ConstrutorMalhaFacetada m, bool converterLinear)
        {
            // 1. Abóbada interna do Salão Principal (z in [0.0, 10.55], meiaLargura 13.8, yBase 0.85, teto 6.15 na boca -> 7.65 no centro)
            Vector3[,] salao = ConstruirTunelInterno(
                m, zIni: 0.00f, zFim: 10.55f, passosZ: 10,
                meiaLargura: 13.8f, yBase: 0.85f, yTopoIni: 6.15f, yTopoMeio: 7.65f, yTopoFim: 7.55f,
                segmentosArco: 16, ampRuido: 0.36f, sementeLocal: 9101u, converterLinear);

            // 2. Abóbada interna da Galeria Norte + Fenda + Câmara do Tesouro (z in [10.85, 23.60])
            Vector3[,] galeria = ConstruirTunelInterno(
                m, zIni: 10.85f, zFim: 23.60f, passosZ: 10,
                meiaLargura: 7.45f, yBase: -0.75f, yTopoIni: 6.75f, yTopoMeio: 6.80f, yTopoFim: 5.85f,
                segmentosArco: 14, ampRuido: 0.28f, sementeLocal: 9203u, converterLinear);

            // 3. Parede interna Sul (z = 0.00, olhando para +Z), 100% soldada ao anel inicial do Salão,
            //    com abertura arqueada exata para a EntradaCaverna (x in [-2.05, +2.05], y 0.85 -> 5.05).
            Vector3[] anelSalaoSul = ExtrairAnel(salao, 0);
            Vector3[] contornoEntradaSul = ContornoArcoAbertura(z: 0.00f, meiaLargura: 2.05f, yBase: 0.85f, yLateral: 3.95f, yTopo: 5.05f, anelSalaoSul.Length);
            FecharParedeComAbertura(m, anelSalaoSul, contornoEntradaSul, normalAlvo: Vector3.forward, converterLinear);

            // Colarinho interno da entrada (z = -1.35 até z = 0.00) + aba oculta dentro da EntradaCaverna:
            // veda 100% qualquer fresta oblíqua de céu entre o morro e a EntradaCaverna.
            Vector3[] contornoEntradaBoca = ContornoArcoAbertura(z: -1.35f, meiaLargura: 2.05f, yBase: 0.85f, yLateral: 3.95f, yTopo: 5.05f, anelSalaoSul.Length);
            ConectarAneisColarinho(m, contornoEntradaBoca, contornoEntradaSul, dentroParaCentro: true, converterLinear);

            Vector3[] abaOcultaEntrada = ContornoArcoAbertura(z: -1.35f, meiaLargura: 3.35f, yBase: 0.85f, yLateral: 5.05f, yTopo: 6.15f, anelSalaoSul.Length);
            FecharParedeComAbertura(m, abaOcultaEntrada, contornoEntradaBoca, normalAlvo: Vector3.forward, converterLinear);

            // 4. Parede divisória do Portão (z = 10.55 sul / z = 10.85 norte), 100% soldada aos dois túneis,
            //    deixando exatamente o vão do Portao_Moldura (x in [-1.26, +1.26], y 0.85 -> 4.72).
            Vector3[] anelSalaoNorte = ExtrairAnel(salao, salao.GetLength(0) - 1);
            Vector3[] vaoPortaoSul = ContornoRetangularAbertura(z: 10.55f, meiaLargura: 1.26f, yBase: 0.85f, yTopo: 4.72f, anelSalaoNorte.Length);
            FecharParedeComAbertura(m, anelSalaoNorte, vaoPortaoSul, normalAlvo: Vector3.back, converterLinear);

            Vector3[] anelGaleriaSul = ExtrairAnel(galeria, 0);
            Vector3[] vaoPortaoNorte = ContornoRetangularAbertura(z: 10.85f, meiaLargura: 1.26f, yBase: 0.85f, yTopo: 4.72f, anelGaleriaSul.Length);
            FecharParedeComAbertura(m, anelGaleriaSul, vaoPortaoNorte, normalAlvo: Vector3.forward, converterLinear);

            // Colarinho curto de 0.30 m no vão do portão (para não haver fresta lateral ao olhar de lado).
            Vector3[] vaoPortaoColA = ContornoRetangularAbertura(z: 10.55f, meiaLargura: 1.26f, yBase: 0.85f, yTopo: 4.72f, 15);
            Vector3[] vaoPortaoColB = ContornoRetangularAbertura(z: 10.85f, meiaLargura: 1.26f, yBase: 0.85f, yTopo: 4.72f, 15);
            ConectarAneisColarinho(m, vaoPortaoColA, vaoPortaoColB, dentroParaCentro: true, converterLinear);

            // 5. Parede interna do fundo Norte (z = 23.60, olhando para -Z), 100% soldada ao anel final da Galeria.
            Vector3[] anelGaleriaNorte = ExtrairAnel(galeria, galeria.GetLength(0) - 1);
            FecharParedeFundo(m, anelGaleriaNorte, new Vector3(0f, 3.0f, 23.60f), normalAlvo: Vector3.back, converterLinear);
        }

        private static Vector3[,] ConstruirTunelInterno(ConstrutorMalhaFacetada m,
            float zIni, float zFim, int passosZ,
            float meiaLargura, float yBase, float yTopoIni, float yTopoMeio, float yTopoFim,
            int segmentosArco, float ampRuido, uint sementeLocal, bool converterLinear)
        {
            var grade = new Vector3[passosZ + 1, segmentosArco + 1];

            for (int iz = 0; iz <= passosZ; iz++)
            {
                float tz = iz / (float)passosZ;
                float z = Mathf.Lerp(zIni, zFim, tz);
                float yTopo = tz < 0.25f
                    ? Mathf.Lerp(yTopoIni, yTopoMeio, SuavizarCubica(tz / 0.25f))
                    : (tz > 0.78f
                        ? Mathf.Lerp(yTopoMeio, yTopoFim, SuavizarCubica((tz - 0.78f) / 0.22f))
                        : yTopoMeio);
                float alturaArco = yTopo - yBase;

                for (int ia = 0; ia <= segmentosArco; ia++)
                {
                    float frac = ia / (float)segmentosArco;
                    float ang = Mathf.PI * frac; // 0 = direita (+X), pi = esquerda (-X)
                    float cosA = Mathf.Cos(ang);
                    float sinA = Mathf.Sin(ang);

                    float x = cosA * meiaLargura;
                    float y = yBase + Mathf.Pow(Mathf.Max(0f, sinA), 0.78f) * alturaArco;

                    // Ruído orgânico interno (zerado nas extremidades Z e na base para soldagem hermética).
                    float peso = (iz > 0 && iz < passosZ && ia > 0 && ia < segmentosArco) ? 1f : 0f;
                    if (peso > 0f)
                    {
                        float n1 = (Perlin2D(z * 0.28f + ia * 0.9f, ia * 0.7f + 3.1f, sementeLocal) - 0.5f) * 2f;
                        float n2 = (Perlin2D(z * 0.62f + 11.4f, ia * 1.4f + 7.2f, sementeLocal + 53u) - 0.5f) * 2f;
                        float desl = (n1 * 0.7f + n2 * 0.3f) * ampRuido;
                        x += cosA * desl * 0.85f;
                        y += sinA * desl * 0.75f;
                    }

                    grade[iz, ia] = new Vector3(x, y, z);
                }
            }

            // A1: túnel interno com vértices compartilhados e normais suaves (tira aspecto de papel amassado por dentro).
            int cols = segmentosArco + 1;
            int totalVerts = (passosZ + 1) * cols;
            var posicoes = new Vector3[totalVerts];
            for (int iz = 0; iz <= passosZ; iz++)
                for (int ia = 0; ia <= segmentosArco; ia++)
                    posicoes[iz * cols + ia] = grade[iz, ia];

            var tris = new List<int>(passosZ * segmentosArco * 6);
            for (int iz = 0; iz < passosZ; iz++)
            {
                for (int ia = 0; ia < segmentosArco; ia++)
                {
                    int i00 = iz * cols + ia;
                    int i10 = (iz + 1) * cols + ia;
                    int i11 = (iz + 1) * cols + (ia + 1);
                    int i01 = iz * cols + (ia + 1);

                    Vector3 centro = (posicoes[i00] + posicoes[i10] + posicoes[i11] + posicoes[i01]) * 0.25f;
                    Vector3 paraDentro = new Vector3(-centro.x, 1.5f - centro.y, 0f);
                    AdicionarIndiceTrianguloOrientado(tris, posicoes, i00, i10, i11, paraDentro);
                    AdicionarIndiceTrianguloOrientado(tris, posicoes, i00, i11, i01, paraDentro);
                }
            }

            int[] indicesArr = tris.ToArray();
            Vector3[] normaisSuaves = CalcularNormaisSuaves(posicoes, indicesArr);
            var cores = new Color[totalVerts];
            for (int i = 0; i < totalVerts; i++)
                cores[i] = CalcularCorFaceInterna(posicoes[i], converterLinear);

            m.AdicionarSubMalhaSuave(posicoes, normaisSuaves, cores, indicesArr);
            return grade;
        }

        private static void AdicionarIndiceTrianguloOrientado(List<int> tris, Vector3[] posicoes,
            int ia, int ib, int ic, Vector3 direcaoNormal)
        {
            Vector3 n = Vector3.Cross(posicoes[ib] - posicoes[ia], posicoes[ic] - posicoes[ia]);
            if (n.sqrMagnitude < 1e-8f) return;
            if (Vector3.Dot(n, direcaoNormal) < 0f)
            {
                tris.Add(ia);
                tris.Add(ic);
                tris.Add(ib);
            }
            else
            {
                tris.Add(ia);
                tris.Add(ib);
                tris.Add(ic);
            }
        }

        private static Vector3[] ExtrairAnel(Vector3[,] grade, int iz)
        {
            int n = grade.GetLength(1);
            var anel = new Vector3[n];
            for (int i = 0; i < n; i++) anel[i] = grade[iz, i];
            return anel;
        }

        private static Vector3[] ContornoArcoAbertura(float z, float meiaLargura, float yBase, float yLateral, float yTopo, int qtdPontos)
        {
            var pts = new Vector3[qtdPontos];
            for (int i = 0; i < qtdPontos; i++)
            {
                float t = i / (float)(qtdPontos - 1); // 0 = direita (+X), 1 = esquerda (-X)
                float ang = Mathf.PI * t;
                float x = Mathf.Cos(ang) * meiaLargura;
                float sinA = Mathf.Sin(ang);
                // Laterais quase verticais até yLateral e topo em arco suave até yTopo.
                float y = yBase + (sinA < 0.35f
                    ? (sinA / 0.35f) * (yLateral - yBase)
                    : (yLateral - yBase) + Mathf.Pow((sinA - 0.35f) / 0.65f, 0.75f) * (yTopo - yLateral));
                pts[i] = new Vector3(x, y, z);
            }
            return pts;
        }

        private static Vector3[] ContornoRetangularAbertura(float z, float meiaLargura, float yBase, float yTopo, int qtdPontos)
        {
            var pts = new Vector3[qtdPontos];
            int ultimo = qtdPontos - 1;
            int passosLateral = Mathf.Max(2, ultimo / 4);
            int passosTopo = ultimo - passosLateral * 2;

            for (int i = 0; i <= ultimo; i++)
            {
                if (i <= passosLateral)
                {
                    float t = i / (float)passosLateral;
                    pts[i] = new Vector3(meiaLargura, Mathf.Lerp(yBase, yTopo, t), z);
                }
                else if (i <= passosLateral + passosTopo)
                {
                    float t = (i - passosLateral) / (float)Mathf.Max(1, passosTopo);
                    pts[i] = new Vector3(Mathf.Lerp(meiaLargura, -meiaLargura, t), yTopo, z);
                }
                else
                {
                    float t = (i - passosLateral - passosTopo) / (float)Mathf.Max(1, ultimo - passosLateral - passosTopo);
                    pts[i] = new Vector3(-meiaLargura, Mathf.Lerp(yTopo, yBase, t), z);
                }
            }
            return pts;
        }

        private static void FecharParedeComAbertura(ConstrutorMalhaFacetada m,
            Vector3[] anelExterno, Vector3[] anelAbertura, Vector3 normalAlvo, bool converterLinear)
        {
            int n = anelExterno.Length;
            for (int i = 0; i < n - 1; i++)
            {
                AdicionarQuadOrientado(m,
                    anelExterno[i], anelExterno[i + 1], anelAbertura[i + 1], anelAbertura[i],
                    normalAlvo, converterLinear, interno: true);
            }
        }

        private static void ConectarAneisColarinho(ConstrutorMalhaFacetada m,
            Vector3[] anelA, Vector3[] anelB, bool dentroParaCentro, bool converterLinear)
        {
            int n = anelA.Length;
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 centro = (anelA[i] + anelA[i + 1] + anelB[i + 1] + anelB[i]) * 0.25f;
                Vector3 dir = dentroParaCentro
                    ? new Vector3(-centro.x, 2.2f - centro.y, 0f)
                    : new Vector3(centro.x, centro.y - 2.2f, 0f);
                AdicionarQuadOrientado(m, anelA[i], anelB[i], anelB[i + 1], anelA[i + 1], dir, converterLinear, interno: true);
            }
        }

        private static void FecharParedeFundo(ConstrutorMalhaFacetada m,
            Vector3[] anel, Vector3 pontoCentral, Vector3 normalAlvo, bool converterLinear)
        {
            int n = anel.Length;
            for (int i = 0; i < n - 1; i++)
            {
                AdicionarTrianguloOrientado(m, anel[i], anel[i + 1], pontoCentral, normalAlvo, converterLinear, interno: true);
            }
            // Fecha a faixa inferior sob o ponto central até o chão.
            AdicionarTrianguloOrientado(m, anel[n - 1], anel[0], pontoCentral, normalAlvo, converterLinear, interno: true);
        }

        private static void AdicionarQuadOrientado(ConstrutorMalhaFacetada m,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 direcaoNormal, bool converterLinear, bool interno)
        {
            AdicionarTrianguloOrientado(m, a, b, c, direcaoNormal, converterLinear, interno);
            AdicionarTrianguloOrientado(m, a, c, d, direcaoNormal, converterLinear, interno);
        }

        private static void AdicionarTrianguloOrientado(ConstrutorMalhaFacetada m,
            Vector3 a, Vector3 b, Vector3 c, Vector3 direcaoNormal, bool converterLinear, bool interno)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-8f) return;
            if (Vector3.Dot(n, direcaoNormal) < 0f)
            {
                Vector3 tmp = b;
                b = c;
                c = tmp;
                n = -n;
            }
            Vector3 normalFace = n.normalized;
            Vector3 centro = (a + b + c) * (1f / 3f);
            Color cor = interno
                ? CalcularCorFaceInterna(centro, converterLinear)
                : CalcularCorFaceMorroExterno(centro, normalFace, converterLinear);
            m.AdicionarTriangulo(a, b, c, normalFace, cor);
        }

        private static Color CalcularCorFaceInterna(Vector3 pos, bool converterLinear)
        {
            float tTopo = Mathf.Clamp01((pos.y - 1.5f) / 5.5f);
            float ruido = Perlin2D(pos.x * 0.22f + 6.4f, pos.z * 0.22f + pos.y * 0.18f, SementeMorroCor + 401u);
            float ruidoMusgo = Perlin2D(pos.x * 0.16f + 29.2f, pos.z * 0.16f + pos.y * 0.25f, SementeMorroCor + 509u);

            Color cor = Color.Lerp(CorInternoParede, CorInternoTeto, tTopo);

            // A1: quebra o azul interno com veios quentes de terra/argila na base das paredes e musgo úmido.
            float faixaBaixa = 1f - SuavizarCubica(Mathf.Clamp01((pos.y - 1.4f) / 2.6f));
            float pesoTerra = faixaBaixa * SuavizarCubica(Mathf.Clamp01((ruido - 0.30f) / 0.42f));
            cor = Color.Lerp(cor, CorInternoParedeTerra, pesoTerra * 0.65f);

            float pesoMusgo = (0.35f + 0.65f * faixaBaixa) * SuavizarCubica(Mathf.Clamp01((ruidoMusgo - 0.56f) / 0.26f));
            cor = Color.Lerp(cor, CorInternoParedeMusgo, pesoMusgo * 0.55f);

            float var = 0.90f + ruido * 0.20f;
            cor = new Color(cor.r * var, cor.g * var, cor.b * var, 1f);
            Color finalCor = converterLinear ? cor.linear : cor;
            finalCor.a = 1f;
            return finalCor;
        }

        // ==================== Utilitários comuns ====================

        private static Mesh SalvarAssetMalha(string caminhoAsset, string nome,
            Vector3[] vertices, Vector3[] normais, Vector2[] uvs, Color[] cores, int[] triangulos)
        {
            Mesh malha = AssetDatabase.LoadAssetAtPath<Mesh>(caminhoAsset);
            bool existente = malha != null;
            if (existente) malha.Clear(false);
            else malha = new Mesh();

            malha.name = nome;
            malha.indexFormat = vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            malha.vertices = vertices;
            malha.normals = normais;
            if (uvs != null && uvs.Length == vertices.Length) malha.uv = uvs;
            malha.colors = cores;
            malha.triangles = triangulos;
            malha.RecalculateBounds();
            malha.Optimize();

            if (existente) EditorUtility.SetDirty(malha);
            else AssetDatabase.CreateAsset(malha, caminhoAsset);
            return malha;
        }

        private static void AdicionarTrianguloCima(List<int> indices, Vector3[] posicoes, int a, int b, int c)
        {
            Vector3 normal = Vector3.Cross(posicoes[b] - posicoes[a], posicoes[c] - posicoes[a]);
            if (normal.y < 0f)
            {
                indices.Add(a);
                indices.Add(c);
                indices.Add(b);
            }
            else
            {
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
            }
        }

        private static Vector3[] CalcularNormaisSuaves(Vector3[] posicoes, int[] indices)
        {
            var normais = new Vector3[posicoes.Length];
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i];
                int b = indices[i + 1];
                int c = indices[i + 2];
                Vector3 nFace = Vector3.Cross(posicoes[b] - posicoes[a], posicoes[c] - posicoes[a]);
                normais[a] += nFace;
                normais[b] += nFace;
                normais[c] += nFace;
            }
            for (int i = 0; i < normais.Length; i++)
                normais[i] = normais[i].sqrMagnitude > 1e-8f ? normais[i].normalized : Vector3.up;
            return normais;
        }

        private static float PesoDirecao(float dirX, float dirZ, float alvoX, float alvoZ, float cosAbertura)
        {
            float d = dirX * alvoX + dirZ * alvoZ;
            if (d <= cosAbertura) return 0f;
            return SuavizarQuintica((d - cosAbertura) / (1f - cosAbertura));
        }

        private static float PesoRetanguloSuave(float x, float z, float xMin, float xMax, float zMin, float zMax, float margem)
        {
            float dx = x < xMin ? xMin - x : (x > xMax ? x - xMax : 0f);
            float dz = z < zMin ? zMin - z : (z > zMax ? z - zMax : 0f);
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            return 1f - SuavizarCubica(Mathf.Clamp01(d / Mathf.Max(0.05f, margem)));
        }

        private static float Gaussiana2D(float dx, float dz, float rx, float rz)
        {
            float q = (dx / rx) * (dx / rx) + (dz / rz) * (dz / rz);
            return Mathf.Exp(-q * 1.15f);
        }

        private static void GarantirPasta(string pai, string nome)
        {
            string caminho = pai + "/" + nome;
            if (!AssetDatabase.IsValidFolder(caminho)) AssetDatabase.CreateFolder(pai, nome);
        }

        private static Color CorHex(byte r, byte g, byte b) => new Color(r / 255f, g / 255f, b / 255f, 1f);
        private static float SuavizarCubica(float t) => t * t * (3f - 2f * t);
        private static float SuavizarQuintica(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        private static uint Hash(int x, int y, uint semente)
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u + semente * 1442695041u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }

        private static float Hash01(int x, int y, uint semente) => (Hash(x, y, semente) & 0x00FFFFFFu) / 16777216f;

        private static float Perlin2D(float x, float y, uint semente)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float fx = x - x0;
            float fy = y - y0;
            float sx = SuavizarQuintica(fx);
            float sy = SuavizarQuintica(fy);

            float n00 = ProdutoGradiente(x0, y0, fx, fy, semente);
            float n10 = ProdutoGradiente(x0 + 1, y0, fx - 1f, fy, semente);
            float n01 = ProdutoGradiente(x0, y0 + 1, fx, fy - 1f, semente);
            float n11 = ProdutoGradiente(x0 + 1, y0 + 1, fx - 1f, fy - 1f, semente);

            float nx0 = Mathf.Lerp(n00, n10, sx);
            float nx1 = Mathf.Lerp(n01, n11, sx);
            return Mathf.Clamp01(0.5f + Mathf.Lerp(nx0, nx1, sy) * 0.70710678f);
        }

        private static float ProdutoGradiente(int ix, int iy, float dx, float dy, uint semente)
        {
            float angulo = Hash01(ix, iy, semente) * (Mathf.PI * 2f);
            return Mathf.Cos(angulo) * dx + Mathf.Sin(angulo) * dy;
        }

        private sealed class ConstrutorMalhaFacetada
        {
            public readonly List<Vector3> Vertices = new List<Vector3>(9000);
            public readonly List<Vector3> Normais = new List<Vector3>(9000);
            public readonly List<Vector2> Uvs = new List<Vector2>(9000);
            public readonly List<Color> Cores = new List<Color>(9000);
            public readonly List<int> Indices = new List<int>(9000);

            public void AdicionarTriangulo(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color cor)
            {
                int i = Vertices.Count;
                Vertices.Add(a);
                Vertices.Add(b);
                Vertices.Add(c);
                Normais.Add(normal);
                Normais.Add(normal);
                Normais.Add(normal);
                Uvs.Add(new Vector2(a.x * 0.12f, a.z * 0.12f + a.y * 0.12f));
                Uvs.Add(new Vector2(b.x * 0.12f, b.z * 0.12f + b.y * 0.12f));
                Uvs.Add(new Vector2(c.x * 0.12f, c.z * 0.12f + c.y * 0.12f));
                Cores.Add(cor);
                Cores.Add(cor);
                Cores.Add(cor);
                Indices.Add(i);
                Indices.Add(i + 1);
                Indices.Add(i + 2);
            }

            public void AdicionarSubMalhaSuave(Vector3[] posicoes, Vector3[] normais, Color[] cores, int[] indices)
            {
                if (indices == null || indices.Length == 0) return;
                var mapa = new int[posicoes.Length];
                for (int i = 0; i < mapa.Length; i++) mapa[i] = -1;

                for (int i = 0; i < indices.Length; i++)
                {
                    int orig = indices[i];
                    int dst = mapa[orig];
                    if (dst < 0)
                    {
                        dst = Vertices.Count;
                        mapa[orig] = dst;
                        Vector3 p = posicoes[orig];
                        Vertices.Add(p);
                        Normais.Add(normais[orig]);
                        Uvs.Add(new Vector2(p.x * 0.12f, p.z * 0.12f + p.y * 0.12f));
                        Cores.Add(cores[orig]);
                    }
                    Indices.Add(dst);
                }
            }
        }
    }
}
