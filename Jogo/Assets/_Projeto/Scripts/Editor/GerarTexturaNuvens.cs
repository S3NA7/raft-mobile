using System.IO;
using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Gera a textura periódica de ruído usada pelo shader Jogo/Ceu para desenhar
    /// nuvens cartoon fofas em duas camadas. Funciona tanto pelo menu quanto em batchmode.
    ///
    /// Canais gerados (linear, sRGB desligado):
    ///   R = forma das nuvens (Worley invertido em 2 oitavas + fBM periódico)
    ///   G = detalhe fino (fBM periódico de frequência mais alta)
    ///   B = 0
    ///   A = 1
    /// </summary>
    public static class GerarTexturaNuvens
    {
        private const int Tamanho = 256;
        private const string PastaPai = "Assets/_Projeto";
        private const string NomePastaTexturas = "Texturas";
        private const string CaminhoPastaAsset = PastaPai + "/" + NomePastaTexturas;
        private const string CaminhoAsset = CaminhoPastaAsset + "/Nuvens.png";

        [MenuItem("Jogo/Gerar textura das nuvens", priority = 40)]
        public static void Gerar()
        {
            // Garante a pasta dentro de Assets/_Projeto (cria via AssetDatabase e no disco).
            if (!AssetDatabase.IsValidFolder(CaminhoPastaAsset))
            {
                AssetDatabase.CreateFolder(PastaPai, NomePastaTexturas);
            }

            string caminhoPastaDisco = Path.Combine(Application.dataPath, "_Projeto", NomePastaTexturas);
            Directory.CreateDirectory(caminhoPastaDisco);
            string caminhoArquivoDisco = Path.Combine(caminhoPastaDisco, "Nuvens.png");

            int totalPixels = Tamanho * Tamanho;
            float[] canalR = new float[totalPixels];
            float[] canalG = new float[totalPixels];

            float minR = float.MaxValue;
            float maxR = float.MinValue;
            float minG = float.MaxValue;
            float maxG = float.MinValue;

            // Sementes fixas garantem resultado 100% determinístico em qualquer máquina.
            const uint SementeWorley1 = 101u;
            const uint SementeWorley2 = 211u;
            const uint SementeFbmForma = 307u;
            const uint SementeFbmDetalhe = 503u;

            for (int y = 0; y < Tamanho; y++)
            {
                float v = (float)y / Tamanho;
                int linha = y * Tamanho;

                for (int x = 0; x < Tamanho; x++)
                {
                    float u = (float)x / Tamanho;

                    // R: forma fofa tipo cumulus (2 oitavas de Worley invertido + fBM de gradiente).
                    float worleyGrande = WorleyInvertidoPeriodico(u, v, 4, SementeWorley1);
                    float worleyMedio  = WorleyInvertidoPeriodico(u, v, 8, SementeWorley2);
                    float worley       = worleyGrande * 0.70f + worleyMedio * 0.30f;

                    float fbmForma = FbmPeriodico(u, v, 3, 4, 0.50f, SementeFbmForma);
                    float r = worley * 0.62f + fbmForma * 0.38f;

                    // G: detalhe fino periódico de frequência mais alta para recortar bordas macias.
                    float g = FbmPeriodico(u, v, 8, 4, 0.52f, SementeFbmDetalhe);

                    int indice = linha + x;
                    canalR[indice] = r;
                    canalG[indice] = g;

                    if (r < minR) minR = r;
                    if (r > maxR) maxR = r;
                    if (g < minG) minG = g;
                    if (g > maxG) maxG = g;
                }
            }

            // Reescalona cada canal para aproveitar toda a faixa [0, 1] com bom contraste.
            float invAmplitudeR = maxR > minR ? 1f / (maxR - minR) : 1f;
            float invAmplitudeG = maxG > minG ? 1f / (maxG - minG) : 1f;

            Color[] pixels = new Color[totalPixels];
            for (int i = 0; i < totalPixels; i++)
            {
                float r = Mathf.Clamp01((canalR[i] - minR) * invAmplitudeR);
                float g = Mathf.Clamp01((canalG[i] - minG) * invAmplitudeG);
                pixels[i] = new Color(r, g, 0f, 1f);
            }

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

            AssetDatabase.ImportAsset(CaminhoAsset, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);

            TextureImporter importador = AssetImporter.GetAtPath(CaminhoAsset) as TextureImporter;
            if (importador == null)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                importador = AssetImporter.GetAtPath(CaminhoAsset) as TextureImporter;
            }

            if (importador == null)
            {
                Debug.LogError("[GerarTexturaNuvens] Não consegui abrir o importador de " + CaminhoAsset);
                return;
            }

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
            // Como R guarda forma de baixa frequência e G guarda detalhe de alta frequência,
            // compressões em bloco (como ASTC 6x6) misturam os canais independentes e geram
            // artefatos quadrados visíveis quando a textura é ampliada sobre o céu inteiro.
            // Em 256x256 com mipmaps, RG16 ocupa apenas ~175 KB na VRAM, é obrigatório tanto
            // em Vulkan quanto em OpenGL ES 3 e preserva bordas perfeitamente lisas.
            TextureImporterPlatformSettings android = importador.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = Tamanho;
            android.format = TextureImporterFormat.RG16;
            android.textureCompression = TextureImporterCompression.Uncompressed;
            importador.SetPlatformTextureSettings(android);

            importador.SaveAndReimport();

            Debug.Log("[GerarTexturaNuvens] Textura gerada e configurada em " + CaminhoAsset
                + " (256x256, periódica, linear, Repeat, mipmaps, Android=RG16).");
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
        /// Worley invertido periódico com perfil arredondado (1 - d^2), que produz topos
        /// gordinhos em formato de cumulus em vez de picos pontudos.
        /// </summary>
        private static float WorleyInvertidoPeriodico(float u, float v, int periodo, uint semente)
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
                    // Pequena margem dentro da célula mantém as bolhas bem distribuídas.
                    float fx = (cx + dx) + 0.1f + Hash01(nx, ny, semente) * 0.8f;
                    float fy = (cy + dy) + 0.1f + Hash01(nx, ny, semente + 7919u) * 0.8f;

                    float ddx = fx - px;
                    float ddy = fy - py;
                    float dist2 = ddx * ddx + ddy * ddy;
                    if (dist2 < menorDist2) menorDist2 = dist2;
                }
            }

            // 1 - dist^2 tem derivada nula no centro da célula -> cúpula fofa de nuvem.
            return Mathf.Clamp01(1f - menorDist2);
        }

        /// <summary>
        /// Ruído de gradiente (Perlin) 2D periódico em [0, 1], sem aparência quadriculada.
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

            // Perlin 2D fica dentro de [-0.707, +0.707]; mapeia para [0, 1].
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

        /// <summary>
        /// Soma de múltiplas oitavas de Perlin periódico (cada oitava dobra o período inteiro).
        /// </summary>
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
