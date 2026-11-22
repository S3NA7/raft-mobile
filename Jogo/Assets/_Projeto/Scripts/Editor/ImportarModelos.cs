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

        private readonly struct Modelo
        {
            public readonly string Id, Categoria, Pacote, Arquivo;
            public readonly float Tamanho;
            public readonly Vector3 Rotacao;

            public Modelo(string id, string categoria, string pacote, string arquivo,
                float tamanho, Vector3 rotacao = default)
            {
                Id = id;
                Categoria = categoria;
                Pacote = pacote;
                Arquivo = arquivo;
                Tamanho = tamanho;
                Rotacao = rotacao;
            }
        }

        // Tamanho = maior dimensão em metros, já com a rotação extra aplicada.
        // Edite esta tabela para trocar um modelo ou ajustar sua apresentação.
        private static readonly Modelo[] Modelos =
        {
            new Modelo("tabua", "Itens", "survival-kit", "resource-planks", 1.25f),
            new Modelo("plastico", "Itens", "survival-kit", "bottle-large", 0.55f),
            new Modelo("barril", "Itens", "pirate-kit", "barrel", 0.95f),
            new Modelo("pedra", "Itens", "survival-kit", "resource-stone", 0.45f),
            new Modelo("peca_motor", "Itens", "survival-kit", "metal-panel-screws", 0.5f),
            new Modelo("copo", "Itens", "food-kit", "cup", 0.22f),
            new Modelo("copo_agua", "Itens", "food-kit", "glass", 0.22f),
            new Modelo("peixe_cru", "Itens", "food-kit", "fish", 0.5f),
            new Modelo("peixe_assado", "Itens", "food-kit", "fish", 0.5f),
            new Modelo("carne_tubarao", "Itens", "food-kit", "meat-raw", 0.35f),
            new Modelo("carne_tubarao_assada", "Itens", "food-kit", "meat-cooked", 0.35f),
            new Modelo("coco", "Itens", "food-kit", "coconut", 0.3f),
            new Modelo("folha", "Itens", "nature-kit", "grass_leafsLarge", 0.95f),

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

            new Modelo("barril_deitado", "Flutuadores", "pirate-kit", "barrel", 1f, new Vector3(0f, 0f, 90f)),
            new Modelo("barril_survival", "Flutuadores", "survival-kit", "barrel", 1f, new Vector3(0f, 0f, 90f)),
            new Modelo("caixote", "Flutuadores", "pirate-kit", "crate", 0.9f),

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
                CriarPrefab(modelo, caminhoModelo, materialPacote, coresPorModelo[caminhoModelo]);
                quantidade++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[ImportarModelos] {quantidade} prefabs");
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

        private static Material CriarMaterial(string nome, Shader shader, Color cor, Texture2D textura)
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
            material.SetFloat("_Suavidade", 0.1f);
            EditorUtility.SetDirty(material);
            return material;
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
