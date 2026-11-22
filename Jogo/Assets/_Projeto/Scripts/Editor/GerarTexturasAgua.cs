using System.IO;
using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Gera as duas texturas periódicas usadas pelo shader Jogo/Oceano (P2-01 e P2-02).
    /// Funciona tanto pelo menu do editor quanto em batchmode (sem diálogos).
    ///
    /// Arquivos gerados em Assets/_Projeto/Texturas:
    ///   - AguaNormais.png (256x256, Normal Map estilizado de marolas arredondadas, Android=ASTC 6x6)
    ///   - AguaEspuma.png  (256x256, linear: R = manchas de espuma cartoon com buracos,
    ///                      G = ruído fino para bordas e pontos cintilantes, Android=RG16)
    /// </summary>
    public static class GerarTexturasAgua
    {
        private const int Tamanho = 256;
        private const string PastaPai = "Assets/_Projeto";
        private const string NomePastaTexturas = "Texturas";
        private const string CaminhoPastaAsset = PastaPai + "/" + NomePastaTexturas;
        private const string CaminhoAssetNormais = CaminhoPastaAsset + "/AguaNormais.png";
        private const string CaminhoAssetEspuma = CaminhoPastaAsset + "/AguaEspuma.png";

        // Inclinação calibrada para marolas cartoon suaves (~15° a 25° no pico),
        // aproveitando bem a faixa de 8 bits sem saturar nem parecer água agitada demais.
        private const float ForcaRelevoNormal = 6.5f;

        [MenuItem("Jogo/Gerar texturas da água", priority = 41)]
        public static void Gerar()
        {
            if (!AssetDatabase.IsValidFolder(CaminhoPastaAsset))
            {
                AssetDatabase.CreateFolder(PastaPai, NomePastaTexturas);
            }

            string caminhoPastaDisco = Path.Combine(Application.dataPath, "_Projeto", NomePastaTexturas);
            Directory.CreateDirectory(caminhoPastaDisco);

            GerarNormais(Path.Combine(caminhoPastaDisco, "AguaNormais.png"));
            GerarEspuma(Path.Combine(caminhoPastaDisco, "AguaEspuma.png"));

            Debug.Log("[GerarTexturasAgua] Texturas geradas e configuradas em "
                + CaminhoAssetNormais + " (256x256, NormalMap, periódica, mipmaps, Android=ASTC_6x6) e "
                + CaminhoAssetEspuma + " (256x256, linear RG, periódica, mipmaps, Android=RG16).");
        }

        // ---------- 1. Mapa de normais estilizado de marolas ----------

        private static void GerarNormais(string caminhoArquivoDisco)
        {
            int totalPixels = Tamanho * Tamanho;
            float[] altura = new float[totalPixels];

            float minH = float.MaxValue;
            float maxH = float.MinValue;

            // Sementes fixas garantem resultado 100% determinístico em qualquer máquina.
            const uint SementeMarolaGrande = 131u;
            const uint SementeMarolaMedia  = 257u;
            const uint SementeOndaBase     = 409u;
            const uint SementeOndaMedia    = 617u;

            for (int y = 0; y < Tamanho; y++)
            {
                float v = (float)y / Tamanho;
                int linha = y * Tamanho;

                for (int x = 0; x < Tamanho; x++)
                {
                    float u = (float)x / Tamanho;

                    // Marolas cartoon: células arredondadas suaves (Worley) + ondulação fluida (Perlin).
                    float celulasGrandes = WorleySuaveInvertidoPeriodico(u, v, 5, SementeMarolaGrande);
                    float celulasMedias  = WorleySuaveInvertidoPeriodico(u, v, 10, SementeMarolaMedia);
                    float ondaBase       = PerlinPeriodico(u, v, 4, SementeOndaBase);
                    float ondaMedia      = PerlinPeriodico(u, v, 8, SementeOndaMedia);

                    float h = celulasGrandes * 0.42f
                            + celulasMedias  * 0.22f
                            + ondaBase       * 0.24f
                            + ondaMedia      * 0.12f;

                    altura[linha + x] = h;
                    if (h < minH) minH = h;
                    if (h > maxH) maxH = h;
                }
            }

            // Reescalona para [0, 1] antes de suavizar e derivar.
            float invAmp = maxH > minH ? 1f / (maxH - minH) : 1f;
            for (int i = 0; i < totalPixels; i++)
            {
                altura[i] = Mathf.Clamp01((altura[i] - minH) * invAmp);
            }

            // Uma passagem gaussiana 3x3 periódica deixa as marolas bem sedosas (cara de pintura, sem ruído arenoso).
            float[] alturaSuave = SuavizarCampoPeriodico(altura, Tamanho);

            Color[] pixels = new Color[totalPixels];
            for (int y = 0; y < Tamanho; y++)
            {
                int ym = Envolver(y - 1, Tamanho) * Tamanho;
                int y0 = y * Tamanho;
                int yp = Envolver(y + 1, Tamanho) * Tamanho;

                for (int x = 0; x < Tamanho; x++)
                {
                    int xm = Envolver(x - 1, Tamanho);
                    int x0 = x;
                    int xp = Envolver(x + 1, Tamanho);

                    // Operador de Sobel 3x3 periódico para derivadas suaves e isotrópicas.
                    float dhdx = (alturaSuave[ym + xp] + 2f * alturaSuave[y0 + xp] + alturaSuave[yp + xp]
                                - alturaSuave[ym + xm] - 2f * alturaSuave[y0 + xm] - alturaSuave[yp + xm]) * 0.125f;

                    float dhdy = (alturaSuave[yp + xm] + 2f * alturaSuave[yp + x0] + alturaSuave[yp + xp]
                                - alturaSuave[ym + xm] - 2f * alturaSuave[ym + x0] - alturaSuave[ym + xp]) * 0.125f;

                    Vector3 normal = new Vector3(-dhdx * ForcaRelevoNormal, -dhdy * ForcaRelevoNormal, 1f).normalized;
                    pixels[y0 + x] = new Color(normal.x * 0.5f + 0.5f, normal.y * 0.5f + 0.5f, normal.z * 0.5f + 0.5f, 1f);
                }
            }

            SalvarPng(caminhoArquivoDisco, pixels);

            TextureImporter importador = ImportarEObterImportador(CaminhoAssetNormais);
            if (importador == null) return;

            importador.textureType = TextureImporterType.NormalMap;
            importador.convertToNormalmap = false;
            importador.textureShape = TextureImporterShape.Texture2D;
            importador.sRGBTexture = false;
            importador.wrapMode = TextureWrapMode.Repeat;
            importador.mipmapEnabled = true;
            importador.filterMode = FilterMode.Bilinear;
            importador.anisoLevel = 0;
            importador.alphaSource = TextureImporterAlphaSource.None;
            importador.npotScale = TextureImporterNPOTScale.None;
            importador.maxTextureSize = Tamanho;
            importador.textureCompression = TextureImporterCompression.Compressed;

            // Escolha de formato no Android: ASTC 6x6.
            // Como o mapa de normais das marolas é estilizado e bem suave (sem micro-ruído de alta frequência),
            // o ASTC 6x6 preserva as curvas arredondadas sem gerar blocos visíveis, funciona nativamente tanto
            // em Vulkan quanto em OpenGL ES 3 com UnpackNormalScale do URP, e ocupa só ~45 KB com mipmaps.
            TextureImporterPlatformSettings android = importador.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = Tamanho;
            android.format = TextureImporterFormat.ASTC_6x6;
            android.textureCompression = TextureImporterCompression.Compressed;
            importador.SetPlatformTextureSettings(android);

            importador.SaveAndReimport();
        }

        // ---------- 2. Textura de ruído da espuma (R = manchas cartoon, G = ruído fino) ----------

        private static void GerarEspuma(string caminhoArquivoDisco)
        {
            int totalPixels = Tamanho * Tamanho;
            float[] canalR = new float[totalPixels];
            float[] canalG = new float[totalPixels];

            float minR = float.MaxValue;
            float maxR = float.MinValue;
            float minG = float.MaxValue;
            float maxG = float.MinValue;

            const uint SementeEspumaGrande = 701u;
            const uint SementeEspumaMedia  = 823u;
            const uint SementeEspumaOrg    = 941u;
            const uint SementeBuracos      = 1069u;
            const uint SementeRuidoFino    = 1213u;
            const uint SementeCintilacao   = 1361u;

            for (int y = 0; y < Tamanho; y++)
            {
                float v = (float)y / Tamanho;
                int linha = y * Tamanho;

                for (int x = 0; x < Tamanho; x++)
                {
                    float u = (float)x / Tamanho;

                    // R: manchas arredondadas cartoon com bordas suaves e alguns buracos de bolha.
                    float manchasGrandes = WorleySuaveInvertidoPeriodico(u, v, 5, SementeEspumaGrande);
                    float manchasMedias  = WorleySuaveInvertidoPeriodico(u, v, 9, SementeEspumaMedia);
                    float organico       = FbmPeriodico(u, v, 4, 2, 0.50f, SementeEspumaOrg);
                    float buracos        = WorleyBuracosPeriodico(u, v, 11, SementeBuracos);

                    float r = manchasGrandes * 0.50f
                            + manchasMedias  * 0.28f
                            + organico       * 0.22f
                            - buracos        * 0.42f;

                    // G: ruído fino periódico com picos arredondados (quebra bordas da espuma e
                    // produz pequenos pontos cintilantes redondos quando duas camadas se cruzam).
                    float fbmFino = FbmPeriodico(u, v, 12, 3, 0.48f, SementeRuidoFino);
                    float bolhas  = WorleySuaveInvertidoPeriodico(u, v, 14, SementeCintilacao);
                    float g       = fbmFino * 0.55f + bolhas * 0.45f;

                    int indice = linha + x;
                    canalR[indice] = r;
                    canalG[indice] = g;

                    if (r < minR) minR = r;
                    if (r > maxR) maxR = r;
                    if (g < minG) minG = g;
                    if (g > maxG) maxG = g;
                }
            }

            float invAmpR = maxR > minR ? 1f / (maxR - minR) : 1f;
            float invAmpG = maxG > minG ? 1f / (maxG - minG) : 1f;

            Color[] pixels = new Color[totalPixels];
            for (int i = 0; i < totalPixels; i++)
            {
                float r = Mathf.Clamp01((canalR[i] - minR) * invAmpR);
                float g = Mathf.Clamp01((canalG[i] - minG) * invAmpG);
                pixels[i] = new Color(r, g, 0f, 1f);
            }

            SalvarPng(caminhoArquivoDisco, pixels);

            TextureImporter importador = ImportarEObterImportador(CaminhoAssetEspuma);
            if (importador == null) return;

            importador.textureType = TextureImporterType.Default;
            importador.textureShape = TextureImporterShape.Texture2D;
            importador.sRGBTexture = false;
            importador.wrapMode = TextureWrapMode.Repeat;
            importador.mipmapEnabled = true;
            importador.filterMode = FilterMode.Bilinear;
            importador.anisoLevel = 0;
            importador.alphaSource = TextureImporterAlphaSource.None;
            importador.npotScale = TextureImporterNPOTScale.None;
            importador.maxTextureSize = Tamanho;
            importador.textureCompression = TextureImporterCompression.Uncompressed;

            // Escolha de formato no Android: RG16 (R8G8 linear sem compressão, 2 bytes/pixel).
            // R (manchas recortadas com smoothstep) e G (ruído fino / pontos cintilantes) são sinais
            // independentes: compressões em bloco como ASTC misturam os dois canais e criam bordas
            // quadriculadas na espuma cartoon. Em 256x256 com mipmaps, RG16 ocupa só ~175 KB na VRAM,
            // é garantido em Vulkan e OpenGL ES 3 e mantém o recorte perfeitamente liso.
            TextureImporterPlatformSettings android = importador.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = Tamanho;
            android.format = TextureImporterFormat.RG16;
            android.textureCompression = TextureImporterCompression.Uncompressed;
            importador.SetPlatformTextureSettings(android);

            importador.SaveAndReimport();
        }

        // ---------- Auxiliares de arquivo e importação ----------

        private static void SalvarPng(string caminhoArquivoDisco, Color[] pixels)
        {
            Texture2D textura = new Texture2D(Tamanho, Tamanho, TextureFormat.RGBA32, false, true);
            try
            {
                textura.SetPixels(pixels);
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
                Debug.LogError("[GerarTexturasAgua] Não consegui abrir o importador de " + caminhoAsset);
            }

            return importador;
        }

        private static float[] SuavizarCampoPeriodico(float[] origem, int tamanho)
        {
            float[] destino = new float[tamanho * tamanho];
            for (int y = 0; y < tamanho; y++)
            {
                int ym = Envolver(y - 1, tamanho) * tamanho;
                int y0 = y * tamanho;
                int yp = Envolver(y + 1, tamanho) * tamanho;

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

        // ---------- Funções de ruído periódico determinístico ----------

        private static int Envolver(int valor, int periodo)
        {
            int resto = valor % periodo;
            return resto < 0 ? resto + periodo : resto;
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
        /// Worley invertido periódico com perfil arredondado suave (derivada nula no centro e na borda),
        /// gerando almofadas de água e manchas de espuma gordinhas sem vincos duros.
        /// </summary>
        private static float WorleySuaveInvertidoPeriodico(float u, float v, int periodo, uint semente)
        {
            float px = u * periodo;
            float py = v * periodo;
            int cx = Mathf.FloorToInt(px);
            int cy = Mathf.FloorToInt(py);

            float menorDist2 = 10f;

            for (int dy = -1; dy <= 1; dy++)
            {
                int ny = Envolver(cy + dy, periodo);
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = Envolver(cx + dx, periodo);
                    float fx = (cx + dx) + 0.12f + Hash01(nx, ny, semente) * 0.76f;
                    float fy = (cy + dy) + 0.12f + Hash01(nx, ny, semente + 7919u) * 0.76f;

                    float ddx = fx - px;
                    float ddy = fy - py;
                    float dist2 = ddx * ddx + ddy * ddy;
                    if (dist2 < menorDist2) menorDist2 = dist2;
                }
            }

            float dist = Mathf.Sqrt(menorDist2);
            return Suavizar(Mathf.Clamp01(1f - dist * 0.92f));
        }

        /// <summary>
        /// Esculpe buracos arredondados esparsos (~55% das células) para dar à espuma cartoon
        /// aparência de bolhas vazadas quando ela se afina nas bordas.
        /// </summary>
        private static float WorleyBuracosPeriodico(float u, float v, int periodo, uint semente)
        {
            float px = u * periodo;
            float py = v * periodo;
            int cx = Mathf.FloorToInt(px);
            int cy = Mathf.FloorToInt(py);

            float maiorBuraco = 0f;

            for (int dy = -1; dy <= 1; dy++)
            {
                int ny = Envolver(cy + dy, periodo);
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = Envolver(cx + dx, periodo);
                    if (Hash01(nx, ny, semente + 313u) < 0.45f) continue;

                    float fx = (cx + dx) + 0.18f + Hash01(nx, ny, semente) * 0.64f;
                    float fy = (cy + dy) + 0.18f + Hash01(nx, ny, semente + 5381u) * 0.64f;
                    float raio = 0.24f + Hash01(nx, ny, semente + 9277u) * 0.18f;

                    float ddx = fx - px;
                    float ddy = fy - py;
                    float dist = Mathf.Sqrt(ddx * ddx + ddy * ddy);
                    if (dist >= raio) continue;

                    float buraco = Suavizar(1f - dist / raio);
                    if (buraco > maiorBuraco) maiorBuraco = buraco;
                }
            }

            return maiorBuraco;
        }

        /// <summary>
        /// Ruído de gradiente (Perlin) 2D periódico em [0, 1], sem emendas nas bordas.
        /// </summary>
        private static float PerlinPeriodico(float u, float v, int periodo, uint semente)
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

        private static float FbmPeriodico(float u, float v, int periodoBase, int oitavas, float persistencia, uint semente)
        {
            float soma = 0f;
            float amplitude = 1f;
            float pesoTotal = 0f;
            int periodo = periodoBase;

            for (int i = 0; i < oitavas; i++)
            {
                soma += PerlinPeriodico(u, v, periodo, semente + (uint)(i * 1009)) * amplitude;
                pesoTotal += amplitude;
                amplitude *= persistencia;
                periodo *= 2;
            }

            return pesoTotal > 0f ? soma / pesoTotal : 0f;
        }
    }
}
