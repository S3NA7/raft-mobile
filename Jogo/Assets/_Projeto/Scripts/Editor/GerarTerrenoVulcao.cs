using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Gera a malha esculpida do terreno da Ilha Vulcão (E12) e salva em
    /// <c>Assets/_Projeto/Modelos/Vulcao/TerrenoVulcao.asset</c>.
    ///
    /// Características:
    /// - Praia de areia vulcânica escura (raio médio = 36 m, estendendo-se até 58 m sob o mar);
    /// - Platô norte sob a Cratera monumental (centrada em (0, +17.5)), mantendo a base apoiada sem frestas;
    /// - Vale central e canais levemente rebaixados para os rios de lava (com reflexo quente pintado nos vértices);
    /// - Platô leste elevado e nivelado (y = 3,10 m) para a Praça dos Selos, a PortaSelos e a Câmara do Núcleo,
    ///   ligado ao vale por uma rampa suave após a PonteBasalto_2;
    /// - Cor de vértice em espaço Linear alinhada à paleta de modelar_vulcao.py (~4.800 triângulos).
    /// </summary>
    public static class GerarTerrenoVulcao
    {
        private const string PastaRaiz = "Assets/_Projeto";
        private const string PastaModelos = PastaRaiz + "/Modelos";
        private const string PastaVulcao = PastaModelos + "/Vulcao";
        public const string CaminhoAssetMalha = PastaVulcao + "/TerrenoVulcao.asset";

        /// <summary>Raio médio da linha d'água (m), usado no BiomaDefinicao.raioPraia.</summary>
        public const float RaioPraiaMedio = 36f;

        /// <summary>Centro da Cratera no plano XZ (espaço local da ilha).</summary>
        public static readonly Vector2 CentroCratera = new Vector2(0f, 17.5f);

        /// <summary>Altura nivelada do chão sob a base da Cratera (m).</summary>
        public const float AlturaBaseCratera = 1.35f;

        /// <summary>Altura nivelada do platô da Praça dos Selos e Câmara do Núcleo (m).</summary>
        public const float AlturaPracaSelos = 3.10f;

        private const float RaioBordaExterna = 58f;
        private const float MargemBaseInterpolacao = 10.5f;

        // Sementes determinísticas fixas.
        private const uint SementeCosta = 9109u;
        private const uint SementeRelevo = 9227u;
        private const uint SementeFundo = 9341u;
        private const uint SementeCor = 9463u;
        private const uint SementeJitter = 9587u;

        // Paleta vulcânica (sRGB -> Linear), coerente com modelar_vulcao.py.
        private static readonly Color CorFundoProfundo = CorHex(0x1E, 0x24, 0x2C);
        private static readonly Color CorFundoRaso = CorHex(0x2F, 0x35, 0x3E);
        private static readonly Color CorAreiaMolhada = CorHex(0x1B, 0x1E, 0x24);
        private static readonly Color CorAreiaVulcanica = CorHex(0x2C, 0x31, 0x3A);
        private static readonly Color CorAreiaVulcanicaLuz = CorHex(0x3E, 0x45, 0x52);

        private static readonly Color CorBasaltoEscuro = CorHex(0x1E, 0x22, 0x2B);
        private static readonly Color CorBasaltoMedio = CorHex(0x31, 0x38, 0x46);
        private static readonly Color CorBasaltoClaro = CorHex(0x49, 0x53, 0x64);

        private static readonly Color CorCinzaEscura = CorHex(0x64, 0x69, 0x71);
        private static readonly Color CorCinzaClara = CorHex(0x8E, 0x93, 0x9B);
        private static readonly Color CorPedraAntiga = CorHex(0x8D, 0x85, 0x76);
        private static readonly Color CorReflexoLava = CorHex(0x6E, 0x2D, 0x1E);

        // Segmentos centrais dos canais de lava (para esculpir leito e pintar reflexo quente).
        private static readonly Vector2[] CanalPrincipal =
        {
            new Vector2(-9.5f,   0.5f),
            new Vector2(-4.5f,  -6.8f),
            new Vector2( 0.0f, -10.0f),
            new Vector2( 5.5f, -13.2f),
            new Vector2( 9.5f, -20.5f),
        };

        private static readonly Vector2[] CanalLeste =
        {
            new Vector2(10.8f,   3.5f),
            new Vector2(12.8f,  -2.2f),
            new Vector2(14.0f,  -7.5f),
            new Vector2(12.2f, -14.8f),
            new Vector2( 9.5f, -20.5f),
        };

        private static readonly Vector2[] CanalOeste =
        {
            new Vector2(-15.5f,  8.5f),
            new Vector2(-19.2f,  1.2f),
            new Vector2(-20.4f, -6.5f),
        };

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

        // 29 anéis radiais adaptativos (~4.800 triângulos).
        private static readonly DefinicaoAnel[] Aneis =
        {
            new DefinicaoAnel(16, ModoRaioAnel.FracaoCosta, 0.060f, 0.35f),
            new DefinicaoAnel(16, ModoRaioAnel.FracaoCosta, 0.125f, 0.55f),
            new DefinicaoAnel(32, ModoRaioAnel.FracaoCosta, 0.195f, 0.70f),
            new DefinicaoAnel(32, ModoRaioAnel.FracaoCosta, 0.265f, 0.78f),
            new DefinicaoAnel(32, ModoRaioAnel.FracaoCosta, 0.335f, 0.82f),

            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.400f, 0.82f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.460f, 0.80f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.520f, 0.78f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.580f, 0.74f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.638f, 0.70f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.694f, 0.64f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.748f, 0.56f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.800f, 0.48f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.848f, 0.38f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.892f, 0.28f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.932f, 0.18f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.966f, 0.10f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 0.986f, 0.04f),
            new DefinicaoAnel(64, ModoRaioAnel.FracaoCosta, 1.000f, 0.00f), // linha d'água (y = 0)

            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 1.20f, 0.18f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 2.80f, 0.25f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 4.80f, 0.28f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 7.40f, 0.24f),
            new DefinicaoAnel(64, ModoRaioAnel.MargemExterna, 10.50f, 0.18f),

            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.24f, 0.16f),
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.50f, 0.12f),
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 0.76f, 0.08f),
            new DefinicaoAnel(32, ModoRaioAnel.InterpolacaoBorda, 1.00f, 0.00f),
        };

        /// <summary>Cria ou atualiza a malha do terreno da Ilha Vulcão preservando o GUID do asset.</summary>
        public static Mesh Gerar()
        {
            GarantirPasta(PastaRaiz, "Modelos");
            GarantirPasta(PastaModelos, "Vulcao");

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

            malha.name = "TerrenoVulcao";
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
            Debug.Log($"[GerarTerrenoVulcao] Malha {(existente ? "atualizada" : "gerada")} em {CaminhoAssetMalha}: " +
                      $"{indicesBase.Length / 3} triângulos, {posicoesBase.Length} vértices.");
            return malha;
        }

        /// <summary>Altura exata (m, espaço local da ilha) da superfície do terreno da Ilha Vulcão em (x, z).</summary>
        public static float Altura(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float dirX = r > 1e-5f ? x / r : 1f;
            float dirZ = r > 1e-5f ? z / r : 0f;

            float rCosta = RaioCosta(dirX, dirZ);
            float distCosta = r - rCosta;

            if (distCosta >= 0f)
            {
                float tFundo = Mathf.Clamp01(distCosta / 22f);
                float hAgua = -4.60f * (0.65f * tFundo + 0.35f * SuavizarQuintica(tFundo));
                float ondFundo = (Perlin2D(x * 0.08f + 5.2f, z * 0.08f + 9.4f, SementeFundo) - 0.5f) * 0.38f;
                return hAgua + ondFundo * SuavizarQuintica(Mathf.Clamp01(distCosta / 3.5f));
            }

            float dentro = -distCosta;

            // 1. Praia vulcânica escura subindo suavemente (0 até 1,05 m)
            float tPraia = Mathf.Clamp01(dentro / 6.2f);
            float hPraia = 1.05f * Mathf.Sin(tPraia * (Mathf.PI * 0.5f));

            // 2. Patamar de cinzas e basalto (+0,48 m)
            float tPatamar = SuavizarQuintica(Mathf.Clamp01((dentro - 4.8f) / 5.2f));
            float hBase = hPraia + 0.48f * tPatamar;

            // 3. Relevo vulcânico facetado suave
            float ond = (Perlin2D(x * 0.065f + 3.1f, z * 0.065f + 11.7f, SementeRelevo) - 0.5f) * 0.62f
                      + (Perlin2D(x * 0.145f + 17.5f, z * 0.145f + 2.8f, SementeRelevo + 37u) - 0.5f) * 0.22f;
            float h = hBase + ond * SuavizarQuintica(Mathf.Clamp01(dentro / 4.2f));

            float mascaraInterior = SuavizarQuintica(Mathf.Clamp01((dentro - 2.0f) / 4.2f));

            // 4. Lombinhos basálticos no promontório oeste (-21, -10) e flanco sudeste (+20, -17)
            float qOeste = Mathf.Sqrt(((x + 22.0f) / 10.5f) * ((x + 22.0f) / 10.5f) + ((z + 9.5f) / 9.0f) * ((z + 9.5f) / 9.0f));
            h += 1.85f * SuavizarCubica(Mathf.Clamp01(1f - qOeste)) * mascaraInterior;

            float qSulOeste = Mathf.Sqrt(((x + 15.0f) / 9.0f) * ((x + 15.0f) / 9.0f) + ((z + 20.5f) / 7.5f) * ((z + 20.5f) / 7.5f));
            h += 0.95f * SuavizarCubica(Mathf.Clamp01(1f - qSulOeste)) * mascaraInterior;

            // 5. Colina leste da Praça dos Selos e Câmara do Núcleo (x in [18, 30], z in [1.5, 16.5])
            float pesoPraca = PesoRetanguloSuave(x, z, 18.6f, 29.4f, 2.2f, 15.8f, 4.6f);
            h = Mathf.Lerp(h, AlturaPracaSelos, pesoPraca * mascaraInterior);

            // 6. Rampa suave da saída da PonteBasalto_2 (+16.5, -7.0) até a entrada da Praça dos Selos (+22.5, +1.8)
            float pesoRampaSelos = PesoCorredorSegmento(x, z, 16.2f, -6.8f, 22.8f, 2.0f, 2.4f, 3.0f, out float tRampaSelos);
            if (pesoRampaSelos > 0.001f)
            {
                float hRampa = Mathf.Lerp(1.52f, AlturaPracaSelos, SuavizarCubica(tRampaSelos));
                h = Mathf.Lerp(h, hRampa, pesoRampaSelos * 0.90f * mascaraInterior);
            }

            // 7. Clareira central / chegada da praia sul e área de câmera 20_ilha_de_dentro.png
            float pesoVale = PesoRetanguloSuave(x, z, -12.0f, 12.0f, -18.5f, -2.0f, 4.0f) * mascaraInterior;
            h = Mathf.Lerp(h, 1.48f, pesoVale * 0.68f);

            // 8. Platô nivelado sob toda a base da Cratera (centro (0, 17.5), raio ~20 m)
            float dxC = x - CentroCratera.x;
            float dzC = z - CentroCratera.y;
            float distCratera = Mathf.Sqrt(dxC * dxC + dzC * dzC);
            float pesoCratera = 1f - SuavizarCubica(Mathf.Clamp01((distCratera - 17.5f) / 5.0f));
            h = Mathf.Lerp(h, AlturaBaseCratera, pesoCratera * mascaraInterior);

            // 9. Rebaixo dos canais de lava (-0,42 m) para as faixas RioLava encaixarem no leito sem flutuar
            float pesoLava = PesoCanalLava(x, z);
            if (pesoLava > 0.001f)
                h -= 0.42f * pesoLava * mascaraInterior;

            return h;
        }

        /// <summary>Contorno da linha d'água (y = 0): ilha vulcânica ampla com península norte da cratera.</summary>
        public static float RaioCosta(float dirX, float dirZ)
        {
            float raio = 34.2f;

            // Península norte abraçando a base da Cratera (até ~43 m em +Z)
            raio += 8.6f * PesoDirecao(dirX, dirZ, 0.00f, 1.00f, 0.25f);
            // Cabo leste-nordeste abrigando a Praça dos Selos e a Câmara do Núcleo
            raio += 4.8f * PesoDirecao(dirX, dirZ, 0.88f, 0.47f, 0.34f);
            // Promontório oeste de basalto e canal de lava oeste
            raio += 3.2f * PesoDirecao(dirX, dirZ, -0.92f, 0.39f, 0.36f);
            // Enseada suave de desembarque ao Sul (-Z)
            raio -= 2.8f * PesoDirecao(dirX, dirZ, 0.05f, -0.998f, 0.45f);

            float irreg = (Perlin2D(dirX * 1.65f + 4.3f, dirZ * 1.65f + 8.7f, SementeCosta) - 0.5f) * 2.20f;
            return Mathf.Max(26.0f, raio + irreg);
        }

        private static float PesoCanalLava(float x, float z)
        {
            float p1 = PesoPolilinha(x, z, CanalPrincipal, 1.55f, 1.85f);
            float p2 = PesoPolilinha(x, z, CanalLeste, 1.45f, 1.75f);
            float p3 = PesoPolilinha(x, z, CanalOeste, 1.35f, 1.65f);
            return Mathf.Max(p1, Mathf.Max(p2, p3));
        }

        private static float PesoPolilinha(float x, float z, Vector2[] pontos, float meiaLargura, float margem)
        {
            float melhor = 0f;
            for (int i = 0; i < pontos.Length - 1; i++)
            {
                float d = DistanciaSegmento(x, z, pontos[i].x, pontos[i].y, pontos[i + 1].x, pontos[i + 1].y);
                float p = 1f - SuavizarCubica(Mathf.Clamp01((d - meiaLargura) / Mathf.Max(0.05f, margem)));
                if (p > melhor) melhor = p;
            }
            return melhor;
        }

        private static float DistanciaSegmento(float x, float z, float ax, float az, float bx, float bz)
        {
            float vx = bx - ax, vz = bz - az;
            float len2 = vx * vx + vz * vz;
            float t = len2 > 1e-5f ? Mathf.Clamp01(((x - ax) * vx + (z - az) * vz) / len2) : 0f;
            float dx = x - (ax + vx * t);
            float dz = z - (az + vz * t);
            return Mathf.Sqrt(dx * dx + dz * dz);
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

        private static float PesoCorredorSegmento(float x, float z, float ax, float az, float bx, float bz,
            float meiaLargura, float margem, out float t)
        {
            float vx = bx - ax, vz = bz - az;
            float len2 = vx * vx + vz * vz;
            float proj = ((x - ax) * vx + (z - az) * vz) / len2;
            t = Mathf.Clamp01(proj);
            if (proj < -0.15f || proj > 1.15f) return 0f;
            float px = ax + vx * t;
            float pz = az + vz * t;
            float dist = Mathf.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
            return 1f - SuavizarCubica(Mathf.Clamp01((dist - meiaLargura) / Mathf.Max(0.05f, margem)));
        }

        // ---------- Construção da malha ----------

        private static void ConstruirGeometriaBase(out Vector3[] posicoes, out int[] indices)
        {
            var listaPosicoes = new List<Vector3>(2500);
            var listaIndices = new List<int>(15000);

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
                        float amp = Mathf.Min(0.28f, passoAng * raio * 0.14f) * def.FatorJitter;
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
            float ruidoA = Perlin2D(pos.x * 0.09f + 2.9f, pos.z * 0.09f + 6.3f, SementeCor);
            float ruidoB = Perlin2D(pos.x * 0.22f + 14.1f, pos.z * 0.22f + 4.7f, SementeCor + 79u);

            Color cor;
            if (pos.y < 0f)
            {
                float tProf = SuavizarCubica(Mathf.Clamp01(-pos.y / 4.2f));
                cor = Color.Lerp(CorFundoRaso, CorFundoProfundo, tProf);
                cor = Color.Lerp(cor, CorAreiaMolhada, (1f - Mathf.Clamp01(-pos.y / 0.85f)) * 0.70f);
            }
            else
            {
                // Praia de areia vulcânica escura -> basalto nas encostas + manchas de cinzas claras
                float tSeca = SuavizarCubica(Mathf.Clamp01(pos.y / 0.72f));
                Color areia = Color.Lerp(CorAreiaVulcanica, CorAreiaVulcanicaLuz, ruidoA * 0.65f);
                cor = Color.Lerp(CorAreiaMolhada, areia, tSeca);

                // Basalto vulcânico no interior
                float tBasalto = SuavizarCubica(Mathf.Clamp01((pos.y - 0.95f) / 0.90f));
                Color basalto = Color.Lerp(CorBasaltoEscuro, CorBasaltoClaro, ruidoA * 0.55f + ruidoB * 0.35f);
                cor = Color.Lerp(cor, basalto, tBasalto * 0.86f);

                // Manchas de cinzas vulcânicas claras (quebram o escuro e ajudam a ler o relevo!)
                float tCinza = Mathf.Clamp01((ruidoA - 0.48f) / 0.42f) * SuavizarCubica(Mathf.Clamp01((pos.y - 0.70f) / 0.90f));
                if (tCinza > 0.01f)
                {
                    Color cinza = Color.Lerp(CorCinzaEscura, CorCinzaClara, ruidoB * 0.75f);
                    cor = Color.Lerp(cor, cinza, tCinza * 0.62f);
                }

                // Encostas mais íngremes revelam basalto mais escuro e cortante
                float declive = 1f - Mathf.Clamp01(normal.y);
                if (pos.y > 0.8f && declive > 0.08f)
                {
                    float pesoRocha = SuavizarCubica(Mathf.Clamp01((declive - 0.08f) / 0.24f));
                    cor = Color.Lerp(cor, CorBasaltoMedio, pesoRocha * 0.75f);
                }

                // Trilha de cinzas na rampa até a Praça dos Selos
                float pesoRampa = PesoCorredorSegmento(pos.x, pos.z, 16.2f, -6.8f, 22.8f, 2.0f, 2.0f, 2.4f, out _);
                if (pesoRampa > 0.01f)
                    cor = Color.Lerp(cor, CorCinzaClara, pesoRampa * 0.52f);

                // Praça dos Selos e Câmara do Núcleo: lajes antigas empoeiradas de cinza
                float pesoPraca = PesoRetanguloSuave(pos.x, pos.z, 19.2f, 29.0f, 2.4f, 15.6f, 2.6f);
                if (pesoPraca > 0.01f)
                {
                    Color pisoAntigo = Color.Lerp(CorCinzaEscura, CorPedraAntiga, 0.52f + ruidoB * 0.35f);
                    cor = Color.Lerp(cor, pisoAntigo, pesoPraca * 0.78f);
                }

                // Reflexo quente avermelhado nos canais dos rios de lava
                float pesoLava = PesoCanalLava(pos.x, pos.z);
                if (pesoLava > 0.01f)
                    cor = Color.Lerp(cor, CorReflexoLava, pesoLava * 0.82f);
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
