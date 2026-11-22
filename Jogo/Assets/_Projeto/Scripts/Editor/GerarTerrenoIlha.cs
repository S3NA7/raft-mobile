using System.Collections.Generic;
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
    ///   - Grade radial adaptativa (~3.040 triângulos), mais densa no morro, platô e praia;
    ///   - Normais suaves na praia e no platô, e levemente facetadas no morro (duplicando
    ///     vértices só nos triângulos do morro/barranco);
    ///   - Cores de vértice na paleta da seção 4.2 (convertidas para Linear quando o projeto
    ///     usa ColorSpace.Linear, para bater exatamente com o shader Jogo/Toon).
    /// </summary>
    public static class GerarTerrenoIlha
    {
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

        // Paleta da ilha (seção 4.2 + diretrizes P5-01, sRGB; sem cinza sujo).
        private static readonly Color CorAreiaFunda = CorHex(0xB5, 0x92, 0x5B);
        private static readonly Color CorAreiaMolhada = CorHex(0xC9, 0xA6, 0x6B);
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

        // Grade radial adaptativa:
        //   16 -> 32 -> 64 (morro, platô, degrau, praia e raso) -> 32 (fundo externo até 26 m).
        //   Total exato: 3.040 triângulos (faixa alvo: 2.500 a 4.000).
        private static readonly DefinicaoAnel[] Aneis =
        {
            // Miolo do platô (16 setores)
            new DefinicaoAnel(16, ModoRaioAnel.FracaoCosta, 0.075f, 0.45f),
            new DefinicaoAnel(16, ModoRaioAnel.FracaoCosta, 0.145f, 0.70f),

            // Transição 16 -> 32 e miolo do morro (32 setores)
            new DefinicaoAnel(32, ModoRaioAnel.FracaoCosta, 0.215f, 0.85f),
            new DefinicaoAnel(32, ModoRaioAnel.FracaoCosta, 0.285f, 0.90f),
            new DefinicaoAnel(32, ModoRaioAnel.FracaoCosta, 0.350f, 0.95f),

            // Transição 32 -> 64: morro, platô, degrau, praia seca/molhada e linha d'água (64 setores)
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.405f, 1.00f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.460f, 1.00f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.515f, 1.00f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.570f, 0.95f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.620f, 0.90f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.670f, 0.85f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.720f, 0.80f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.768f, 0.75f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.815f, 0.65f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.860f, 0.55f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.902f, 0.40f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.940f, 0.25f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.972f, 0.12f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 1.000f, 0.00f), // linha d'água exata (y = 0)

            // Água rasa imediata (64 setores, areia visível com cáusticas)
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 0.60f, 0.20f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 1.35f, 0.35f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 2.30f, 0.45f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 3.50f, 0.50f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 4.90f, 0.45f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 6.40f, 0.35f),

            // Transição 64 -> 32 e fundo externo até 26 m (32 setores)
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.26f, 0.25f),
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.52f, 0.20f),
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.77f, 0.10f),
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
                // Fundo de areia descendo suavemente no raso até ~-3,1 m na borda (r = 26 m).
                // Derivada inicial (~-0,189 m/m) casa exatamente com a inclinação da praia seca.
                float tFundo = Mathf.Clamp01(distCosta / 12.5f);
                float hAgua = -3.10f * (0.76f * tFundo + 0.24f * SuavizarQuintica(tFundo));

                // Leve ondulação submersa nos bancos de areia (zero perto da linha d'água).
                float pesoBanco = SuavizarQuintica(Mathf.Clamp01((distCosta - 0.8f) / 4.0f));
                float bancoAreia = (Perlin2D(x * 0.11f + 9.2f, z * 0.11f + 3.4f, SementeRelevo + 31u) - 0.5f) * 0.22f;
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
        /// Avaliado sobre (dirX, dirZ) no círculo unitário -> 100% contínuo em ±180°.
        /// </summary>
        private static float RaioCosta(float dirX, float dirZ)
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

            // Irregularidade suave de baixa frequência (sem serrilhado).
            float irreg = (Perlin2D(dirX * 1.45f + 3.1f, dirZ * 1.45f + 7.4f, SementeCosta) - 0.5f) * 0.85f;
            return raio + irreg;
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

        // ---------- Normais híbridas (suave no platô, levemente facetado no morro) + cor de vértice ----------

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
            int[] mapaCompartilhado = new int[qtdBase];
            for (int i = 0; i < qtdBase; i++) mapaCompartilhado[i] = -1;

            List<Vector3> listaVertices = new List<Vector3>(qtdBase + 1600);
            List<Vector3> listaNormais = new List<Vector3>(qtdBase + 1600);
            List<Color> listaCores = new List<Color>(qtdBase + 1600);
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

                // Peso de facetação: 0 na praia e no platô (malha lisa compartilhada),
                // crescendo suavemente no morro e nas faces rochosas mais íngremes (até 0,62).
                float facetaAltura = SuavizarCubica(Mathf.Clamp01((alturaMedia - 1.55f) / 1.15f));
                float facetaInclinacao = SuavizarCubica(Mathf.Clamp01((0.84f - nFace.y) / 0.16f))
                                       * SuavizarCubica(Mathf.Clamp01((alturaMedia - 0.85f) / 0.50f));
                float pesoFaceta = Mathf.Max(facetaAltura * 0.60f, facetaInclinacao * 0.66f);

                if (pesoFaceta > 0.05f)
                {
                    // Duplica os 3 vértices deste triângulo para dar planos low-poly sutis no morro.
                    triangulosFinais[i] = AdicionarVerticeFacetado(
                        listaVertices, listaNormais, listaCores,
                        pa, normaisSuaves[a], nFace, pesoFaceta, converterLinear);
                    triangulosFinais[i + 1] = AdicionarVerticeFacetado(
                        listaVertices, listaNormais, listaCores,
                        pb, normaisSuaves[b], nFace, pesoFaceta, converterLinear);
                    triangulosFinais[i + 2] = AdicionarVerticeFacetado(
                        listaVertices, listaNormais, listaCores,
                        pc, normaisSuaves[c], nFace, pesoFaceta, converterLinear);
                }
                else
                {
                    // Praia, degrau, platô e fundo raso: vértices compartilhados com normal suave.
                    triangulosFinais[i] = ObterOuCriarVerticeSuave(
                        a, mapaCompartilhado, listaVertices, listaNormais, listaCores,
                        pa, normaisSuaves[a], converterLinear);
                    triangulosFinais[i + 1] = ObterOuCriarVerticeSuave(
                        b, mapaCompartilhado, listaVertices, listaNormais, listaCores,
                        pb, normaisSuaves[b], converterLinear);
                    triangulosFinais[i + 2] = ObterOuCriarVerticeSuave(
                        c, mapaCompartilhado, listaVertices, listaNormais, listaCores,
                        pc, normaisSuaves[c], converterLinear);
                }
            }

            verticesFinais = listaVertices.ToArray();
            normaisFinais = listaNormais.ToArray();
            coresFinais = listaCores.ToArray();
        }

        private static int ObterOuCriarVerticeSuave(
            int indiceBase,
            int[] mapa,
            List<Vector3> vertices,
            List<Vector3> normais,
            List<Color> cores,
            Vector3 posicao,
            Vector3 normalSuave,
            bool converterLinear)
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
            List<Vector3> vertices,
            List<Vector3> normais,
            List<Color> cores,
            Vector3 posicao,
            Vector3 normalSuave,
            Vector3 normalFace,
            float pesoFaceta,
            bool converterLinear)
        {
            int novo = vertices.Count;
            Vector3 normalFinal = Vector3.Lerp(normalSuave, normalFace, pesoFaceta).normalized;
            vertices.Add(posicao);
            normais.Add(normalFinal);
            cores.Add(CalcularCorVertice(posicao, normalSuave, normalFinal, converterLinear));
            return novo;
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

            // 1. Areia: fundo submerso -> molhada (#C9A66B) -> seca clara (#F2D89B).
            float tFundaParaMolhada = SuavizarCubica(Mathf.Clamp01((y + 2.60f) / 2.15f));
            Color corAreia = Color.Lerp(CorAreiaFunda, CorAreiaMolhada, tFundaParaMolhada);

            float linhaSeca = 0.20f + (ruidoBorda - 0.5f) * 0.10f;
            float tMolhadaParaSeca = SuavizarCubica(Mathf.Clamp01((y - (linhaSeca - 0.14f)) / 0.28f));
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
