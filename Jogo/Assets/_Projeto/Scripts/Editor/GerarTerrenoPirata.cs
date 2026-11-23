using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Gera a malha esculpida do terreno da Ilha Pirata (E10) e salva em
    /// <c>Assets/_Projeto/Modelos/IlhaPirata/TerrenoPirata.asset</c>.
    ///
    /// Características:
    /// - Ilha em forma de meia-lua (raio médio da praia = 25 m, estendendo-se até 46 m sob o mar);
    /// - Praia clara luminosa no arco central/oeste/leste (onde encalhou o navio naufragado tombado);
    /// - Colina do forte costeiro a Norte-Nordeste com pátio nivelado em y = 4,45 m e rampa suave caminhável;
    /// - BAÍA RASA abrigada a Sul-Sudoeste (2 a 8 m de fundo, descendo suavemente até ~-7,2 m),
    ///   totalmente dentro da faixa de cáusticas do shader Jogo/Toon (0 a -8 m) e do mergulho do jogador;
    /// - Cor de vértice em espaço Linear alinhada à paleta de modelar_ilha_pirata.py (~4.500 triângulos).
    /// </summary>
    public static class GerarTerrenoPirata
    {
        private const string PastaRaiz = "Assets/_Projeto";
        private const string PastaModelos = PastaRaiz + "/Modelos";
        private const string PastaPirata = PastaModelos + "/IlhaPirata";
        public const string CaminhoAssetMalha = PastaPirata + "/TerrenoPirata.asset";

        /// <summary>Raio médio da linha d'água (m), usado no BiomaDefinicao.raioPraia.</summary>
        public const float RaioPraiaMedio = 25f;

        /// <summary>Altura nivelada do pátio das ruínas do forte costeiro (m).</summary>
        public const float AlturaPatioForte = 4.45f;

        private const float RaioBordaExterna = 46f;
        private const float MargemBaseInterpolacao = 12.0f;

        // Sementes fixas: geração 100% determinística.
        private const uint SementeCosta = 8117u;
        private const uint SementeRelevo = 8221u;
        private const uint SementeFundo = 8329u;
        private const uint SementeCor = 8443u;
        private const uint SementeJitter = 8563u;

        // Paleta alinhada a modelar_ilha_pirata.py (areia clara quente, pedra creme e musgo/grama costeira).
        private static readonly Color CorFundoProfundo = CorHex(0x46, 0x6A, 0x6B);
        private static readonly Color CorFundoBaia = CorHex(0x6D, 0x94, 0x8A);
        private static readonly Color CorAreiaSubmersa = CorHex(0xB8, 0xAB, 0x86);
        private static readonly Color CorAreiaMolhada = CorHex(0xB8, 0x9C, 0x6E);
        private static readonly Color CorAreiaClara = CorHex(0xD6, 0xBC, 0x8C);
        private static readonly Color CorAreiaLuz = CorHex(0xE2, 0xCB, 0x9C);

        private static readonly Color CorGramaCosteira = CorHex(0x74, 0x86, 0x46);
        private static readonly Color CorGramaEscura = CorHex(0x58, 0x69, 0x35);
        private static readonly Color CorTrilhaAreia = CorHex(0xB8, 0x9A, 0x6C);
        private static readonly Color CorPedraForte = CorHex(0xB9, 0xAE, 0x97);
        private static readonly Color CorPedraEscura = CorHex(0x8E, 0x84, 0x70);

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
            // Miolo central (16 -> 32 setores)
            new DefinicaoAnel(16, ModoRaioAnel.FracaoCosta, 0.065f, 0.35f),
            new DefinicaoAnel(16, ModoRaioAnel.FracaoCosta, 0.135f, 0.55f),
            new DefinicaoAnel(32, ModoRaioAnel.FracaoCosta, 0.210f, 0.72f),
            new DefinicaoAnel(32, ModoRaioAnel.FracaoCosta, 0.290f, 0.80f),
            new DefinicaoAnel(32, ModoRaioAnel.FracaoCosta, 0.365f, 0.85f),

            // Praia, naufrágio, rampa e colina do forte (64 setores)
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.435f, 0.85f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.505f, 0.82f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.575f, 0.78f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.640f, 0.72f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.705f, 0.65f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.765f, 0.58f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.820f, 0.48f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.870f, 0.38f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.915f, 0.26f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.955f, 0.14f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.982f, 0.06f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 1.000f, 0.00f), // linha d'água (y = 0)

            // Baía rasa detalhada (64 setores)
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 1.10f, 0.18f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 2.45f, 0.26f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 4.10f, 0.32f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 6.00f, 0.34f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 8.20f, 0.30f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 10.20f, 0.24f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 12.00f, 0.20f),

            // Borda externa da baía e declive marinho até 46 m (32 setores)
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.25f, 0.18f),
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.52f, 0.14f),
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.78f, 0.08f),
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 1.00f, 0.00f),
        };

        /// <summary>Cria ou atualiza a malha do terreno da Ilha Pirata preservando o mesmo GUID.</summary>
        public static Mesh Gerar()
        {
            GarantirPasta(PastaRaiz, "Modelos");
            GarantirPasta(PastaModelos, "IlhaPirata");

            ConstruirGeometriaBase(out Vector3[] posicoesBase, out int[] indicesBase);
            Vector3[] normaisSuaves = CalcularNormaisSuaves(posicoesBase, indicesBase);

            bool converterLinear = PlayerSettings.colorSpace == ColorSpace.Linear;
            var cores = new Color[posicoesBase.Length];
            for (int i = 0; i < posicoesBase.Length; i++)
                cores[i] = CalcularCorVertice(posicoesBase[i], normaisSuaves[i], converterLinear);

            Mesh malha = AssetDatabase.LoadAssetAtPath<Mesh>(CaminhoAssetMalha);
            bool existente = malha != null;
            if (existente) malha.Clear(false);
            else malha = new Mesh();

            malha.name = "TerrenoPirata";
            malha.indexFormat = posicoesBase.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            malha.vertices = posicoesBase;
            malha.normals = normaisSuaves;
            malha.colors = cores;
            malha.triangles = indicesBase;
            malha.RecalculateBounds();
            malha.Optimize();

            if (existente) EditorUtility.SetDirty(malha);
            else AssetDatabase.CreateAsset(malha, CaminhoAssetMalha);

            AssetDatabase.SaveAssets();
            Debug.Log($"[GerarTerrenoPirata] Malha {(existente ? "atualizada" : "gerada")} em {CaminhoAssetMalha}: " +
                      $"{indicesBase.Length / 3} triângulos, {posicoesBase.Length} vértices.");
            return malha;
        }

        /// <summary>Altura exata (m, espaço local da ilha) da superfície do terreno da Ilha Pirata em (x, z).</summary>
        public static float Altura(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float dirX = r > 1e-5f ? x / r : 1f;
            float dirZ = r > 1e-5f ? z / r : 0f;

            float rCosta = RaioCosta(dirX, dirZ);
            float distCosta = r - rCosta;

            if (distCosta >= 0f)
            {
                // Fundo marinho normal ao redor da ilha (~-4.2 m na borda externa)
                float tFundo = Mathf.Clamp01(distCosta / 22f);
                float hAgua = -4.20f * (0.68f * tFundo + 0.32f * SuavizarQuintica(tFundo));

                // Bacia da BAÍA RASA (2 a 8 m de profundidade) centrada em (-4.5, -17.0):
                // desce suavemente até ~-6.8 m no coração dos destroços e do baú submerso!
                float bx = (x + 4.5f) / 14.5f;
                float bz = (z + 17.0f) / 12.5f;
                float distBaia = Mathf.Sqrt(bx * bx + bz * bz);
                float pesoBaia = 1f - SuavizarCubica(Mathf.Clamp01((distBaia - 0.30f) / 0.78f));
                float bordaPraia = SuavizarQuintica(Mathf.Clamp01(distCosta / 3.2f));
                float fundoBaia = Mathf.Lerp(-2.40f, -6.75f, pesoBaia);
                hAgua = Mathf.Lerp(hAgua, Mathf.Min(hAgua, fundoBaia), pesoBaia * bordaPraia);

                // Pequenos bancos de areia e ondulações naturais do leito
                float ondFundo = (Perlin2D(x * 0.09f + 4.7f, z * 0.09f + 8.3f, SementeFundo) - 0.5f) * 0.42f;
                return hAgua + ondFundo * bordaPraia;
            }

            float dentro = -distCosta;

            // 1. Praia clara larga e suave (0 até ~0,95 m)
            float tPraia = Mathf.Clamp01(dentro / 5.6f);
            float hPraia = 0.95f * Mathf.Sin(tPraia * (Mathf.PI * 0.5f));

            // 2. Patamar de dunas suaves atrás da praia (+0,55 m)
            float tDuna = SuavizarQuintica(Mathf.Clamp01((dentro - 4.0f) / 4.5f));
            float hBase = hPraia + 0.55f * tDuna;

            // 3. Ondulação orgânica leve da praia/restingas
            float ond = (Perlin2D(x * 0.075f + 2.4f, z * 0.075f + 10.6f, SementeRelevo) - 0.5f) * 0.44f
                      + (Perlin2D(x * 0.16f + 18.2f, z * 0.16f + 4.1f, SementeRelevo + 41u) - 0.5f) * 0.14f;
            float h = hBase + ond * SuavizarQuintica(Mathf.Clamp01(dentro / 3.5f));

            // 4. Colina do Forte Costeiro a Norte-Nordeste (centro em (5.0, +15.2))
            float fx = (x - 5.0f) / 14.8f;
            float fz = (z - 15.2f) / 11.4f;
            float qForte = Mathf.Sqrt(fx * fx + fz * fz);
            float mascaraColina = SuavizarQuintica(Mathf.Clamp01((dentro - 1.6f) / 3.6f));
            float hColina = (AlturaPatioForte - 1.45f) * SuavizarCubica(Mathf.Clamp01(1f - qForte));
            h += hColina * mascaraColina;

            // 5. Lombinho rochoso/arenoso a Oeste-Noroeste (-14.5, +12.5) emoldurando o naufrágio
            float ox = (x + 14.5f) / 8.5f;
            float oz = (z - 12.5f) / 7.8f;
            float qOeste = Mathf.Sqrt(ox * ox + oz * oz);
            h += 1.65f * SuavizarCubica(Mathf.Clamp01(1f - qOeste)) * mascaraColina;

            // 6. Rampa caminhável suave da praia (2.5, +3.0) até a entrada do forte (3.5, +10.2)
            float pesoRampa = PesoCorredorRampa(x, z, out float tRampa);
            if (pesoRampa > 0.001f)
            {
                float hRampa = Mathf.Lerp(1.38f, AlturaPatioForte, SuavizarCubica(tRampa));
                h = Mathf.Lerp(h, hRampa, pesoRampa * 0.86f);
            }

            // 7. Pátio nivelado das Ruínas do Forte (x in [-3.2, +13.2], z in [+10.2, +20.2]) em y = 4,45 m
            float pesoPatio = PesoRetanguloSuave(x, z, -2.8f, 12.8f, 10.5f, 19.6f, 2.8f);
            h = Mathf.Lerp(h, AlturaPatioForte, pesoPatio * mascaraColina);

            // 8. Clareira da praia central (MesaMapa em (1.4, +0.8)) suavemente nivelada em ~1,35 m
            float dMesa = Mathf.Sqrt((x - 1.4f) * (x - 1.4f) + (z - 0.8f) * (z - 0.8f));
            float pesoMesa = 1f - SuavizarCubica(Mathf.Clamp01((dMesa - 2.6f) / 3.2f));
            h = Mathf.Lerp(h, 1.35f, pesoMesa * 0.72f);

            // 9. Faixa da praia oeste sob o navio naufragado suavemente nivelada (~1,10 m) para entrar no casco sem degrau
            float pesoNaufragio = PesoRetanguloSuave(x, z, -12.5f, -3.5f, -4.5f, 8.0f, 3.2f) * SuavizarCubica(Mathf.Clamp01(dentro / 3.0f));
            h = Mathf.Lerp(h, 1.12f, pesoNaufragio * 0.65f);

            return h;
        }

        /// <summary>
        /// Contorno da linha d'água (y = 0): meia-lua abraçando a BAÍA RASA ao Sul-Sudoeste
        /// e estendendo-se para a colina do forte ao Norte-Nordeste.
        /// </summary>
        public static float RaioCosta(float dirX, float dirZ)
        {
            float raio = 24.4f;

            // Península da colina do forte (Norte-Nordeste)
            raio += 6.2f * PesoDirecao(dirX, dirZ, 0.26f, 0.966f, 0.22f);
            // Braço arenoso Oeste (abraça a baía pelo lado do naufrágio)
            raio += 3.2f * PesoDirecao(dirX, dirZ, -0.94f, -0.34f, 0.42f);
            // Cabo Leste das palmeiras (abraça a baía pelo lado leste)
            raio += 2.6f * PesoDirecao(dirX, dirZ, 0.88f, -0.47f, 0.42f);
            // Flanco Noroeste
            raio += 2.0f * PesoDirecao(dirX, dirZ, -0.78f, 0.62f, 0.38f);

            // Grande enseada da BAÍA RASA ao Sul-Sudoeste (recua a praia até ~9,5 m no miolo sul!)
            raio -= 15.2f * PesoDirecao(dirX, dirZ, -0.22f, -0.975f, 0.48f);

            float irreg = (Perlin2D(dirX * 1.45f + 5.1f, dirZ * 1.45f + 9.3f, SementeCosta) - 0.5f) * 1.50f;
            return Mathf.Max(8.2f, raio + irreg);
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

        private static float PesoCorredorRampa(float x, float z, out float t)
        {
            // Eixo da trilha/rampa de (2.4, 3.0) até (3.6, 10.6)
            const float ax = 2.4f, az = 3.0f;
            const float bx = 3.6f, bz = 10.6f;
            float vx = bx - ax, vz = bz - az;
            float len2 = vx * vx + vz * vz;
            float proj = ((x - ax) * vx + (z - az) * vz) / len2;
            t = Mathf.Clamp01(proj);
            float px = ax + vx * t;
            float pz = az + vz * t;
            float dist = Mathf.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
            if (proj < -0.18f || proj > 1.15f) return 0f;
            return 1f - SuavizarCubica(Mathf.Clamp01((dist - 1.9f) / 2.6f));
        }

        // ---------- Construção da malha ----------

        private static void ConstruirGeometriaBase(out Vector3[] posicoes, out int[] indices)
        {
            var listaPosicoes = new List<Vector3>(2300);
            var listaIndices = new List<int>(13500);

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

        private static void AdicionarTrianguloCima(List<int> indices, Vector3[] posicoes, int a, int b, int c)
        {
            Vector3 normal = Vector3.Cross(posicoes[b] - posicoes[a], posicoes[c] - posicoes[a]);
            if (normal.y < 0f) { indices.Add(a); indices.Add(c); indices.Add(b); }
            else { indices.Add(a); indices.Add(b); indices.Add(c); }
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

        private static Color CalcularCorVertice(Vector3 pos, Vector3 normal, bool converterLinear)
        {
            float ruidoA = Perlin2D(pos.x * 0.11f + 3.7f, pos.z * 0.11f + 7.9f, SementeCor);
            float ruidoB = Perlin2D(pos.x * 0.25f + 16.4f, pos.z * 0.25f + 5.1f, SementeCor + 83u);

            Color cor;
            if (pos.y < 0f)
            {
                // Fundo da baía rasa (turquesa escuro no fundo -> areia clara submersa perto da praia)
                float tProf = SuavizarCubica(Mathf.Clamp01((-pos.y - 0.5f) / 6.0f));
                Color areiaFundo = Color.Lerp(CorAreiaSubmersa, CorFundoBaia, SuavizarCubica(Mathf.Clamp01(-pos.y / 3.4f)));
                cor = Color.Lerp(areiaFundo, CorFundoProfundo, tProf * 0.72f);
                cor = Color.Lerp(cor, CorAreiaMolhada, (1f - Mathf.Clamp01(-pos.y / 0.9f)) * 0.65f);
            }
            else
            {
                // Praia clara luminosa -> grama costeira na colina -> laje de pedra no forte
                float tSeca = SuavizarCubica(Mathf.Clamp01(pos.y / 0.65f));
                Color praia = Color.Lerp(CorAreiaClara, CorAreiaLuz, ruidoA * 0.75f);
                cor = Color.Lerp(CorAreiaMolhada, praia, tSeca);

                // Grama costeira tropical acima de ~1,75 m (fora da praia clara)
                float tGrama = SuavizarCubica(Mathf.Clamp01((pos.y - 1.65f) / 1.10f));
                if (tGrama > 0.001f)
                {
                    Color grama = Color.Lerp(CorGramaEscura, CorGramaCosteira, ruidoA * 0.7f + ruidoB * 0.3f);
                    cor = Color.Lerp(cor, grama, tGrama * 0.92f);
                }

                // Encostas íngremes mostram afloramento de pedra costeira creme
                float declive = 1f - Mathf.Clamp01(normal.y);
                if (pos.y > 1.3f && declive > 0.10f)
                {
                    float pesoRocha = SuavizarCubica(Mathf.Clamp01((declive - 0.10f) / 0.22f));
                    Color pedra = Color.Lerp(CorPedraEscura, CorPedraForte, ruidoB);
                    cor = Color.Lerp(cor, pedra, pesoRocha * 0.85f);
                }

                // Trilha de areia/terra batida na rampa para o forte
                float pesoRampa = PesoCorredorRampa(pos.x, pos.z, out _);
                if (pesoRampa > 0.01f)
                    cor = Color.Lerp(cor, CorTrilhaAreia, pesoRampa * 0.72f);

                // Pátio das ruínas do forte (chão de pedra desgastada com manchas de musgo/areia)
                float pesoPatio = PesoRetanguloSuave(pos.x, pos.z, -2.5f, 12.5f, 10.6f, 19.4f, 2.2f);
                if (pesoPatio > 0.01f)
                {
                    Color chaoForte = Color.Lerp(CorPedraForte, CorPedraEscura, ruidoB * 0.55f);
                    if (ruidoA > 0.62f)
                        chaoForte = Color.Lerp(chaoForte, CorGramaCosteira, (ruidoA - 0.62f) / 0.38f * 0.52f);
                    cor = Color.Lerp(cor, chaoForte, pesoPatio * 0.88f);
                }
            }

            Color finalCor = converterLinear ? cor.linear : cor;
            finalCor.a = 1f;
            return finalCor;
        }

        private static void GarantirPasta(string pai, string nome)
        {
            string caminho = pai + "/" + nome;
            if (!AssetDatabase.IsValidFolder(caminho))
                AssetDatabase.CreateFolder(pai, nome);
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
