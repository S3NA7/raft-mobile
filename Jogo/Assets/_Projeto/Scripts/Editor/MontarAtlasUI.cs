using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// P9-02 / M0-03: gera o Sprite Atlas V2 único da interface (Assets/_Projeto/UI/AtlasUI.spriteatlasv2)
    /// reunindo os sprites 9-slice (UI/Sprites) e todos os ícones (UI/Icones, incluindo subpastas) numa
    /// única textura (ASTC 4x4 no Android, sem mipmaps), para o uGUI agrupar as chamadas de desenho da HUD.
    ///
    /// Funciona pelo menu do editor e em batchmode, sem diálogos. Os sprites continuam referenciados
    /// normalmente no TemaUI (o empacotamento é transparente para o código em execução).
    /// </summary>
    public static class MontarAtlasUI
    {
        public const string CaminhoAtlas = "Assets/_Projeto/UI/AtlasUI.spriteatlasv2";
        public const string PastaSprites = "Assets/_Projeto/UI/Sprites";
        public const string PastaIcones = "Assets/_Projeto/UI/Icones";

        private const string CaminhoAtlasV1Antigo = "Assets/_Projeto/UI/AtlasUI.spriteatlas";
        private const string Marca = "[MontarAtlasUI]";
        private const int TamanhoMaximoIcone = 128;

        // Se a compressão ASTC 4x4 gerar artefato nas bordas 9-slice ou na sombra no celular,
        // mude para false (ou rode MontarComRgbaAndroid) para usar RGBA32 sem perda.
        private const bool UsarAstcNoAndroidPadrao = true;

        /// <summary>
        /// Devolve, sem efeito colateral, os caminhos de asset (Assets/_Projeto/UI/Icones/...) de todos
        /// os arquivos .png encontrados em UI/Icones e suas subpastas, ordenados e sem duplicatas.
        /// Usado pelo montador e pelos testes EditMode.
        /// </summary>
        public static string[] IconesEsperados()
        {
            return ListarPngsNaPasta(PastaIcones);
        }

        /// <summary>
        /// Devolve, sem efeito colateral, os caminhos de asset (Assets/_Projeto/UI/Sprites/...) de todos
        /// os arquivos .png encontrados em UI/Sprites e suas subpastas, ordenados e sem duplicatas.
        /// </summary>
        public static string[] SpritesEsperados()
        {
            return ListarPngsNaPasta(PastaSprites);
        }

        /// <summary>
        /// Devolve, sem efeito colateral, todos os caminhos de .png (UI/Sprites + UI/Icones) que devem
        /// estar empacotados no AtlasUI.spriteatlasv2, ordenados e sem duplicatas.
        /// </summary>
        public static string[] TodosSpritesEsperados()
        {
            string[] sprites = SpritesEsperados();
            string[] icones = IconesEsperados();
            var conjunto = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var lista = new List<string>(sprites.Length + icones.Length);

            for (int i = 0; i < sprites.Length; i++)
            {
                if (conjunto.Add(sprites[i])) lista.Add(sprites[i]);
            }
            for (int i = 0; i < icones.Length; i++)
            {
                if (conjunto.Add(icones[i])) lista.Add(icones[i]);
            }

            lista.Sort(StringComparer.Ordinal);
            return lista.ToArray();
        }

        [MenuItem("Jogo/Montar atlas da interface", priority = 52)]
        public static void Montar()
        {
            MontarInterno(UsarAstcNoAndroidPadrao);
        }

        /// <summary>Alternativa sem compressão no Android (RGBA32), caso o ASTC 4x4 suje bordas 9-slice.</summary>
        public static void MontarComRgbaAndroid()
        {
            MontarInterno(usarAstcNoAndroid: false);
        }

        /// <summary>
        /// Garante que todo .png em UI/Icones (e subpastas) esteja importado como Sprite (128 px, ASTC 4x4
        /// no Android). Só chama SaveAndReimport quando algo realmente precisa ser ajustado.
        /// </summary>
        internal static int GarantirImportacaoIcones()
        {
            string[] caminhos = IconesEsperados();
            int reimportados = 0;

            for (int i = 0; i < caminhos.Length; i++)
            {
                string caminho = caminhos[i];
                var importador = AssetImporter.GetAtPath(caminho) as TextureImporter;
                if (importador == null)
                {
                    AssetDatabase.ImportAsset(caminho, ImportAssetOptions.ForceSynchronousImport);
                    importador = AssetImporter.GetAtPath(caminho) as TextureImporter;
                    if (importador == null) continue;
                }

                TextureImporterPlatformSettings android = importador.GetPlatformTextureSettings("Android");
                bool mudou = importador.textureType != TextureImporterType.Sprite
                    || importador.spriteImportMode != SpriteImportMode.Single
                    || !importador.alphaIsTransparency
                    || importador.maxTextureSize != TamanhoMaximoIcone
                    || !android.overridden
                    || android.maxTextureSize != TamanhoMaximoIcone
                    || android.format != TextureImporterFormat.ASTC_4x4;

                if (!mudou) continue;

                importador.textureType = TextureImporterType.Sprite;
                importador.spriteImportMode = SpriteImportMode.Single;
                importador.alphaIsTransparency = true;
                importador.maxTextureSize = TamanhoMaximoIcone;
                importador.textureCompression = TextureImporterCompression.Compressed;
                android.overridden = true;
                android.maxTextureSize = TamanhoMaximoIcone;
                android.format = TextureImporterFormat.ASTC_4x4;
                importador.SetPlatformTextureSettings(android);
                importador.SaveAndReimport();
                reimportados++;
            }

            return reimportados;
        }

        private static void MontarInterno(bool usarAstcNoAndroid)
        {
            // Liga Sprite Atlas V2 no projeto (vale no Editor/Play Mode para os prints e no build Android).
            SpritePackerMode modoAnterior = EditorSettings.spritePackerMode;
            if (EditorSettings.spritePackerMode != SpritePackerMode.SpriteAtlasV2)
            {
                EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;
            }

            // Se existir um atlas V1 antigo no mesmo local, remove para não duplicar texturas no build.
            if (AssetDatabase.LoadAssetAtPath<Object>(CaminhoAtlasV1Antigo) != null)
            {
                AssetDatabase.DeleteAsset(CaminhoAtlasV1Antigo);
            }

            var pastaSprites = AssetDatabase.LoadAssetAtPath<DefaultAsset>(PastaSprites);
            var pastaIcones = AssetDatabase.LoadAssetAtPath<DefaultAsset>(PastaIcones);
            if (pastaSprites == null || pastaIcones == null)
            {
                Debug.LogError($"{Marca} Pasta ausente: Sprites={(pastaSprites != null ? "ok" : "FALTA")}, " +
                               $"Icones={(pastaIcones != null ? "ok" : "FALTA")}.");
                return;
            }

            // Garante que novos .png em UI/Icones (ou subpastas) estejam importados como Sprite antes de empacotar.
            GarantirImportacaoIcones();

            string[] spritesEsperados = SpritesEsperados();
            string[] iconesEsperados = IconesEsperados();

            // Recria o SpriteAtlasAsset de forma determinística; Save preserva o .meta/GUID se já existir.
            // Adicionar apenas as duas pastas raiz evita qualquer duplicação (o SpriteAtlas V2 inclui subpastas).
            var atlasAsset = new SpriteAtlasAsset();

            // Sem rotação e sem tight packing para não distorcer as bordas 9-slice;
            // padding 4 + dilatação de alfa evitam vazamento bilinear e alinham aos blocos ASTC 4x4.
            var empacotamento = new SpriteAtlasPackingSettings
            {
                blockOffset = 1,
                padding = 4,
                enableRotation = false,
                enableTightPacking = false,
                enableAlphaDilation = true,
            };

            // Sem mipmaps: mantém os 9-slice nítidos e impede sangramento entre vizinhos no atlas.
            var textura = new SpriteAtlasTextureSettings
            {
                readable = false,
                generateMipMaps = false,
                sRGB = true,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 1,
            };

            // maxTextureSize = 2048 deixa o Unity gerar 1024x1024 quando couber e crescer para 2048x1024
            // (página única, sem quebrar batching na HUD) caso o total de sprites de 128 px ultrapasse
            // os 7x7 = 49 blocos que cabem numa textura 1024x1024 com padding 4.
            var plataformaPadrao = new TextureImporterPlatformSettings
            {
                name = "DefaultTexturePlatform",
                overridden = false,
                maxTextureSize = 2048,
                format = TextureImporterFormat.Automatic,
                textureCompression = TextureImporterCompression.Uncompressed,
                crunchedCompression = false,
                compressionQuality = 100,
            };

            // Android: ASTC 4x4 (alta qualidade, ~1 MB em 1024x1024 / ~2 MB em 2048x1024) ou RGBA32 sem perda.
            var plataformaAndroid = new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 2048,
                format = usarAstcNoAndroid ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.RGBA32,
                textureCompression = usarAstcNoAndroid
                    ? TextureImporterCompression.Compressed
                    : TextureImporterCompression.Uncompressed,
                crunchedCompression = false,
                compressionQuality = 100,
            };

            atlasAsset.Add(new Object[] { pastaSprites, pastaIcones });
            SpriteAtlasAsset.Save(atlasAsset, CaminhoAtlas);

            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(CaminhoAtlas, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);

            // Unity 6.3: as configurações do atlas V2 ficam no importador (as do SpriteAtlasAsset são obsoletas).
            var importador = (SpriteAtlasImporter)AssetImporter.GetAtPath(CaminhoAtlas);
            importador.includeInBuild = true;
            importador.packingSettings = empacotamento;
            importador.textureSettings = textura;
            importador.SetPlatformSettings(plataformaPadrao);
            importador.SetPlatformSettings(plataformaAndroid);
            importador.SaveAndReimport();

            RelatarResultado(modoAnterior, spritesEsperados, iconesEsperados, usarAstcNoAndroid);
        }

        private static void RelatarResultado(
            SpritePackerMode modoAnterior,
            string[] spritesEsperados,
            string[] iconesEsperados,
            bool usarAstcNoAndroid)
        {
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(CaminhoAtlas);
            if (atlas == null)
            {
                Debug.LogError($"{Marca} Falha ao carregar o atlas gerado em {CaminhoAtlas}.");
                return;
            }

            int empacotados = atlas.spriteCount;
            var paginas = new HashSet<Texture2D>();
            var descricaoPaginas = new List<string>();
            var nomesNoAtlas = new HashSet<string>(StringComparer.Ordinal);
            bool passouDe1024 = false;

            if (empacotados > 0)
            {
                var clones = new Sprite[empacotados];
                int lidos = atlas.GetSprites(clones);
                for (int i = 0; i < lidos; i++)
                {
                    Sprite s = clones[i];
                    if (s == null) continue;

                    string nomeLimpo = s.name;
                    if (nomeLimpo.EndsWith("(Clone)", StringComparison.Ordinal))
                    {
                        nomeLimpo = nomeLimpo.Substring(0, nomeLimpo.Length - "(Clone)".Length);
                    }
                    nomesNoAtlas.Add(nomeLimpo);

                    Texture2D tex = s.texture;
                    if (tex != null && paginas.Add(tex))
                    {
                        if (tex.width > 1024 || tex.height > 1024) passouDe1024 = true;
                        descricaoPaginas.Add($"{tex.width}x{tex.height} ({tex.format})");
                    }
                    Object.DestroyImmediate(s);
                }
            }

            var ausentes = new List<string>();
            ConferirEsperados(spritesEsperados, nomesNoAtlas, ausentes);
            ConferirEsperados(iconesEsperados, nomesNoAtlas, ausentes);

            int totalEsperado = spritesEsperados.Length + iconesEsperados.Length;
            string resumoPaginas = descricaoPaginas.Count > 0
                ? string.Join(", ", descricaoPaginas)
                : "nenhuma página gerada";
            string formatoAndroid = usarAstcNoAndroid ? "ASTC_4x4" : "RGBA32";

            Debug.Log($"{Marca} Atlas salvo em {CaminhoAtlas} | modo: {modoAnterior} -> {EditorSettings.spritePackerMode} | " +
                      $"origem: {spritesEsperados.Length} sprites + {iconesEsperados.Length} ícones ({totalEsperado} total) | " +
                      $"empacotados: {empacotados} | páginas ({paginas.Count}): {resumoPaginas} | " +
                      $"padding: 4, rotação: não, tight: não, mipmaps: não, filtro: Bilinear, Android: {formatoAndroid}");

            if (ausentes.Count > 0 || empacotados < totalEsperado)
            {
                string listaFaltando = ausentes.Count > 0 ? " Faltaram: " + string.Join(", ", ausentes) + "." : "";
                Debug.LogWarning($"{Marca} Nem todos os sprites entraram no atlas ({empacotados}/{totalEsperado}).{listaFaltando} " +
                                 "Confira se todos os PNGs de UI/Sprites e UI/Icones estão importados como Sprite.");
            }
            if (paginas.Count > 1)
            {
                Debug.LogWarning($"{Marca} O atlas gerou {paginas.Count} páginas ({resumoPaginas}). " +
                                 "Se os ícones estiverem acima de 128 px, confira o maxTextureSize.");
            }
            else if (passouDe1024)
            {
                Debug.Log($"{Marca} Página única mantida ({resumoPaginas}) acima de 1024x1024 para comportar os " +
                          $"{totalEsperado} sprites sem quebrar o batching da HUD.");
            }
        }

        private static void ConferirEsperados(string[] caminhos, HashSet<string> nomesNoAtlas, List<string> ausentes)
        {
            for (int i = 0; i < caminhos.Length; i++)
            {
                string caminho = caminhos[i];
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(caminho);
                string nomeEsperado = sprite != null ? sprite.name : Path.GetFileNameWithoutExtension(caminho);
                if (!nomesNoAtlas.Contains(nomeEsperado))
                {
                    ausentes.Add(caminho);
                }
            }
        }

        private static string[] ListarPngsNaPasta(string pastaAsset)
        {
            string caminhoDisco = CaminhoAssetParaDisco(pastaAsset);
            if (string.IsNullOrEmpty(caminhoDisco) || !Directory.Exists(caminhoDisco))
            {
                return Array.Empty<string>();
            }

            string raizAssets = Path.GetFullPath(Application.dataPath).Replace('\\', '/').TrimEnd('/');
            string[] arquivos = Directory.GetFiles(caminhoDisco, "*.png", SearchOption.AllDirectories);
            var resultado = new List<string>(arquivos.Length);
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < arquivos.Length; i++)
            {
                string completo = Path.GetFullPath(arquivos[i]).Replace('\\', '/');
                if (!completo.StartsWith(raizAssets + "/", StringComparison.OrdinalIgnoreCase)) continue;
                string relativo = "Assets" + completo.Substring(raizAssets.Length);
                if (vistos.Add(relativo)) resultado.Add(relativo);
            }

            resultado.Sort(StringComparer.Ordinal);
            return resultado.ToArray();
        }

        private static string CaminhoAssetParaDisco(string caminhoAsset)
        {
            if (string.IsNullOrEmpty(caminhoAsset)) return null;
            string normalizado = caminhoAsset.Replace('\\', '/');
            if (normalizado.StartsWith("Assets/", StringComparison.Ordinal))
            {
                return Path.Combine(Application.dataPath, normalizado.Substring("Assets/".Length));
            }
            if (string.Equals(normalizado, "Assets", StringComparison.Ordinal))
            {
                return Application.dataPath;
            }
            return Path.GetFullPath(normalizado);
        }
    }
}
