using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Jogo.Core;
using Jogo.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// P6 / M0-03: monta o tema da interface (Resources/TemaUI.asset): sprites 9-slice (UI/Sprites, do
    /// GerarSpritesUI), ícones do game-icons.net (UI/Icones, CC BY 3.0), fontes TextMeshPro Fredoka
    /// SemiBold e Bold (UI/Fontes, OFL) com materiais de contorno escuro (#24160C 85%) e sombra (preto 45%).
    /// Rode antes Jogo.Ferramentas.MontarTemaUI.ImportarEssenciaisTMP (uma vez por projeto).
    /// </summary>
    public static class MontarTemaUI
    {
        public const string CaminhoTema = "Assets/_Projeto/Resources/TemaUI.asset";
        public const string CaminhoTextosPtBr = "Assets/_Projeto/Resources/Textos/pt-BR.json";
        public const string CaminhoCreditos = "Assets/_Projeto/Resources/Textos/creditos.txt";

        private const string Raiz = "Assets/_Projeto/UI";
        private const int TamanhoPontoSdf = 72;
        private const int MargemSdf = 8;
        private const int TamanhoAtlasInicial = 1024;
        private const int TamanhoAtlasExpandido = 2048;

        // Caracteres fixos usados no jogo (português, dígitos e símbolos de UI/HUD) —
        // somados aos caracteres reais de pt-BR.json e creditos.txt para manter o atlas estático completo.
        private const string LetrasBase =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            "ÀÁÂÃÄÇÈÉÊËÍÎÏÓÔÕÖÚÛÜàáâãäçèéêëíîïóôõöúûü°ºª·…–—“”‘’•×÷±";

        /// <summary>
        /// Devolve, sem efeito colateral, todos os caracteres únicos que precisam existir no atlas
        /// estático das fontes Fredoka (TMP): caracteres fixos + todos os campos "texto" decodificados
        /// de Resources/Textos/pt-BR.json + Resources/Textos/creditos.txt (sem caracteres de controle).
        /// </summary>
        public static string CaracteresNecessarios()
        {
            var conjunto = new SortedSet<char>();
            AdicionarCaracteres(conjunto, LetrasBase);

            string jsonTextos = LerTextoAsset(CaminhoTextosPtBr);
            if (!string.IsNullOrEmpty(jsonTextos))
            {
                try
                {
                    // JsonUtility decodifica \n, \t, \", \\ e escapes \uXXXX automaticamente.
                    Textos.Tabela tabela = JsonUtility.FromJson<Textos.Tabela>(jsonTextos);
                    if (tabela?.textos != null)
                    {
                        for (int i = 0; i < tabela.textos.Length; i++)
                        {
                            Textos.Entrada entrada = tabela.textos[i];
                            if (entrada != null) AdicionarCaracteres(conjunto, entrada.texto);
                        }
                    }
                }
                catch (ArgumentException erro)
                {
                    Debug.LogWarning($"[MontarTemaUI] Falha ao ler {CaminhoTextosPtBr}: {erro.Message}");
                }
            }
            else
            {
                Debug.LogWarning($"[MontarTemaUI] Arquivo de textos não encontrado em {CaminhoTextosPtBr}.");
            }

            string creditos = LerTextoAsset(CaminhoCreditos);
            if (!string.IsNullOrEmpty(creditos))
            {
                AdicionarCaracteres(conjunto, creditos);
            }
            else
            {
                Debug.LogWarning($"[MontarTemaUI] Arquivo de créditos não encontrado em {CaminhoCreditos}.");
            }

            var resultado = new char[conjunto.Count];
            conjunto.CopyTo(resultado);
            return new string(resultado);
        }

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
            var tema = AssetDatabase.LoadAssetAtPath<TemaUI>(CaminhoTema);
            if (tema == null)
            {
                tema = ScriptableObject.CreateInstance<TemaUI>();
                AssetDatabase.CreateAsset(tema, CaminhoTema);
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

            // Ícones: garante importação como Sprite (128 px, ASTC 4x4 Android) para todos os .png de UI/Icones.
            MontarAtlasUI.GarantirImportacaoIcones();
            string[] caminhosIcones = MontarAtlasUI.IconesEsperados();
            var icones = new List<Sprite>(caminhosIcones.Length);
            for (int i = 0; i < caminhosIcones.Length; i++)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(caminhosIcones[i]);
                if (sprite != null) icones.Add(sprite);
            }
            icones.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            tema.icones = icones.ToArray();

            // Fontes TextMeshPro com todos os caracteres únicos de pt-BR.json + creditos.txt + base.
            string caracteres = CaracteresNecessarios();
            tema.fonteBold = CriarFonte("Fredoka-Bold", caracteres, out tema.contornoBold);
            tema.fonteSemiBold = CriarFonte("Fredoka-SemiBold", caracteres, out tema.contornoSemiBold);

            EditorUtility.SetDirty(tema);
            AssetDatabase.SaveAssets();
            MontarAtlasUI.Montar();
            Debug.Log($"[MontarTemaUI] Tema montado: {icones.Count} ícones, {caracteres.Length} caracteres necessários, " +
                      $"botão {(tema.botaoMadeira != null ? "ok" : "FALTA")}, " +
                      $"fontes {(tema.fonteBold != null ? "ok" : "FALTA")}/{(tema.fonteSemiBold != null ? "ok" : "FALTA")}");
        }

        private static TMP_FontAsset CriarFonte(string nome, string caracteres, out Material contorno)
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
                sdf = TMP_FontAsset.CreateFontAsset(
                    fonte,
                    TamanhoPontoSdf,
                    MargemSdf,
                    GlyphRenderMode.SDFAA,
                    TamanhoAtlasInicial,
                    TamanhoAtlasInicial,
                    AtlasPopulationMode.Dynamic);
                sdf.name = nome + " SDF";
                AssetDatabase.CreateAsset(sdf, caminhoSdf);
                sdf.atlasTextures[0].name = nome + " Atlas";
                AssetDatabase.AddObjectToAsset(sdf.atlasTextures[0], sdf);
                sdf.material.name = nome + " Material";
                AssetDatabase.AddObjectToAsset(sdf.material, sdf);
            }

            // Mantém a regra de só chamar TryAddCharacters quando faltar algum caractere no atlas.
            if (!sdf.HasCharacters(caracteres, out List<char> faltando) && faltando != null && faltando.Count > 0)
            {
                sdf.atlasPopulationMode = AtlasPopulationMode.Dynamic; // só aceita letras novas no modo dinâmico
                sdf.TryAddCharacters(caracteres, out string faltaram);

                // Se algum caractere que existe no .ttf não coube na textura atual, aumenta o atlas mantendo SDF.
                if (!string.IsNullOrEmpty(faltaram) && AlgumExisteNaFonte(fonte, faltaram))
                {
                    if (sdf.atlasWidth < TamanhoAtlasExpandido || sdf.atlasHeight < TamanhoAtlasInicial)
                    {
                        ExpandirAtlasSdf(sdf, caracteres, TamanhoAtlasExpandido, TamanhoAtlasInicial, out faltaram);
                        Debug.Log($"[MontarTemaUI] {nome}: atlas SDF expandido para {TamanhoAtlasExpandido}x{TamanhoAtlasInicial}.");
                    }
                    if (!string.IsNullOrEmpty(faltaram) && AlgumExisteNaFonte(fonte, faltaram)
                        && sdf.atlasHeight < TamanhoAtlasExpandido)
                    {
                        ExpandirAtlasSdf(sdf, caracteres, TamanhoAtlasExpandido, TamanhoAtlasExpandido, out faltaram);
                        Debug.Log($"[MontarTemaUI] {nome}: atlas SDF expandido para {TamanhoAtlasExpandido}x{TamanhoAtlasExpandido}.");
                    }
                }

                if (!string.IsNullOrEmpty(faltaram))
                {
                    Debug.LogWarning("[MontarTemaUI] " + nome + " sem as letras: " + faltaram);
                }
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
            contorno.SetFloat(ShaderUtilities.ID_TextureWidth, sdf.atlasWidth);
            contorno.SetFloat(ShaderUtilities.ID_TextureHeight, sdf.atlasHeight);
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

        private static bool AlgumExisteNaFonte(Font fonte, string caracteres)
        {
            if (fonte == null || string.IsNullOrEmpty(caracteres)) return false;
            for (int i = 0; i < caracteres.Length; i++)
            {
                if (fonte.HasCharacter(caracteres[i])) return true;
            }
            return false;
        }

        private static void ExpandirAtlasSdf(TMP_FontAsset sdf, string caracteres, int largura, int altura, out string faltaram)
        {
            faltaram = null;
            if (sdf == null || sdf.atlasTexture == null) return;

            sdf.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            sdf.atlasTexture.Reinitialize(largura, altura);
            var zerados = new Color32[largura * altura];
            sdf.atlasTexture.SetPixels32(zerados);
            sdf.atlasTexture.Apply(false, false);

            var so = new SerializedObject(sdf);
            SerializedProperty propLargura = so.FindProperty("m_AtlasWidth");
            SerializedProperty propAltura = so.FindProperty("m_AtlasHeight");
            if (propLargura != null) propLargura.intValue = largura;
            if (propAltura != null) propAltura.intValue = altura;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (sdf.material != null)
            {
                sdf.material.SetFloat(ShaderUtilities.ID_TextureWidth, largura);
                sdf.material.SetFloat(ShaderUtilities.ID_TextureHeight, altura);
                EditorUtility.SetDirty(sdf.material);
            }

            sdf.ClearFontAssetData(setAtlasSizeToZero: false);
            sdf.ReadFontAssetDefinition();
            sdf.TryAddCharacters(caracteres, out faltaram);
            EditorUtility.SetDirty(sdf.atlasTexture);
            EditorUtility.SetDirty(sdf);
        }

        private static void AdicionarCaracteres(SortedSet<char> destino, string texto)
        {
            if (string.IsNullOrEmpty(texto)) return;
            for (int i = 0; i < texto.Length; i++)
            {
                char c = texto[i];
                // Caracteres de controle (\n, \r, \t) e BOM não geram glifos no atlas SDF do TextMeshPro.
                if (char.IsControl(c) || c == '\uFEFF') continue;
                destino.Add(c);
            }
        }

        private static string LerTextoAsset(string caminhoAsset)
        {
            if (!string.IsNullOrEmpty(caminhoAsset) && caminhoAsset.StartsWith("Assets/", StringComparison.Ordinal))
            {
                string caminhoDisco = Path.Combine(Application.dataPath, caminhoAsset.Substring("Assets/".Length));
                if (File.Exists(caminhoDisco))
                {
                    return File.ReadAllText(caminhoDisco, Encoding.UTF8);
                }
            }

            TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>(caminhoAsset);
            return asset != null ? asset.text : null;
        }
    }
}
