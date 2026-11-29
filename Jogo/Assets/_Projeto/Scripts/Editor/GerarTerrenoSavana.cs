using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Gera a malha esculpida do terreno da Ilha Savana (E5) e salva em
    /// <c>Assets/_Projeto/Modelos/Savana/TerrenoSavana.asset</c>.
    ///
    /// Características:
    /// - Raio médio da praia na linha d'água = 22 m (coerente com BiomaDefinicao.raioPraia = 22),
    ///   estendendo-se sob a água até 38 m (descendo suavemente até ~-3,4 m para o raso turquesa);
    /// - Enseada larga ao Sul (-Z) para desembarque, amplo platô dourado central (~1,4 a 2,1 m),
    ///   colina arenosa/terracota a Leste (~4,8 m, escalável) e afloramento a Noroeste (~4,1 m);
    /// - Grade radial adaptativa (~3.400 triângulos), normais suaves na praia/platô e levemente
    ///   facetadas nas encostas de arenito;
    /// - Paleta seca e dourada de savana com cor de vértice em espaço Linear (compatível com Jogo/Toon).
    /// </summary>
    public static class GerarTerrenoSavana
    {
        private const string PastaRaiz = "Assets/_Projeto";
        private const string PastaModelos = PastaRaiz + "/Modelos";
        private const string PastaSavana = PastaModelos + "/Savana";
        public const string CaminhoAssetMalha = PastaSavana + "/TerrenoSavana.asset";

        /// <summary>Raio médio da linha d'água (m), usado no BiomaDefinicao.raioPraia.</summary>
        public const float RaioPraiaMedio = 22f;
        private const float RaioBordaExterna = 38f;
        private const float MargemBaseInterpolacao = 8.5f;

        // Sementes fixas: geração 100% determinística.
        private const uint SementeCosta = 5107u;
        private const uint SementeDegrau = 6311u;
        private const uint SementeRelevo = 7417u;
        private const uint SementeMorro = 8521u;
        private const uint SementeCor = 9623u;
        private const uint SementeJitter = 4219u;

        // Paleta Savana (sRGB, alinhada ao modelar_savana.py + areia molhada M1-05 + contraste forte areia/terra/capim/trilha M1-01).
        private static readonly Color CorAreiaFunda = CorHex(0x7C, 0x5E, 0x35);
        private static readonly Color CorAreiaMolhada = CorHex(0x86, 0x61, 0x32);
        private static readonly Color CorCascalhoUmido = CorHex(0xA4, 0x86, 0x5A);
        private static readonly Color CorAreiaSeca = CorHex(0xE2, 0xC2, 0x84);
        private static readonly Color CorAreiaClara = CorHex(0xEE, 0xD4, 0x9B);

        private static readonly Color CorTerraDourada = CorHex(0xB8, 0x7E, 0x3E);
        private static readonly Color CorTerraSol = CorHex(0xCA, 0x92, 0x4E);
        private static readonly Color CorTerraSecaEscura = CorHex(0x88, 0x55, 0x29);
        private static readonly Color CorPalhaOliva = CorHex(0x86, 0x8F, 0x3C);
        private static readonly Color CorGramaSavana = CorHex(0x54, 0x74, 0x30);
        // M1-01: contraste legível entre praia arenosa clara, terra ocre-terracota, capim verde-oliva e trilhas batidas.
        private static readonly Color CorTerraOcre = CorHex(0xA8, 0x50, 0x26);
        private static readonly Color CorTrilha = CorHex(0x6E, 0x44, 0x24);

        private static readonly Color CorArenitoBase = CorHex(0xB4, 0x62, 0x41);
        private static readonly Color CorArenitoLuz = CorHex(0xD1, 0x7F, 0x58);
        private static readonly Color CorArenitoSombra = CorHex(0x8C, 0x47, 0x30);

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

        private static readonly DefinicaoAnel[] Aneis =
        {
            // Miolo do platô central (16 setores)
            new DefinicaoAnel(16, ModoRaioAnel.FracaoCosta, 0.070f, 0.40f),
            new DefinicaoAnel(16, ModoRaioAnel.FracaoCosta, 0.140f, 0.65f),

            // Transição 16 -> 32 (32 setores)
            new DefinicaoAnel(32, ModoRaioAnel.FracaoCosta, 0.210f, 0.80f),
            new DefinicaoAnel(32, ModoRaioAnel.FracaoCosta, 0.280f, 0.85f),
            new DefinicaoAnel(32, ModoRaioAnel.FracaoCosta, 0.345f, 0.90f),

            // Platô, colinas e degrau (64 setores)
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.405f, 0.95f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.465f, 0.95f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.525f, 0.95f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.585f, 0.90f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.640f, 0.85f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.695f, 0.80f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.745f, 0.70f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.795f, 0.58f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.840f, 0.35f),

            // Transição 64 -> 128: faixa da praia molhada, linha d'água e raso imediato (128 setores, sem bicos)
            new DefinicaoAnel(128, ModoRaioAnel.FracaoCosta, 0.885f, 0.08f),
            new DefinicaoAnel(128, ModoRaioAnel.FracaoCosta, 0.925f, 0.00f),
            new DefinicaoAnel(128, ModoRaioAnel.FracaoCosta, 0.962f, 0.00f),
            new DefinicaoAnel(128, ModoRaioAnel.FracaoCosta, 0.985f, 0.00f),
            new DefinicaoAnel(128, ModoRaioAnel.FracaoCosta, 1.000f, 0.00f), // linha d'água (y = 0)

            // Água rasa arenosa (128 -> 64 setores)
            new DefinicaoAnel(128, ModoRaioAnel.MargemExterna, 0.75f, 0.00f),
            new DefinicaoAnel(128, ModoRaioAnel.MargemExterna, 1.75f, 0.00f),
            new DefinicaoAnel(128, ModoRaioAnel.MargemExterna, 3.10f, 0.08f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 4.80f, 0.25f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 6.60f, 0.28f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 8.50f, 0.22f),

            // Fundo externo até 38 m (32 setores)
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.28f, 0.20f),
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.56f, 0.15f),
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.80f, 0.08f),
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 1.00f, 0.00f)
        };

        /// <summary>Cria ou atualiza a malha do terreno da Savana preservando o mesmo GUID.</summary>
        public static Mesh Gerar()
        {
            GarantirPasta(PastaRaiz, "Modelos");
            GarantirPasta(PastaModelos, "Savana");

            ConstruirGeometriaBase(out Vector3[] posicoesBase, out int[] indicesBase);
            Vector3[] normaisSuaves = CalcularNormaisSuaves(posicoesBase, indicesBase);

            ConstruirMalhaFinal(
                posicoesBase,
                indicesBase,
                normaisSuaves,
                out Vector3[] verticesFinais,
                out Vector3[] normaisFinais,
                out Color[] coresFinais,
                out int[] triangulosFinais);

            Mesh malha = AssetDatabase.LoadAssetAtPath<Mesh>(CaminhoAssetMalha);
            bool existente = malha != null;
            if (existente) malha.Clear(false);
            else malha = new Mesh();

            malha.name = "TerrenoSavana";
            malha.indexFormat = verticesFinais.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            malha.vertices = verticesFinais;
            malha.normals = normaisFinais;
            malha.colors = coresFinais;
            malha.triangles = triangulosFinais;
            malha.RecalculateBounds();
            malha.Optimize();

            if (existente) EditorUtility.SetDirty(malha);
            else AssetDatabase.CreateAsset(malha, CaminhoAssetMalha);

            AssetDatabase.SaveAssets();

            // M1-05: assa a máscara da costa ("savana") com a mesma função de altura da malha.
            GerarTerrenoIlha.AssarMascaraCosta("savana", RaioBordaExterna, Altura);

            Debug.Log($"[GerarTerrenoSavana] Malha {(existente ? "atualizada" : "gerada")} em {CaminhoAssetMalha}: " +
                      $"{triangulosFinais.Length / 3} triângulos, {verticesFinais.Length} vértices.");
            return malha;
        }

        /// <summary>Altura exata (m, espaço local da ilha) da superfície do terreno da Savana em (x, z).</summary>
        public static float Altura(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float dirX = r > 1e-5f ? x / r : 1f;
            float dirZ = r > 1e-5f ? z / r : 0f;

            float rCosta = RaioCosta(dirX, dirZ);
            float distCosta = r - rCosta;

            if (distCosta >= 0f)
            {
                // Rampa submersa inicial firme (M1-05): impede "dedos" quando o vale da onda cruza a costa.
                float tFundo = Mathf.Clamp01(distCosta / 16f);
                float quedaInicial = -0.50f * (1f - Mathf.Exp(-distCosta / 2.4f));
                float hAgua = quedaInicial - 3.10f * (0.70f * tFundo + 0.30f * SuavizarQuintica(tFundo));
                float pesoBanco = SuavizarQuintica(Mathf.Clamp01((distCosta - 2.5f) / 5.0f));
                float bancoAreia = (Perlin2D(x * 0.08f + 5.1f, z * 0.08f + 9.7f, SementeRelevo + 31u) - 0.5f) * 0.22f;
                return hAgua + bancoAreia * pesoBanco;
            }

            float dentro = -distCosta;

            // 1. Praia larga e suave (0 até ~0,62 m).
            float tPraia = Mathf.Clamp01(dentro / 4.8f);
            float hPraia = 0.62f * Mathf.Sin(tPraia * (Mathf.PI * 0.5f));

            // 2. Degrau suave para o platô dourado da savana (~1,55 m).
            float ruidoDegrau = (Perlin2D(x * 0.09f + 13.4f, z * 0.09f + 7.2f, SementeDegrau) - 0.5f) * 1.8f;
            float inicioDegrau = 3.4f + ruidoDegrau;
            float fatorPlato = SuavizarQuintica(Mathf.Clamp01((dentro - inicioDegrau) / 3.8f));
            float hPlato = 0.98f * fatorPlato;

            // 3. Dunas arenosas e ondulação marcante de savana no interior (M1-06: fim do visual "panqueca").
            float ruidoDuna = Perlin2D(x * 0.06f + 9.4f, z * 0.06f + 15.1f, SementeRelevo + 53u);
            float faseDuna = x * 0.21f + z * 0.15f + (ruidoDuna - 0.5f) * 2.4f;
            float cristaDuna = 0.5f + 0.5f * Mathf.Sin(faseDuna);
            float hDunas = (cristaDuna * cristaDuna * 0.72f - 0.18f);
            float ondulacao = (Perlin2D(x * 0.068f + 3.8f, z * 0.068f + 11.2f, SementeRelevo) - 0.5f) * 0.88f
                            + (Perlin2D(x * 0.15f + 21.5f, z * 0.15f + 6.4f, SementeRelevo + 97u) - 0.5f) * 0.26f
                            + hDunas;
            float pesoOndulacao = SuavizarQuintica(Mathf.Clamp01(dentro / 3.2f)) * (0.25f + 0.75f * fatorPlato);
            float hOndulacao = ondulacao * pesoOndulacao;

            // 4. Relevos de arenito e dunas altas da savana (Leste, Noroeste, Norte-Nordeste, Sudoeste e Sudeste).
            float mascaraInterior = SuavizarQuintica(Mathf.Clamp01((dentro - 2.2f) / 4.0f));
            float hMorros = AvaliarMorros(x, z) * mascaraInterior;

            // 5. Clareira dos totens levemente nivelada em torno de (0, 2.5) e faixa da câmera (4, -6) suave.
            float dClareira = Mathf.Sqrt(x * x + (z - 2.5f) * (z - 2.5f));
            float pesoClareira = 1f - SuavizarCubica(Mathf.Clamp01((dClareira - 4.4f) / 4.4f));
            float alturaBruta = hPraia + hPlato + hOndulacao + hMorros;
            float hFinal = Mathf.Lerp(alturaBruta, 1.72f, pesoClareira * 0.74f);

            // Garante que o platô da câmera 20_ilha_de_dentro em (4, -6) fique confortável abaixo de y = 2.0 m.
            float dCam = Mathf.Sqrt((x - 4.0f) * (x - 4.0f) + (z + 6.0f) * (z + 6.0f));
            float pesoCam = 1f - SuavizarCubica(Mathf.Clamp01((dCam - 2.2f) / 3.4f));
            return Mathf.Lerp(hFinal, Mathf.Min(hFinal, 1.62f), pesoCam * 0.78f);
        }

        /// <summary>Raio da linha d'água (y = 0): média ~22 m, enseada ao Sul (-Z) para desembarque (suavizado M1-05).</summary>
        public static float RaioCosta(float dirX, float dirZ)
        {
            return GerarTerrenoIlha.SuavizarRaioCircular(dirX, dirZ, RaioCostaBruto);
        }

        private static float RaioCostaBruto(float dirX, float dirZ)
        {
            float raio = 21.8f + 1.4f * (dirX * dirX - dirZ * dirZ);

            // Lóbulos naturais da ilha (Leste, Oeste, Norte)
            raio += 2.6f * PesoDirecao(dirX, dirZ, 0.9659f, 0.2588f, 0.30f);   // Leste-Nordeste
            raio += 2.2f * PesoDirecao(dirX, dirZ, -0.9397f, -0.3420f, 0.30f); // Oeste-Sudoeste
            raio += 2.4f * PesoDirecao(dirX, dirZ, -0.2588f, 0.9659f, 0.32f);  // Norte-Noroeste
            raio += 1.5f * PesoDirecao(dirX, dirZ, 0.5736f, -0.8192f, 0.45f);  // Cabo Sudeste

            // Enseada acolhedora ao Sul (-Z) e reentrância suave a Nordeste
            raio -= 4.2f * PesoDirecao(dirX, dirZ, -0.0872f, -0.9962f, 0.58f);
            raio -= 1.8f * PesoDirecao(dirX, dirZ, 0.6428f, 0.7660f, 0.62f);

            float irreg = (Perlin2D(dirX * 1.00f + 4.3f, dirZ * 1.00f + 8.7f, SementeCosta) - 0.5f) * 1.05f;
            return raio + irreg;
        }

        private static float PesoDirecao(float dirX, float dirZ, float alvoX, float alvoZ, float cosAbertura)
        {
            float d = dirX * alvoX + dirZ * alvoZ;
            if (d <= cosAbertura) return 0f;
            return SuavizarQuintica((d - cosAbertura) / (1f - cosAbertura));
        }

        private static float AvaliarMorros(float x, float z)
        {
            // 1. Colina Leste (11.5, 3.0): ~+4,35 m acima do platô (silhueta marcante do mar, escalável por oeste).
            float dx = x - 11.5f;
            float dz = z - 3.0f;
            float tLado = SuavizarQuintica(Mathf.Clamp01((dx + 2.0f) / 4.5f));
            float rx = Mathf.Lerp(9.2f, 6.0f, tLado);
            const float rz = 8.4f;
            float q1 = Mathf.Sqrt((dx / rx) * (dx / rx) + (dz / rz) * (dz / rz));
            float mod1 = 1f + (Perlin2D(x * 0.14f + 19.2f, z * 0.14f + 8.6f, SementeMorro) - 0.5f) * 0.22f;
            float hLeste = 4.35f * SuavizarCubica(Mathf.Clamp01(1f - q1 * mod1));

            // 2. Afloramento Noroeste (-9.5, 9.5): ~+3,45 m, emoldura o recanto do baú enterrado.
            float ox = (x + 9.5f) / 8.0f;
            float oz = (z - 9.5f) / 7.4f;
            float q2 = Mathf.Sqrt(ox * ox + oz * oz);
            float hNoroeste = 3.45f * SuavizarCubica(Mathf.Clamp01(1f - q2));

            // 3. Duna Sudoeste (-10.5, -5.5): ~+1,85 m, quebra o horizonte oeste.
            float lx = (x + 10.5f) / 7.2f;
            float lz = (z + 5.5f) / 6.6f;
            float q3 = Mathf.Sqrt(lx * lx + lz * lz);
            float hSudoeste = 1.85f * SuavizarCubica(Mathf.Clamp01(1f - q3));

            // 4. Duna Norte-Nordeste (4.8, 14.5): ~+2,15 m, emoldura o fundo atrás da clareira dos totens.
            float nx = (x - 4.8f) / 7.6f;
            float nz = (z - 14.5f) / 6.2f;
            float q4 = Mathf.Sqrt(nx * nx + nz * nz);
            float hNorte = 2.15f * SuavizarCubica(Mathf.Clamp01(1f - q4));

            // 5. Elevação Sudeste (11.8, -10.2): ~+1,05 m, destaca o acampamento de exploradores visto do mar.
            float sx = (x - 11.8f) / 6.8f;
            float sz = (z + 10.2f) / 6.2f;
            float q5 = Mathf.Sqrt(sx * sx + sz * sz);
            float hSudeste = 1.05f * SuavizarCubica(Mathf.Clamp01(1f - q5));

            return hLeste + hNoroeste * (1f - 0.30f * (hLeste / 4.35f)) + hSudoeste + hNorte + hSudeste;
        }

        // ---------- Construção da malha ----------

        private static void ConstruirGeometriaBase(out Vector3[] posicoes, out int[] indices)
        {
            var listaPosicoes = new List<Vector3>(1900);
            var listaIndices = new List<int>(10500);

            listaPosicoes.Add(new Vector3(0f, Altura(0f, 0f), 0f));

            int[] inicioAnel = new int[Aneis.Length];
            for (int a = 0; a < Aneis.Length; a++)
            {
                DefinicaoAnel def = Aneis[a];
                inicioAnel[a] = listaPosicoes.Count;
                int setores = def.Setores;
                float passoAng = (Mathf.PI * 2f) / setores;

                for (int s = 0; s < setores; s++)
                {
                    float ang = s * passoAng;
                    float dirX = Mathf.Cos(ang);
                    float dirZ = Mathf.Sin(ang);
                    float rCosta = RaioCosta(dirX, dirZ);

                    float raio = CalcularRaioAnel(def, rCosta);
                    float vx = dirX * raio;
                    float vz = dirZ * raio;

                    if (def.FatorJitter > 0f)
                    {
                        float amp = Mathf.Min(0.24f, passoAng * raio * 0.15f) * def.FatorJitter;
                        float jx = (Hash01(a * 131 + s, 19, SementeJitter) - 0.5f) * 2f * amp;
                        float jz = (Hash01(a * 131 + s, 47, SementeJitter) - 0.5f) * 2f * amp;
                        vx += jx;
                        vz += jz;
                    }

                    listaPosicoes.Add(new Vector3(vx, Altura(vx, vz), vz));
                }
            }

            posicoes = listaPosicoes.ToArray();

            int setoresMiolo = Aneis[0].Setores;
            int baseAnel0 = inicioAnel[0];
            for (int s = 0; s < setoresMiolo; s++)
            {
                int prox = (s + 1) % setoresMiolo;
                AdicionarTrianguloCima(listaIndices, posicoes, 0, baseAnel0 + prox, baseAnel0 + s);
            }

            for (int a = 0; a < Aneis.Length - 1; a++)
            {
                int sInt = Aneis[a].Setores;
                int sExt = Aneis[a + 1].Setores;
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

        private static float CalcularRaioAnel(in DefinicaoAnel def, float rCosta)
        {
            switch (def.Modo)
            {
                case ModoRaioAnel.FracaoCosta: return rCosta * def.Valor;
                case ModoRaioAnel.MargemExterna: return rCosta + def.Valor;
                default: return Mathf.Lerp(rCosta + MargemBaseInterpolacao, RaioBordaExterna, def.Valor);
            }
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

        private static void ConstruirMalhaFinal(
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
            var mapaCompartilhado = new int[qtdBase];
            for (int i = 0; i < qtdBase; i++) mapaCompartilhado[i] = -1;

            var listaVertices = new List<Vector3>(qtdBase + 1600);
            var listaNormais = new List<Vector3>(qtdBase + 1600);
            var listaCores = new List<Color>(qtdBase + 1600);
            triangulosFinais = new int[indicesBase.Length];

            for (int i = 0; i < indicesBase.Length; i += 3)
            {
                int a = indicesBase[i];
                int b = indicesBase[i + 1];
                int c = indicesBase[i + 2];

                Vector3 pa = posicoesBase[a];
                Vector3 pb = posicoesBase[b];
                Vector3 pc = posicoesBase[c];

                Vector3 nFace = Vector3.Cross(pb - pa, pc - pa);
                nFace = nFace.sqrMagnitude > 1e-8f ? nFace.normalized : Vector3.up;
                float alturaMedia = (pa.y + pb.y + pc.y) * (1f / 3f);

                float facetaAltura = SuavizarCubica(Mathf.Clamp01((alturaMedia - 2.2f) / 1.4f));
                float facetaInclinacao = SuavizarCubica(Mathf.Clamp01((0.88f - nFace.y) / 0.14f))
                                       * SuavizarCubica(Mathf.Clamp01((alturaMedia - 1.1f) / 0.6f));
                float pesoFaceta = Mathf.Max(facetaAltura * 0.55f, facetaInclinacao * 0.68f);

                if (pesoFaceta > 0.05f)
                {
                    triangulosFinais[i] = AdicionarVerticeFacetado(listaVertices, listaNormais, listaCores, pa, normaisSuaves[a], nFace, pesoFaceta, converterLinear);
                    triangulosFinais[i + 1] = AdicionarVerticeFacetado(listaVertices, listaNormais, listaCores, pb, normaisSuaves[b], nFace, pesoFaceta, converterLinear);
                    triangulosFinais[i + 2] = AdicionarVerticeFacetado(listaVertices, listaNormais, listaCores, pc, normaisSuaves[c], nFace, pesoFaceta, converterLinear);
                }
                else
                {
                    triangulosFinais[i] = ObterOuCriarVerticeSuave(a, mapaCompartilhado, listaVertices, listaNormais, listaCores, pa, normaisSuaves[a], converterLinear);
                    triangulosFinais[i + 1] = ObterOuCriarVerticeSuave(b, mapaCompartilhado, listaVertices, listaNormais, listaCores, pb, normaisSuaves[b], converterLinear);
                    triangulosFinais[i + 2] = ObterOuCriarVerticeSuave(c, mapaCompartilhado, listaVertices, listaNormais, listaCores, pc, normaisSuaves[c], converterLinear);
                }
            }

            verticesFinais = listaVertices.ToArray();
            normaisFinais = listaNormais.ToArray();
            coresFinais = listaCores.ToArray();
        }

        private static int ObterOuCriarVerticeSuave(int indiceBase, int[] mapa,
            List<Vector3> vertices, List<Vector3> normais, List<Color> cores,
            Vector3 posicao, Vector3 normalSuave, bool converterLinear)
        {
            int existente = mapa[indiceBase];
            if (existente >= 0) return existente;
            int novo = vertices.Count;
            mapa[indiceBase] = novo;
            vertices.Add(posicao);
            normais.Add(normalSuave);
            cores.Add(CalcularCorVertice(posicao, normalSuave, normalSuave, converterLinear));
            return novo;
        }

        private static int AdicionarVerticeFacetado(
            List<Vector3> vertices, List<Vector3> normais, List<Color> cores,
            Vector3 posicao, Vector3 normalSuave, Vector3 normalFace, float pesoFaceta, bool converterLinear)
        {
            int novo = vertices.Count;
            Vector3 normalFinal = Vector3.Lerp(normalSuave, normalFace, pesoFaceta).normalized;
            vertices.Add(posicao);
            normais.Add(normalFinal);
            cores.Add(CalcularCorVertice(posicao, normalSuave, normalFinal, converterLinear));
            return novo;
        }

        private static float NormalizarRuido(float n) => Mathf.Clamp01((n - 0.30f) / 0.40f);

        private static Color CalcularCorVertice(Vector3 pos, Vector3 normalSuave, Vector3 normalFinal, bool converterLinear)
        {
            float x = pos.x;
            float y = pos.y;
            float z = pos.z;

            float ruidoBorda = NormalizarRuido(Perlin2D(x * 0.12f + 4.7f, z * 0.12f + 12.1f, SementeCor));
            float ruidoGrande = NormalizarRuido(Perlin2D(x * 0.085f + 18.3f, z * 0.085f + 6.9f, SementeCor + 101u));
            float ruidoMedio = NormalizarRuido(Perlin2D(x * 0.20f + 2.4f, z * 0.20f + 27.5f, SementeCor + 211u));
            float ruidoArenito = NormalizarRuido(Perlin2D(x * 0.18f + 31.1f, z * 0.18f + 9.8f, SementeCor + 307u));

            // 1. Areia (M1-05 + M1-01): submersa -> areia molhada escura (-0,3 a +0,6 m) -> cascalho úmido -> areia seca clara
            float tFunda = SuavizarCubica(Mathf.Clamp01((y + 2.6f) / 2.3f));
            Color corAreia = Color.Lerp(CorAreiaFunda, CorAreiaMolhada, tFunda);

            float centroUmido = SuavizarCubica(Mathf.Clamp01((y + 0.45f) / 0.30f))
                              * (1f - SuavizarCubica(Mathf.Clamp01((y - 0.18f) / 0.35f)));
            corAreia = Color.Lerp(corAreia, corAreia * 0.88f, centroUmido);
            corAreia.a = 1f;

            float linhaSeca = 0.54f + (ruidoBorda - 0.5f) * 0.14f;
            float tSeca = SuavizarCubica(Mathf.Clamp01((y - (linhaSeca - 0.28f)) / 0.32f));
            Color areiaSeca = Color.Lerp(CorAreiaSeca, CorAreiaClara, ruidoGrande * 0.45f);
            corAreia = Color.Lerp(corAreia, areiaSeca, tSeca);

            // Faixa de cascalho úmido / transição entre praia clara e terra da savana (y = 0,48..1,10 m).
            float faixaCascalho = SuavizarCubica(Mathf.Clamp01((y - 0.44f) / 0.22f))
                                * (1f - SuavizarCubica(Mathf.Clamp01((y - 0.90f) / 0.32f)))
                                * (0.45f + 0.55f * ruidoMedio);
            corAreia = Color.Lerp(corAreia, CorCascalhoUmido, faixaCascalho * 0.65f);

            // 2. Solo variado da savana (M1-01): terra marrom-dourada, grandes manchas ocre-terracota, capim verde-oliva e trilhas
            float sinal = ruidoGrande * 0.64f + ruidoMedio * 0.36f;
            Color corSavana;
            if (sinal < 0.36f)
            {
                float t = sinal / 0.36f;
                corSavana = Color.Lerp(CorTerraSecaEscura, CorTerraDourada, SuavizarCubica(t));
            }
            else if (sinal < 0.68f)
            {
                float t = (sinal - 0.36f) / 0.32f;
                corSavana = Color.Lerp(CorTerraDourada, CorTerraSol, SuavizarCubica(t) * 0.78f);
            }
            else
            {
                float t = (sinal - 0.68f) / 0.32f;
                corSavana = Color.Lerp(CorTerraDourada, CorPalhaOliva, SuavizarCubica(t) * 0.90f);
            }

            // Manchas expressivas de terra ocre-terracota (agora com ruído normalizado 0..1 para aparecerem de verdade).
            float ruidoOcre = NormalizarRuido(Perlin2D(x * 0.08f + 51.3f, z * 0.08f + 3.7f, SementeCor + 401u));
            float pesoOcre = SuavizarCubica(Mathf.Clamp01((ruidoOcre - 0.46f) / 0.34f));
            corSavana = Color.Lerp(corSavana, CorTerraOcre, pesoOcre * 0.78f);

            // Manchas amplas e nítidas de capim verde-oliva/seco (~40% do interior, inclusive ao redor dos baobás e platô).
            float ruidoGrama = NormalizarRuido(Perlin2D(x * 0.095f + 27.6f, z * 0.095f + 19.4f, SementeCor + 457u));
            float pesoGramaRuido = SuavizarCubica(Mathf.Clamp01((ruidoGrama - 0.38f) / 0.34f));
            // Bolsões de capim garantidos perto dos bosques de baobás e nas bordas do platô central.
            float bolsaoCapim = Mathf.Max(
                PesoBolsao(x, z, -5.5f, 3.0f, 5.2f),
                Mathf.Max(
                    PesoBolsao(x, z, 6.2f, 2.5f, 5.0f),
                    Mathf.Max(
                        PesoBolsao(x, z, -3.5f, -5.5f, 4.4f),
                        PesoBolsao(x, z, 5.5f, -3.0f, 4.2f))));
            float pesoGrama = Mathf.Clamp01(Mathf.Max(pesoGramaRuido, bolsaoCapim * 0.88f))
                            * SuavizarCubica(Mathf.Clamp01((y - 0.90f) / 0.40f));
            Color tomGrama = Color.Lerp(CorPalhaOliva, CorGramaSavana, 0.35f + 0.65f * ruidoMedio);
            corSavana = Color.Lerp(corSavana, tomGrama, pesoGrama * 0.86f);

            // Trilhas de terra batida ligando chegada sul -> praça central dos totens, acampamento e árvores marcadas.
            float pesoTrilhaDireta = Mathf.Max(
                PesoTrilhaSegmento(x, z, 0.2f, -16.5f, 1.4f, -6.5f, 1.45f, 1.5f),
                Mathf.Max(
                    PesoTrilhaSegmento(x, z, 1.4f, -6.5f, 0.0f, 2.0f, 1.50f, 1.5f),
                    Mathf.Max(
                        PesoTrilhaSegmento(x, z, 1.4f, -6.5f, 9.2f, -9.0f, 1.30f, 1.35f),
                        Mathf.Max(
                            PesoTrilhaSegmento(x, z, -4.5f, -11.5f, -9.5f, -5.5f, 1.20f, 1.25f),
                            Mathf.Max(
                                PesoTrilhaSegmento(x, z, -9.5f, -5.5f, -12.5f, 1.5f, 1.20f, 1.25f),
                                PesoTrilhaSegmento(x, z, -12.5f, 1.5f, -7.2f, 12.2f, 1.20f, 1.25f))))));
            float linhaTrilhaRuido = Mathf.Abs(NormalizarRuido(Perlin2D(x * 0.05f + 7.7f, z * 0.05f + 41.2f, SementeCor + 503u)) - 0.5f);
            float pesoTrilha = Mathf.Max(pesoTrilhaDireta * 0.92f, (1f - SuavizarCubica(Mathf.Clamp01(linhaTrilhaRuido / 0.07f))) * 0.45f);
            corSavana = Color.Lerp(corSavana, CorTrilha, pesoTrilha);

            // Variação fina de tufos e pedrisco (claro/escuro).
            float ruidoFino = NormalizarRuido(Perlin2D(x * 0.38f + 13.1f, z * 0.38f + 5.3f, SementeCor + 601u));
            corSavana *= 0.88f + ruidoFino * 0.24f;
            corSavana.a = 1f;

            float alturaSavana = 0.78f + (ruidoBorda - 0.5f) * 0.34f;
            float pesoSavana = SuavizarCubica(Mathf.Clamp01((y - (alturaSavana - 0.24f)) / 0.48f));
            Color cor = Color.Lerp(corAreia, corSavana, pesoSavana);

            // 3. Arenito terracota nas encostas mais íngremes e topos rochosos
            float normalYRef = normalSuave.y * 0.76f + normalFinal.y * 0.24f;
            float mascaraAltura = SuavizarCubica(Mathf.Clamp01((y - 1.25f) / 0.80f));
            float tInclinacao = SuavizarCubica(Mathf.Clamp01((0.92f - (normalYRef + (ruidoArenito - 0.5f) * 0.045f)) / 0.13f));
            float pesoArenito = Mathf.Clamp01(tInclinacao * mascaraAltura + SuavizarCubica(Mathf.Clamp01((y - 3.4f) / 1.4f)) * 0.42f);

            if (pesoArenito > 0.001f)
            {
                float tom = Mathf.Clamp01(ruidoArenito * 0.6f + Mathf.Clamp01((y - 2.0f) / 2.8f) * 0.4f);
                Color corArenito = tom < 0.5f
                    ? Color.Lerp(CorArenitoSombra, CorArenitoBase, tom * 2f)
                    : Color.Lerp(CorArenitoBase, CorArenitoLuz, (tom - 0.5f) * 2f);
                cor = Color.Lerp(cor, corArenito, pesoArenito);
            }

            Color corFinal = converterLinear ? cor.linear : cor;
            corFinal.a = 1f;
            return corFinal;
        }

        private static float PesoBolsao(float x, float z, float cx, float cz, float raio)
        {
            float dx = x - cx, dz = z - cz;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            return 1f - SuavizarCubica(Mathf.Clamp01(d / Mathf.Max(0.1f, raio)));
        }

        private static float PesoTrilhaSegmento(float x, float z, float ax, float az, float bx, float bz,
            float meiaLargura, float margem)
        {
            float vx = bx - ax, vz = bz - az;
            float len2 = vx * vx + vz * vz;
            float t = len2 > 1e-5f ? Mathf.Clamp01(((x - ax) * vx + (z - az) * vz) / len2) : 0f;
            float dx = x - (ax + vx * t);
            float dz = z - (az + vz * t);
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            return 1f - SuavizarCubica(Mathf.Clamp01((d - meiaLargura) / Mathf.Max(0.05f, margem)));
        }

        // ---------- Auxiliares ----------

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
    }
}
