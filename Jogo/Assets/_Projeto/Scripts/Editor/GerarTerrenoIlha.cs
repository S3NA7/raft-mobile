using System;
using System.Collections.Generic;
using Jogo.Mundo;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Gera a malha esculpida do terreno da ilha (P5-01) e salva como asset reutilizável em
    /// Assets/_Projeto/Modelos/Ilha/TerrenoIlha.asset.
    ///
    /// Características:
    ///   - Ilha tropical pequena (~22 x 20 m na linha d'água, estendendo-se até 26 m de raio
    ///     debaixo d'água descendo até ~-3,1 m para a areia aparecer no raso com cáusticas);
    ///   - Contorno irregular orgânico (3 lóbulos + enseada voltada para o lado da chegada),
    ///     praia larga e baixa (0 a ~0,47 m), degrau suave para platô de grama (~1,0 a 1,5 m)
    ///     e morrinho arredondado fora do centro (~4,6 m) com face rochosa mais íngreme;
    ///   - Grade radial adaptativa (~4.000 triângulos), mais densa no morro, silhueta e praia;
    ///   - Normais suavizadas por ângulo (52°, faixa 45–60°) preservando altura e colisores,
    ///     eliminando o aspecto facetado de papel amassado (Bloco A / A1);
    ///   - Fornece utilitários comuns de suavização de normais (<see cref="ConstruirNormaisSuavizadas"/>
    ///     e <see cref="SuavizarNormaisMalhaDesindexada"/>) compartilhados por todas as ilhas;
    ///   - Cores de vértice na paleta da seção 4.2 (convertidas para Linear quando o projeto
    ///     usa ColorSpace.Linear, para bater exatamente com o shader Jogo/Toon).
    /// </summary>
    public static class GerarTerrenoIlha
    {
        /// <summary>Ângulo padrão de suavização de normais (graus, faixa 45–60°) para terrenos e morros das ilhas.</summary>
        public const float AnguloSuavizacaoTerrenoPadrao = 52f;
        private const string PastaRaiz = "Assets/_Projeto";
        private const string PastaModelos = PastaRaiz + "/Modelos";
        private const string PastaIlha = PastaModelos + "/Ilha";
        private const string CaminhoAssetMalha = PastaIlha + "/TerrenoIlha.asset";

        private const float RaioBordaExterna = 26f;

        // Sementes fixas para geração 100% determinística em qualquer máquina.
        private const uint SementeCosta = 1907u;
        private const uint SementeDegrau = 3109u;
        private const uint SementeRelevo = 4517u;
        private const uint SementeMorro = 6203u;
        private const uint SementeCor = 7817u;
        private const uint SementeJitter = 9103u;

        // Paleta da ilha (seção 4.2 + diretrizes P5-01 / M1-05, sRGB; sem cinza sujo).
        private static readonly Color CorAreiaFunda = CorHex(0x8E, 0x6F, 0x41);
        private static readonly Color CorAreiaMolhada = CorHex(0xA6, 0x81, 0x48);
        private static readonly Color CorAreiaSeca = CorHex(0xF2, 0xD8, 0x9B);
        private static readonly Color CorAreiaClara = CorHex(0xF7, 0xE2, 0xAE);

        private static readonly Color CorGramaBase = CorHex(0x7F, 0xBF, 0x4A);
        private static readonly Color CorGramaEscura = CorHex(0x5E, 0x9E, 0x3C);
        private static readonly Color CorGramaProfunda = CorHex(0x4E, 0x8A, 0x32);
        private static readonly Color CorGramaClara = CorHex(0x9A, 0xD2, 0x5A);

        private static readonly Color CorPedraBase = CorHex(0xB8, 0xA5, 0x8A);
        private static readonly Color CorPedraQuente = CorHex(0xA6, 0x90, 0x74);
        private static readonly Color CorPedraClara = CorHex(0xC8, 0xB7, 0x9D);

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

        // Grade radial adaptativa (M1-05 + Bloco A1):
        //   16 -> 32 -> 64 (morro com silhueta redonda e platô) -> 128 (praia e linha d'água sem serrilhado) -> 64 -> 32 (fundo até 26 m).
        private static readonly DefinicaoAnel[] Aneis =
        {
            // Miolo do platô (16 -> 32 setores)
            new DefinicaoAnel(16, ModoRaioAnel.FracaoCosta, 0.075f, 0.25f),
            new DefinicaoAnel(32, ModoRaioAnel.FracaoCosta, 0.145f, 0.32f),

            // Transição 32 -> 64 já no corpo do morro para silhueta suave contra o céu (64 setores)
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.215f, 0.36f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.285f, 0.38f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.350f, 0.40f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.405f, 0.40f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.460f, 0.40f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.515f, 0.38f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.570f, 0.36f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.620f, 0.34f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.670f, 0.32f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.720f, 0.30f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.768f, 0.26f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.815f, 0.22f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.860f, 0.14f),

            // Transição 64 -> 128: faixa da praia molhada, linha d'água e raso imediato (128 setores, sem bicos)
            new DefinicaoAnel(128, ModoRaioAnel.FracaoCosta, 0.902f, 0.04f),
            new DefinicaoAnel(128, ModoRaioAnel.FracaoCosta, 0.938f, 0.00f),
            new DefinicaoAnel(128, ModoRaioAnel.FracaoCosta, 0.970f, 0.00f),
            new DefinicaoAnel(128, ModoRaioAnel.FracaoCosta, 0.986f, 0.00f),
            new DefinicaoAnel(128, ModoRaioAnel.FracaoCosta, 1.000f, 0.00f), // linha d'água exata (y = 0)

            // Água rasa imediata (128 setores -> 64 setores, areia visível com cáusticas)
            new DefinicaoAnel(128, ModoRaioAnel.MargemExterna, 0.55f, 0.00f),
            new DefinicaoAnel(128, ModoRaioAnel.MargemExterna, 1.25f, 0.00f),
            new DefinicaoAnel(128, ModoRaioAnel.MargemExterna, 2.20f, 0.06f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 3.50f, 0.20f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 4.90f, 0.22f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 6.40f, 0.20f),

            // Transição 64 -> 32 e fundo externo até 26 m (32 setores)
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.26f, 0.16f),
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.52f, 0.12f),
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.77f, 0.06f),
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 1.00f, 0.00f) // borda circular limpa (r = 26 m)
        };

        private const float MargemBaseInterpolacao = 6.40f;

        [MenuItem("Jogo/Gerar terreno da ilha", priority = 45)]
        private static void GerarPeloMenu()
        {
            Gerar();
        }

        /// <summary>
        /// Cria ou atualiza a malha do terreno da ilha em Assets/_Projeto/Modelos/Ilha/TerrenoIlha.asset,
        /// preservando o mesmo asset (GUID) quando já existe.
        /// </summary>
        public static Mesh Gerar()
        {
            GarantirPasta(PastaRaiz, "Modelos");
            GarantirPasta(PastaModelos, "Ilha");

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
            if (existente)
            {
                malha.Clear(false);
            }
            else
            {
                malha = new Mesh();
            }

            malha.name = "TerrenoIlha";
            malha.indexFormat = verticesFinais.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            malha.vertices = verticesFinais;
            malha.normals = normaisFinais;
            malha.colors = coresFinais;
            malha.triangles = triangulosFinais;
            malha.RecalculateBounds();
            malha.Optimize();

            if (existente)
            {
                EditorUtility.SetDirty(malha);
            }
            else
            {
                AssetDatabase.CreateAsset(malha, CaminhoAssetMalha);
            }

            AssetDatabase.SaveAssets();

            // M1-05: assa a máscara da costa ("comum") com a mesma função de altura da malha.
            AssarMascaraCosta("comum", RaioBordaExterna, Altura);

            float alturaMin = float.MaxValue;
            float alturaMax = float.MinValue;
            for (int i = 0; i < verticesFinais.Length; i++)
            {
                float y = verticesFinais[i].y;
                if (y < alturaMin) alturaMin = y;
                if (y > alturaMax) alturaMax = y;
            }

            int quantidadeTriangulos = triangulosFinais.Length / 3;
            Debug.Log($"[GerarTerrenoIlha] Malha {(existente ? "atualizada" : "gerada")} em {CaminhoAssetMalha}: "
                + $"{quantidadeTriangulos} triângulos, {verticesFinais.Length} vértices "
                + $"(altura de {alturaMin:F2} m na borda até {alturaMax:F2} m no morro).");

            return malha;
        }

        /// <summary>
        /// Retorna a altura exata (em metros, espaço local da ilha) da superfície do terreno em (x, z).
        /// O mar médio fica em y = 0. Use este método para apoiar palmeiras, pedras e arbustos no chão.
        /// </summary>
        public static float Altura(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float dirX = r > 1e-5f ? x / r : 1f;
            float dirZ = r > 1e-5f ? z / r : 0f;

            float rCosta = RaioCosta(dirX, dirZ);
            float distCosta = r - rCosta; // < 0 em terra, 0 na linha d'água, > 0 na água

            if (distCosta >= 0f)
            {
                // Fundo de areia descendo firme logo abaixo da linha d'água (evita "dedos" quando o vale da onda passa)
                // e suavizando até ~-3,20 m na borda externa (r = 26 m).
                float tFundo = Mathf.Clamp01(distCosta / 12.5f);
                float quedaInicial = -0.35f * (1f - Mathf.Exp(-distCosta / 2.2f));
                float hAgua = quedaInicial - 2.85f * (0.72f * tFundo + 0.28f * SuavizarQuintica(tFundo));

                // Leve ondulação submersa nos bancos de areia (zero perto da linha d'água).
                float pesoBanco = SuavizarQuintica(Mathf.Clamp01((distCosta - 2.2f) / 4.2f));
                float bancoAreia = (Perlin2D(x * 0.11f + 9.2f, z * 0.11f + 3.4f, SementeRelevo + 31u) - 0.5f) * 0.20f;
                return hAgua + bancoAreia * pesoBanco;
            }

            float dentro = -distCosta;

            // 1. Praia larga e baixa (0 até ~0,47 m), tangente contínua com a rampa submersa.
            float tPraia = Mathf.Clamp01(dentro / 3.9f);
            float hPraia = 0.47f * Mathf.Sin(tPraia * (Mathf.PI * 0.5f));

            // 2. Degrau suave para o platô de grama (~1,25 m), com borda organicamente sinuosa.
            float ruidoDegrau = (Perlin2D(x * 0.14f + 11.3f, z * 0.14f + 5.7f, SementeDegrau) - 0.5f) * 1.15f;
            float inicioDegrau = 2.55f + ruidoDegrau;
            float fatorPlato = SuavizarQuintica(Mathf.Clamp01((dentro - inicioDegrau) / 2.65f));
            float hPlato = 0.78f * fatorPlato;

            // 3. Desníveis largos e gordinhos no platô e na praia (zero na linha d'água).
            float ondulacao = (Perlin2D(x * 0.10f + 2.5f, z * 0.10f + 8.1f, SementeRelevo) - 0.5f) * 0.34f
                            + (Perlin2D(x * 0.21f + 17.2f, z * 0.21f + 4.3f, SementeRelevo + 97u) - 0.5f) * 0.12f;
            float pesoOndulacao = SuavizarQuintica(Mathf.Clamp01(dentro / 2.2f)) * (0.20f + 0.80f * fatorPlato);
            float hOndulacao = ondulacao * pesoOndulacao;

            // 4. Relevo do morrinho arredondado fora do centro (~4,65 m) + ombro secundário + lombinho oeste.
            // Contido para dentro da praia para nunca deformar a linha d'água.
            float mascaraInterior = SuavizarQuintica(Mathf.Clamp01((dentro - 1.5f) / 2.7f));
            float hMorros = AvaliarMorros(x, z) * mascaraInterior;

            return hPraia + hPlato + hOndulacao + hMorros;
        }

        // ---------- Relevo: contorno da costa e morros ----------

        /// <summary>
        /// Raio da linha d'água (y = 0) na direção unitária (dirX, dirZ):
        /// ~22 x 20 m no geral, com 3 lóbulos gordinhos e uma enseada acolhedora em Sul-Sudeste.
        /// Suavizado por filtro angular passa-baixa (M1-05) para garantir costa orgânica sem bicos.
        /// </summary>
        private static float RaioCosta(float dirX, float dirZ)
        {
            return SuavizarRaioCircular(dirX, dirZ, RaioCostaBruto);
        }

        private static float RaioCostaBruto(float dirX, float dirZ)
        {
            // Base levemente ovalada (um pouco mais larga em X que em Z).
            float raio = 10.25f + 0.65f * (dirX * dirX - dirZ * dirZ);

            // 3 lóbulos principais + pequeno cabo SSW para moldurar a enseada.
            raio += 1.80f * PesoDirecao(dirX, dirZ, 0.9781f, -0.2079f, 0.25f);  // Lóbulo Leste-Sudeste (-12°)
            raio += 1.55f * PesoDirecao(dirX, dirZ, -0.9703f, 0.2419f, 0.25f);  // Lóbulo Oeste-Noroeste (166°)
            raio += 1.65f * PesoDirecao(dirX, dirZ, 0.2419f, 0.9703f, 0.25f);   // Lóbulo Norte-Nordeste (76°)
            raio += 1.15f * PesoDirecao(dirX, dirZ, -0.3090f, -0.9511f, 0.45f); // Cabo Sul-Sudoeste (-108°)

            // Enseada principal (Sul-Sudeste, -60°) + reentrância suave (Sudoeste, -142°).
            raio -= 2.45f * PesoDirecao(dirX, dirZ, 0.5000f, -0.8660f, 0.58f);
            raio -= 1.05f * PesoDirecao(dirX, dirZ, -0.7880f, -0.6157f, 0.65f);

            // Irregularidade suave de baixa frequência (sem serrilhado nem bicos).
            float irreg = (Perlin2D(dirX * 1.00f + 3.1f, dirZ * 1.00f + 7.4f, SementeCosta) - 0.5f) * 0.65f;
            return raio + irreg;
        }

        /// <summary>
        /// Filtro gaussiano circular de 5 pontos (±6° e ±12°, sem trigonometria por amostra) compartilhado
        /// entre todos os geradores de terreno (M1-05) para arredondar quinas da borda da praia.
        /// </summary>
        internal static float SuavizarRaioCircular(float dirX, float dirZ, Func<float, float, float> raioBruto)
        {
            const float cos6 = 0.99452190f;
            const float sin6 = 0.10452846f;
            const float cos12 = 0.97814760f;
            const float sin12 = 0.20791169f;

            float r0 = raioBruto(dirX, dirZ);
            float rp1 = raioBruto(dirX * cos6 - dirZ * sin6, dirX * sin6 + dirZ * cos6);
            float rm1 = raioBruto(dirX * cos6 + dirZ * sin6, -dirX * sin6 + dirZ * cos6);
            float rp2 = raioBruto(dirX * cos12 - dirZ * sin12, dirX * sin12 + dirZ * cos12);
            float rm2 = raioBruto(dirX * cos12 + dirZ * sin12, -dirX * sin12 + dirZ * cos12);

            return r0 * 0.30f + (rp1 + rm1) * 0.23f + (rp2 + rm2) * 0.12f;
        }

        private static float PesoDirecao(float dirX, float dirZ, float alvoX, float alvoZ, float cosAbertura)
        {
            float d = dirX * alvoX + dirZ * alvoZ;
            if (d <= cosAbertura) return 0f;
            return SuavizarQuintica((d - cosAbertura) / (1f - cosAbertura));
        }

        /// <summary>
        /// Morro principal arredondado fora do centro (2.8, 2.5) com lado sudoeste suave
        /// (escalável pelo jogador, < 40°) e face sudeste mais íngreme (~50°, barranco rochoso),
        /// acompanhado de um ombro secundário ao norte-noroeste e um lombinho baixo a oeste.
        /// </summary>
        private static float AvaliarMorros(float x, float z)
        {
            // Morro principal em (2.8, 2.5): elevação de +3,40 m acima do platô -> pico ~4,65 m.
            float dx = x - 2.8f;
            float dz = z - 2.5f;

            // Eixo do barranco/rocha apontando para Sudeste (-42°, visível em 3/4 de quem chega).
            const float eixoX = 0.7431f;
            const float eixoZ = -0.6691f;
            float projFrente = dx * eixoX + dz * eixoZ;
            float projLado = dx * -eixoZ + dz * eixoX;

            // Transição C1 do raio: lado da rocha mais curto (4,20 m -> ~50°), lado do platô longo (6,30 m -> ~39°).
            float tLado = SuavizarQuintica(Mathf.Clamp01((projFrente + 1.5f) / 3.0f));
            float raioFrente = Mathf.Lerp(6.30f, 4.20f, tLado);
            const float raioLado = 5.25f;

            float q = Mathf.Sqrt(
                (projFrente / raioFrente) * (projFrente / raioFrente) +
                (projLado / raioLado) * (projLado / raioLado));

            // Pequena modulação orgânica para quebrar simetria geométrica (costelas gordinhas).
            float modMorro = 1f + (Perlin2D(x * 0.22f + 23.1f, z * 0.22f + 13.7f, SementeMorro) - 0.5f) * 0.20f;
            float hPrincipal = 3.40f * SuavizarCubica(Mathf.Clamp01(1f - q * modMorro));

            // Ombro secundário gordinho em (-0.6, 3.8), dando silhueta assimétrica de dois volumes.
            float ox = (x + 0.6f) / 4.4f;
            float oz = (z - 3.8f) / 3.7f;
            float qOmbro = Mathf.Sqrt(ox * ox + oz * oz);
            float hOmbro = 1.15f * SuavizarCubica(Mathf.Clamp01(1f - qOmbro));

            // Mistura suave (zero quando ambos são zero, sem somar demais no topo do morro principal).
            float hConjunto = hPrincipal + hOmbro * (1f - 0.55f * (hPrincipal / 3.40f));

            // Lombinho suave no lado oeste (-5.2, 0.8) para equilibrar o platô.
            float lx = (x + 5.2f) / 3.8f;
            float lz = (z - 0.8f) / 3.5f;
            float qLombo = Mathf.Sqrt(lx * lx + lz * lz);
            float hLombo = 0.45f * SuavizarCubica(Mathf.Clamp01(1f - qLombo));

            return hConjunto + hLombo;
        }

        // ---------- Construção da malha radial adaptativa ----------

        private static void ConstruirGeometriaBase(out Vector3[] posicoes, out int[] indices)
        {
            List<Vector3> listaPosicoes = new List<Vector3>(1800);
            List<int> listaIndices = new List<int>(9600);

            // Vértice 0: centro exato da ilha.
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

                    // Pequena perturbação orgânica determinística no interior para quebrar o aspecto
                    // de anéis concêntricos perfeitos (zero na linha d'água e na borda externa).
                    if (def.FatorJitter > 0f)
                    {
                        float amp = Mathf.Min(0.14f, passoAng * raio * 0.16f) * def.FatorJitter;
                        float jx = (Hash01(a * 131 + s, 17, SementeJitter) - 0.5f) * 2f * amp;
                        float jz = (Hash01(a * 131 + s, 43, SementeJitter) - 0.5f) * 2f * amp;
                        vx += jx;
                        vz += jz;
                    }

                    listaPosicoes.Add(new Vector3(vx, Altura(vx, vz), vz));
                }
            }

            posicoes = listaPosicoes.ToArray();

            // Miolo: liga o centro (0) ao anel 0 (16 triângulos).
            int setoresMiolo = Aneis[0].Setores;
            int baseAnel0 = inicioAnel[0];
            for (int s = 0; s < setoresMiolo; s++)
            {
                int prox = (s + 1) % setoresMiolo;
                AdicionarTrianguloCima(listaIndices, posicoes, 0, baseAnel0 + prox, baseAnel0 + s);
            }

            // Faixas entre anéis consecutivos.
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

                        // Escolhe a diagonal mais curta em 3D (com desempate alternado) para acompanhar
                        // organicamente o relevo do morro sem criar espirais artificiais.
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
                    // Transição estanque 1 -> 2 (3 triângulos por setor, sem T-junctions).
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
                    // Transição estanque 2 -> 1 (3 triângulos por setor, sem T-junctions).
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
                case ModoRaioAnel.FracaoCosta:
                    return rCosta * def.Valor;
                case ModoRaioAnel.MargemExterna:
                    return rCosta + def.Valor;
                default:
                    return Mathf.Lerp(rCosta + MargemBaseInterpolacao, RaioBordaExterna, def.Valor);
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
            Vector3[] normais = new Vector3[posicoes.Length];

            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i];
                int b = indices[i + 1];
                int c = indices[i + 2];

                // Ponderação natural pela área do triângulo (comprimento do produto vetorial).
                Vector3 nFace = Vector3.Cross(posicoes[b] - posicoes[a], posicoes[c] - posicoes[a]);
                normais[a] += nFace;
                normais[b] += nFace;
                normais[c] += nFace;
            }

            for (int i = 0; i < normais.Length; i++)
            {
                normais[i] = normais[i].sqrMagnitude > 1e-8f ? normais[i].normalized : Vector3.up;
            }

            return normais;
        }

        // ---------- Normais suavizadas por ângulo (45–60°, compartilhado por todas as ilhas) + cor de vértice ----------

        /// <summary>
        /// Calcula normais suavizadas por ângulo de corte (<paramref name="anguloSuavizacaoGraus"/>, padrão 52°,
        /// faixa 45–60°) para qualquer terreno ou morro indexado, preservando 100% das posições e dos triângulos.
        /// Faces adjacentes dentro do limite compartilham o mesmo vértice e normal suave (sem aspecto de papel amassado);
        /// apenas dobras realmente agudas acima do ângulo recebem divisão de normal.
        /// </summary>
        public static void ConstruirNormaisSuavizadas(
            Vector3[] posicoesBase,
            int[] indicesBase,
            float anguloSuavizacaoGraus,
            out Vector3[] verticesFinais,
            out Vector3[] normaisFinais,
            out int[] triangulosFinais,
            out int[] indiceVerticeOrigem)
        {
            int qtdBase = posicoesBase.Length;
            int qtdTriangulos = indicesBase.Length / 3;
            float cosLimite = Mathf.Cos(Mathf.Clamp(anguloSuavizacaoGraus, 1f, 89f) * Mathf.Deg2Rad);

            var normaisArea = new Vector3[qtdTriangulos];
            var normaisUnit = new Vector3[qtdTriangulos];
            var facesPorVertice = new List<int>[qtdBase];
            for (int v = 0; v < qtdBase; v++)
                facesPorVertice[v] = new List<int>(8);

            for (int t = 0; t < qtdTriangulos; t++)
            {
                int bIdx = t * 3;
                int a = indicesBase[bIdx];
                int b = indicesBase[bIdx + 1];
                int c = indicesBase[bIdx + 2];

                Vector3 cruz = Vector3.Cross(posicoesBase[b] - posicoesBase[a], posicoesBase[c] - posicoesBase[a]);
                normaisArea[t] = cruz;
                normaisUnit[t] = cruz.sqrMagnitude > 1e-10f ? cruz.normalized : Vector3.up;

                facesPorVertice[a].Add(t);
                facesPorVertice[b].Add(t);
                facesPorVertice[c].Add(t);
            }

            var listaVertices = new List<Vector3>(qtdBase + 128);
            var listaNormais = new List<Vector3>(qtdBase + 128);
            var listaOrigem = new List<int>(qtdBase + 128);
            triangulosFinais = new int[indicesBase.Length];

            var filaGrupo = new List<int>(16);

            for (int v = 0; v < qtdBase; v++)
            {
                List<int> faces = facesPorVertice[v];
                int qtdFaces = faces.Count;
                if (qtdFaces == 0) continue;

                // Caso rápido (quase 100% do terreno): todas as faces incidentes estão dentro do ângulo de suavização.
                bool tudoSuave = true;
                for (int i = 0; i < qtdFaces && tudoSuave; i++)
                {
                    Vector3 ni = normaisUnit[faces[i]];
                    for (int j = i + 1; j < qtdFaces; j++)
                    {
                        if (Vector3.Dot(ni, normaisUnit[faces[j]]) < cosLimite)
                        {
                            tudoSuave = false;
                            break;
                        }
                    }
                }

                if (tudoSuave)
                {
                    Vector3 soma = Vector3.zero;
                    for (int i = 0; i < qtdFaces; i++)
                        soma += normaisArea[faces[i]];
                    Vector3 normalMedia = soma.sqrMagnitude > 1e-10f ? soma.normalized : Vector3.up;

                    int idxNovo = listaVertices.Count;
                    listaVertices.Add(posicoesBase[v]);
                    listaNormais.Add(normalMedia);
                    listaOrigem.Add(v);

                    for (int i = 0; i < qtdFaces; i++)
                        AtribuirVerticeNoTriangulo(indicesBase, triangulosFinais, faces[i], v, idxNovo);
                }
                else
                {
                    // Quina aguda (> anguloSuavizacaoGraus): separa apenas os grupos que cruzam o limite.
                    var visitado = new bool[qtdFaces];
                    for (int i0 = 0; i0 < qtdFaces; i0++)
                    {
                        if (visitado[i0]) continue;
                        filaGrupo.Clear();
                        filaGrupo.Add(i0);
                        visitado[i0] = true;

                        Vector3 refInicial = normaisUnit[faces[i0]];
                        for (int k = 0; k < filaGrupo.Count; k++)
                        {
                            Vector3 nAtual = normaisUnit[faces[filaGrupo[k]]];
                            for (int j = 0; j < qtdFaces; j++)
                            {
                                if (visitado[j]) continue;
                                Vector3 nCand = normaisUnit[faces[j]];
                                if (Vector3.Dot(nAtual, nCand) >= cosLimite && Vector3.Dot(refInicial, nCand) >= cosLimite * 0.85f)
                                {
                                    visitado[j] = true;
                                    filaGrupo.Add(j);
                                }
                            }
                        }

                        Vector3 soma = Vector3.zero;
                        for (int k = 0; k < filaGrupo.Count; k++)
                            soma += normaisArea[faces[filaGrupo[k]]];
                        Vector3 normalGrupo = soma.sqrMagnitude > 1e-10f ? soma.normalized : refInicial;

                        int idxNovo = listaVertices.Count;
                        listaVertices.Add(posicoesBase[v]);
                        listaNormais.Add(normalGrupo);
                        listaOrigem.Add(v);

                        for (int k = 0; k < filaGrupo.Count; k++)
                            AtribuirVerticeNoTriangulo(indicesBase, triangulosFinais, faces[filaGrupo[k]], v, idxNovo);
                    }
                }
            }

            verticesFinais = listaVertices.ToArray();
            normaisFinais = listaNormais.ToArray();
            indiceVerticeOrigem = listaOrigem.ToArray();
        }

        /// <summary>
        /// Suaviza as normais de uma malha já construída com vértices separados por triângulo (ex.: morros/abóbadas
        /// desindexadas), soldando posições coincidentes (precisão 1 mm) e mesclando faces dentro de
        /// <paramref name="anguloSuavizacaoGraus"/> (padrão 52°). Não altera posições, UVs, cores nem triângulos.
        /// </summary>
        public static Vector3[] SuavizarNormaisMalhaDesindexada(
            Vector3[] vertices,
            int[] triangulos,
            float anguloSuavizacaoGraus = AnguloSuavizacaoTerrenoPadrao)
        {
            int qtdVerts = vertices.Length;
            int qtdTris = triangulos.Length / 3;
            float cosLimite = Mathf.Cos(Mathf.Clamp(anguloSuavizacaoGraus, 1f, 89f) * Mathf.Deg2Rad);

            var normaisArea = new Vector3[qtdTris];
            var normaisUnit = new Vector3[qtdTris];
            var facesPorChave = new Dictionary<(int, int, int), List<int>>(qtdVerts / 3);
            var chavePorVertice = new (int, int, int)[qtdVerts];

            for (int v = 0; v < qtdVerts; v++)
            {
                Vector3 p = vertices[v];
                chavePorVertice[v] = (
                    Mathf.RoundToInt(p.x * 1000f),
                    Mathf.RoundToInt(p.y * 1000f),
                    Mathf.RoundToInt(p.z * 1000f));
            }

            for (int t = 0; t < qtdTris; t++)
            {
                int bIdx = t * 3;
                int a = triangulos[bIdx];
                int b = triangulos[bIdx + 1];
                int c = triangulos[bIdx + 2];

                Vector3 cruz = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                normaisArea[t] = cruz;
                normaisUnit[t] = cruz.sqrMagnitude > 1e-10f ? cruz.normalized : Vector3.up;

                RegistrarFaceChave(facesPorChave, chavePorVertice[a], t);
                RegistrarFaceChave(facesPorChave, chavePorVertice[b], t);
                RegistrarFaceChave(facesPorChave, chavePorVertice[c], t);
            }

            var normaisOut = new Vector3[qtdVerts];
            for (int t = 0; t < qtdTris; t++)
            {
                int bIdx = t * 3;
                Vector3 nRef = normaisUnit[t];
                for (int k = 0; k < 3; k++)
                {
                    int vIdx = triangulos[bIdx + k];
                    List<int> vizinhas = facesPorChave[chavePorVertice[vIdx]];
                    Vector3 soma = Vector3.zero;
                    for (int i = 0; i < vizinhas.Count; i++)
                    {
                        int tv = vizinhas[i];
                        if (Vector3.Dot(nRef, normaisUnit[tv]) >= cosLimite)
                            soma += normaisArea[tv];
                    }
                    normaisOut[vIdx] = soma.sqrMagnitude > 1e-10f ? soma.normalized : nRef;
                }
            }

            return normaisOut;
        }

        private static void RegistrarFaceChave(Dictionary<(int, int, int), List<int>> mapa, (int, int, int) chave, int face)
        {
            if (!mapa.TryGetValue(chave, out List<int> lista))
            {
                lista = new List<int>(8);
                mapa[chave] = lista;
            }
            lista.Add(face);
        }

        private static void AtribuirVerticeNoTriangulo(int[] indicesBase, int[] triangulosFinais, int face, int vOrig, int vNovo)
        {
            int bIdx = face * 3;
            if (indicesBase[bIdx] == vOrig) triangulosFinais[bIdx] = vNovo;
            if (indicesBase[bIdx + 1] == vOrig) triangulosFinais[bIdx + 1] = vNovo;
            if (indicesBase[bIdx + 2] == vOrig) triangulosFinais[bIdx + 2] = vNovo;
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

            ConstruirNormaisSuavizadas(
                posicoesBase,
                indicesBase,
                AnguloSuavizacaoTerrenoPadrao,
                out verticesFinais,
                out normaisFinais,
                out triangulosFinais,
                out int[] indiceOrigem);

            coresFinais = new Color[verticesFinais.Length];
            for (int i = 0; i < verticesFinais.Length; i++)
            {
                Vector3 nSuaveRef = normaisSuaves[indiceOrigem[i]];
                coresFinais[i] = CalcularCorVertice(verticesFinais[i], nSuaveRef, normaisFinais[i], converterLinear);
            }
        }

        /// <summary>
        /// Cor de vértice no estilo cartoon ensolarado (seção 4.2):
        ///   - areia molhada (#C9A66B) abaixo e perto da água (escurecendo suavemente no fundo);
        ///   - areia seca clara (#F2D89B) na faixa de praia;
        ///   - transição macia com borda irregular para a grama (#7FBF4A) com manchas mais
        ///     escuras (#5E9E3C / #4E8A32) e áreas mais claras ao sol;
        ///   - terra/pedra clara (#B8A58A) nas encostas íngremes do morro.
        /// </summary>
        private static Color CalcularCorVertice(Vector3 pos, Vector3 normalSuave, Vector3 normalFinal, bool converterLinear)
        {
            float x = pos.x;
            float y = pos.y;
            float z = pos.z;

            // Ruídos suaves determinísticos para quebrar qualquer linha de altura mecânica.
            float ruidoBorda = Perlin2D(x * 0.19f + 4.7f, z * 0.19f + 12.1f, SementeCor);
            float ruidoManchaGrande = Perlin2D(x * 0.15f + 18.3f, z * 0.15f + 6.9f, SementeCor + 101u);
            float ruidoManchaMedia = Perlin2D(x * 0.33f + 2.4f, z * 0.33f + 27.5f, SementeCor + 211u);
            float ruidoPedra = Perlin2D(x * 0.28f + 31.1f, z * 0.28f + 9.8f, SementeCor + 307u);

            // 1. Areia (M1-05): fundo submerso -> faixa de areia molhada escura (y de -0,3 a +0,6 m) -> seca clara.
            float tFundaParaMolhada = SuavizarCubica(Mathf.Clamp01((y + 2.40f) / 2.10f));
            Color corAreia = Color.Lerp(CorAreiaFunda, CorAreiaMolhada, tFundaParaMolhada);

            // Leve escurecimento úmido no coração da linha d'água (y entre -0,3 e +0,25 m).
            float centroUmido = SuavizarCubica(Mathf.Clamp01((y + 0.45f) / 0.30f))
                              * (1f - SuavizarCubica(Mathf.Clamp01((y - 0.15f) / 0.35f)));
            corAreia = Color.Lerp(corAreia, corAreia * 0.88f, centroUmido);
            corAreia.a = 1f;

            float linhaSeca = 0.56f + (ruidoBorda - 0.5f) * 0.12f;
            float tMolhadaParaSeca = SuavizarCubica(Mathf.Clamp01((y - (linhaSeca - 0.28f)) / 0.32f));
            Color areiaSecaVariada = Color.Lerp(CorAreiaSeca, CorAreiaClara, ruidoManchaGrande * 0.35f);
            corAreia = Color.Lerp(corAreia, areiaSecaVariada, tMolhadaParaSeca);

            // 2. Grama (#7FBF4A) com manchas escuras (#5E9E3C / #4E8A32) e toques claros ao sol.
            float sinalGrama = ruidoManchaGrande * 0.65f + ruidoManchaMedia * 0.35f;
            // Topo do morro e áreas altas tendem a ficar ligeiramente mais ensolaradas.
            sinalGrama = Mathf.Clamp01(sinalGrama + Mathf.Clamp01((y - 2.0f) * 0.08f));

            Color corGrama;
            if (sinalGrama < 0.45f)
            {
                float tEscura = sinalGrama / 0.45f;
                Color verdeEscuro = Color.Lerp(CorGramaProfunda, CorGramaEscura, Mathf.Clamp01(ruidoManchaMedia * 1.4f));
                corGrama = Color.Lerp(verdeEscuro, CorGramaBase, SuavizarCubica(tEscura));
            }
            else
            {
                float tClara = (sinalGrama - 0.45f) / 0.55f;
                corGrama = Color.Lerp(CorGramaBase, CorGramaClara, SuavizarCubica(tClara) * 0.72f);
            }

            // Transição macia com borda irregular entre areia seca e grama.
            float alturaGrama = 0.70f + (ruidoBorda - 0.5f) * 0.36f;
            float pesoGrama = SuavizarCubica(Mathf.Clamp01((y - (alturaGrama - 0.20f)) / 0.40f));
            Color cor = Color.Lerp(corAreia, corGrama, pesoGrama);

            // 3. Terra/pedra clara (#B8A58A) nas encostas íngremes acima da praia.
            float normalYRef = normalSuave.y * 0.78f + normalFinal.y * 0.22f;
            float mascaraAlturaPedra = SuavizarCubica(Mathf.Clamp01((y - 0.75f) / 0.55f));
            float tInclinacao = SuavizarCubica(Mathf.Clamp01((0.845f - (normalYRef + (ruidoPedra - 0.5f) * 0.055f)) / 0.165f));
            float pesoPedra = tInclinacao * mascaraAlturaPedra;

            if (pesoPedra > 0.001f)
            {
                // Variação quente na pedra (nunca cinza sujo): mais clara no alto, mais terrosa embaixo.
                float tomPedra = Mathf.Clamp01(ruidoPedra * 0.65f + Mathf.Clamp01((y - 1.5f) / 3.0f) * 0.35f);
                Color corPedra = tomPedra < 0.5f
                    ? Color.Lerp(CorPedraQuente, CorPedraBase, tomPedra * 2f)
                    : Color.Lerp(CorPedraBase, CorPedraClara, (tomPedra - 0.5f) * 2f);
                cor = Color.Lerp(cor, corPedra, pesoPedra);
            }

            // O projeto usa ColorSpace.Linear e o shader Jogo/Toon multiplica entrada.cor diretamente
            // sem SRGBToLinear; converter para .linear preserva fielmente os hex da paleta.
            Color corFinal = converterLinear ? cor.linear : cor;
            corFinal.a = 1f;
            return corFinal;
        }

        // ---------- Máscara da costa (M1-05) compartilhada por todas as ilhas ----------

        /// <summary>
        /// Assa a <see cref="MascaraCosta"/> em <c>Assets/_Projeto/Resources/Biomas/Costa/{id}.asset</c>
        /// com a textura 128×128 R8 (linear, clamp, bilinear, sem mipmaps) como sub-asset, usando a mesma
        /// função de altura da malha. Fora da borda do terreno desvanece suavemente até mar aberto (0).
        /// </summary>
        internal static MascaraCosta AssarMascaraCosta(string id, float raioBordaExterna, Func<float, float, float> funcaoAltura)
        {
            const int resolucao = 128;
            float meioLado = raioBordaExterna + 10f;

            GarantirPasta(PastaRaiz, "Resources");
            GarantirPasta(PastaRaiz + "/Resources", "Biomas");
            GarantirPasta(PastaRaiz + "/Resources/Biomas", "Costa");

            string caminhoAsset = PastaRaiz + "/Resources/Biomas/Costa/" + id + ".asset";
            MascaraCosta asset = AssetDatabase.LoadAssetAtPath<MascaraCosta>(caminhoAsset);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<MascaraCosta>();
                asset.name = id;
                AssetDatabase.CreateAsset(asset, caminhoAsset);
            }

            byte[] dados = new byte[resolucao * resolucao];
            float minH = MascaraCosta.AlturaMinima; // -4 m
            float maxH = MascaraCosta.AlturaMaxima; // +2 m
            float invFaixa = 1f / (maxH - minH);
            float inicioFadeRaio = Mathf.Max(4f, raioBordaExterna - 4f);
            float fimFadeRaio = meioLado - 2f;
            float invFadeRaio = 1f / Mathf.Max(1f, fimFadeRaio - inicioFadeRaio);

            int pixelsTerra = 0;
            for (int py = 0; py < resolucao; py++)
            {
                float v = (py + 0.5f) / resolucao;
                float z = (v * 2f - 1f) * meioLado;
                bool bordaY = py == 0 || py == resolucao - 1;
                int linha = py * resolucao;

                for (int px = 0; px < resolucao; px++)
                {
                    if (bordaY || px == 0 || px == resolucao - 1)
                    {
                        dados[linha + px] = 0; // borda externa garantidamente mar aberto (clamp seguro)
                        continue;
                    }

                    float u = (px + 0.5f) / resolucao;
                    float x = (u * 2f - 1f) * meioLado;
                    float y = funcaoAltura(x, z);

                    // Desvanece suavemente até -4 m (mar aberto = 0) antes da borda do quadrado,
                    // evitando qualquer contorno quadrado em ilhas cujo fundo para em -3,1..-3,5 m.
                    float r = Mathf.Sqrt(x * x + z * z);
                    if (r > inicioFadeRaio)
                    {
                        float tFade = SuavizarCubica(Mathf.Clamp01((r - inicioFadeRaio) * invFadeRaio));
                        y = Mathf.Lerp(y, minH, tFade);
                    }

                    if (y >= 0f) pixelsTerra++;
                    float t = Mathf.Clamp01((y - minH) * invFaixa);
                    dados[linha + px] = (byte)Mathf.RoundToInt(t * 255f);
                }
            }

            Texture2D tex = asset.textura;
            bool podeReaproveitar = tex != null
                && AssetDatabase.GetAssetPath(tex) == caminhoAsset
                && tex.width == resolucao
                && tex.height == resolucao
                && tex.format == TextureFormat.R8
                && tex.mipmapCount == 1
                && !tex.isDataSRGB
                && tex.isReadable;

            if (!podeReaproveitar)
            {
                UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(caminhoAsset);
                for (int i = 0; i < subAssets.Length; i++)
                {
                    if (subAssets[i] is Texture2D antiga)
                        UnityEngine.Object.DestroyImmediate(antiga, allowDestroyingAssets: true);
                }

                tex = new Texture2D(resolucao, resolucao, TextureFormat.R8, mipChain: false, linear: true);
                AssetDatabase.AddObjectToAsset(tex, asset);
            }

            tex.name = "MascaraCosta_" + id;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 0;
            tex.SetPixelData(dados, mipLevel: 0);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);

            asset.textura = tex;
            asset.meioLado = meioLado;
            asset.raioCosta = MascaraCosta.MedirRaioCosta(tex, meioLado); // FIX-02: os navios contornam a costa real
            EditorUtility.SetDirty(tex);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();

            Debug.Log($"[MascaraCosta] Assada '{id}' em {caminhoAsset}: 128x128 R8 linear, meioLado={meioLado:F1} m, pixelsTerra={pixelsTerra}.");
            return asset;
        }

        // ---------- Auxiliares matemáticos e de asset ----------

        private static void GarantirPasta(string pai, string nome)
        {
            string caminho = pai + "/" + nome;
            if (!AssetDatabase.IsValidFolder(caminho))
            {
                AssetDatabase.CreateFolder(pai, nome);
            }
        }

        private static Color CorHex(byte r, byte g, byte b)
        {
            return new Color(r / 255f, g / 255f, b / 255f, 1f);
        }

        private static float SuavizarCubica(float t)
        {
            return t * t * (3f - 2f * t);
        }

        private static float SuavizarQuintica(float t)
        {
            return t * t * t * (t * (t * 6f - 15f) + 10f);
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

        /// <summary>Ruído de gradiente (Perlin) 2D determinístico em [0, 1].</summary>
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
            float valor = Mathf.Lerp(nx0, nx1, sy);

            return Mathf.Clamp01(0.5f + valor * 0.70710678f);
        }

        private static float ProdutoGradiente(int ix, int iy, float dx, float dy, uint semente)
        {
            float angulo = Hash01(ix, iy, semente) * (Mathf.PI * 2f);
            return Mathf.Cos(angulo) * dx + Mathf.Sin(angulo) * dy;
        }
    }
}
