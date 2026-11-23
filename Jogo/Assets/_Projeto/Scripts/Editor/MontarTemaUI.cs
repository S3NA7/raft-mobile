using System.Collections.Generic;
using System.IO;
using Jogo.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// P6: monta o tema da interface (Resources/TemaUI.asset): sprites 9-slice (UI/Sprites, do
    /// GerarSpritesUI), ícones do game-icons.net (UI/Icones, CC BY 3.0), fontes TextMeshPro Fredoka
    /// SemiBold e Bold (UI/Fontes, OFL) com materiais de contorno escuro (#24160C 85%) e sombra (preto 45%).
    /// Rode antes Jogo.Ferramentas.MontarTemaUI.ImportarEssenciaisTMP (uma vez por projeto).
    /// </summary>
    public static class MontarTemaUI
    {
        private const string Raiz = "Assets/_Projeto/UI";

        // Letras usadas no jogo (português) — o atlas fica estático e pronto, sem gerar letra no celular.
        private const string Letras =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            "ÀÁÂÃÄÇÈÉÊËÍÎÏÓÔÕÖÚÛÜàáâãäçèéêëíîïóôõöúûü°ºª·…–—“”‘’•×÷±";

        [MenuItem("Jogo/Importar recursos do TextMeshPro", priority = 50)]
        public static void ImportarEssenciaisTMP()
        {
            if (AssetDatabase.FindAssets("t:TMP_Settings").Length > 0)
            {
                Debug.Log("[MontarTemaUI] Recursos do TextMeshPro já importados.");
                return;
            }
            string pacote = Path.GetFullPath("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage");
            AssetDatabase.ImportPackage(pacote, false);
            AssetDatabase.Refresh();
            Debug.Log("[MontarTemaUI] Recursos do TextMeshPro importados de " + pacote);
        }

        [MenuItem("Jogo/Montar tema da interface", priority = 51)]
        public static void Montar()
        {
            var tema = AssetDatabase.LoadAssetAtPath<TemaUI>("Assets/_Projeto/Resources/TemaUI.asset");
            if (tema == null)
            {
                tema = ScriptableObject.CreateInstance<TemaUI>();
                AssetDatabase.CreateAsset(tema, "Assets/_Projeto/Resources/TemaUI.asset");
            }

            // Sprites 9-slice (o importador e as bordas já vêm do GerarSpritesUI).
            Sprite S(string nome) => AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/Sprites/" + nome + ".png");
            tema.botaoMadeira = S("botao_madeira");
            tema.botaoLatao = S("botao_latao");
            tema.botaoPerigo = S("botao_perigo");
            tema.painel = S("painel");
            tema.pergaminho = S("pergaminho");
            tema.cartao = S("cartao");
            tema.cartaoSelecionado = S("cartao_selecionado");
            tema.slot = S("slot");
            tema.slotSelecionado = S("slot_selecionado");
            tema.barraTrilho = S("barra_trilho");
            tema.barraPreenchimento = S("barra_preenchimento");
            tema.joystickBase = S("joystick_base");
            tema.joystickPino = S("joystick_pino");
            tema.sombra = S("sombra");

            // Ícones: brancos, pequenos e comprimidos (vão de 40 a 90 px na tela).
            var icones = new List<Sprite>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Raiz + "/Icones" }))
            {
                string caminho = AssetDatabase.GUIDToAssetPath(guid);
                var importador = (TextureImporter)AssetImporter.GetAtPath(caminho);
                bool mudou = importador.textureType != TextureImporterType.Sprite || importador.maxTextureSize != 128;
                if (mudou)
                {
                    importador.textureType = TextureImporterType.Sprite;
                    importador.spriteImportMode = SpriteImportMode.Single;
                    importador.alphaIsTransparency = true;
                    importador.mipmapEnabled = true;
                    importador.maxTextureSize = 128;
                    importador.textureCompression = TextureImporterCompression.Compressed;
                    var android = importador.GetPlatformTextureSettings("Android");
                    android.overridden = true;
                    android.maxTextureSize = 128;
                    android.format = TextureImporterFormat.ASTC_4x4;
                    importador.SetPlatformTextureSettings(android);
                    importador.SaveAndReimport();
                }
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(caminho);
                if (sprite != null) icones.Add(sprite);
            }
            icones.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            tema.icones = icones.ToArray();

            // Fontes TextMeshPro.
            tema.fonteBold = CriarFonte("Fredoka-Bold", out tema.contornoBold);
            tema.fonteSemiBold = CriarFonte("Fredoka-SemiBold", out tema.contornoSemiBold);

            EditorUtility.SetDirty(tema);
            AssetDatabase.SaveAssets();
            MontarAtlasUI.Montar();
            Debug.Log($"[MontarTemaUI] Tema montado: {icones.Count} ícones, botão {(tema.botaoMadeira != null ? "ok" : "FALTA")}, " +
                      $"fontes {(tema.fonteBold != null ? "ok" : "FALTA")}/{(tema.fonteSemiBold != null ? "ok" : "FALTA")}");
        }

        private static TMP_FontAsset CriarFonte(string nome, out Material contorno)
        {
            contorno = null;
            string caminhoTtf = Raiz + "/Fontes/" + nome + ".ttf";
            string caminhoSdf = Raiz + "/Fontes/" + nome + " SDF.asset";
            var fonte = AssetDatabase.LoadAssetAtPath<Font>(caminhoTtf);
            if (fonte == null)
            {
                Debug.LogError("[MontarTemaUI] Falta " + caminhoTtf);
                return null;
            }

            var sdf = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(caminhoSdf);
            if (sdf == null)
            {
                sdf = TMP_FontAsset.CreateFontAsset(fonte, 72, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
                sdf.name = nome + " SDF";
                AssetDatabase.CreateAsset(sdf, caminhoSdf);
                sdf.atlasTextures[0].name = nome + " Atlas";
                AssetDatabase.AddObjectToAsset(sdf.atlasTextures[0], sdf);
                sdf.material.name = nome + " Material";
                AssetDatabase.AddObjectToAsset(sdf.material, sdf);
            }
            // Só acrescenta se faltar alguma letra (a fonte estática já salva não precisa e nem consegue).
            if (!sdf.HasCharacters(Letras, out List<char> faltando) && faltando != null && faltando.Count > 0)
            {
                sdf.atlasPopulationMode = AtlasPopulationMode.Dynamic; // só aceita letras novas no modo dinâmico
                sdf.TryAddCharacters(Letras, out string faltaram);
                if (!string.IsNullOrEmpty(faltaram)) Debug.LogWarning("[MontarTemaUI] " + nome + " sem as letras: " + faltaram);
            }
            sdf.atlasPopulationMode = AtlasPopulationMode.Static; // atlas pronto: nada é gerado no celular
            EditorUtility.SetDirty(sdf);

            // Material de contorno + sombra (preset; o nome começa com o da fonte para aparecer na lista do TMP).
            string caminhoMat = Raiz + "/Fontes/" + nome + " SDF Contorno.mat";
            contorno = AssetDatabase.LoadAssetAtPath<Material>(caminhoMat);
            if (contorno == null)
            {
                contorno = new Material(sdf.material);
                AssetDatabase.CreateAsset(contorno, caminhoMat);
            }
            Shader movel = Shader.Find("TextMeshPro/Mobile/Distance Field");
            if (movel != null) contorno.shader = movel;
            contorno.SetTexture("_MainTex", sdf.atlasTexture);
            contorno.EnableKeyword("OUTLINE_ON");
            contorno.SetColor("_OutlineColor", new Color(0x24 / 255f, 0x16 / 255f, 0x0C / 255f, 0.85f));
            contorno.SetFloat("_OutlineWidth", 0.22f);
            contorno.EnableKeyword("UNDERLAY_ON");
            contorno.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.45f));
            contorno.SetFloat("_UnderlayOffsetX", 0.55f);
            contorno.SetFloat("_UnderlayOffsetY", -0.75f);
            contorno.SetFloat("_UnderlaySoftness", 0.25f);
            ShaderUtilities.UpdateShaderRatios(contorno);
            EditorUtility.SetDirty(contorno);
            return sdf;
        }
    }
}
