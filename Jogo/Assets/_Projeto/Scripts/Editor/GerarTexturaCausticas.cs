using System.IO;
using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Rede de cáusticas autoral e periódica, com células deformadas e linhas macias.
    /// O shader lê apenas R. Funciona pelo menu e por -executeMethod em batchmode.
    /// </summary>
    public static class GerarTexturaCausticas
    {
        private const int Tamanho = 256;
        private const int CelulasPorEixo = 6;
        private const float Volta = Mathf.PI * 2f;
        private const string Pasta = "Assets/_Projeto/Texturas";
        private const string Caminho = Pasta + "/Causticas.png";

        [MenuItem("Jogo/Gerar textura das cáusticas", priority = 42)]
        public static void Gerar()
        {
            if (!AssetDatabase.IsValidFolder(Pasta))
                AssetDatabase.CreateFolder("Assets/_Projeto", "Texturas");

            Vector2[] centros = CriarCentros();
            Color32[] pixels = new Color32[Tamanho * Tamanho];
            for (int y = 0; y < Tamanho; y++)
            {
                for (int x = 0; x < Tamanho; x++)
                {
                    // Quatro amostras por pixel suavizam as curvas antes dos mipmaps.
                    // Centros dos pixels, sem duplicar a última coluna/linha: Repeat fecha o período.
                    float valor = 0f;
                    for (int amostraY = 0; amostraY < 2; amostraY++)
                    {
                        for (int amostraX = 0; amostraX < 2; amostraX++)
                        {
                            float u = (x + 0.25f + amostraX * 0.5f) / Tamanho;
                            float v = (y + 0.25f + amostraY * 0.5f) / Tamanho;
                            valor += DesenharRede(u, v, centros);
                        }
                    }

                    byte intensidade = (byte)Mathf.RoundToInt(Mathf.Clamp01(valor * 0.25f) * 255f);
                    // RGB iguais deixam o PNG legível fora do Unity; no Android só R é armazenado.
                    pixels[y * Tamanho + x] = new Color32(intensidade, intensidade, intensidade, 255);
                }
            }

            string pastaDisco = Path.Combine(Application.dataPath, "_Projeto", "Texturas");
            Directory.CreateDirectory(pastaDisco);
            Texture2D textura = new Texture2D(Tamanho, Tamanho, TextureFormat.RGBA32, false, true);
            try
            {
                textura.SetPixels32(pixels);
                textura.Apply(false, false);
                File.WriteAllBytes(Path.Combine(pastaDisco, "Causticas.png"), textura.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(textura);
            }

            AssetDatabase.ImportAsset(Caminho, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            TextureImporter importador = AssetImporter.GetAtPath(Caminho) as TextureImporter;
            if (importador == null)
                throw new System.InvalidOperationException("[GerarTexturaCausticas] Não foi possível importar " + Caminho);

            importador.textureType = TextureImporterType.Default;
            importador.textureShape = TextureImporterShape.Texture2D;
            importador.sRGBTexture = false;
            importador.alphaSource = TextureImporterAlphaSource.None;
            importador.alphaIsTransparency = false;
            importador.wrapMode = TextureWrapMode.Repeat;
            importador.filterMode = FilterMode.Bilinear;
            importador.mipmapEnabled = true;
            importador.mipmapFilter = TextureImporterMipFilter.BoxFilter;
            importador.borderMipmap = false;
            importador.fadeout = false;
            importador.mipMapsPreserveCoverage = false;
            importador.anisoLevel = 0;
            importador.npotScale = TextureImporterNPOTScale.None;
            importador.maxTextureSize = Tamanho;
            importador.isReadable = false;
            importador.textureCompression = TextureImporterCompression.Uncompressed;

            // R8 linear, sem blocos de compressão: preserva as linhas finas e o min() das duas
            // amostras no shader. 256² com mipmaps ocupa 87.381 bytes (~85 KiB).
            // Um canal normalizado de 8 bits funciona tanto em Vulkan quanto em OpenGL ES 3.
            TextureImporterPlatformSettings android = importador.GetPlatformTextureSettings("Android");
            android.name = "Android";
            android.overridden = true;
            android.maxTextureSize = Tamanho;
            android.format = TextureImporterFormat.R8;
            android.textureCompression = TextureImporterCompression.Uncompressed;
            android.crunchedCompression = false;
            importador.SetPlatformTextureSettings(android);
            importador.SaveAndReimport();

            Debug.Log("[GerarTexturaCausticas] Gerada " + Caminho
                + " (256x256, periódica, canal R, linear, Repeat, mipmaps, Bilinear, Android=R8).");
        }

        private static Vector2[] CriarCentros()
        {
            Vector2[] centros = new Vector2[CelulasPorEixo * CelulasPorEixo];
            for (int y = 0; y < CelulasPorEixo; y++)
            {
                for (int x = 0; x < CelulasPorEixo; x++)
                {
                    // Uma semente por célula evita buracos enormes, com irregularidade autoral.
                    float deslocamentoX = 0.15f + Aleatorio(x, y, 101u) * 0.7f;
                    float deslocamentoY = 0.15f + Aleatorio(x, y, 503u) * 0.7f;
                    centros[y * CelulasPorEixo + x] = new Vector2(
                        (x + deslocamentoX) / CelulasPorEixo, (y + deslocamentoY) / CelulasPorEixo);
                }
            }
            return centros;
        }

        private static float Aleatorio(int x, int y, uint semente)
        {
            // Estável entre execuções, sem modificar UnityEngine.Random nem depender do relógio.
            unchecked
            {
                uint mistura = (uint)x * 374761393u + (uint)y * 668265263u + semente * 1442695041u;
                mistura = (mistura ^ (mistura >> 13)) * 1274126177u;
                mistura ^= mistura >> 16;
                return (mistura & 0x00FFFFFFu) / 16777216f;
            }
        }

        private static float DesenharRede(float u, float v, Vector2[] centros)
        {
            // Frequências inteiras: deslocar u ou v em 1 preserva EXATAMENTE o período.
            // A deformação curva as bordas retas do Voronoi sem costura entre os ladrilhos.
            float px = u + 0.028f * Mathf.Sin(Volta * v) + 0.016f * Mathf.Sin(Volta * (2f * u + v));
            float py = v + 0.028f * Mathf.Sin(Volta * u) + 0.016f * Mathf.Sin(Volta * (2f * v - u));
            float primeira = float.MaxValue;
            float segunda = float.MaxValue;
            for (int i = 0; i < centros.Length; i++)
            {
                float dx = px - centros[i].x;
                float dy = py - centros[i].y;
                // Distância no toro: o ponto da borda enxerga os centros do lado oposto.
                dx -= Mathf.Round(dx);
                dy -= Mathf.Round(dy);
                float distancia = dx * dx + dy * dy;
                if (distancia < primeira)
                {
                    segunda = primeira;
                    primeira = distancia;
                }
                else if (distancia < segunda)
                {
                    segunda = distancia;
                }
            }

            float borda = Mathf.Sqrt(segunda) - Mathf.Sqrt(primeira);
            float nucleo = 1f - Transicao(0.0015f, 0.024f, borda);
            float halo = 1f - Transicao(0.008f, 0.060f, borda);
            float variacao = 0.88f + 0.12f * Mathf.Sin(Volta * (u + v));
            return (nucleo * 0.78f + halo * 0.22f) * variacao;
        }

        private static float Transicao(float inicio, float fim, float valor)
        {
            float t = Mathf.Clamp01((valor - inicio) / (fim - inicio));
            return t * t * (3f - 2f * t);
        }
    }
}
