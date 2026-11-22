using System.Collections.Generic;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// P9-02: gera o Sprite Atlas V2 único da interface (Assets/_Projeto/UI/AtlasUI.spriteatlasv2)
    /// reunindo os sprites 9-slice (UI/Sprites) e os ícones (UI/Icones) numa única textura, para
    /// o uGUI agrupar as chamadas de desenho da HUD.
    ///
    /// Funciona pelo menu do editor e em batchmode, sem diálogos. Os sprites continuam referenciados
    /// normalmente no TemaUI (o empacotamento é transparente para o código em execução).
    /// </summary>
    public static class MontarAtlasUI
    {
        public const string CaminhoAtlas = "Assets/_Projeto/UI/AtlasUI.spriteatlasv2";
        private const string CaminhoAtlasV1Antigo = "Assets/_Projeto/UI/AtlasUI.spriteatlas";
        private const string PastaSprites = "Assets/_Projeto/UI/Sprites";
        private const string PastaIcones = "Assets/_Projeto/UI/Icones";
        private const string Marca = "[MontarAtlasUI]";

        // Se a compressão ASTC 4x4 gerar artefato nas bordas 9-slice ou na sombra no celular,
        // mude para false (ou rode MontarComRgbaAndroid) para usar RGBA32 sem perda (~4 MB em 1024x1024).
        private const bool UsarAstcNoAndroidPadrao = true;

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

            int qtdSprites = AssetDatabase.FindAssets("t:Sprite", new[] { PastaSprites }).Length;
            int qtdIcones = AssetDatabase.FindAssets("t:Sprite", new[] { PastaIcones }).Length;

            // Recria o SpriteAtlasAsset de forma determinística; Save preserva o .meta/GUID se já existir.
            var atlasAsset = new SpriteAtlasAsset();

            // Sem rotação e sem tight packing para não distorcer as bordas 9-slice;
            // padding 4 + dilatação de alfa evitam vazamento bilinear nas beiradas.
            var empacotamento = (new SpriteAtlasPackingSettings
            {
                blockOffset = 1,
                padding = 4,
                enableRotation = false,
                enableTightPacking = false,
                enableAlphaDilation = true,
            });

            // Sem mipmaps: mantém os 9-slice nítidos e impede sangramento entre vizinhos no atlas.
            var textura = (new SpriteAtlasTextureSettings
            {
                readable = false,
                generateMipMaps = false,
                sRGB = true,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 1,
            });

            // Editor / padrão: sem compressão para os prints manterem fidelidade total.
            var plataformaPadrao = (new TextureImporterPlatformSettings
            {
                name = "DefaultTexturePlatform",
                overridden = false,
                maxTextureSize = 2048,
                format = TextureImporterFormat.Automatic,
                textureCompression = TextureImporterCompression.Uncompressed,
                crunchedCompression = false,
                compressionQuality = 100,
            });

            // Android: ASTC 4x4 (alta qualidade, ~1 MB em 1024x1024) ou RGBA32 sem perda.
            var plataformaAndroid = (new TextureImporterPlatformSettings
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
            });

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

            RelatarResultado(modoAnterior, qtdSprites, qtdIcones, usarAstcNoAndroid);
        }

        private static void RelatarResultado(SpritePackerMode modoAnterior, int qtdSprites, int qtdIcones, bool usarAstcNoAndroid)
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
            if (empacotados > 0)
            {
                var clones = new Sprite[empacotados];
                int lidos = atlas.GetSprites(clones);
                for (int i = 0; i < lidos; i++)
                {
                    Sprite s = clones[i];
                    if (s == null) continue;
                    Texture2D tex = s.texture;
                    if (tex != null && paginas.Add(tex))
                    {
                        descricaoPaginas.Add($"{tex.width}x{tex.height} ({tex.format})");
                    }
                    Object.DestroyImmediate(s);
                }
            }

            string resumoPaginas = descricaoPaginas.Count > 0
                ? string.Join(", ", descricaoPaginas)
                : "nenhuma página gerada";
            string formatoAndroid = usarAstcNoAndroid ? "ASTC_4x4" : "RGBA32";

            Debug.Log($"{Marca} Atlas salvo em {CaminhoAtlas} | modo: {modoAnterior} -> {EditorSettings.spritePackerMode} | " +
                      $"origem: {qtdSprites} sprites + {qtdIcones} ícones ({qtdSprites + qtdIcones} total) | " +
                      $"empacotados: {empacotados} | páginas ({paginas.Count}): {resumoPaginas} | " +
                      $"padding: 4, rotação: não, tight: não, mipmaps: não, filtro: Bilinear, Android: {formatoAndroid}");

            if (empacotados < qtdSprites + qtdIcones)
            {
                Debug.LogWarning($"{Marca} Nem todos os sprites entraram no atlas ({empacotados}/{qtdSprites + qtdIcones}). " +
                                 "Confira se todos os PNGs de UI/Sprites e UI/Icones estão importados como Sprite.");
            }
            if (paginas.Count > 1)
            {
                Debug.LogWarning($"{Marca} O atlas gerou {paginas.Count} páginas ({resumoPaginas}). " +
                                 "Se os ícones estiverem acima de 128 px, confira o maxTextureSize em MontarTemaUI.");
            }
        }
    }
}
