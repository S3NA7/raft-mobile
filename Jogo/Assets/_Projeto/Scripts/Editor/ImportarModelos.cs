using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Jogo.Ferramentas
{
    /// <summary>Converte os FBX CC0 da Kenney em prefabs visuais com o shader do jogo.</summary>
    public static class ImportarModelos
    {
        private const string PastaModelos = "Assets/_Projeto/Modelos/Kenney";
        private const string PastaMateriais = "Assets/_Projeto/Materiais";
        private const string PastaPrefabs = "Assets/_Projeto/Resources/Modelos";

        private enum PaletaVisual
        {
            Padrao,
            BarrilMadeira,
            PlasticoClaro,
            FlutuadorMadeira,
            FlutuadorFerrugem,
            FlutuadorAzulFosco,
            FlutuadorBege
        }

        private readonly struct Modelo
        {
            public readonly string Id, Categoria, Pacote, Arquivo;
            public readonly float Tamanho;
            public readonly Vector3 Rotacao;
            public readonly PaletaVisual Paleta;
            public readonly float DeslocamentoY;

            public Modelo(string id, string categoria, string pacote, string arquivo,
                float tamanho, Vector3 rotacao = default,
                PaletaVisual paleta = PaletaVisual.Padrao, float deslocamentoY = 0f)
            {
                Id = id;
                Categoria = categoria;
                Pacote = pacote;
                Arquivo = arquivo;
                Tamanho = tamanho;
                Rotacao = rotacao;
                Paleta = paleta;
                DeslocamentoY = deslocamentoY;
            }
        }

        // Tamanho = maior dimensão em metros, já com a rotação extra aplicada.
        // Edite esta tabela para trocar um modelo ou ajustar sua apresentação.
        // Obs.: "folha" e "caixote_entulho" vêm do Blender (MontarPecasJangada); "batata" e "corda" de MontarPersonagens.
        private static readonly Modelo[] Modelos =
        {
            new Modelo("tabua", "Itens", "survival-kit", "resource-planks", 1.25f),
            new Modelo("plastico", "Itens", "survival-kit", "bottle-large", 0.72f, new Vector3(0f, 0f, 82f), PaletaVisual.PlasticoClaro, 0.04f),
            new Modelo("barril", "Itens", "pirate-kit", "barrel", 1.05f, new Vector3(10f, 0f, 82f), PaletaVisual.BarrilMadeira, 0.08f),
            new Modelo("pedra", "Itens", "survival-kit", "resource-stone", 0.45f),
            new Modelo("peca_motor", "Itens", "survival-kit", "metal-panel-screws", 0.5f),
            new Modelo("copo", "Itens", "food-kit", "cup", 0.22f),
            new Modelo("copo_agua", "Itens", "food-kit", "glass", 0.22f),
            new Modelo("peixe_cru", "Itens", "food-kit", "fish", 0.5f),
            new Modelo("peixe_assado", "Itens", "food-kit", "fish", 0.5f),
            new Modelo("carne_tubarao", "Itens", "food-kit", "meat-raw", 0.35f),
            new Modelo("carne_tubarao_assada", "Itens", "food-kit", "meat-cooked", 0.35f),
            new Modelo("coco", "Itens", "food-kit", "coconut", 0.3f),

            new Modelo("palmeira_curva", "Ilha", "pirate-kit", "palm-bend", 9f),
            new Modelo("palmeira_reta", "Ilha", "pirate-kit", "palm-straight", 8f),
            new Modelo("palmeira_curva_detalhe", "Ilha", "pirate-kit", "palm-detailed-bend", 9f),
            new Modelo("palmeira_reta_detalhe", "Ilha", "pirate-kit", "palm-detailed-straight", 8f),
            new Modelo("pedra_areia_a", "Ilha", "pirate-kit", "rocks-sand-a", 2.2f),
            new Modelo("pedra_areia_b", "Ilha", "pirate-kit", "rocks-sand-b", 2.2f),
            new Modelo("pedra_areia_c", "Ilha", "pirate-kit", "rocks-sand-c", 2.2f),
            new Modelo("pedra_grande_a", "Ilha", "nature-kit", "rock_largeA", 2.5f),
            new Modelo("pedra_grande_b", "Ilha", "nature-kit", "rock_largeB", 2.5f),
            new Modelo("pedra_grande_c", "Ilha", "nature-kit", "rock_largeC", 2.5f),
            new Modelo("arbusto", "Ilha", "nature-kit", "plant_bush", 1.2f),
            new Modelo("arbusto_grande", "Ilha", "nature-kit", "plant_bushLarge", 1.8f),
            new Modelo("capim", "Ilha", "nature-kit", "grass_large", 0.8f),
            new Modelo("flor_amarela", "Ilha", "nature-kit", "flower_yellowA", 0.5f),
            new Modelo("flor_vermelha", "Ilha", "nature-kit", "flower_redA", 0.5f),

            // B1: flutuadores em cores apagadas (madeira, ferrugem, azul-acinzentado discreto e bege), sem azul/vermelho vivos.
            new Modelo("barril_deitado", "Flutuadores", "pirate-kit", "barrel", 0.70f, new Vector3(0f, 0f, 90f), PaletaVisual.FlutuadorMadeira),
            new Modelo("barril_survival", "Flutuadores", "survival-kit", "barrel", 0.68f, new Vector3(0f, 0f, 90f), PaletaVisual.FlutuadorFerrugem),
            new Modelo("barril_azul", "Flutuadores", "survival-kit", "barrel", 0.68f, new Vector3(0f, 0f, 90f), PaletaVisual.FlutuadorAzulFosco),
            new Modelo("caixote", "Flutuadores", "pirate-kit", "crate", 0.56f, default, PaletaVisual.FlutuadorBege),

            new Modelo("fogueira_suporte", "Pecas", "survival-kit", "campfire-stand", 1.1f),
            new Modelo("fogueira_buraco", "Pecas", "survival-kit", "campfire-pit", 1f),
            new Modelo("balde", "Pecas", "survival-kit", "bucket", 0.5f),
            new Modelo("colchonete", "Pecas", "survival-kit", "bedroll", 1.7f),
            new Modelo("caixa_aberta", "Pecas", "survival-kit", "box-large-open", 1f),
            new Modelo("mastro_cordas", "Pecas", "pirate-kit", "mast-ropes", 4f),
            new Modelo("mastro", "Pecas", "pirate-kit", "mast", 4f),
            new Modelo("bandeira", "Pecas", "pirate-kit", "flag", 1.2f),
            new Modelo("cerca", "Pecas", "survival-kit", "fence", 1.5f),
            new Modelo("lona", "Pecas", "survival-kit", "tent-canvas-half", 1.5f),
            new Modelo("martelo", "Pecas", "survival-kit", "tool-hammer", 0.45f),
            new Modelo("remo", "Pecas", "pirate-kit", "tool-paddle", 1.4f),
        };

        [MenuItem("Jogo/Importar modelos dos pacotes", priority = 44)]
        public static void Importar()
        {
            string fontes = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../Arte/Fontes/Pacotes"));
            // Valida tudo antes de copiar: erro indica também o prefab que ficou sem fonte.
            foreach (Modelo modelo in Modelos)
            {
                string origem = Path.Combine(PastaFonte(fontes, modelo.Pacote), modelo.Arquivo + ".fbx");
                if (!File.Exists(origem))
                    throw new FileNotFoundException($"[ImportarModelos] FBX ausente para {modelo.Categoria}/{modelo.Id}: {origem}", origem);
            }

            Shader shader = Shader.Find("Jogo/Toon");
            if (shader == null) throw new InvalidOperationException("[ImportarModelos] Shader Jogo/Toon não encontrado.");
            CriarPasta(PastaMateriais);
            var materiaisPacotes = new Dictionary<string, Material>();
            var materiaisPaletas = new Dictionary<string, Material>();
            var modelosImportados = new HashSet<string>();
            var coresPorModelo = new Dictionary<string, Dictionary<string, Material[]>>();
            int quantidade = 0;
            foreach (Modelo modelo in Modelos)
            {
                string pasta = PastaModelos + "/" + modelo.Pacote;
                CriarPasta(pasta);
                string fonte = PastaFonte(fontes, modelo.Pacote);
                if (!materiaisPacotes.TryGetValue(modelo.Pacote, out Material materialPacote))
                {
                    string paleta = Path.Combine(fonte, "Textures/colormap.png");
                    if (File.Exists(paleta))
                    {
                        string destinoPaleta = pasta + "/Textures/colormap.png";
                        CriarPasta(pasta + "/Textures");
                        Copiar(paleta, destinoPaleta);
                        var textura = AssetDatabase.LoadAssetAtPath<Texture2D>(destinoPaleta);
                        if (textura == null) throw new InvalidOperationException("[ImportarModelos] Não foi possível carregar " + destinoPaleta);
                        materialPacote = CriarMaterial("Kenney_" + modelo.Pacote, shader, Color.white, textura);
                    }
                    materiaisPacotes.Add(modelo.Pacote, materialPacote);
                }

                Material materialModelo = materialPacote;
                if (modelo.Paleta != PaletaVisual.Padrao && materialPacote != null)
                {
                    string chavePaleta = modelo.Pacote + "_" + modelo.Paleta;
                    if (!materiaisPaletas.TryGetValue(chavePaleta, out materialModelo))
                    {
                        string origemPaleta = Path.Combine(fonte, "Textures/colormap.png");
                        materialModelo = CriarMaterialPaletaAjustada(modelo.Pacote, modelo.Paleta, origemPaleta, pasta, shader);
                        materiaisPaletas.Add(chavePaleta, materialModelo);
                    }
                }

                string caminhoModelo = pasta + "/" + modelo.Arquivo + ".fbx";
                if (modelosImportados.Add(caminhoModelo))
                {
                    Copiar(Path.Combine(fonte, modelo.Arquivo + ".fbx"), caminhoModelo);
                    var importador = AssetImporter.GetAtPath(caminhoModelo) as ModelImporter;
                    if (importador == null) throw new InvalidOperationException("[ImportarModelos] FBX não reconhecido: " + caminhoModelo);
                    Configurar(importador);
                    Dictionary<string, Material[]> cores = null;
                    if (materialPacote == null)
                        cores = LerCoresEmbutidas(importador, modelo.Pacote, shader);
                    else
                        importador.SaveAndReimport();
                    coresPorModelo.Add(caminhoModelo, cores);
                }
                CriarPrefab(modelo, caminhoModelo, materialModelo, coresPorModelo[caminhoModelo]);
                quantidade++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[ImportarModelos] {quantidade} prefabs");
            // P9: a importação deixa os FBX "não legíveis"; a jangada combina malhas e precisa delas legíveis.
            PrepararMalhasJangada.Preparar();
        }

        private static string PastaFonte(string fontes, string pacote) =>
            Path.Combine(fontes, "kenney_" + pacote, "Models/FBX format");

        private static void CriarPasta(string caminho)
        {
            if (AssetDatabase.IsValidFolder(caminho)) return;
            int separador = caminho.LastIndexOf('/');
            string pai = caminho.Substring(0, separador);
            CriarPasta(pai);
            AssetDatabase.CreateFolder(pai, caminho.Substring(separador + 1));
        }

        private static void Copiar(string origem, string destino)
        {
            // Sobrescreve somente o arquivo, preservando o .meta e todas as referências.
            string absoluto = Path.Combine(Application.dataPath, "..", destino);
            File.Copy(origem, absoluto, true);
            AssetDatabase.ImportAsset(destino, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        }

        private static void Configurar(ModelImporter importador)
        {
            importador.globalScale = 1f;
            importador.useFileScale = true;
            importador.importCameras = false;
            importador.importLights = false;
            importador.importAnimation = false;
            importador.animationType = ModelImporterAnimationType.None;
            importador.importNormals = ModelImporterNormals.Import;
            importador.materialImportMode = ModelImporterMaterialImportMode.None;
            importador.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importador.isReadable = false;
            importador.meshCompression = ModelImporterMeshCompression.Medium;
            importador.addCollider = false;
        }

        private static Dictionary<string, Material[]> LerCoresEmbutidas(ModelImporter importador,
            string pacote, Shader shader)
        {
            string caminho = importador.assetPath;
            var resultado = new Dictionary<string, Material[]>();
            try
            {
                // None não disponibiliza materiais em LoadAllAssetsAtPath. Lemos os embutidos
                // temporariamente, sem extrair, e guardamos apenas referências aos novos Toon.
                importador.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importador.SaveAndReimport();
                var convertidos = new Dictionary<Material, Material>();
                foreach (Object objeto in AssetDatabase.LoadAllAssetsAtPath(caminho))
                {
                    if (!(objeto is Material original)) continue;
                    Color cor;
                    if (original.HasProperty("_Color")) cor = original.GetColor("_Color");
                    else if (original.HasProperty("_BaseColor")) cor = original.GetColor("_BaseColor");
                    else throw new InvalidOperationException($"[ImportarModelos] Material sem cor: {original.name} em {caminho}");
                    string nome = "Kenney_" + pacote + "_" + NomeSeguro(original.name);
                    convertidos.Add(original, CriarMaterial(nome, shader, cor, null));
                }
                var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
                if (modelo == null) throw new InvalidOperationException("[ImportarModelos] Modelo não carregado: " + caminho);
                foreach (Renderer desenho in modelo.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] originais = desenho.sharedMaterials;
                    var materiais = new Material[originais.Length];
                    for (int i = 0; i < originais.Length; i++)
                    {
                        if (originais[i] == null || !convertidos.TryGetValue(originais[i], out materiais[i]))
                            throw new InvalidOperationException($"[ImportarModelos] Cor embutida ausente em {caminho}, objeto {desenho.name}, material {i}.");
                    }
                    resultado.Add(ChaveDesenho(desenho, modelo.transform), materiais);
                }
            }
            finally
            {
                // Mesmo em caso de erro, o FBX termina sem importar/extrair materiais.
                importador = (ModelImporter)AssetImporter.GetAtPath(caminho);
                importador.materialImportMode = ModelImporterMaterialImportMode.None;
                importador.SaveAndReimport();
            }
            return resultado;
        }

        private static string NomeSeguro(string nome)
        {
            foreach (char caractere in Path.GetInvalidFileNameChars()) nome = nome.Replace(caractere, '_');
            return nome;
        }

        private static string ChaveDesenho(Renderer desenho, Transform raiz)
        {
            // Índices de irmãos também distinguem nós que têm o mesmo nome no FBX.
            string chave = desenho.GetType().Name;
            for (Transform t = desenho.transform; t != raiz; t = t.parent)
                chave = t.GetSiblingIndex() + "/" + chave;
            return chave;
        }

        private static Material CriarMaterial(string nome, Shader shader, Color cor, Texture2D textura, float suavidade = 0.1f)
        {
            string caminho = PastaMateriais + "/" + nome + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (material == null)
            {
                material = new Material(shader) { name = nome };
                AssetDatabase.CreateAsset(material, caminho);
            }
            material.shader = shader;
            material.SetTexture("_BaseMap", textura);
            material.SetColor("_BaseColor", cor);
            material.SetFloat("_Suavidade", suavidade);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// B1/B4: gera uma cópia remapeada do colormap.png da Kenney para flutuadores, barril e plástico,
        /// removendo azul e vermelho saturados sem alterar a paleta original de palmeiras e estações.
        /// </summary>
        private static Material CriarMaterialPaletaAjustada(string pacote, PaletaVisual paleta,
            string origemPaleta, string pastaPacote, Shader shader)
        {
            if (!File.Exists(origemPaleta))
                throw new FileNotFoundException("[ImportarModelos] Colormap ausente: " + origemPaleta, origemPaleta);

            string nomePaleta = paleta.ToString();
            string destinoTextura = pastaPacote + "/Textures/colormap_" + nomePaleta + ".png";
            CriarPasta(pastaPacote + "/Textures");

            byte[] bytesOrigem = File.ReadAllBytes(origemPaleta);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            try
            {
                if (!tex.LoadImage(bytesOrigem))
                    throw new InvalidOperationException("[ImportarModelos] Falha ao ler " + origemPaleta);

                Color[] pixels = tex.GetPixels();
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = TransformarCorPaleta(pixels[i], paleta);
                tex.SetPixels(pixels);
                tex.Apply(false, false);

                string absoluto = Path.Combine(Application.dataPath, "..", destinoTextura);
                File.WriteAllBytes(absoluto, tex.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }

            AssetDatabase.ImportAsset(destinoTextura, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            var importador = AssetImporter.GetAtPath(destinoTextura) as TextureImporter;
            if (importador != null)
            {
                importador.textureType = TextureImporterType.Default;
                importador.sRGBTexture = true;
                importador.wrapMode = TextureWrapMode.Clamp;
                importador.filterMode = FilterMode.Bilinear;
                importador.mipmapEnabled = true;
                importador.alphaSource = TextureImporterAlphaSource.None;
                importador.textureCompression = TextureImporterCompression.Compressed;

                TextureImporterPlatformSettings android = importador.GetPlatformTextureSettings("Android");
                android.overridden = true;
                android.maxTextureSize = 256;
                android.format = TextureImporterFormat.ASTC_6x6;
                android.textureCompression = TextureImporterCompression.Compressed;
                importador.SetPlatformTextureSettings(android);
                importador.SaveAndReimport();
            }

            var textura = AssetDatabase.LoadAssetAtPath<Texture2D>(destinoTextura);
            if (textura == null)
                throw new InvalidOperationException("[ImportarModelos] Não foi possível carregar " + destinoTextura);
            return CriarMaterial("Kenney_" + pacote + "_" + nomePaleta, shader, Color.white, textura, 0.08f);
        }

        private static Color TransformarCorPaleta(Color c, PaletaVisual paleta)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            // Preserva pretos puros de áreas não usadas da textura.
            if (v < 0.03f) return c;

            bool ehAzulado = h >= 0.48f && h <= 0.84f && s >= 0.06f;
            bool ehVermelhoLaranja = (h < 0.14f || h > 0.90f) && s >= 0.14f;
            bool ehVerde = h >= 0.24f && h < 0.48f && s >= 0.10f;

            switch (paleta)
            {
                case PaletaVisual.BarrilMadeira:
                    // Aros azulados do pirate-kit viram ferro escuro/ferrugem escura; madeira fica quente e natural.
                    if (ehAzulado)
                        return ComAlfa(Color.HSVToRGB(0.06f, 0.14f, Mathf.Clamp(v * 0.38f, 0.12f, 0.26f)), c.a);
                    if (ehVermelhoLaranja)
                        return ComAlfa(Color.HSVToRGB(Mathf.Lerp(h, 0.075f, 0.45f), Mathf.Clamp(s * 0.84f, 0.24f, 0.54f), Mathf.Clamp(v * 0.96f, 0.28f, 0.78f)), c.a);
                    return ComAlfa(Color.HSVToRGB(h, s * 0.55f, v), c.a);

                case PaletaVisual.PlasticoClaro:
                    // Garrafa em plástico claro esverdeado/bege legível de longe sobre o mar azul, tampa em madeira/bege.
                    if (ehVerde || ehAzulado)
                        return ComAlfa(Color.HSVToRGB(0.45f, 0.16f, Mathf.Clamp(v * 1.12f, 0.68f, 0.88f)), c.a);
                    if (ehVermelhoLaranja)
                        return ComAlfa(Color.HSVToRGB(0.085f, Mathf.Clamp(s * 0.58f, 0.16f, 0.34f), Mathf.Clamp(v * 0.95f, 0.36f, 0.74f)), c.a);
                    return ComAlfa(Color.HSVToRGB(0.11f, Mathf.Min(s, 0.12f), Mathf.Clamp(v * 1.05f, 0.55f, 0.90f)), c.a);

                case PaletaVisual.FlutuadorMadeira:
                    // Barril de madeira apagada/curtida pela água, com aros em ferro escuro apagado (sem azul).
                    if (ehAzulado)
                        return ComAlfa(Color.HSVToRGB(0.06f, 0.12f, Mathf.Clamp(v * 0.42f, 0.16f, 0.30f)), c.a);
                    if (ehVermelhoLaranja)
                        return ComAlfa(Color.HSVToRGB(Mathf.Lerp(h, 0.075f, 0.50f), Mathf.Min(s * 0.50f, 0.30f), Mathf.Clamp(v * 0.84f, 0.24f, 0.62f)), c.a);
                    return ComAlfa(Color.HSVToRGB(h, s * 0.40f, v * 0.86f), c.a);

                case PaletaVisual.FlutuadorFerrugem:
                    // Tambor vermelho+azul do survival-kit vira ferrugem apagada com faixas bege/metal gasto.
                    if (ehVermelhoLaranja)
                        return ComAlfa(Color.HSVToRGB(0.055f, Mathf.Clamp(s * 0.50f, 0.20f, 0.36f), Mathf.Clamp(v * 0.68f, 0.26f, 0.55f)), c.a);
                    if (ehAzulado)
                        return ComAlfa(Color.HSVToRGB(0.085f, 0.16f, Mathf.Clamp(v * 0.78f, 0.36f, 0.62f)), c.a);
                    return ComAlfa(Color.HSVToRGB(h, s * 0.38f, v * 0.82f), c.a);

                case PaletaVisual.FlutuadorAzulFosco:
                    // Variante em azul-acinzentado bem discreto com faixas bege-cinza (sem azul saturado).
                    if (ehVermelhoLaranja)
                        return ComAlfa(Color.HSVToRGB(0.56f, Mathf.Clamp(s * 0.30f, 0.14f, 0.23f), Mathf.Clamp(v * 0.64f, 0.28f, 0.54f)), c.a);
                    if (ehAzulado)
                        return ComAlfa(Color.HSVToRGB(0.10f, 0.12f, Mathf.Clamp(v * 0.82f, 0.44f, 0.68f)), c.a);
                    return ComAlfa(Color.HSVToRGB(0.56f, Mathf.Min(s * 0.25f, 0.16f), v * 0.82f), c.a);

                case PaletaVisual.FlutuadorBege:
                    // Caixote em madeira bege/areia envelhecida, detalhes em ferro escuro apagado.
                    if (ehAzulado)
                        return ComAlfa(Color.HSVToRGB(0.07f, 0.12f, Mathf.Clamp(v * 0.45f, 0.18f, 0.34f)), c.a);
                    if (ehVermelhoLaranja)
                        return ComAlfa(Color.HSVToRGB(Mathf.Lerp(h, 0.095f, 0.65f), Mathf.Clamp(s * 0.44f, 0.14f, 0.28f), Mathf.Clamp(v * 1.04f, 0.38f, 0.74f)), c.a);
                    return ComAlfa(Color.HSVToRGB(0.095f, Mathf.Min(s * 0.35f, 0.20f), Mathf.Clamp(v * 0.92f, 0.32f, 0.72f)), c.a);

                default:
                    return c;
            }
        }

        private static Color ComAlfa(Color cor, float alfa)
        {
            cor.a = alfa;
            return cor;
        }

        private static void CriarPrefab(Modelo entrada, string caminhoModelo, Material materialPacote,
            Dictionary<string, Material[]> cores)
        {
            GameObject fonte = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoModelo);
            if (fonte == null) throw new InvalidOperationException("[ImportarModelos] Modelo não carregado: " + caminhoModelo);
            var raiz = new GameObject(entrada.Id);
            try
            {
                // Instância comum: o prefab guarda os Toon, sem depender dos materiais do FBX.
                GameObject modelo = Object.Instantiate(fonte, raiz.transform, false);
                modelo.name = entrada.Arquivo;
                modelo.transform.localPosition = Vector3.zero;
                modelo.transform.localRotation = Quaternion.Euler(entrada.Rotacao) * modelo.transform.localRotation;
                Renderer[] desenhos = modelo.GetComponentsInChildren<Renderer>(true);
                foreach (Renderer desenho in desenhos)
                {
                    var filtro = desenho.GetComponent<MeshFilter>();
                    Mesh malha = filtro != null ? filtro.sharedMesh : (desenho as SkinnedMeshRenderer)?.sharedMesh;
                    if (malha == null || malha.subMeshCount == 0)
                        throw new InvalidOperationException("[ImportarModelos] Objeto sem malha: " + caminhoModelo + "/" + desenho.name);
                    Material[] materiais;
                    if (materialPacote != null)
                    {
                        materiais = new Material[malha.subMeshCount];
                        for (int i = 0; i < materiais.Length; i++) materiais[i] = materialPacote;
                    }
                    else if (!cores.TryGetValue(ChaveDesenho(desenho, modelo.transform), out materiais)
                        || materiais.Length != malha.subMeshCount)
                        throw new InvalidOperationException("[ImportarModelos] Materiais não correspondem à malha: " + caminhoModelo + "/" + desenho.name);
                    desenho.sharedMaterials = materiais;
                    desenho.shadowCastingMode = ShadowCastingMode.On;
                    desenho.receiveShadows = true;
                }

                Bounds limites = Medir(desenhos, caminhoModelo);
                float maiorDimensao = Mathf.Max(limites.size.x, limites.size.y, limites.size.z);
                if (maiorDimensao <= 0f || float.IsNaN(maiorDimensao) || float.IsInfinity(maiorDimensao))
                    throw new InvalidOperationException("[ImportarModelos] Dimensões inválidas: " + caminhoModelo);
                modelo.transform.localScale *= entrada.Tamanho / maiorDimensao;
                limites = Medir(desenhos, caminhoModelo);
                Vector3 apoio = limites.center;
                if (entrada.Categoria != "Itens") apoio.y = limites.min.y;
                apoio.y -= entrada.DeslocamentoY;
                modelo.transform.position -= apoio;

                string pasta = PastaPrefabs + "/" + entrada.Categoria;
                CriarPasta(pasta);
                string destino = pasta + "/" + entrada.Id + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(raiz, destino, out bool sucesso);
                if (!sucesso) throw new InvalidOperationException("[ImportarModelos] Falha ao salvar " + destino);
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static Bounds Medir(Renderer[] desenhos, string caminho)
        {
            if (desenhos.Length == 0) throw new InvalidOperationException("[ImportarModelos] Modelo sem Renderer: " + caminho);
            Bounds limites = desenhos[0].bounds;
            for (int i = 1; i < desenhos.Length; i++) limites.Encapsulate(desenhos[i].bounds);
            return limites;
        }
    }
}
