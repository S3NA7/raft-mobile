using System;
using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;
using Jogo.Mundo;
using Jogo.Mundo.Savana;
using Jogo.Progressao;
using Jogo.Puzzles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Fase E5 — Ilha Savana (GDD seções 0.2, 7.2, 8, 9 e 25):
    /// Editor determinístico e compatível com batchmode que gera:
    /// 1. Prefabs em <c>Resources/Modelos/Savana/</c> a partir dos 20 FBX do Blender (material CorDeVertice / Jogo/Toon, colisores simples);
    /// 2. 11 itens (<c>ItemDefinicao</c> v2 em <c>Resources/Itens/</c>) e a receita <c>receita_tocha</c> em <c>Resources/Receitas/</c>;
    /// 3. Terreno seco e dourado (<c>GerarTerrenoSavana</c>) e a cena aditiva "muda" <c>Cenas/Ilha_Savana.unity</c>
    ///    com <see cref="RaizIlha"/>, ativação em lotes, zonas de calor/sombra, puzzles "Os três totens" e "Baú enterrado",
    ///    5 colecionáveis (pistas e artefatos) e recursos exclusivos (≤ 60 mil triângulos);
    /// 4. <see cref="BiomaDefinicao"/> "savana" em <c>Resources/Biomas/savana.asset</c>;
    /// 5. Inclusão de <c>Ilha_Savana.unity</c> no <see cref="EditorBuildSettings"/> preservando as demais cenas.
    ///
    /// Uso pelo terminal:
    ///   ferramentas\rodar-no-unity.ps1 -Metodo Jogo.Ferramentas.MontarIlhaSavana.Montar
    /// </summary>
    public static class MontarIlhaSavana
    {
        private const string Marca = "[MontarIlhaSavana]";
        private const string Raiz = "Assets/_Projeto";

        public const string CaminhoCena = Raiz + "/Cenas/Ilha_Savana.unity";
        private const string PastaModelosFbx = Raiz + "/Modelos/Savana";
        private const string PastaModelosCeuFbx = Raiz + "/Modelos/Ceu";
        private const string PastaPrefabs = Raiz + "/Resources/Modelos/Savana";
        private const string PastaMateriais = Raiz + "/Materiais/Savana";
        private const string PastaItens = Raiz + "/Resources/Itens";
        private const string PastaReceitas = Raiz + "/Resources/Receitas";
        private const string PastaBiomas = Raiz + "/Resources/Biomas";

        private const string CaminhoMatCorVertice = Raiz + "/Materiais/CorDeVertice.mat";
        private const string CaminhoMatTerreno = PastaMateriais + "/TerrenoSavana.mat";
        private const string CaminhoMatBrilho = PastaMateriais + "/BrilhoSavana.mat";
        private const string CaminhoBioma = PastaBiomas + "/savana.asset";

        private const string CaminhoMalhaMarca = PastaModelosFbx + "/MarcaArvoreSavana.asset";
        private const string CaminhoMalhaMadeiraSeca = PastaModelosFbx + "/MadeiraSecaSavana.asset";
        private const string CaminhoMalhaFibra = PastaModelosFbx + "/FibraSavana.asset";
        private const string CaminhoMalhaTracoOrdem = PastaModelosFbx + "/TracoOrdemSavana.asset";

        private const int LimiteTriangulos = 60000;

        private enum TipoColisorPrefab
        {
            Nenhum,
            CapsulaBaoba,
            CapsulaArvoreSeca,
            CaixaAjustada,
            CaixaTotem,
            CaixaPintura,
            CaixaMonte,
            CaixaBau
        }

        private readonly struct SpecFbx
        {
            public readonly string Nome;
            public readonly TipoColisorPrefab Colisor;
            public readonly bool Sombra;

            public SpecFbx(string nome, TipoColisorPrefab colisor, bool sombra = true)
            {
                Nome = nome;
                Colisor = colisor;
                Sombra = sombra;
            }
        }

        private static readonly SpecFbx[] ModelosSavana =
        {
            new SpecFbx("Baoba_A", TipoColisorPrefab.CapsulaBaoba),
            new SpecFbx("Baoba_B", TipoColisorPrefab.CapsulaBaoba),
            new SpecFbx("ArvoreSeca_A", TipoColisorPrefab.CapsulaArvoreSeca),
            new SpecFbx("ArvoreSeca_B", TipoColisorPrefab.CapsulaArvoreSeca),
            new SpecFbx("CapimSeco_A", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("CapimSeco_B", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("Rocha_A", TipoColisorPrefab.CaixaAjustada),
            new SpecFbx("Rocha_B", TipoColisorPrefab.CaixaAjustada),
            new SpecFbx("Rocha_C", TipoColisorPrefab.CaixaAjustada),
            new SpecFbx("Totem", TipoColisorPrefab.CaixaTotem),
            new SpecFbx("PedraSimbolo_Sol", TipoColisorPrefab.Nenhum),
            new SpecFbx("PedraSimbolo_Lua", TipoColisorPrefab.Nenhum),
            new SpecFbx("PedraSimbolo_Onda", TipoColisorPrefab.Nenhum),
            new SpecFbx("PinturaRupestre", TipoColisorPrefab.CaixaPintura),
            new SpecFbx("MonteDeTerra", TipoColisorPrefab.CaixaMonte),
            new SpecFbx("Bau_Base", TipoColisorPrefab.CaixaBau),
            new SpecFbx("Bau_Tampa", TipoColisorPrefab.Nenhum),
            new SpecFbx("Pa", TipoColisorPrefab.Nenhum),
            new SpecFbx("Tocha", TipoColisorPrefab.Nenhum),
            new SpecFbx("FrutaSeca", TipoColisorPrefab.Nenhum),
        };

        [MenuItem("Jogo/Montar Ilha Savana (E5)", priority = 53)]
        public static void MontarMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Montar();
        }

        /// <summary>Monta prefabs, itens, receita, terreno, cena Ilha_Savana.unity, bioma e Build Settings.</summary>
        public static void Montar()
        {
            Shader shaderToon = Shader.Find("Jogo/Toon")
                ?? AssetDatabase.LoadAssetAtPath<Shader>(Raiz + "/Shaders/Toon.shader");
            if (shaderToon == null)
                throw new InvalidOperationException($"{Marca} Shader 'Jogo/Toon' não encontrado.");

            Shader shaderEmissivo = Shader.Find("Jogo/Emissivo")
                ?? AssetDatabase.LoadAssetAtPath<Shader>(Raiz + "/Shaders/Emissivo.shader");
            if (shaderEmissivo == null)
                throw new InvalidOperationException($"{Marca} Shader 'Jogo/Emissivo' não encontrado.");

            GarantirPasta(Raiz + "/Cenas");
            GarantirPasta(PastaPrefabs);
            GarantirPasta(PastaMateriais);
            GarantirPasta(PastaItens);
            GarantirPasta(PastaReceitas);
            GarantirPasta(PastaBiomas);

            // 1. Materiais compartilhados
            Material matCorVertice = ObterMaterialCorDeVertice(shaderToon);
            Material matTerreno = ObterMaterialTerreno(shaderToon);
            Material matBrilho = ObterMaterialBrilho(shaderEmissivo);

            // 2. Prefabs dos 20 FBX da Savana + extras low-poly + pistola/cartucho (se existirem em Modelos/Ceu)
            int prefabsFeitos = MontarPrefabsSavana(matCorVertice);
            CriarPrefabsAuxiliares(matCorVertice);
            MontarPrefabOpcionalCeu("PistolaSinalizadora", matCorVertice);
            MontarPrefabOpcionalCeu("Cartucho", matCorVertice);

            // 3. Itens (ItemDefinicao v2) e Receita da Tocha
            CriarItensEReceitaSavana();

            // 4. Malha do terreno da Savana
            GerarTerrenoSavana.Gerar();

            // 5. BiomaDefinicao "savana"
            CriarBiomaSavana();

            AssetDatabase.SaveAssets();

            // 6. Cena aditiva Ilha_Savana.unity
            MontarCenaAditiva(matTerreno, matBrilho);

            // 7. Build Settings (preservando as cenas já existentes)
            AdicionarCenaNaBuild(CaminhoCena);

            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} Concluído: {prefabsFeitos} prefabs FBX em {PastaPrefabs}, itens/receita, bioma {CaminhoBioma} e cena {CaminhoCena}.");
        }

        // ==================== 1. Prefabs dos FBX ====================

        private static int MontarPrefabsSavana(Material matCorVertice)
        {
            int feitos = 0;
            for (int i = 0; i < ModelosSavana.Length; i++)
            {
                SpecFbx spec = ModelosSavana[i];
                string caminhoFbx = PastaModelosFbx + "/" + spec.Nome + ".fbx";
                ConfigurarImportadorFbx(caminhoFbx);

                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
                if (fbx == null)
                    throw new InvalidOperationException($"{Marca} FBX ausente: {caminhoFbx}");

                var raiz = new GameObject(spec.Nome);
                try
                {
                    GameObject corpo = Object.Instantiate(fbx, raiz.transform, false);
                    corpo.name = "Malha";
                    corpo.transform.localPosition = Vector3.zero;
                    corpo.transform.localRotation = Quaternion.identity;
                    corpo.transform.localScale = Vector3.one;

                    foreach (Collider c in corpo.GetComponentsInChildren<Collider>(true))
                        Object.DestroyImmediate(c);

                    foreach (MeshRenderer desenho in corpo.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var filtro = desenho.GetComponent<MeshFilter>();
                        int slots = filtro != null && filtro.sharedMesh != null && filtro.sharedMesh.subMeshCount > 0
                            ? filtro.sharedMesh.subMeshCount
                            : Math.Max(1, desenho.sharedMaterials.Length);
                        var mats = new Material[slots];
                        for (int m = 0; m < slots; m++) mats[m] = matCorVertice;
                        desenho.sharedMaterials = mats;
                        desenho.shadowCastingMode = spec.Sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                        desenho.receiveShadows = true;
                    }

                    AplicarColisorSimples(raiz, spec.Colisor);
                    LimparFlagsStatic(raiz);

                    string destino = PastaPrefabs + "/" + spec.Nome + ".prefab";
                    PrefabUtility.SaveAsPrefabAsset(raiz, destino, out bool ok);
                    if (!ok) throw new InvalidOperationException($"{Marca} Falha ao salvar {destino}");
                    feitos++;
                }
                finally
                {
                    Object.DestroyImmediate(raiz);
                }
            }
            return feitos;
        }

        private static void MontarPrefabOpcionalCeu(string nomeFbx, Material matCorVertice)
        {
            string caminhoFbx = PastaModelosCeuFbx + "/" + nomeFbx + ".fbx";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx) == null) return;
            ConfigurarImportadorFbx(caminhoFbx);
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
            if (fbx == null) return;

            var raiz = new GameObject(nomeFbx);
            try
            {
                GameObject corpo = Object.Instantiate(fbx, raiz.transform, false);
                corpo.name = "Malha";
                corpo.transform.localPosition = Vector3.zero;
                corpo.transform.localRotation = Quaternion.identity;
                corpo.transform.localScale = Vector3.one;

                foreach (Collider c in corpo.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(c);

                foreach (MeshRenderer desenho in corpo.GetComponentsInChildren<MeshRenderer>(true))
                {
                    int slots = Math.Max(1, desenho.sharedMaterials.Length);
                    var mats = new Material[slots];
                    for (int m = 0; m < slots; m++) mats[m] = matCorVertice;
                    desenho.sharedMaterials = mats;
                    desenho.shadowCastingMode = ShadowCastingMode.On;
                    desenho.receiveShadows = true;
                }

                LimparFlagsStatic(raiz);
                PrefabUtility.SaveAsPrefabAsset(raiz, PastaPrefabs + "/" + nomeFbx + ".prefab");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static void ConfigurarImportadorFbx(string caminhoFbx)
        {
            var importador = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter;
            if (importador == null) return;

            bool mudou = importador.materialImportMode != ModelImporterMaterialImportMode.None
                || importador.importCameras
                || importador.importLights
                || importador.importAnimation
                || importador.animationType != ModelImporterAnimationType.None
                || importador.meshCompression != ModelImporterMeshCompression.Medium
                || importador.addCollider
                || importador.isReadable;

            if (!mudou) return;

            importador.globalScale = 1f;
            importador.useFileScale = true;
            importador.importCameras = false;
            importador.importLights = false;
            importador.importAnimation = false;
            importador.animationType = ModelImporterAnimationType.None;
            importador.materialImportMode = ModelImporterMaterialImportMode.None;
            importador.isReadable = false;
            importador.meshCompression = ModelImporterMeshCompression.Medium;
            importador.addCollider = false;
            importador.SaveAndReimport();
        }

        private static void AplicarColisorSimples(GameObject raiz, TipoColisorPrefab tipo)
        {
            switch (tipo)
            {
                case TipoColisorPrefab.CapsulaBaoba:
                    var capB = raiz.AddComponent<CapsuleCollider>();
                    capB.radius = 1.25f;
                    capB.height = 5.4f;
                    capB.center = new Vector3(0f, 2.7f, 0f);
                    break;

                case TipoColisorPrefab.CapsulaArvoreSeca:
                    var capA = raiz.AddComponent<CapsuleCollider>();
                    capA.radius = 0.30f;
                    capA.height = 3.6f;
                    capA.center = new Vector3(0f, 1.8f, 0f);
                    break;

                case TipoColisorPrefab.CaixaAjustada:
                    Bounds b = LimitesLocais(raiz);
                    var box = raiz.AddComponent<BoxCollider>();
                    box.center = b.center;
                    box.size = b.size * 0.84f;
                    break;

                case TipoColisorPrefab.CaixaTotem:
                    var boxT = raiz.AddComponent<BoxCollider>();
                    boxT.center = new Vector3(0f, 1.12f, 0f);
                    boxT.size = new Vector3(0.90f, 2.24f, 0.80f);
                    break;

                case TipoColisorPrefab.CaixaPintura:
                    var boxP = raiz.AddComponent<BoxCollider>();
                    boxP.center = new Vector3(0f, 0.74f, 0f);
                    boxP.size = new Vector3(2.26f, 1.48f, 0.44f);
                    break;

                case TipoColisorPrefab.CaixaMonte:
                    var boxM = raiz.AddComponent<BoxCollider>();
                    boxM.center = new Vector3(0f, 0.25f, 0f);
                    boxM.size = new Vector3(1.50f, 0.52f, 1.42f);
                    break;

                case TipoColisorPrefab.CaixaBau:
                    var boxBau = raiz.AddComponent<BoxCollider>();
                    boxBau.center = new Vector3(0f, 0.34f, 0f);
                    boxBau.size = new Vector3(0.94f, 0.68f, 0.60f);
                    break;
            }
        }

        /// <summary>
        /// Cria pequenos assets low-poly complementares com cor de vértice (salvos em disco, sem primitivas em runtime):
        /// marca de árvore da trilha do tesouro, feixe de madeira seca, feixe de fibra e tracinho de ordem (I/II/III).
        /// </summary>
        private static void CriarPrefabsAuxiliares(Material matCorVertice)
        {
            Mesh malhaMarca = SalvarMalhaAsset(CaminhoMalhaMarca, ConstruirMalhaMarcaArvore());
            SalvarPrefabDeMalha("MarcaArvore", malhaMarca, matCorVertice, sombra: false);

            Mesh malhaMadeira = SalvarMalhaAsset(CaminhoMalhaMadeiraSeca, ConstruirMalhaMadeiraSeca());
            SalvarPrefabDeMalha("MadeiraSeca", malhaMadeira, matCorVertice, sombra: true);

            Mesh malhaFibra = SalvarMalhaAsset(CaminhoMalhaFibra, ConstruirMalhaFibra());
            SalvarPrefabDeMalha("Fibra", malhaFibra, matCorVertice, sombra: false);

            Mesh malhaTraco = SalvarMalhaAsset(CaminhoMalhaTracoOrdem, ConstruirMalhaTracoOrdem());
            SalvarPrefabDeMalha("TracoOrdem", malhaTraco, matCorVertice, sombra: false);
        }

        private static void SalvarPrefabDeMalha(string nome, Mesh malha, Material mat, bool sombra)
        {
            var raiz = new GameObject(nome);
            try
            {
                raiz.AddComponent<MeshFilter>().sharedMesh = malha;
                var r = raiz.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
                LimparFlagsStatic(raiz);
                PrefabUtility.SaveAsPrefabAsset(raiz, PastaPrefabs + "/" + nome + ".prefab");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        // ==================== 2. Itens (v2) e Receita da Tocha ====================

        private static void CriarItensEReceitaSavana()
        {
            GameObject pSol = CarregarPrefabSavana("PedraSimbolo_Sol");
            GameObject pLua = CarregarPrefabSavana("PedraSimbolo_Lua");
            GameObject pOnda = CarregarPrefabSavana("PedraSimbolo_Onda");
            GameObject pPa = CarregarPrefabSavana("Pa");
            GameObject pTocha = CarregarPrefabSavana("Tocha");
            GameObject pFruta = CarregarPrefabSavana("FrutaSeca");
            GameObject pMadeira = CarregarPrefabSavana("MadeiraSeca");
            GameObject pFibra = CarregarPrefabSavana("Fibra");
            GameObject pPistola = AssetDatabase.LoadAssetAtPath<GameObject>(PastaPrefabs + "/PistolaSinalizadora.prefab");
            GameObject pCartucho = AssetDatabase.LoadAssetAtPath<GameObject>(PastaPrefabs + "/Cartucho.prefab");

            Sprite icSinalizador = AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/UI/Icones/ic_sinalizador.png");
            Sprite icPedra = AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/UI/Icones/ic_pedra.png");
            Sprite icTabua = AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/UI/Icones/ic_tabua.png");
            Sprite icCorda = AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/UI/Icones/ic_corda.png");

            // Os nomes batem exatamente com item.<id> em Resources/Textos/pt-BR.json (validado por TextosTestes).
            SalvarItem("pedra_sol", "Pedra do Sol", new Color(0.92f, 0.68f, 0.24f),
                CategoriaItem.Material, pilha: 3, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pSol, icone: icPedra);

            SalvarItem("pedra_lua", "Pedra da Lua", new Color(0.76f, 0.84f, 0.90f),
                CategoriaItem.Material, pilha: 3, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pLua, icone: icPedra);

            SalvarItem("pedra_onda", "Pedra da Onda", new Color(0.28f, 0.66f, 0.75f),
                CategoriaItem.Material, pilha: 3, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pOnda, icone: icPedra);

            ItemDefinicao itemPa = SalvarItem("pa", "Pá", new Color(0.68f, 0.52f, 0.34f),
                CategoriaItem.Ferramenta, pilha: 1, equipavel: true, ordemBarra: 25, acao: AcaoPrincipal.Nenhuma,
                prefab: pPa, icone: null);
            GarantirEfeito<EfeitoEquipar>(itemPa, "Efeito pa", null);

            ItemDefinicao itemTocha = SalvarItem("tocha", "Tocha", new Color(0.90f, 0.56f, 0.22f),
                CategoriaItem.Ferramenta, pilha: 1, equipavel: true, ordemBarra: 30, acao: AcaoPrincipal.Nenhuma,
                prefab: pTocha, icone: null);
            GarantirEfeito<EfeitoEquipar>(itemTocha, "Efeito tocha", null);

            ItemDefinicao itemBlueprint = SalvarItem("blueprint_tocha", "Projeto da tocha", new Color(0.86f, 0.76f, 0.50f),
                CategoriaItem.Receita, pilha: 1, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pTocha, icone: null);
            GarantirEfeito<EfeitoAprenderReceita>(itemBlueprint, "Efeito blueprint_tocha", e => e.receita = "tocha");

            ItemDefinicao itemFruta = SalvarItem("fruta_seca", "Fruta seca", new Color(0.76f, 0.44f, 0.24f),
                CategoriaItem.Alimento, pilha: 99, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pFruta, icone: null, fome: 18f, sede: 0f);
            GarantirEfeito<EfeitoComerBeber>(itemFruta, "Efeito fruta_seca", e => { e.fome = 18f; e.sede = 0f; });

            SalvarItem("madeira_seca", "Madeira seca", new Color(0.54f, 0.46f, 0.38f),
                CategoriaItem.Material, pilha: 99, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pMadeira, icone: icTabua);

            SalvarItem("fibra", "Fibra", new Color(0.82f, 0.68f, 0.36f),
                CategoriaItem.Material, pilha: 99, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pFibra, icone: icCorda);

            ItemDefinicao itemPistola = SalvarItem("pistola_sinalizadora", "Pistola sinalizadora", new Color(0.92f, 0.42f, 0.18f),
                CategoriaItem.Ferramenta, pilha: 1, equipavel: true, ordemBarra: 40, acao: AcaoPrincipal.Sinalizador,
                prefab: pPistola, icone: icSinalizador);
            GarantirEfeito<EfeitoEquipar>(itemPistola, "Efeito pistola_sinalizadora", null);

            SalvarItem("cartucho", "Cartucho sinalizador", new Color(0.86f, 0.26f, 0.22f),
                CategoriaItem.Material, pilha: 20, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pCartucho, icone: icSinalizador);

            // Receita da tocha (usa os recursos exclusivos da Savana; desbloqueada pelo blueprint_tocha)
            string caminhoReceita = PastaReceitas + "/receita_tocha.asset";
            var receita = AssetDatabase.LoadAssetAtPath<ReceitaDefinicao>(caminhoReceita);
            if (receita == null)
            {
                receita = ScriptableObject.CreateInstance<ReceitaDefinicao>();
                AssetDatabase.CreateAsset(receita, caminhoReceita);
            }
            receita.resultado = "tocha";
            receita.quantidade = 1;
            receita.ordem = 12;
            receita.precisaBlueprint = true; // só depois do puzzle dos três totens
            receita.ingredientes = new[]
            {
                new Ingrediente("madeira_seca", 2),
                new Ingrediente("fibra", 2),
            };
            EditorUtility.SetDirty(receita);
        }

        private static ItemDefinicao SalvarItem(string id, string nome, Color cor,
            CategoriaItem categoria, int pilha, bool equipavel, int ordemBarra, AcaoPrincipal acao,
            GameObject prefab, Sprite icone, float fome = 0f, float sede = 0f)
        {
            string caminho = PastaItens + "/" + id + ".asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemDefinicao>(caminho);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemDefinicao>();
                AssetDatabase.CreateAsset(item, caminho);
            }

            item.id = id;
            item.nome = nome;
            item.cor = cor;
            item.versaoDados = 2;
            item.categoria = categoria;
            item.pilhaMaxima = Mathf.Max(1, pilha);
            item.equipavel = equipavel;
            item.sempreDisponivel = false;
            item.ordemBarra = ordemBarra;
            item.acaoPrincipal = acao;
            item.fome = fome;
            item.sede = sede;
            item.sobraAoUsar = "";
            if (prefab != null) item.prefabVisual = prefab;

            // Tenta ícone específico ic_<id>.png primeiro; se não houver, usa o ícone informado.
            Sprite iconeProprio = AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/UI/Icones/ic_" + id + ".png");
            item.icone = iconeProprio != null ? iconeProprio : icone;

            EditorUtility.SetDirty(item);
            return item;
        }

        private static void GarantirEfeito<T>(ItemDefinicao item, string nomeEfeito, Action<T> configurar) where T : EfeitoItem
        {
            T efeito = null;
            if (item.efeitos != null && item.efeitos.Length == 1 && item.efeitos[0] is T existente)
            {
                efeito = existente;
            }
            else
            {
                // Remove sub-assets antigos de efeito para manter o asset limpo ao rodar novamente.
                string caminho = AssetDatabase.GetAssetPath(item);
                foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(caminho))
                {
                    if (sub is EfeitoItem antigo) Object.DestroyImmediate(antigo, allowDestroyingAssets: true);
                }
                efeito = ScriptableObject.CreateInstance<T>();
                efeito.name = nomeEfeito;
                AssetDatabase.AddObjectToAsset(efeito, item);
                item.efeitos = new EfeitoItem[] { efeito };
            }

            configurar?.Invoke(efeito);
            EditorUtility.SetDirty(efeito);
            EditorUtility.SetDirty(item);
        }

        // ==================== 3. BiomaDefinicao ====================

        private static void CriarBiomaSavana()
        {
            var bioma = AssetDatabase.LoadAssetAtPath<BiomaDefinicao>(CaminhoBioma);
            if (bioma == null)
            {
                bioma = ScriptableObject.CreateInstance<BiomaDefinicao>();
                AssetDatabase.CreateAsset(bioma, CaminhoBioma);
            }

            bioma.id = "savana";
            bioma.chaveNome = "bioma.savana";
            bioma.nivelMinimo = 3;
            bioma.preRequisitos = Array.Empty<string>();
            bioma.nomeCena = "Ilha_Savana";
            bioma.raioPraia = GerarTerrenoSavana.RaioPraiaMedio; // 22 m
            bioma.sobrescreverAmbiente = true;
            bioma.corNeblina = new Color(0.95f, 0.84f, 0.62f, 1f); // neblina dourada leve
            bioma.forcaAmbiente = 0.48f;
            bioma.calorBase = 1;
            bioma.recursos = new[] { "madeira_seca", "fibra", "fruta_seca" };
            bioma.puzzles = new[] { "savana/totens", "savana/bau_enterrado" };
            bioma.colecionaveis = new[]
            {
                "savana/pista_totens",
                "savana/pista_arvores",
                "savana/pista_caverna",
                "savana/artefato_estatua",
                "savana/artefato_pingente",
            };
            bioma.musica = "";

            EditorUtility.SetDirty(bioma);
        }

        // ==================== 4. Cena aditiva Ilha_Savana.unity ====================

        private static void MontarCenaAditiva(Material matTerreno, Material matBrilho)
        {
            Scene cena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Cena aditiva "muda" (GDD 0.2): sem câmera, luz, Volume, EventSystem nem RenderSettings próprios.
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.fog = false;

            // Recarrega assets do disco após abrir a cena nova.
            Mesh malhaTerreno = AssetDatabase.LoadAssetAtPath<Mesh>(GerarTerrenoSavana.CaminhoAssetMalha);
            matTerreno = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatTerreno);
            matBrilho = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatBrilho);

            var raizObj = new GameObject("Raiz IlhaSavana");
            var raizIlha = raizObj.AddComponent<RaizIlha>();
            raizIlha.idBioma = "savana";
            raizIlha.filhosPorQuadro = 3;

            Transform raiz = raizObj.transform;

            // 12 lotes filhos (ativados em lotes pelo RaizIlha sem travar no S24 FE).
            Transform loteTerreno = CriarLote(raiz, "Lote_01_Terreno_Calor");
            Transform loteBaobas = CriarLote(raiz, "Lote_02_Baobas_Sombras");
            Transform loteArvores = CriarLote(raiz, "Lote_03_ArvoresSecas_Trilha");
            Transform loteRochasNorte = CriarLote(raiz, "Lote_04_Rochas_Norte");
            Transform loteRochasSul = CriarLote(raiz, "Lote_05_Rochas_Sul");
            Transform loteCapimA = CriarLote(raiz, "Lote_06_Capim_A");
            Transform loteCapimB = CriarLote(raiz, "Lote_07_Capim_B");
            Transform lotePuzzleTotens = CriarLote(raiz, "Lote_08_Puzzle_Totens");
            Transform lotePuzzleBau = CriarLote(raiz, "Lote_09_Puzzle_Bau");
            Transform loteChaves = CriarLote(raiz, "Lote_10_Chaves_E_Pa");
            Transform loteColecionaveis = CriarLote(raiz, "Lote_11_Colecionaveis");
            Transform loteRecursos = CriarLote(raiz, "Lote_12_Recursos");

            MontarTerrenoECalor(loteTerreno, malhaTerreno, matTerreno);
            Vector2[] posBaobas = MontarBaobasESombras(loteBaobas);
            Vector2[] posArvoresSecas = MontarArvoresSecasEMarcas(loteArvores);
            MontarRochas(loteRochasNorte, loteRochasSul);
            MontarCapim(loteCapimA, loteCapimB, posBaobas);
            MontarPuzzleTresTotens(lotePuzzleTotens);
            MontarPuzzleBauEnterrado(lotePuzzleBau, matBrilho);
            MontarChavesEPa(loteChaves, matBrilho);
            MontarColecionaveis(loteColecionaveis, matBrilho);
            MontarRecursos(loteRecursos, posBaobas, posArvoresSecas);

            // Validação: zero Static, apenas 1 MeshCollider (no terreno) e orçamento ≤ 60.000 triângulos.
            ValidarELimparCena(raizObj, out int triangulosTotais, out int meshColliders);

            // Salva os lotes filhos desligados para o RaizIlha ligar em lotes sem travar (GDD 0.2).
            for (int i = 0; i < raiz.childCount; i++)
                raiz.GetChild(i).gameObject.SetActive(false);
            raizObj.SetActive(true);

            EditorSceneManager.SaveScene(cena, CaminhoCena);
            Debug.Log($"{Marca} Cena salva em {CaminhoCena}: {triangulosTotais} triângulos (limite {LimiteTriangulos}), " +
                      $"{raiz.childCount} lotes, {meshColliders} MeshCollider (só terreno), 0 Static.");
        }

        private static void MontarTerrenoECalor(Transform pai, Mesh malhaTerreno, Material matTerreno)
        {
            var terreno = new GameObject("Terreno_Savana");
            terreno.transform.SetParent(pai, false);
            terreno.AddComponent<MeshFilter>().sharedMesh = malhaTerreno;
            var renderer = terreno.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = matTerreno;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            // Malha de colisão só no terreno (GDD seção 24): o CharacterController caminha acompanhando o relevo.
            terreno.AddComponent<MeshCollider>().sharedMesh = malhaTerreno;

            // Zona de calor nível 1 cobrindo toda a ilha, aquecendo para nível 2 ao meio-dia (GDD seção 9).
            var zonaObj = new GameObject("ZonaCalor_Savana");
            zonaObj.transform.SetParent(pai, false);
            var caixa = zonaObj.AddComponent<BoxCollider>();
            caixa.isTrigger = true;
            caixa.center = new Vector3(0f, 6f, 0f);
            caixa.size = new Vector3(56f, 18f, 56f);

            var calor = zonaObj.AddComponent<ZonaCalor>();
            calor.nivel = 1;
            calor.esquentaAoMeioDia = true;
            calor.sombra = false;
        }

        private static Vector2[] MontarBaobasESombras(Transform pai)
        {
            (string modelo, Vector2 pos, float giro, float escala)[] baobas =
            {
                ("Baoba_A", new Vector2(-11.5f, -5.2f), 25f, 1.05f),  // Baobá oeste (sombra da Pedra da Lua)
                ("Baoba_B", new Vector2(7.8f, -7.8f), 140f, 1.00f),   // Baobá sudeste (perto da chegada)
                ("Baoba_A", new Vector2(6.8f, 10.8f), 220f, 0.96f),   // Baobá nordeste
                ("Baoba_B", new Vector2(-5.8f, 6.2f), 310f, 1.02f),   // Baobá centro-noroeste
                ("Baoba_A", new Vector2(14.0f, -2.5f), 75f, 0.92f),   // Baobá pé da colina leste
            };

            var posicoes = new Vector2[baobas.Length];
            for (int i = 0; i < baobas.Length; i++)
            {
                var b = baobas[i];
                posicoes[i] = b.pos;
                GameObject arvore = ColocarNoChao(pai, b.modelo, $"Baoba_{i + 1}", b.pos, b.giro, b.escala, afundar: 0.12f);

                // Zona de sombra embaixo da copa do baobá (alivia 1 nível de calor: GDD seção 7.2 e 9).
                var sombraObj = new GameObject($"Sombra_Baoba_{i + 1}");
                sombraObj.transform.SetParent(arvore.transform, false);
                sombraObj.transform.localPosition = Vector3.zero;
                var caixaSombra = sombraObj.AddComponent<BoxCollider>();
                caixaSombra.isTrigger = true;
                caixaSombra.center = new Vector3(0f, 2.3f, 0f);
                caixaSombra.size = new Vector3(7.4f, 4.8f, 7.4f);

                var zonaSombra = sombraObj.AddComponent<ZonaCalor>();
                zonaSombra.nivel = 0;
                zonaSombra.esquentaAoMeioDia = false;
                zonaSombra.sombra = true;
            }
            return posicoes;
        }

        private static Vector2[] MontarArvoresSecasEMarcas(Transform pai)
        {
            // 4 primeiras árvores formam a trilha marcada apontando até o MonteDeTerra em (-7.2, 12.2).
            Vector2 alvoTesouro = new Vector2(-7.2f, 12.2f);
            (string modelo, Vector2 pos, float giro, float escala, bool marcada)[] arvores =
            {
                ("ArvoreSeca_A", new Vector2(-4.5f, -11.5f), 15f, 1.05f, true),
                ("ArvoreSeca_B", new Vector2(-9.5f, -5.5f), 110f, 1.00f, true),
                ("ArvoreSeca_A", new Vector2(-12.5f, 1.5f), 205f, 1.02f, true),
                ("ArvoreSeca_B", new Vector2(-10.5f, 8.2f), 290f, 0.96f, true),

                // 5 árvores secas de ambientação distribuídas pela savana
                ("ArvoreSeca_A", new Vector2(11.0f, -11.0f), 45f, 0.95f, false),
                ("ArvoreSeca_B", new Vector2(15.2f, 5.4f), 170f, 1.05f, false),
                ("ArvoreSeca_A", new Vector2(-15.5f, 3.8f), 255f, 1.00f, false),
                ("ArvoreSeca_B", new Vector2(2.2f, 14.5f), 320f, 0.92f, false),
                ("ArvoreSeca_A", new Vector2(7.5f, 1.2f), 88f, 0.90f, false),
            };

            GameObject prefabMarca = CarregarPrefabSavana("MarcaArvore");
            var posicoes = new Vector2[arvores.Length];

            for (int i = 0; i < arvores.Length; i++)
            {
                var a = arvores[i];
                posicoes[i] = a.pos;
                ColocarNoChao(pai, a.modelo, $"ArvoreSeca_{i + 1}", a.pos, a.giro, a.escala, afundar: 0.08f);

                if (a.marcada)
                {
                    Vector2 proximo = i < 3 ? arvores[i + 1].pos : alvoTesouro;
                    Vector2 dir = (proximo - a.pos).normalized;
                    float anguloSeta = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;

                    var marca = (GameObject)PrefabUtility.InstantiatePrefab(prefabMarca, pai);
                    marca.name = $"MarcaTrilha_{i + 1}";
                    marca.transform.localPosition = new Vector3(a.pos.x, GerarTerrenoSavana.Altura(a.pos.x, a.pos.y) + 1.25f, a.pos.y);
                    marca.transform.localRotation = Quaternion.Euler(0f, anguloSeta, 0f);
                }
            }
            return posicoes;
        }

        private static void MontarRochas(Transform paiNorte, Transform paiSul)
        {
            (string modelo, Vector2 pos, float giro, float escala)[] rochas =
            {
                // Norte (emolduram o recanto do baú enterrado e a enseada da Pedra da Onda)
                ("Rocha_B", new Vector2(-9.6f, 13.8f), 25f, 1.15f),
                ("Rocha_A", new Vector2(-4.4f, 14.2f), 115f, 1.05f),
                ("Rocha_C", new Vector2(-6.2f, 15.8f), 200f, 1.00f),
                ("Rocha_A", new Vector2(3.0f, 17.5f), 40f, 1.10f),
                ("Rocha_B", new Vector2(6.8f, 16.2f), 155f, 1.05f),
                ("Rocha_C", new Vector2(10.8f, 12.6f), 280f, 1.10f),
                ("Rocha_A", new Vector2(-14.6f, 9.6f), 70f, 1.00f),
                ("Rocha_C", new Vector2(0.5f, 9.6f), 15f, 0.95f),

                // Sul e Colina Leste
                ("Rocha_B", new Vector2(14.8f, 1.8f), 60f, 1.25f),
                ("Rocha_A", new Vector2(13.0f, 6.2f), 190f, 1.10f),
                ("Rocha_C", new Vector2(9.2f, 4.4f), 310f, 0.90f),
                ("Rocha_A", new Vector2(14.5f, -9.8f), 85f, 1.05f),
                ("Rocha_C", new Vector2(-15.5f, -9.2f), 230f, 1.10f),
                ("Rocha_B", new Vector2(-16.8f, -1.8f), 125f, 1.05f),
                ("Rocha_C", new Vector2(4.2f, -14.8f), 340f, 0.88f),
                ("Rocha_A", new Vector2(-7.8f, -14.5f), 50f, 0.92f),
            };

            for (int i = 0; i < rochas.Length; i++)
            {
                var r = rochas[i];
                Transform destino = i < 8 ? paiNorte : paiSul;
                ColocarNoChao(destino, r.modelo, $"Rocha_{i + 1}", r.pos, r.giro, r.escala, afundar: 0.14f);
            }
        }

        private static void MontarCapim(Transform paiA, Transform paiB, Vector2[] posBaobas)
        {
            var sorteio = new System.Random(55101);
            int colocados = 0;
            const int Alvo = 54;

            for (int tentativa = 0; tentativa < 900 && colocados < Alvo; tentativa++)
            {
                float x = (float)(sorteio.NextDouble() * 38.0 - 19.0);
                float z = (float)(sorteio.NextDouble() * 38.0 - 19.0);
                float y = GerarTerrenoSavana.Altura(x, z);
                if (y < 0.85f) continue; // fora da praia baixa e da água

                // Deixa a clareira dos totens e o recanto do baú bem legíveis.
                if (new Vector2(x, z - 3.2f).sqrMagnitude < 25f) continue;
                if (new Vector2(x + 7.2f, z - 12.2f).sqrMagnitude < 6.25f) continue;

                // Evita brotar dentro dos troncos dos baobás.
                bool muitoPertoBaoba = false;
                for (int b = 0; b < posBaobas.Length; b++)
                {
                    if ((new Vector2(x, z) - posBaobas[b]).sqrMagnitude < 4.5f)
                    {
                        muitoPertoBaoba = true;
                        break;
                    }
                }
                if (muitoPertoBaoba) continue;

                string modelo = (colocados & 1) == 0 ? "CapimSeco_A" : "CapimSeco_B";
                float giro = (float)(sorteio.NextDouble() * 360.0);
                float escala = 0.85f + (float)(sorteio.NextDouble() * 0.45);
                Transform pai = colocados < Alvo / 2 ? paiA : paiB;
                ColocarNoChao(pai, modelo, $"Capim_{colocados + 1}", new Vector2(x, z), giro, escala, afundar: 0.04f);
                colocados++;
            }
        }

        // ---------- Puzzle 1: "Os três totens" (Sequência: Sol I -> Lua II -> Onda III) ----------

        private static void MontarPuzzleTresTotens(Transform pai)
        {
            var setor = new GameObject("Puzzle_TresTotens");
            setor.transform.SetParent(pai, false);

            // Pintura Rupestre no fundo norte da clareira, virada para o jogador (-Z).
            Vector2 posPintura = new Vector2(0f, 6.0f);
            GameObject pintura = ColocarNoChao(setor.transform, "PinturaRupestre", "PinturaRupestre", posPintura, 180f, 1.0f, afundar: 0.06f);
            pintura.AddComponent<InteragivelPinturaRupestre>();

            // 3 Totens em semicírculo voltados para o centro da clareira (I = Sol, II = Lua, III = Onda).
            (string nome, string idGatilho, string idItem, string prefabPedra, Vector2 pos, float giro, int ordem)[] specs =
            {
                ("Totem_I_Sol",  "savana/totens/sol",  "pedra_sol",  "PedraSimbolo_Sol",  new Vector2(-3.2f, 2.8f), 152f, 1),
                ("Totem_II_Lua", "savana/totens/lua",  "pedra_lua",  "PedraSimbolo_Lua",  new Vector2(0.0f,  1.8f), 180f, 2),
                ("Totem_III_Onda","savana/totens/onda","pedra_onda", "PedraSimbolo_Onda", new Vector2(3.2f,  2.8f), 208f, 3),
            };

            GameObject prefabTraco = CarregarPrefabSavana("TracoOrdem");
            var gatilhos = new GatilhoEncaixe[specs.Length];

            for (int i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                GameObject totem = ColocarNoChao(setor.transform, "Totem", s.nome, s.pos, s.giro, 1.0f, afundar: 0.05f);

                // Pedra-símbolo encaixada na cavidade exata do Totem.fbx: localPosition = (0, 1.15, 0.23).
                GameObject pedraEncaixada = (GameObject)PrefabUtility.InstantiatePrefab(CarregarPrefabSavana(s.prefabPedra), totem.transform);
                pedraEncaixada.name = "PedraEncaixada";
                pedraEncaixada.transform.localPosition = new Vector3(0f, 1.15f, 0.23f);
                pedraEncaixada.transform.localRotation = Quaternion.identity;
                pedraEncaixada.SetActive(false);

                // Tracinhos I, II, III na base frontal (+Z) do totem reforçando a leitura da PinturaRupestre.
                for (int t = 0; t < s.ordem; t++)
                {
                    float offsetX = (t - (s.ordem - 1) * 0.5f) * 0.11f;
                    var traco = (GameObject)PrefabUtility.InstantiatePrefab(prefabTraco, totem.transform);
                    traco.name = $"MarcaOrdem_{t + 1}";
                    traco.transform.localPosition = new Vector3(offsetX, 0.52f, 0.34f);
                    traco.transform.localRotation = Quaternion.identity;
                }

                // RequireComponent adiciona InteragivelPuzzle automaticamente.
                var encaixe = totem.AddComponent<GatilhoEncaixe>();
                ConfigurarGatilhoEncaixe(encaixe, s.idGatilho, s.idItem, valorAlvo: 1, consumirItem: false, pedraEncaixada);
                gatilhos[i] = encaixe;
            }

            // Recompensas: blueprint da tocha (+ consome as 3 pedras só após resolver!) + 150 XP (FontesXP.Puzzle).
            var recBlueprint = setor.AddComponent<RecompensaDarBlueprint>();
            ConfigurarRecompensaBlueprint(recBlueprint, "tocha", "blueprint_tocha", aprenderNaHora: true,
                new[] { "pedra_sol", "pedra_lua", "pedra_onda" });

            var recXP = setor.AddComponent<RecompensaDarXP>();
            ConfigurarDarXP(recXP, 150, FontesXP.Puzzle);

            var controlador = setor.AddComponent<ControladorPuzzle>();
            ConfigurarControlador(
                controlador,
                "savana/totens",
                "savana",
                TipoCondicaoPuzzle.Sequencia,
                new (Gatilho, int)[] { (gatilhos[0], 1), (gatilhos[1], 1), (gatilhos[2], 1) },
                new RecompensaPuzzle[] { recBlueprint, recXP },
                reiniciarAoErrar: true);
        }

        // ---------- Puzzle 2: "Baú enterrado" (Usar com a pá no MonteDeTerra -> abre Baú) ----------

        private static void MontarPuzzleBauEnterrado(Transform pai, Material matBrilho)
        {
            var setor = new GameObject("Puzzle_BauEnterrado");
            setor.transform.SetParent(pai, false);

            Vector2 posTesouro = new Vector2(-7.2f, 12.2f);
            float giroTesouro = 155f; // voltado para quem chega seguindo a última árvore marcada

            // Monte de terra (interação com "pa", sem consumir a ferramenta).
            GameObject monte = ColocarNoChao(setor.transform, "MonteDeTerra", "MonteDeTerra", posTesouro, giroTesouro, 1.0f, afundar: 0.06f);
            var gatilhoCavar = monte.AddComponent<GatilhoEncaixe>();
            ConfigurarGatilhoEncaixe(gatilhoCavar, "savana/bau_enterrado/monte", "pa", valorAlvo: 1, consumirItem: false, visualEncaixado: null);

            // Baú desenterrado (Base + Tampa na dobradiça (0, 0.42, -0.28) + brilho interno), nasce desativado.
            GameObject bau = ColocarNoChao(setor.transform, "Bau_Base", "Bau_Tesouro", posTesouro, giroTesouro, 1.0f, afundar: 0.04f);
            GameObject tampa = (GameObject)PrefabUtility.InstantiatePrefab(CarregarPrefabSavana("Bau_Tampa"), bau.transform);
            tampa.name = "Bau_Tampa";
            tampa.transform.localPosition = new Vector3(0f, 0.42f, -0.28f);
            tampa.transform.localRotation = Quaternion.identity;

            GameObject brilhoInterno = CriarEsferaBrilho(bau.transform, "BrilhoTesouro", new Vector3(0f, 0.36f, 0f), 0.28f, matBrilho);
            if (brilhoInterno != null) brilhoInterno.SetActive(false);
            bau.SetActive(false);

            // Recompensas em ordem: esconde o monte -> mostra o baú -> anima tampa e dá pistola + 2 cartuchos -> 150 XP.
            var recEsconderMonte = setor.AddComponent<RecompensaAtivarObjeto>();
            ConfigurarAtivarObjetos(recEsconderMonte, new[] { monte }, estadoAtivo: false);

            var recMostrarBau = setor.AddComponent<RecompensaAtivarObjeto>();
            ConfigurarAtivarObjetos(recMostrarBau, new[] { bau }, estadoAtivo: true);

            var recAbrirBau = setor.AddComponent<RecompensaAbrirBau>();
            ConfigurarAbrirBau(recAbrirBau, tampa.transform, new Vector3(-85f, 0f, 0f), brilhoInterno,
                new (string, int)[]
                {
                    ("pistola_sinalizadora", 1),
                    ("cartucho", 2),
                });

            var recXP = setor.AddComponent<RecompensaDarXP>();
            ConfigurarDarXP(recXP, 150, FontesXP.Puzzle);

            var controlador = setor.AddComponent<ControladorPuzzle>();
            ConfigurarControlador(
                controlador,
                "savana/bau_enterrado",
                "savana",
                TipoCondicaoPuzzle.Todas,
                new (Gatilho, int)[] { (gatilhoCavar, 1) },
                new RecompensaPuzzle[] { recEsconderMonte, recMostrarBau, recAbrirBau, recXP },
                reiniciarAoErrar: false);
        }

        // ---------- Chaves (3 pedras-símbolo) e Pá ----------

        private static void MontarChavesEPa(Transform pai, Material matBrilho)
        {
            // Pá cravada no chão perto da 1ª árvore marcada na chegada sul (fácil de encontrar).
            CriarColetavelIlha(pai, "Pa_Ilha", "savana/pa_inicial", "pa", 1, "Pa",
                new Vector2(-3.2f, -12.0f), alturaExtra: 0.48f, rotacao: new Vector3(12f, 35f, -162f),
                escala: 1.0f, matBrilho: matBrilho, alturaBrilho: 0.25f);

            // 3 Pedras-símbolo escondidas em pontos distintos e temáticos da ilha (brilho sutil a até 6 m).
            CriarColetavelIlha(pai, "Chave_PedraSol", "savana/chave_sol", "pedra_sol", 1, "PedraSimbolo_Sol",
                new Vector2(11.8f, 2.8f), alturaExtra: 0.18f, rotacao: new Vector3(-18f, 210f, 0f),
                escala: 1.15f, matBrilho: matBrilho, alturaBrilho: 0.22f);

            CriarColetavelIlha(pai, "Chave_PedraLua", "savana/chave_lua", "pedra_lua", 1, "PedraSimbolo_Lua",
                new Vector2(-12.2f, -4.4f), alturaExtra: 0.18f, rotacao: new Vector3(-16f, 45f, 0f),
                escala: 1.15f, matBrilho: matBrilho, alturaBrilho: 0.22f);

            CriarColetavelIlha(pai, "Chave_PedraOnda", "savana/chave_onda", "pedra_onda", 1, "PedraSimbolo_Onda",
                new Vector2(4.8f, 16.4f), alturaExtra: 0.18f, rotacao: new Vector3(-18f, 160f, 0f),
                escala: 1.15f, matBrilho: matBrilho, alturaBrilho: 0.22f);
        }

        // ---------- 5 Colecionáveis (3 Pistas + 2 Artefatos, contados no Diário) ----------

        private static void MontarColecionaveis(Transform pai, Material matBrilho)
        {
            (string nome, string id, TipoColecionavel tipo, string prefabModelo, Vector2 pos, float escala)[] lista =
            {
                ("Colecionavel_PistaTotens",    "savana/pista_totens",     TipoColecionavel.Pista,    "PedraSimbolo_Sol",  new Vector2(2.6f, -10.2f), 0.72f),
                ("Colecionavel_PistaArvores",   "savana/pista_arvores",    TipoColecionavel.Pista,    "MadeiraSeca",       new Vector2(-5.2f, 4.2f),  0.75f),
                ("Colecionavel_PistaCaverna",   "savana/pista_caverna",    TipoColecionavel.Pista,    "Tocha",             new Vector2(13.2f, 4.6f),  0.80f),
                ("Colecionavel_ArtefatoEstatua","savana/artefato_estatua", TipoColecionavel.Artefato, "Totem",             new Vector2(1.2f, 15.8f),  0.24f),
                ("Colecionavel_ArtefatoPingente","savana/artefato_pingente",TipoColecionavel.Artefato,"PedraSimbolo_Lua",  new Vector2(-15.2f, 3.2f), 0.75f),
            };

            for (int i = 0; i < lista.Length; i++)
            {
                var c = lista[i];
                var obj = new GameObject(c.nome);
                obj.transform.SetParent(pai, false);
                float y = GerarTerrenoSavana.Altura(c.pos.x, c.pos.y);
                obj.transform.localPosition = new Vector3(c.pos.x, y + 0.08f, c.pos.y);

                var colisor = obj.AddComponent<SphereCollider>();
                colisor.isTrigger = true;
                colisor.center = new Vector3(0f, 0.35f, 0f);
                colisor.radius = 1.1f;

                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(CarregarPrefabSavana(c.prefabModelo), obj.transform);
                visual.name = "Visual";
                visual.transform.localPosition = new Vector3(0f, 0.14f, 0f);
                visual.transform.localRotation = Quaternion.Euler(0f, i * 67f, 0f);
                visual.transform.localScale = Vector3.one * c.escala;
                foreach (Collider colFilho in visual.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(colFilho);

                GameObject brilho = CriarEsferaBrilho(obj.transform, "Brilho", new Vector3(0f, 0.50f, 0f), 0.22f, matBrilho);
                Renderer rendererBrilho = brilho != null ? brilho.GetComponent<Renderer>() : null;
                var comp = obj.AddComponent<Colecionavel>();
                ConfigurarColecionavel(comp, c.id, "savana", c.tipo, "colecionavel." + c.id,
                    idItemOuReceita: "", quantidade: 1, xp: 30, distanciaBrilho: 6f,
                    rendererBrilho: rendererBrilho, coletarPorProximidade: true);
            }
        }

        // ---------- Recursos exclusivos (fruta_seca, madeira_seca, fibra) ----------

        private static void MontarRecursos(Transform pai, Vector2[] posBaobas, Vector2[] posArvoresSecas)
        {
            // 5 frutas secas caídas ao pé dos 5 baobás
            for (int i = 0; i < posBaobas.Length; i++)
            {
                float ang = (i * 1.3f + 0.4f);
                Vector2 p = posBaobas[i] + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 2.15f;
                CriarColetavelIlha(pai, $"FrutaSeca_{i + 1}", $"savana/fruta_{i + 1}", "fruta_seca", 1, "FrutaSeca",
                    p, alturaExtra: 0.10f, rotacao: new Vector3(14f, i * 72f, 8f), escala: 1.45f, matBrilho: null, alturaBrilho: 0f);
            }

            // 5 feixes de madeira seca perto das árvores secas
            for (int i = 0; i < 5 && i < posArvoresSecas.Length; i++)
            {
                Vector2 p = posArvoresSecas[i] + new Vector2(1.4f, -0.9f);
                CriarColetavelIlha(pai, $"MadeiraSeca_{i + 1}", $"savana/madeira_{i + 1}", "madeira_seca", 1, "MadeiraSeca",
                    p, alturaExtra: 0.04f, rotacao: new Vector3(0f, i * 53f + 20f, 0f), escala: 1.0f, matBrilho: null, alturaBrilho: 0f);
            }

            // 5 feixes de fibra espalhados pelo platô dourado
            Vector2[] posFibras =
            {
                new Vector2(3.6f, -6.5f),
                new Vector2(-6.5f, -8.2f),
                new Vector2(8.8f, 6.2f),
                new Vector2(-2.4f, 11.4f),
                new Vector2(10.5f, -5.5f),
            };
            for (int i = 0; i < posFibras.Length; i++)
            {
                CriarColetavelIlha(pai, $"Fibra_{i + 1}", $"savana/fibra_{i + 1}", "fibra", 1, "Fibra",
                    posFibras[i], alturaExtra: 0.04f, rotacao: new Vector3(0f, i * 61f, 0f), escala: 1.0f, matBrilho: null, alturaBrilho: 0f);
            }
        }

        private static void CriarColetavelIlha(Transform pai, string nome, string idColeta, string idItem, int qtd,
            string nomePrefab, Vector2 pos, float alturaExtra, Vector3 rotacao, float escala, Material matBrilho, float alturaBrilho)
        {
            var obj = new GameObject(nome);
            obj.transform.SetParent(pai, false);
            float y = GerarTerrenoSavana.Altura(pos.x, pos.y);
            obj.transform.localPosition = new Vector3(pos.x, y + alturaExtra, pos.y);

            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(CarregarPrefabSavana(nomePrefab), obj.transform);
            visual.name = "Visual";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.Euler(rotacao);
            visual.transform.localScale = Vector3.one * escala;
            foreach (Collider c in visual.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            Renderer rendererBrilho = null;
            if (matBrilho != null)
            {
                GameObject brilho = CriarEsferaBrilho(obj.transform, "Brilho", new Vector3(0f, alturaBrilho, 0f), 0.22f, matBrilho);
                if (brilho != null) rendererBrilho = brilho.GetComponent<Renderer>();
            }

            var comp = obj.AddComponent<ColetavelIlha>();
            var so = new SerializedObject(comp);
            so.FindProperty("idColeta").stringValue = idColeta;
            so.FindProperty("idIlha").stringValue = "savana";
            so.FindProperty("idItem").stringValue = idItem;
            so.FindProperty("quantidade").intValue = qtd;
            so.FindProperty("rendererBrilho").objectReferenceValue = rendererBrilho;
            so.FindProperty("distanciaBrilho").floatValue = 6f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ==================== Auxiliares de cena, serialização e Build ====================

        private static Transform CriarLote(Transform raiz, string nome)
        {
            var lote = new GameObject(nome);
            lote.transform.SetParent(raiz, false);
            return lote.transform;
        }

        private static GameObject ColocarNoChao(Transform pai, string nomePrefab, string nomeObjeto,
            Vector2 pos, float giroY, float escala, float afundar = 0.05f)
        {
            GameObject prefab = CarregarPrefabSavana(nomePrefab);
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pai);
            obj.name = nomeObjeto;
            obj.transform.localPosition = new Vector3(pos.x, GerarTerrenoSavana.Altura(pos.x, pos.y) - afundar, pos.y);
            obj.transform.localRotation = Quaternion.Euler(0f, giroY, 0f);
            obj.transform.localScale = Vector3.one * escala;
            return obj;
        }

        private static GameObject CriarEsferaBrilho(Transform pai, string nome, Vector3 posLocal, float diametro, Material matBrilho)
        {
            if (matBrilho == null) return null;
            GameObject esfera = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            esfera.name = nome;
            esfera.transform.SetParent(pai, false);
            esfera.transform.localPosition = posLocal;
            esfera.transform.localScale = Vector3.one * diametro;
            Collider colisor = esfera.GetComponent<Collider>();
            if (colisor != null) Object.DestroyImmediate(colisor);
            var r = esfera.GetComponent<MeshRenderer>();
            if (r != null)
            {
                r.sharedMaterial = matBrilho;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return esfera;
        }

        private static GameObject CarregarPrefabSavana(string nome)
        {
            string caminho = PastaPrefabs + "/" + nome + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
            if (prefab == null)
                throw new InvalidOperationException($"{Marca} Prefab não encontrado: {caminho}");
            return prefab;
        }

        private static void ValidarELimparCena(GameObject raiz, out int triangulos, out int meshColliders)
        {
            triangulos = 0;
            meshColliders = 0;

            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = t.gameObject;
                go.isStatic = false;
                GameObjectUtility.SetStaticEditorFlags(go, 0);

                var filtro = go.GetComponent<MeshFilter>();
                if (filtro != null && filtro.sharedMesh != null)
                    triangulos += filtro.sharedMesh.triangles.Length / 3;

                var mc = go.GetComponent<MeshCollider>();
                if (mc != null)
                {
                    if (go.name == "Terreno_Savana")
                    {
                        meshColliders++;
                    }
                    else
                    {
                        if (PrefabUtility.IsPartOfPrefabInstance(mc)) mc.enabled = false;
                        else Object.DestroyImmediate(mc);
                    }
                }
            }

            if (triangulos > LimiteTriangulos)
                Debug.LogWarning($"{Marca} Atenção: cena passou do orçamento de {LimiteTriangulos} triângulos ({triangulos}).");
        }

        private static void AdicionarCenaNaBuild(string caminhoCena)
        {
            var cenas = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int indice = cenas.FindIndex(c => string.Equals(c.path, caminhoCena, StringComparison.OrdinalIgnoreCase));
            if (indice >= 0)
            {
                cenas[indice].enabled = true;
            }
            else
            {
                // Mantém todas as cenas já presentes (em especial Mar.unity no índice 0).
                cenas.Add(new EditorBuildSettingsScene(caminhoCena, true));
            }
            EditorBuildSettings.scenes = cenas.ToArray();
        }

        private static void ConfigurarGatilhoEncaixe(GatilhoEncaixe gatilho, string id, string idItemExigido,
            int valorAlvo, bool consumirItem, GameObject visualEncaixado)
        {
            var so = new SerializedObject(gatilho);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("valorInicial").intValue = 0;
            so.FindProperty("idItemExigido").stringValue = idItemExigido;
            so.FindProperty("valorQuandoEncaixado").intValue = valorAlvo;
            so.FindProperty("consumirItem").boolValue = consumirItem;
            so.FindProperty("visualEncaixado").objectReferenceValue = visualEncaixado;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigurarControlador(ControladorPuzzle controlador, string idPuzzle, string idIlha,
            TipoCondicaoPuzzle condicao, (Gatilho gatilho, int valorAlvo)[] entradas, RecompensaPuzzle[] recompensas,
            bool reiniciarAoErrar)
        {
            var so = new SerializedObject(controlador);
            so.FindProperty("idPuzzle").stringValue = idPuzzle;
            so.FindProperty("idIlha").stringValue = idIlha;
            so.FindProperty("tipoCondicao").enumValueIndex = (int)condicao;
            so.FindProperty("reiniciarGatilhosAoErrarSequencia").boolValue = reiniciarAoErrar;

            SerializedProperty propEntradas = so.FindProperty("entradas");
            propEntradas.arraySize = entradas.Length;
            for (int i = 0; i < entradas.Length; i++)
            {
                SerializedProperty el = propEntradas.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("gatilho").objectReferenceValue = entradas[i].gatilho;
                el.FindPropertyRelative("valorAlvo").intValue = entradas[i].valorAlvo;
            }

            SerializedProperty propRecs = so.FindProperty("recompensas");
            propRecs.arraySize = recompensas.Length;
            for (int i = 0; i < recompensas.Length; i++)
                propRecs.GetArrayElementAtIndex(i).objectReferenceValue = recompensas[i];

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigurarRecompensaBlueprint(RecompensaDarBlueprint rec, string idReceita,
            string idItemBlueprint, bool aprenderNaHora, string[] consumirAoResolver)
        {
            var so = new SerializedObject(rec);
            so.FindProperty("idReceita").stringValue = idReceita;
            so.FindProperty("idItemBlueprint").stringValue = idItemBlueprint;
            so.FindProperty("aprenderNaHora").boolValue = aprenderNaHora;
            SerializedProperty prop = so.FindProperty("consumirItensAoResolver");
            prop.arraySize = consumirAoResolver.Length;
            for (int i = 0; i < consumirAoResolver.Length; i++)
                prop.GetArrayElementAtIndex(i).stringValue = consumirAoResolver[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigurarAbrirBau(RecompensaAbrirBau bau, Transform tampa, Vector3 rotAberta,
            GameObject conteudoVisual, (string id, int qtd)[] itens)
        {
            var so = new SerializedObject(bau);
            so.FindProperty("tampa").objectReferenceValue = tampa;
            so.FindProperty("rotacaoAbertaExtra").vector3Value = rotAberta;
            so.FindProperty("conteudoVisual").objectReferenceValue = conteudoVisual;
            SerializedProperty prop = so.FindProperty("itens");
            prop.arraySize = itens.Length;
            for (int i = 0; i < itens.Length; i++)
            {
                SerializedProperty el = prop.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("id").stringValue = itens[i].id;
                el.FindPropertyRelative("quantidade").intValue = itens[i].qtd;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigurarAtivarObjetos(RecompensaAtivarObjeto rec, GameObject[] alvos, bool estadoAtivo)
        {
            var so = new SerializedObject(rec);
            so.FindProperty("estadoAtivo").boolValue = estadoAtivo;
            SerializedProperty prop = so.FindProperty("alvos");
            prop.arraySize = alvos.Length;
            for (int i = 0; i < alvos.Length; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = alvos[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigurarDarXP(RecompensaDarXP rec, int xp, string fonte)
        {
            var so = new SerializedObject(rec);
            so.FindProperty("xp").intValue = xp;
            so.FindProperty("fonte").stringValue = fonte;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigurarColecionavel(Colecionavel col, string id, string idIlha, TipoColecionavel tipo,
            string chaveNome, string idItemOuReceita, int quantidade, int xp, float distanciaBrilho,
            Renderer rendererBrilho, bool coletarPorProximidade)
        {
            var so = new SerializedObject(col);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("idIlha").stringValue = idIlha;
            so.FindProperty("tipo").enumValueIndex = (int)tipo;
            so.FindProperty("chaveNome").stringValue = chaveNome;
            so.FindProperty("idItemOuReceita").stringValue = idItemOuReceita;
            so.FindProperty("quantidadeItem").intValue = quantidade;
            so.FindProperty("xpAoColetar").intValue = xp;
            so.FindProperty("distanciaBrilho").floatValue = distanciaBrilho;
            so.FindProperty("rendererBrilho").objectReferenceValue = rendererBrilho;
            so.FindProperty("coletarPorProximidade").boolValue = coletarPorProximidade;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ==================== Materiais e Malhas Auxiliares ====================

        private static Material ObterMaterialCorDeVertice(Shader shaderToon)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatCorVertice);
            if (mat == null)
            {
                GarantirPasta(Raiz + "/Materiais");
                mat = new Material(shaderToon) { name = "CorDeVertice" };
                AssetDatabase.CreateAsset(mat, CaminhoMatCorVertice);
            }
            mat.shader = shaderToon;
            mat.SetTexture("_BaseMap", null);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Suavidade", 0.12f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material ObterMaterialTerreno(Shader shaderToon)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatTerreno);
            if (mat == null)
            {
                mat = new Material(shaderToon) { name = "TerrenoSavana" };
                AssetDatabase.CreateAsset(mat, CaminhoMatTerreno);
            }
            mat.shader = shaderToon;
            mat.SetTexture("_BaseMap", null);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Suavidade", 0.08f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material ObterMaterialBrilho(Shader shaderEmissivo)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatBrilho);
            if (mat == null)
            {
                mat = new Material(shaderEmissivo) { name = "BrilhoSavana" };
                AssetDatabase.CreateAsset(mat, CaminhoMatBrilho);
            }
            mat.shader = shaderEmissivo;
            mat.SetColor("_CorBase", new Color(0.95f, 0.72f, 0.22f, 1f));
            mat.SetColor("_CorBrilho", new Color(1.00f, 0.96f, 0.68f, 1f));
            mat.SetFloat("_Intensidade", 1.65f);
            mat.SetVector("_RolagemUV", new Vector4(0.05f, 0.10f, 1.8f, 1.8f));
            mat.SetFloat("_RuidoForca", 0.45f);
            mat.SetFloat("_RuidoEscala", 3.0f);
            mat.SetFloat("_PulsoVelocidade", 1.8f);
            mat.SetFloat("_PulsoAmplitude", 0.14f);
            mat.SetFloat("_BordaForca", 0.45f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh SalvarMalhaAsset(string caminho, Mesh origem)
        {
            Mesh malha = AssetDatabase.LoadAssetAtPath<Mesh>(caminho);
            bool existe = malha != null;
            if (existe) malha.Clear(false);
            else malha = new Mesh();

            malha.name = origem.name;
            malha.vertices = origem.vertices;
            malha.normals = origem.normals;
            malha.colors = origem.colors;
            malha.triangles = origem.triangles;
            malha.RecalculateBounds();
            malha.Optimize();
            Object.DestroyImmediate(origem);

            if (existe) EditorUtility.SetDirty(malha);
            else AssetDatabase.CreateAsset(malha, caminho);
            return malha;
        }

        /// <summary>Faixa ocre amarrada no tronco + seta entalhada apontando para +Z (trilha do baú).</summary>
        private static Mesh ConstruirMalhaMarcaArvore()
        {
            var construtor = new ConstrutorMalhaCor("MarcaArvoreSavana");
            Color ocre = CorLinear(0xB8, 0x45, 0x26);
            Color ocreClaro = CorLinear(0xDF, 0x6B, 0x38);
            Color corda = CorLinear(0xD8, 0xBA, 0x84);

            // Anel rústico em volta do tronco
            construtor.AdicionarCaixa(Vector3.zero, new Vector3(0.64f, 0.16f, 0.64f), ocre, Vector3.zero);
            construtor.AdicionarCaixa(new Vector3(0f, 0.11f, 0f), new Vector3(0.66f, 0.05f, 0.66f), corda, Vector3.zero);
            // Haste e ponta da seta apontando na direção +Z (próxima árvore / monte de terra)
            construtor.AdicionarCaixa(new Vector3(0f, 0f, 0.48f), new Vector3(0.11f, 0.09f, 0.44f), ocreClaro, Vector3.zero);
            construtor.AdicionarCaixa(new Vector3(-0.09f, 0f, 0.62f), new Vector3(0.08f, 0.09f, 0.24f), ocreClaro, new Vector3(0f, 38f, 0f));
            construtor.AdicionarCaixa(new Vector3(0.09f, 0f, 0.62f), new Vector3(0.08f, 0.09f, 0.24f), ocreClaro, new Vector3(0f, -38f, 0f));
            return construtor.Finalizar();
        }

        /// <summary>Feixe de 3 galhos de madeira seca amarrados (recurso madeira_seca).</summary>
        private static Mesh ConstruirMalhaMadeiraSeca()
        {
            var construtor = new ConstrutorMalhaCor("MadeiraSecaSavana");
            Color madBase = CorLinear(0x7D, 0x6F, 0x61);
            Color madClara = CorLinear(0x9E, 0x90, 0x7F);
            Color madEsc = CorLinear(0x5B, 0x4D, 0x41);
            Color corda = CorLinear(0xD8, 0xBA, 0x84);

            construtor.AdicionarCaixa(new Vector3(-0.07f, 0.05f, 0f), new Vector3(0.09f, 0.09f, 0.72f), madBase, new Vector3(0f, 4f, 0f));
            construtor.AdicionarCaixa(new Vector3(0.07f, 0.05f, 0.02f), new Vector3(0.09f, 0.08f, 0.68f), madEsc, new Vector3(0f, -5f, 0f));
            construtor.AdicionarCaixa(new Vector3(0f, 0.12f, -0.02f), new Vector3(0.09f, 0.08f, 0.76f), madClara, new Vector3(2f, 2f, 12f));
            construtor.AdicionarCaixa(Vector3.up * 0.08f, new Vector3(0.24f, 0.18f, 0.08f), corda, Vector3.zero);
            return construtor.Finalizar();
        }

        /// <summary>Feixe dourado de fibra seca amarrada (recurso fibra).</summary>
        private static Mesh ConstruirMalhaFibra()
        {
            var construtor = new ConstrutorMalhaCor("FibraSavana");
            Color palha = CorLinear(0xCF, 0xA8, 0x58);
            Color palhaClara = CorLinear(0xE8, 0xCA, 0x7B);
            Color palhaBase = CorLinear(0x9F, 0x78, 0x37);

            construtor.AdicionarCaixa(new Vector3(0f, 0.07f, 0f), new Vector3(0.24f, 0.12f, 0.50f), palha, new Vector3(0f, 8f, 0f));
            construtor.AdicionarCaixa(new Vector3(-0.04f, 0.10f, 0.02f), new Vector3(0.18f, 0.10f, 0.56f), palhaClara, new Vector3(4f, -12f, 6f));
            construtor.AdicionarCaixa(new Vector3(0f, 0.08f, 0f), new Vector3(0.27f, 0.14f, 0.07f), palhaBase, Vector3.zero);
            return construtor.Finalizar();
        }

        /// <summary>Tracinho ocre em relevo (I, II, III) para a base dos totens.</summary>
        private static Mesh ConstruirMalhaTracoOrdem()
        {
            var construtor = new ConstrutorMalhaCor("TracoOrdemSavana");
            Color ocre = CorLinear(0xB1, 0x5B, 0x3B);
            construtor.AdicionarCaixa(Vector3.zero, new Vector3(0.05f, 0.22f, 0.04f), ocre, Vector3.zero);
            return construtor.Finalizar();
        }

        private static Color CorLinear(byte r, byte g, byte b)
        {
            var c = new Color(r / 255f, g / 255f, b / 255f, 1f);
            return PlayerSettings.colorSpace == ColorSpace.Linear ? c.linear : c;
        }

        private static Bounds LimitesLocais(GameObject objeto)
        {
            var limites = new Bounds(Vector3.zero, Vector3.zero);
            bool primeiro = true;
            foreach (MeshFilter filtro in objeto.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filtro.sharedMesh == null) continue;
                Bounds b = filtro.sharedMesh.bounds;
                Matrix4x4 m = objeto.transform.worldToLocalMatrix * filtro.transform.localToWorldMatrix;
                Vector3 c = m.MultiplyPoint3x4(b.center);
                Vector3 e = new Vector3(
                    Mathf.Abs(m.m00) * b.extents.x + Mathf.Abs(m.m01) * b.extents.y + Mathf.Abs(m.m02) * b.extents.z,
                    Mathf.Abs(m.m10) * b.extents.x + Mathf.Abs(m.m11) * b.extents.y + Mathf.Abs(m.m12) * b.extents.z,
                    Mathf.Abs(m.m20) * b.extents.x + Mathf.Abs(m.m21) * b.extents.y + Mathf.Abs(m.m22) * b.extents.z);
                var local = new Bounds(c, e * 2f);
                if (primeiro) { limites = local; primeiro = false; }
                else limites.Encapsulate(local);
            }
            return limites;
        }

        private static void LimparFlagsStatic(GameObject raiz)
        {
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.isStatic = false;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            }
        }

        private static void GarantirPasta(string caminho)
        {
            if (AssetDatabase.IsValidFolder(caminho)) return;
            int barra = caminho.LastIndexOf('/');
            string pai = caminho.Substring(0, barra);
            GarantirPasta(pai);
            AssetDatabase.CreateFolder(pai, caminho.Substring(barra + 1));
        }

        private sealed class ConstrutorMalhaCor
        {
            private readonly string nome;
            private readonly List<Vector3> vertices = new List<Vector3>(128);
            private readonly List<Vector3> normais = new List<Vector3>(128);
            private readonly List<Color> cores = new List<Color>(128);
            private readonly List<int> indices = new List<int>(192);

            private static readonly Vector3[] NormaisFace =
            {
                Vector3.forward, Vector3.back, Vector3.up, Vector3.down, Vector3.right, Vector3.left
            };

            private static readonly Vector3[][] CantosFace =
            {
                new[] { new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, 0.5f), new Vector3(0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f) },
                new[] { new Vector3(0.5f, -0.5f, -0.5f), new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(-0.5f, 0.5f, -0.5f), new Vector3(0.5f, 0.5f, -0.5f) },
                new[] { new Vector3(-0.5f, 0.5f, 0.5f), new Vector3(0.5f, 0.5f, 0.5f), new Vector3(0.5f, 0.5f, -0.5f), new Vector3(-0.5f, 0.5f, -0.5f) },
                new[] { new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, 0.5f), new Vector3(-0.5f, -0.5f, 0.5f) },
                new[] { new Vector3(0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.5f, -0.5f), new Vector3(0.5f, 0.5f, 0.5f) },
                new[] { new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, -0.5f) },
            };

            public ConstrutorMalhaCor(string nome) => this.nome = nome;

            public void AdicionarCaixa(Vector3 centro, Vector3 tamanho, Color cor, Vector3 rotEuler)
            {
                Quaternion rot = Quaternion.Euler(rotEuler);
                for (int f = 0; f < 6; f++)
                {
                    int b = vertices.Count;
                    Vector3 n = rot * NormaisFace[f];
                    for (int c = 0; c < 4; c++)
                    {
                        Vector3 p = Vector3.Scale(CantosFace[f][c], tamanho);
                        vertices.Add(rot * p + centro);
                        normais.Add(n);
                        cores.Add(cor);
                    }
                    indices.Add(b); indices.Add(b + 1); indices.Add(b + 2);
                    indices.Add(b); indices.Add(b + 2); indices.Add(b + 3);
                }
            }

            public Mesh Finalizar()
            {
                var malha = new Mesh { name = nome };
                malha.SetVertices(vertices);
                malha.SetNormals(normais);
                malha.SetColors(cores);
                malha.SetTriangles(indices, 0);
                malha.RecalculateBounds();
                return malha;
            }
        }
    }
}
