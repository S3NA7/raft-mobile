using System;
using System.Collections.Generic;
using Jogo.Core;
using Jogo.Interacao;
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
        private const string PastaModelosAssados = PastaModelosFbx + "/Assados";
        private const string PastaModelosTingidos = PastaModelosFbx + "/Tingidas";
        private const string PastaModelosCombinados = PastaModelosFbx + "/Combinados";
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
        private const float DistanciaMinimaArbustoGrande = 3.2f;

        private enum ModoTingimento
        {
            Nenhum,
            Folhagem,
            MadeiraSeca
        }

        private readonly struct AlvoCamera
        {
            public readonly string Nome;
            public readonly Vector3 Ponto;
            public readonly Transform RaizAlvo;

            public AlvoCamera(string nome, Vector3 ponto, Transform raizAlvo)
            {
                Nome = nome;
                Ponto = ponto;
                RaizAlvo = raizAlvo;
            }
        }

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
            new SpecFbx("PedraSimbolo_Sol", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("PedraSimbolo_Lua", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("PedraSimbolo_Onda", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("PinturaRupestre", TipoColisorPrefab.CaixaPintura),
            new SpecFbx("MonteDeTerra", TipoColisorPrefab.CaixaMonte),
            new SpecFbx("Bau_Base", TipoColisorPrefab.CaixaBau),
            new SpecFbx("Bau_Tampa", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("Pa", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("Tocha", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("FrutaSeca", TipoColisorPrefab.Nenhum, sombra: false),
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
            // Bloco A (A1 + A7): garante que os modelos CC0 (Kenney/Quaternius/KayKit) e os materiais do bioma estejam importados.
            ImportarPacotesCC0.GarantirImportados();
            ImportarPacotesKayKit.GarantirImportados();

            Shader shaderToon = Shader.Find("Jogo/Toon")
                ?? AssetDatabase.LoadAssetAtPath<Shader>(Raiz + "/Shaders/Toon.shader");
            if (shaderToon == null)
                throw new InvalidOperationException($"{Marca} Shader 'Jogo/Toon' não encontrado.");

            Shader shaderEmissivo = Shader.Find("Jogo/Emissivo")
                ?? AssetDatabase.LoadAssetAtPath<Shader>(Raiz + "/Shaders/Emissivo.shader");
            if (shaderEmissivo == null)
                throw new InvalidOperationException($"{Marca} Shader 'Jogo/Emissivo' não encontrado.");

            GarantirPasta(Raiz + "/Cenas");
            GarantirPasta(PastaModelosAssados);
            GarantirPasta(PastaModelosTingidos);
            GarantirPasta(PastaPrefabs);
            GarantirPasta(PastaMateriais);
            GarantirPasta(PastaItens);
            GarantirPasta(PastaReceitas);
            GarantirPasta(PastaBiomas);

            // 1. Materiais compartilhados (exatamente 4 materiais Jogo/Toon na cena: CorDeVertice [terreno + baobás + puzzles],
            //    KayKit_Savana [props KayKit + vegetação + árvores secas + cova + pá], Rocha_Savana [pedras avermelhadas], Kenney_survival-kit).
            Material matCorVertice = ObterMaterialCorDeVertice(shaderToon);
            ObterMaterialTerreno(shaderToon);
            Material matBrilho = ObterMaterialBrilho(shaderEmissivo);
            Material matKayKit = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesCC0.CaminhoMatKayKitSavana);
            if (matKayKit == null)
                throw new InvalidOperationException($"{Marca} Material ausente: {ImportarPacotesCC0.CaminhoMatKayKitSavana}");
            Material matRocha = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesCC0.CaminhoMatRochaSavana);
            if (matRocha == null)
                throw new InvalidOperationException($"{Marca} Material ausente: {ImportarPacotesCC0.CaminhoMatRochaSavana}");
            Material matSurvival = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesCC0.CaminhoMatKenneySurvival);
            if (matSurvival == null)
                throw new InvalidOperationException($"{Marca} Material ausente: {ImportarPacotesCC0.CaminhoMatKenneySurvival}");

            // 2. Prefabs da Savana (Bloco A: árvores secas Forest/Halloween, pedras avermelhadas Rocha_Savana, arbustos/grama ForestNature, pá RPGTools)
            int prefabsFeitos = MontarPrefabsSavana(matCorVertice, matKayKit, matRocha);
            int prefabsCC0 = CriarPrefabsCC0Savana(matKayKit, matRocha, matSurvival);
            CriarPrefabsAuxiliares(matCorVertice);
            MontarPrefabOpcionalCeu("PistolaSinalizadora", matCorVertice);
            MontarPrefabOpcionalCeu("Cartucho", matCorVertice);

            // 3. Itens (ItemDefinicao v2) e Receita da Tocha
            CriarItensEReceitaSavana();

            // 4. Malha do terreno da Savana (normais suavizadas + silhueta reforçada)
            GerarTerrenoSavana.Gerar();

            // 5. BiomaDefinicao "savana"
            CriarBiomaSavana();

            AssetDatabase.SaveAssets();

            // 6. Cena aditiva Ilha_Savana.unity (terreno usa CorDeVertice para manter 4/4 materiais Jogo/Toon)
            MontarCenaAditiva(matCorVertice, matBrilho);

            // 7. Build Settings (preservando as cenas já existentes)
            AdicionarCenaNaBuild(CaminhoCena);

            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} Concluído: {prefabsFeitos} prefabs base + {prefabsCC0} prefabs CC0 em {PastaPrefabs}, itens/receita, bioma {CaminhoBioma} e cena {CaminhoCena}.");
        }

        // ==================== 1. Prefabs dos FBX + CC0 (M1-06 + Bloco A) ====================

        private static int MontarPrefabsSavana(Material matCorVertice, Material matKayKit, Material matRocha)
        {
            int feitos = 0;

            // Paletas dos baobás assadas em CorDeVertice.mat (0 material extra!)
            Color copaSombraA = CorLinear(0x3F, 0x52, 0x22);
            Color copaBaseA = CorLinear(0x6E, 0x82, 0x34);
            Color copaLuzA = CorLinear(0xA6, 0xB2, 0x4C);
            Color copaSombraB = CorLinear(0x4A, 0x54, 0x24);
            Color copaBaseB = CorLinear(0x7C, 0x84, 0x36);
            Color copaLuzB = CorLinear(0xB8, 0xB2, 0x54);
            Color troncoSombra = CorLinear(0x4E, 0x3D, 0x30);
            Color troncoBase = CorLinear(0x7C, 0x64, 0x4E);
            Color troncoLuz = CorLinear(0xA2, 0x8A, 0x70);

            for (int i = 0; i < ModelosSavana.Length; i++)
            {
                SpecFbx spec = ModelosSavana[i];

                // M1-06 + Bloco A + A8: peças substituídas por modelos KayKit/CC0 mantendo o nome exato do prefab e colisores.
                switch (spec.Nome)
                {
                    case "Totem":
                        // A8-03: totem do puzzle usa Rocha_Savana.mat (arenito quente do bioma em vez de pedra cinza).
                        CriarPrefabTotemCC0(matRocha);
                        feitos++;
                        continue;

                    case "Baoba_A":
                        CriarPrefabArvoreSubmeshAssada(
                            ImportarPacotesCC0.CaminhoFbxKenneyNature("tree_plateau"),
                            "Baoba_A", alturaAlvo: 7.4f, escalaLarguraExtra: 1.18f,
                            copaSombraA, copaBaseA, copaLuzA,
                            troncoSombra, troncoBase, troncoLuz,
                            semente: 701, matCorVertice, spec.Colisor, sombra: true);
                        feitos++;
                        continue;

                    case "Baoba_B":
                        CriarPrefabArvoreSubmeshAssada(
                            ImportarPacotesCC0.CaminhoFbxKenneyNature("tree_plateau_dark"),
                            "Baoba_B", alturaAlvo: 6.9f, escalaLarguraExtra: 1.15f,
                            copaSombraB, copaBaseB, copaLuzB,
                            troncoSombra, troncoBase, troncoLuz,
                            semente: 709, matCorVertice, spec.Colisor, sombra: true);
                        feitos++;
                        continue;

                    case "ArvoreSeca_A":
                        CriarPrefabKayKitComTipoColisor(
                            CarregarFbxKayKit(PacoteKayKit.ForestNature, "Tree_Bare_1_A_Color1", "Tree_Bare_1_B_Color1", "Tree_Bare_1_C_Color1"),
                            "ArvoreSeca_A", matKayKit, maiorDimensaoAlvo: 4.9f, spec.Colisor, sombra: true,
                            tingimento: ModoTingimento.MadeiraSeca, sementeTingimento: 101);
                        feitos++;
                        continue;

                    case "ArvoreSeca_B":
                        CriarPrefabKayKitComTipoColisor(
                            CarregarFbxKayKit(PacoteKayKit.ForestNature, "Tree_Bare_2_A_Color1", "Tree_Bare_2_B_Color1", "Tree_Bare_1_B_Color1"),
                            "ArvoreSeca_B", matKayKit, maiorDimensaoAlvo: 4.4f, spec.Colisor, sombra: true,
                            tingimento: ModoTingimento.MadeiraSeca, sementeTingimento: 102);
                        feitos++;
                        continue;

                    case "CapimSeco_A":
                        CriarPrefabKayKitComTipoColisor(
                            CarregarFbxKayKit(PacoteKayKit.ForestNature, "Grass_1_A_Color1", "Grass_1_B_Color1", "Grass_1_C_Color1"),
                            "CapimSeco_A", matKayKit, maiorDimensaoAlvo: 1.00f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true,
                            tingimento: ModoTingimento.Folhagem, sementeTingimento: 201);
                        feitos++;
                        continue;

                    case "CapimSeco_B":
                        CriarPrefabKayKitComTipoColisor(
                            CarregarFbxKayKit(PacoteKayKit.ForestNature, "Grass_2_A_Color1", "Grass_2_B_Color1", "Grass_1_D_Color1"),
                            "CapimSeco_B", matKayKit, maiorDimensaoAlvo: 0.90f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true,
                            tingimento: ModoTingimento.Folhagem, sementeTingimento: 202);
                        feitos++;
                        continue;

                    case "Rocha_A":
                        CriarPrefabKayKitComTipoColisor(
                            CarregarFbxKayKit(PacoteKayKit.ForestNature, "Rock_1_A_Color1", "Rock_1_B_Color1"),
                            "Rocha_A", matRocha, maiorDimensaoAlvo: 2.6f, spec.Colisor, sombra: true);
                        feitos++;
                        continue;

                    case "Rocha_B":
                        CriarPrefabKayKitComTipoColisor(
                            CarregarFbxKayKit(PacoteKayKit.ForestNature, "Rock_2_A_Color1", "Rock_2_B_Color1"),
                            "Rocha_B", matRocha, maiorDimensaoAlvo: 2.4f, spec.Colisor, sombra: true);
                        feitos++;
                        continue;

                    case "Rocha_C":
                        CriarPrefabKayKitComTipoColisor(
                            CarregarFbxKayKit(PacoteKayKit.ForestNature, "Rock_3_A_Color1", "Rock_3_B_Color1"),
                            "Rocha_C", matRocha, maiorDimensaoAlvo: 2.2f, spec.Colisor, sombra: true);
                        feitos++;
                        continue;

                    case "Pa":
                        CriarPrefabKayKitComTipoColisor(
                            CarregarFbxKayKit(PacoteKayKit.RPGTools, "shovel"),
                            "Pa", matKayKit, maiorDimensaoAlvo: 1.15f, TipoColisorPrefab.Nenhum, sombra: false);
                        feitos++;
                        continue;

                    case "Tocha":
                        CriarPrefabKayKitComTipoColisor(
                            CarregarFbxKayKit(PacoteKayKit.RPGTools, "torch"),
                            "Tocha", matKayKit, maiorDimensaoAlvo: 0.72f, TipoColisorPrefab.Nenhum, sombra: false);
                        feitos++;
                        continue;
                }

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

        /// <summary>
        /// M1-06: monólito/totem antigo estilizado montado com peças KayKit Dungeon (base escalonada + pilar decorado
        /// + coroa) usando o material compartilhado KayKit_Savana e colisor primitivo em caixa.
        /// Altura final ~2,45 m, largura frontal ~0,84 m, face frontal em z ≈ +0,40 m.
        /// </summary>
        private static void CriarPrefabTotemCC0(Material matKayKit)
        {
            GameObject fbxColuna = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("column"));
            GameObject fbxPilar = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("pillar_decorated"));
            GameObject fbxCapitel = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("pillar"));

            var raiz = new GameObject("Totem");
            try
            {
                // Base larga de pedra (altura 0,58 m, largura ~1,02 m)
                InstanciarNormalizado(fbxColuna, raiz.transform, "Base_KayKit", matKayKit,
                    larguraAlvo: 1.02f, alturaAlvo: 0.58f, profundidadeAlvo: 0.94f,
                    offsetY: 0f, sombra: true);

                // Corpo esculpido principal (de y = 0,48 m até ~2,26 m)
                InstanciarNormalizado(fbxPilar, raiz.transform, "Corpo_KayKit", matKayKit,
                    larguraAlvo: 0.78f, alturaAlvo: 1.82f, profundidadeAlvo: 0.76f,
                    offsetY: 0.46f, sombra: true);

                // Coroa/remate antigo no topo (de y = 2,16 m até ~2,52 m)
                InstanciarNormalizado(fbxCapitel, raiz.transform, "Coroa_KayKit", matKayKit,
                    larguraAlvo: 0.90f, alturaAlvo: 0.36f, profundidadeAlvo: 0.84f,
                    offsetY: 2.16f, sombra: true);

                var boxT = raiz.AddComponent<BoxCollider>();
                boxT.center = new Vector3(0f, 1.24f, 0f);
                boxT.size = new Vector3(1.04f, 2.48f, 0.96f);

                LimparFlagsStatic(raiz);
                string destino = PastaPrefabs + "/Totem.prefab";
                PrefabUtility.SaveAsPrefabAsset(raiz, destino, out bool ok);
                if (!ok) throw new InvalidOperationException($"{Marca} Falha ao salvar {destino}");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static int CriarPrefabsCC0Savana(Material matKayKit, Material matRocha, Material matSurvival)
        {
            int feitos = 0;

            // 1. 5 Rochedos avermelhados (ForestNature Rock_* + Rocha_Savana.mat) + 2 pedrinhas de camada 8 (Bloco A1 + A7)
            (string nome, string fbx, string alt, float tam)[] rochedos =
            {
                ("RochedoSavana_1", "Rock_3_A_Color1", "Rock_3_B_Color1", 4.1f),
                ("RochedoSavana_2", "Rock_3_C_Color1", "Rock_3_D_Color1", 3.9f),
                ("RochedoSavana_3", "Rock_3_E_Color1", "Rock_3_F_Color1", 3.7f),
                ("RochedoSavana_4", "Rock_2_B_Color1", "Rock_2_A_Color1", 3.6f),
                ("RochedoSavana_5", "Rock_1_C_Color1", "Rock_1_A_Color1", 3.4f),
            };
            for (int i = 0; i < rochedos.Length; i++)
            {
                var r = rochedos[i];
                CriarPrefabKayKitComTipoColisor(
                    CarregarFbxKayKit(PacoteKayKit.ForestNature, r.fbx, r.alt),
                    r.nome, matRocha, r.tam, TipoColisorPrefab.CaixaAjustada, sombra: true);
                feitos++;
            }
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.ForestNature, "Rock_1_B_Color1", "Rock_1_A_Color1"),
                "PedrinhaSavana_1", matRocha, 1.15f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.ForestNature, "Rock_2_C_Color1", "Rock_2_A_Color1"),
                "PedrinhaSavana_2", matRocha, 0.95f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true);
            feitos += 2;

            // 2. Árvores secas extras do HalloweenBits (A8-03: todas com madeira desbotada cinza-bege via TingidorBioma)
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.HalloweenBits, "tree_dead_medium", "tree_dead_small"),
                "ArvoreSeca_C", matKayKit, 4.6f, TipoColisorPrefab.CapsulaArvoreSeca, sombra: true,
                tingimento: ModoTingimento.MadeiraSeca, sementeTingimento: 103);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.HalloweenBits, "tree_dead_large", "tree_dead_medium"),
                "ArvoreSeca_D", matKayKit, 5.2f, TipoColisorPrefab.CapsulaArvoreSeca, sombra: true,
                tingimento: ModoTingimento.MadeiraSeca, sementeTingimento: 104);
            feitos += 2;

            // 3. Arbustos e grama do ForestNature (A8-04: folhagem tingida em verde-oliva seco com sementes próprias, camada 8, KayKit_Savana.mat)
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.ForestNature, "Bush_2_C_Color1", "Bush_2_A_Color1", "Bush_1_A_Color1"),
                "ArbustoSavana_P", matKayKit, 1.35f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true,
                tingimento: ModoTingimento.Folhagem, sementeTingimento: 211);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.ForestNature, "Bush_1_A_Color1", "Bush_2_A_Color1", "Bush_3_A_Color1"),
                "ArbustoSavana_M", matKayKit, 1.70f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true,
                tingimento: ModoTingimento.Folhagem, sementeTingimento: 212);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.ForestNature, "Bush_4_A_Color1", "Bush_1_B_Color1", "Bush_2_B_Color1"),
                "ArbustoSavana_G", matKayKit, 2.10f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true,
                tingimento: ModoTingimento.Folhagem, sementeTingimento: 213);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.ForestNature, "Grass_1_B_Color1", "Grass_1_A_Color1", "Grass_2_A_Color1"),
                "CapimSavana_CC0", matKayKit, 0.95f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true,
                tingimento: ModoTingimento.Folhagem, sementeTingimento: 203);
            feitos += 4;

            // 4. Cova aberta do puzzle "Baú enterrado" (HalloweenBits floor_dirt_grave)
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.HalloweenBits, "floor_dirt_grave"),
                "CovaAbertaSavana", matKayKit, 2.35f, TipoColisorPrefab.Nenhum, sombra: false);
            feitos++;

            // 5. Toras caídas (KayKit Resource Bits com textura original preservada em KayKit_Savana.mat)
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.ResourceBits, "Wood_Log_A"),
                "ToraSavana_A", matKayKit, 2.4f, TipoColisorPrefab.CaixaAjustada, sombra: true);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.ResourceBits, "Wood_Log_B"),
                "ToraSavana_B", matKayKit, 2.1f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true);
            feitos += 2;

            // 6. Suprimentos de madeira do acampamento (A8-03: muros/pilares/entulhos de pedra cinza removidos da Savana)
            CriarPrefabCC0ComMaterial(ImportarPacotesCC0.CaminhoFbxDungeon("barrel_large"), "BarrilSavana", matKayKit, 1.05f, comColisor: true, sombra: true);
            CriarPrefabCC0ComMaterial(ImportarPacotesCC0.CaminhoFbxDungeon("crates_stacked"), "CaixotesSavana", matKayKit, 1.55f, comColisor: true, sombra: true);
            feitos += 2;

            // 7. Acampamento de exploradores (Kenney Survival Kit, material único Kenney_survival-kit, escala humana real)
            CriarPrefabCC0ComMaterial(ImportarPacotesCC0.CaminhoFbxKenneySurvival("tent-canvas"), "TendaGrandeSavana", matSurvival, 3.2f, comColisor: true, sombra: true);
            CriarPrefabCC0ComMaterial(ImportarPacotesCC0.CaminhoFbxKenneySurvival("tent-canvas-half"), "TendaAbertaSavana", matSurvival, 2.6f, comColisor: true, sombra: true);
            CriarPrefabCC0ComMaterial(ImportarPacotesCC0.CaminhoFbxKenneySurvival("structure-roof"), "AbrigoSavana", matSurvival, 3.8f, comColisor: true, sombra: true);
            CriarPrefabCC0ComMaterial(ImportarPacotesCC0.CaminhoFbxKenneySurvival("fence"), "CercaSavana", matSurvival, 2.35f, comColisor: true, sombra: true);
            CriarPrefabCC0ComMaterial(ImportarPacotesCC0.CaminhoFbxKenneySurvival("fence-doorway"), "PortaoCercaSavana", matSurvival, 2.55f, comColisor: false, sombra: true);
            CriarPrefabCC0ComMaterial(ImportarPacotesCC0.CaminhoFbxKenneySurvival("signpost"), "PlacaSavana", matSurvival, 2.0f, comColisor: false, sombra: true);
            CriarPrefabCC0ComMaterial(ImportarPacotesCC0.CaminhoFbxKenneySurvival("campfire-stand"), "FogueiraSavana", matSurvival, 1.35f, comColisor: false, sombra: false);
            CriarPrefabCC0ComMaterial(ImportarPacotesCC0.CaminhoFbxKenneySurvival("bedroll"), "ColchoneteSavana", matSurvival, 1.75f, comColisor: false, sombra: false);
            CriarPrefabCC0ComMaterial(ImportarPacotesCC0.CaminhoFbxKenneySurvival("bucket"), "BaldeSavana", matSurvival, 0.55f, comColisor: false, sombra: false);
            feitos += 9;

            return feitos;
        }

        private static GameObject CarregarFbxKayKit(PacoteKayKit pacote, string nomePreferido, params string[] alternativas)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ImportarPacotesKayKit.CaminhoFbx(pacote, nomePreferido));
            if (fbx != null) return fbx;
            if (alternativas != null)
            {
                for (int i = 0; i < alternativas.Length; i++)
                {
                    fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ImportarPacotesKayKit.CaminhoFbx(pacote, alternativas[i]));
                    if (fbx != null)
                    {
                        Debug.LogWarning($"{Marca} Modelo '{nomePreferido}' ausente em {pacote}; usando alternativa '{alternativas[i]}'.");
                        return fbx;
                    }
                }
            }
            return ImportarPacotesKayKit.CarregarFbx(pacote, nomePreferido);
        }

        private static void CriarPrefabKayKitComTipoColisor(GameObject fbx, string nomePrefab, Material mat,
            float maiorDimensaoAlvo, TipoColisorPrefab tipoColisor, bool sombra, bool camadaDetalhe = false,
            ModoTingimento tingimento = ModoTingimento.Nenhum, int sementeTingimento = 0)
        {
            var raiz = new GameObject(nomePrefab);
            try
            {
                GameObject corpo = Object.Instantiate(fbx, raiz.transform, false);
                corpo.name = "Malha_KayKit";
                corpo.transform.localPosition = Vector3.zero;
                corpo.transform.localRotation = Quaternion.identity;
                corpo.transform.localScale = Vector3.one;

                foreach (Collider c in corpo.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(c);

                MeshRenderer[] renderers = corpo.GetComponentsInChildren<MeshRenderer>(true);
                int idxMalha = 0;
                for (int i = 0; i < renderers.Length; i++)
                {
                    MeshRenderer r = renderers[i];
                    if (r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null && tingimento != ModoTingimento.Nenhum)
                    {
                        string sufixo = renderers.Length > 1 ? $"_{idxMalha}" : string.Empty;
                        string caminhoAsset = $"{PastaModelosTingidos}/{nomePrefab}{sufixo}.asset";
                        Mesh malhaTingida = tingimento == ModoTingimento.Folhagem
                            ? TingidorBioma.AssarFolhagem(f.sharedMesh, TingidorBioma.Bioma.Savana, caminhoAsset, sementeTingimento + idxMalha * 17)
                            : TingidorBioma.AssarMadeiraSeca(f.sharedMesh, TingidorBioma.Bioma.Savana, caminhoAsset, sementeTingimento + idxMalha * 17);
                        f.sharedMesh = malhaTingida;
                        idxMalha++;
                    }

                    int slots = r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null && mf.sharedMesh.subMeshCount > 0
                        ? mf.sharedMesh.subMeshCount : Math.Max(1, r.sharedMaterials.Length);
                    var mats = new Material[slots];
                    for (int m = 0; m < slots; m++) mats[m] = mat;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    r.receiveShadows = true;
                }

                Bounds b = LimitesLocais(raiz);
                float maior = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (maior > 1e-4f)
                    corpo.transform.localScale = Vector3.one * (maiorDimensaoAlvo / maior);

                Bounds b2 = LimitesLocais(raiz);
                corpo.transform.localPosition = new Vector3(-b2.center.x, -b2.min.y, -b2.center.z);

                AplicarColisorSimples(raiz, tipoColisor);
                if (camadaDetalhe)
                    MarcarCamadaDetalhe(raiz);
                LimparFlagsStatic(raiz);

                string destino = PastaPrefabs + "/" + nomePrefab + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(raiz, destino, out bool ok);
                if (!ok) throw new InvalidOperationException($"{Marca} Falha ao salvar {destino}");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static void MarcarCamadaDetalhe(GameObject raiz)
        {
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = RaizIlha.CamadaDetalhe;
        }

        private static GameObject CarregarFbxObrigatorio(string caminhoFbx)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
            if (fbx == null)
                throw new InvalidOperationException($"{Marca} FBX CC0 ausente: {caminhoFbx}. Rode Jogo > Importar pacotes CC0 (M1).");
            return fbx;
        }

        private static void InstanciarNormalizado(GameObject fbx, Transform pai, string nome, Material mat,
            float larguraAlvo, float alturaAlvo, float profundidadeAlvo, float offsetY, bool sombra)
        {
            var container = new GameObject(nome);
            container.transform.SetParent(pai, false);
            GameObject corpo = Object.Instantiate(fbx, container.transform, false);
            corpo.name = "Malha";
            corpo.transform.localPosition = Vector3.zero;
            corpo.transform.localRotation = Quaternion.identity;
            corpo.transform.localScale = Vector3.one;

            foreach (Collider c in corpo.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);
            foreach (MeshRenderer r in corpo.GetComponentsInChildren<MeshRenderer>(true))
            {
                var f = r.GetComponent<MeshFilter>();
                int slots = f != null && f.sharedMesh != null && f.sharedMesh.subMeshCount > 0
                    ? f.sharedMesh.subMeshCount : Math.Max(1, r.sharedMaterials.Length);
                var mats = new Material[slots];
                for (int m = 0; m < slots; m++) mats[m] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
            }

            Bounds b = LimitesLocais(container);
            float sx = b.size.x > 1e-4f ? larguraAlvo / b.size.x : 1f;
            float sy = b.size.y > 1e-4f ? alturaAlvo / b.size.y : 1f;
            float sz = b.size.z > 1e-4f ? profundidadeAlvo / b.size.z : 1f;
            corpo.transform.localScale = new Vector3(sx, sy, sz);

            Bounds b2 = LimitesLocais(container);
            corpo.transform.localPosition = new Vector3(-b2.center.x, offsetY - b2.min.y, -b2.center.z);
        }

        private static void CriarPrefabCC0ComMaterial(string caminhoFbx, string nomePrefab, Material mat,
            float maiorDimensaoAlvo, bool comColisor, bool sombra)
        {
            GameObject fbx = CarregarFbxObrigatorio(caminhoFbx);
            var raiz = new GameObject(nomePrefab);
            try
            {
                GameObject corpo = Object.Instantiate(fbx, raiz.transform, false);
                corpo.name = "Malha";
                corpo.transform.localPosition = Vector3.zero;
                corpo.transform.localRotation = Quaternion.identity;
                corpo.transform.localScale = Vector3.one;

                foreach (Collider c in corpo.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(c);
                foreach (MeshRenderer r in corpo.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var f = r.GetComponent<MeshFilter>();
                    int slots = f != null && f.sharedMesh != null && f.sharedMesh.subMeshCount > 0
                        ? f.sharedMesh.subMeshCount : Math.Max(1, r.sharedMaterials.Length);
                    var mats = new Material[slots];
                    for (int m = 0; m < slots; m++) mats[m] = mat;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    r.receiveShadows = true;
                }

                Bounds b = LimitesLocais(raiz);
                float maior = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (maior > 1e-4f)
                    corpo.transform.localScale = Vector3.one * (maiorDimensaoAlvo / maior);

                Bounds b2 = LimitesLocais(raiz);
                corpo.transform.localPosition = new Vector3(-b2.center.x, -b2.min.y, -b2.center.z);

                if (comColisor)
                {
                    Bounds bCol = LimitesLocais(raiz);
                    if (bCol.size.sqrMagnitude > 1e-4f)
                    {
                        var box = raiz.AddComponent<BoxCollider>();
                        box.center = bCol.center;
                        box.size = bCol.size * 0.84f;
                    }
                }

                LimparFlagsStatic(raiz);
                string destino = PastaPrefabs + "/" + nomePrefab + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(raiz, destino, out bool ok);
                if (!ok) throw new InvalidOperationException($"{Marca} Falha ao salvar {destino}");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        /// <summary>
        /// M1-01: assa árvore CC0 (Kenney Nature <c>tree_plateau*</c>) pintando submesh 0 como copa
        /// e submesh 1 como tronco/casca (com fallback por altura se houver 1 submesh), em 1 único mesh com CorDeVertice.mat.
        /// </summary>
        private static void CriarPrefabArvoreSubmeshAssada(string caminhoFbx, string nomePrefab,
            float alturaAlvo, float escalaLarguraExtra,
            Color copaSombra, Color copaBase, Color copaLuz,
            Color troncoSombra, Color troncoBase, Color troncoLuz,
            int semente, Material matCorVertice, TipoColisorPrefab tipoColisor, bool sombra)
        {
            Mesh malha = ExtrairMalhaArvorePorSubmesh(caminhoFbx, nomePrefab, alturaAlvo, escalaLarguraExtra,
                copaSombra, copaBase, copaLuz, troncoSombra, troncoBase, troncoLuz, semente);
            Mesh malhaAsset = SalvarMalhaAsset(PastaModelosAssados + "/" + nomePrefab + ".asset", malha);

            var raiz = new GameObject(nomePrefab);
            try
            {
                raiz.AddComponent<MeshFilter>().sharedMesh = malhaAsset;
                var r = raiz.AddComponent<MeshRenderer>();
                r.sharedMaterial = matCorVertice;
                r.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;

                AplicarColisorSimples(raiz, tipoColisor);

                LimparFlagsStatic(raiz);
                string destino = PastaPrefabs + "/" + nomePrefab + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(raiz, destino, out bool ok);
                if (!ok) throw new InvalidOperationException($"{Marca} Falha ao salvar {destino}");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static Mesh ExtrairMalhaArvorePorSubmesh(string caminhoFbx, string nomeDestino,
            float alturaAlvo, float escalaLarguraExtra,
            Color copaSombra, Color copaBase, Color copaLuz,
            Color troncoSombra, Color troncoBase, Color troncoLuz, int semente)
        {
            var imp = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter;
            bool eraLegivel = imp != null && imp.isReadable;
            if (imp != null && !eraLegivel)
            {
                imp.isReadable = true;
                imp.SaveAndReimport();
            }

            try
            {
                GameObject fbx = CarregarFbxObrigatorio(caminhoFbx);
                MeshFilter[] filtros = fbx.GetComponentsInChildren<MeshFilter>(true);
                var verts = new List<Vector3>(384);
                var norms = new List<Vector3>(384);
                var ehCopa = new List<bool>(384);
                var tris = new List<int>(768);

                Matrix4x4 invRaiz = fbx.transform.worldToLocalMatrix;
                bool separouPorSubmesh = false;

                for (int f = 0; f < filtros.Length; f++)
                {
                    Mesh m = filtros[f].sharedMesh;
                    if (m == null) continue;
                    Matrix4x4 mat = invRaiz * filtros[f].transform.localToWorldMatrix;
                    Matrix4x4 matNorm = mat.inverse.transpose;
                    Vector3[] mv = m.vertices;
                    Vector3[] mn = m.normals;
                    bool temN = mn != null && mn.Length == mv.Length;
                    int subCount = Math.Max(1, m.subMeshCount);
                    if (subCount > 1) separouPorSubmesh = true;

                    // Duplica vértices por submesh para que a fronteira copa/tronco fique limpa sem sangrar cor.
                    for (int s = 0; s < subCount; s++)
                    {
                        int[] mt = m.GetTriangles(s);
                        if (mt == null || mt.Length == 0) continue;
                        bool copa = (s == 0);
                        var mapa = new Dictionary<int, int>(mt.Length / 2);
                        for (int i = 0; i < mt.Length; i++)
                        {
                            int orig = mt[i];
                            if (!mapa.TryGetValue(orig, out int novoIdx))
                            {
                                novoIdx = verts.Count;
                                mapa[orig] = novoIdx;
                                verts.Add(mat.MultiplyPoint3x4(mv[orig]));
                                Vector3 n = temN ? matNorm.MultiplyVector(mn[orig]) : Vector3.up;
                                norms.Add(n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up);
                                ehCopa.Add(copa);
                            }
                            tris.Add(novoIdx);
                        }
                    }
                }

                if (verts.Count == 0)
                    throw new InvalidOperationException($"{Marca} FBX de árvore sem vértices: {caminhoFbx}");

                Vector3 min = verts[0];
                Vector3 max = verts[0];
                for (int i = 1; i < verts.Count; i++)
                {
                    min = Vector3.Min(min, verts[i]);
                    max = Vector3.Max(max, verts[i]);
                }

                Vector3 dim = max - min;
                float escalaY = dim.y > 1e-5f ? alturaAlvo / dim.y : 1f;
                float escalaXZ = escalaY * escalaLarguraExtra;
                Vector3 centroBase = new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);
                float alturaFinal = Mathf.Max(0.5f, dim.y * escalaY);

                var cores = new Color[verts.Count];
                for (int i = 0; i < verts.Count; i++)
                {
                    Vector3 d = verts[i] - centroBase;
                    Vector3 p = new Vector3(d.x * escalaXZ, d.y * escalaY, d.z * escalaXZ);
                    verts[i] = p;

                    float hNorm = Mathf.Clamp01(p.y / alturaFinal);
                    bool usarCopa = separouPorSubmesh ? ehCopa[i] : (hNorm > 0.48f);

                    Color c;
                    if (usarCopa)
                    {
                        float tLuz = Mathf.Clamp01(hNorm * 0.55f + Mathf.Max(0f, norms[i].y) * 0.45f);
                        float tSombra = Mathf.Clamp01((0.55f - norms[i].y) * 0.65f);
                        c = Color.Lerp(copaBase, copaLuz, tLuz * 0.65f);
                        c = Color.Lerp(c, copaSombra, tSombra * 0.55f);
                    }
                    else
                    {
                        float tAo = Mathf.Clamp01(1f - p.y / (alturaFinal * 0.34f)) * 0.55f;
                        float tLuz = Mathf.Clamp01(hNorm * 0.60f + Mathf.Max(0f, norms[i].y) * 0.40f) * 0.45f;
                        c = Color.Lerp(troncoBase, troncoLuz, tLuz);
                        c = Color.Lerp(c, troncoSombra, tAo);
                    }

                    float h = Mathf.Sin(p.x * 12.9898f + p.y * 78.233f + p.z * 37.719f + semente) * 43758.5453f;
                    float variacao = 0.93f + (h - Mathf.Floor(h)) * 0.14f;
                    cores[i] = new Color(Mathf.Clamp01(c.r * variacao), Mathf.Clamp01(c.g * variacao), Mathf.Clamp01(c.b * variacao), 1f);
                }

                var malha = new Mesh { name = nomeDestino };
                malha.SetVertices(verts);
                malha.SetNormals(norms);
                malha.SetColors(cores);
                malha.SetTriangles(tris, 0);
                malha.RecalculateBounds();
                return malha;
            }
            finally
            {
                if (imp != null && !eraLegivel)
                {
                    imp.isReadable = false;
                    imp.SaveAndReimport();
                }
            }
        }

        private static Mesh ExtrairMalhaNormalizadaComCor(string caminhoFbx, string nomeDestino, float tamanhoAlvo,
            Color corSombra, Color corBase, Color corLuz, int semente)
        {
            var imp = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter;
            bool eraLegivel = imp != null && imp.isReadable;
            if (imp != null && !eraLegivel)
            {
                imp.isReadable = true;
                imp.SaveAndReimport();
            }

            try
            {
                GameObject fbx = CarregarFbxObrigatorio(caminhoFbx);
                MeshFilter[] filtros = fbx.GetComponentsInChildren<MeshFilter>(true);
                var verts = new List<Vector3>(256);
                var norms = new List<Vector3>(256);
                var tris = new List<int>(512);

                Matrix4x4 invRaiz = fbx.transform.worldToLocalMatrix;
                for (int f = 0; f < filtros.Length; f++)
                {
                    Mesh m = filtros[f].sharedMesh;
                    if (m == null) continue;
                    Matrix4x4 mat = invRaiz * filtros[f].transform.localToWorldMatrix;
                    Matrix4x4 matNorm = mat.inverse.transpose;
                    Vector3[] mv = m.vertices;
                    Vector3[] mn = m.normals;
                    int[] mt = m.triangles;
                    int baseIdx = verts.Count;
                    bool temN = mn != null && mn.Length == mv.Length;

                    for (int i = 0; i < mv.Length; i++)
                    {
                        verts.Add(mat.MultiplyPoint3x4(mv[i]));
                        Vector3 n = temN ? matNorm.MultiplyVector(mn[i]) : Vector3.up;
                        norms.Add(n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up);
                    }
                    for (int i = 0; i < mt.Length; i++)
                        tris.Add(baseIdx + mt[i]);
                }

                if (verts.Count == 0)
                    throw new InvalidOperationException($"{Marca} FBX sem vértices: {caminhoFbx}");

                Vector3 min = verts[0];
                Vector3 max = verts[0];
                for (int i = 1; i < verts.Count; i++)
                {
                    min = Vector3.Min(min, verts[i]);
                    max = Vector3.Max(max, verts[i]);
                }

                Vector3 dim = max - min;
                float maior = Mathf.Max(dim.x, Mathf.Max(dim.y, dim.z));
                float escala = maior > 1e-5f ? tamanhoAlvo / maior : 1f;
                Vector3 centroBase = new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);
                float alturaFinal = Mathf.Max(0.25f, dim.y * escala);

                var cores = new Color[verts.Count];
                for (int i = 0; i < verts.Count; i++)
                {
                    Vector3 p = (verts[i] - centroBase) * escala;
                    verts[i] = p;

                    float hNorm = Mathf.Clamp01(p.y / alturaFinal);
                    float tAo = Mathf.Clamp01(1f - p.y / (alturaFinal * 0.36f)) * 0.58f;
                    float tLuz = Mathf.Clamp01(hNorm * 0.72f + Mathf.Max(0f, norms[i].y) * 0.28f) * 0.52f;

                    Color c = Color.Lerp(corBase, corLuz, tLuz);
                    c = Color.Lerp(c, corSombra, tAo);

                    float h = Mathf.Sin(p.x * 12.9898f + p.y * 78.233f + p.z * 37.719f + semente) * 43758.5453f;
                    float variacao = 0.93f + (h - Mathf.Floor(h)) * 0.14f;
                    cores[i] = new Color(Mathf.Clamp01(c.r * variacao), Mathf.Clamp01(c.g * variacao), Mathf.Clamp01(c.b * variacao), 1f);
                }

                var malha = new Mesh { name = nomeDestino };
                malha.SetVertices(verts);
                malha.SetNormals(norms);
                malha.SetColors(cores);
                malha.SetTriangles(tris, 0);
                malha.RecalculateBounds();
                return malha;
            }
            finally
            {
                if (imp != null && !eraLegivel)
                {
                    imp.isReadable = false;
                    imp.SaveAndReimport();
                }
            }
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
        /// Cria pequenos assets complementares com cor de vértice (salvos em disco, sem primitivas em runtime):
        /// marca de árvore da trilha do tesouro e tracinho de ordem (I/II/III), além de MadeiraSeca e Fibra em CC0 (M1-01).
        /// </summary>
        private static void CriarPrefabsAuxiliares(Material matCorVertice)
        {
            Mesh malhaMarca = SalvarMalhaAsset(CaminhoMalhaMarca, ConstruirMalhaMarcaArvore());
            SalvarPrefabDeMalha("MarcaArvore", malhaMarca, matCorVertice, sombra: false);

            // M1-01: substitui caixas procedurais por modelos CC0 (Kenney Nature log_stack e grass_large) assados em CorDeVertice.
            Mesh malhaMadeira = SalvarMalhaAsset(CaminhoMalhaMadeiraSeca,
                ExtrairMalhaNormalizadaComCor(
                    ImportarPacotesCC0.CaminhoFbxKenneyNature("log_stack"),
                    "MadeiraSecaSavana", tamanhoAlvo: 0.78f,
                    CorLinear(0x52, 0x45, 0x39), CorLinear(0x7E, 0x6F, 0x5E), CorLinear(0xA6, 0x95, 0x82),
                    semente: 761));
            SalvarPrefabDeMalha("MadeiraSeca", malhaMadeira, matCorVertice, sombra: true);

            Mesh malhaFibra = SalvarMalhaAsset(CaminhoMalhaFibra,
                ExtrairMalhaNormalizadaComCor(
                    ImportarPacotesCC0.CaminhoFbxKenneyNature("grass_large"),
                    "FibraSavana", tamanhoAlvo: 0.62f,
                    CorLinear(0x98, 0x72, 0x32), CorLinear(0xD2, 0xAC, 0x5A), CorLinear(0xEC, 0xD0, 0x80),
                    semente: 769));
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
                prefab: MontarItensMao.VisualOu("pa", pPa), icone: MontarItensMao.IconeOu("pa", null));
            GarantirEfeito<EfeitoEquipar>(itemPa, "Efeito pa", null);

            GameObject pTochaEquipada = AssetDatabase.LoadAssetAtPath<GameObject>(MontarTochas.CaminhoPrefabTochaEquipada);
            ItemDefinicao itemTocha = SalvarItem("tocha", "Tocha", new Color(0.90f, 0.56f, 0.22f),
                CategoriaItem.Ferramenta, pilha: 1, equipavel: true, ordemBarra: 30, acao: AcaoPrincipal.Nenhuma,
                prefab: pTochaEquipada != null ? pTochaEquipada : pTocha, icone: null);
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

            // FIX-03: a tocha é livre e usa só o que vem do mar. Antes, ela dependia do puzzle dos totens e de
            // recursos que só existem aqui; quem saía da Savana sem resolver o puzzle ficava sem tocha na Caverna.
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
            receita.precisaBlueprint = false;
            receita.ingredientes = new[]
            {
                new Ingrediente("tabua", 2),
                new Ingrediente("corda", 1),
                new Ingrediente("folha", 2),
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

            // Recarrega assets do disco após abrir a cena nova (terreno usa CorDeVertice para manter 4/4 materiais Jogo/Toon).
            Mesh malhaTerreno = AssetDatabase.LoadAssetAtPath<Mesh>(GerarTerrenoSavana.CaminhoAssetMalha);
            matTerreno = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatCorVertice);
            matBrilho = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatBrilho);

            var raizObj = new GameObject("Raiz IlhaSavana");
            var raizIlha = raizObj.AddComponent<RaizIlha>();
            raizIlha.idBioma = "savana";
            raizIlha.filhosPorQuadro = 3;

            Transform raiz = raizObj.transform;

            // A8-03: ponto da câmera de dentro (altura de jogador: chão + 1,65 m via GerarTerrenoSavana.Altura)
            // enquadrando a trilha de terra batida, os três totens e as acácias (baobás) ao fundo.
            var pontoFotoDentro = new GameObject("PontoFotoDentro");
            pontoFotoDentro.transform.SetParent(raiz, false);
            Vector2 posFotoXZ = new Vector2(2.2f, -7.0f);
            Vector2 alvoFotoXZ = new Vector2(-0.4f, 3.2f);
            Vector3 posFoto = new Vector3(posFotoXZ.x, GerarTerrenoSavana.Altura(posFotoXZ.x, posFotoXZ.y) + 1.65f, posFotoXZ.y);
            Vector3 alvoFoto = new Vector3(alvoFotoXZ.x, GerarTerrenoSavana.Altura(alvoFotoXZ.x, alvoFotoXZ.y) + 1.65f, alvoFotoXZ.y);
            pontoFotoDentro.transform.localPosition = posFoto;
            pontoFotoDentro.transform.localRotation = Quaternion.LookRotation((alvoFoto - posFoto).normalized, Vector3.up);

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

            var arbustosGrandes = new List<Vector2>(48);

            MontarTerrenoECalor(loteTerreno, malhaTerreno, matTerreno);
            Vector2[] posBaobas = MontarBaobasESombras(loteBaobas, arbustosGrandes);
            Vector2[] posArvoresSecas = MontarArvoresSecasEMarcas(loteArvores);
            MontarRochasEGrupos(loteRochasNorte, loteRochasSul, arbustosGrandes);
            MontarAcampamentoSavana(loteRochasSul);
            MontarCapimEVegetacaoCosta(loteCapimA, loteCapimB, posBaobas, posFotoXZ, arbustosGrandes);
            MontarPuzzleTresTotens(lotePuzzleTotens);
            MontarPuzzleBauEnterrado(lotePuzzleBau, matBrilho);
            MontarChavesEPa(loteChaves, matBrilho);
            MontarColecionaveis(loteColecionaveis, matBrilho);
            MontarRecursos(loteRecursos, posBaobas, posArvoresSecas);

            // A8-03/A8-04: confere enquadramento do PontoFotoDentro (60° vertical / 2,17:1, 0 objetos a < 4 m no quadro,
            // trilha + acácias + totens visíveis) removendo enfeites bloqueantes ANTES de combinar as malhas.
            ConferirELimparPontoFotoDentro(raizObj, pontoFotoDentro.transform, loteBaobas, lotePuzzleTotens);

            // M5-01: combina malhas estáticas não-interativas por setor 40×40 m e material (detalhes na camada 8 sem sombra).
            CombinadorIlha.CombinarIlha(raizObj, PastaModelosCombinados, "Savana", tamanhoSetor: 40f, usarLodNosDetalhes: true, distanciaLodDetalhes: 60f);
            CombinadorIlha.DesligarSombraEmPropsPequenosFora(raizObj, limiteTamanho: 1.6f);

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

        private static Vector2[] MontarBaobasESombras(Transform pai, List<Vector2> arbustosGrandes)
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

                // M1-06 + Bloco A + A8-04: grupo orgânico na base do baobá (pedras avermelhadas enterradas + arbustos tingidos enterrados 20-30%).
                float aBase = i * 1.25f + 0.35f;
                Vector2 pPedra1 = b.pos + new Vector2(Mathf.Cos(aBase), Mathf.Sin(aBase)) * 2.55f;
                Vector2 pPedra2 = b.pos + new Vector2(Mathf.Cos(aBase + 2.3f), Mathf.Sin(aBase + 2.3f)) * 2.85f;
                Vector2 pArb1 = b.pos + new Vector2(Mathf.Cos(aBase + 1.15f), Mathf.Sin(aBase + 1.15f)) * 2.30f;
                Vector2 pArb2 = b.pos + new Vector2(Mathf.Cos(aBase + 3.55f), Mathf.Sin(aBase + 3.55f)) * 2.45f;
                ColocarRochaEnterrada(pai, $"RochedoSavana_{(i % 5) + 1}", $"PedraBaoba_{i + 1}_A", pPedra1, b.giro + 40f, 0.42f, fracaoEnterrada: 0.40f);
                ColocarRochaEnterrada(pai, $"PedrinhaSavana_{(i % 2) + 1}", $"PedraBaoba_{i + 1}_B", pPedra2, b.giro + 165f, 0.95f, fracaoEnterrada: 0.40f, camadaDetalhe: true);

                string prefArb1 = PodeColocarArbustoGrande(pArb1, arbustosGrandes) ? "ArbustoSavana_G" : "ArbustoSavana_P";
                if (prefArb1 == "ArbustoSavana_G") arbustosGrandes.Add(pArb1);
                ColocarVegetacaoEnterrada(pai, prefArb1, $"ArbustoBaoba_{i + 1}_A", pArb1,
                    b.giro + 90f, EscalaVegetacaoDeterministica(i * 11 + 3), FracaoEnterradaDeterministica(i * 7 + 1));
                ColocarVegetacaoEnterrada(pai, "ArbustoSavana_P", $"ArbustoBaoba_{i + 1}_B", pArb2,
                    b.giro + 225f, EscalaVegetacaoDeterministica(i * 11 + 8), FracaoEnterradaDeterministica(i * 7 + 4));
                if ((i & 1) == 0)
                {
                    Vector2 pTora = b.pos + new Vector2(Mathf.Cos(aBase + 4.8f), Mathf.Sin(aBase + 4.8f)) * 3.15f;
                    ColocarNoChao(pai, "ToraSavana_A", $"ToraBaoba_{i + 1}", pTora, b.giro + 55f, 0.95f, afundar: 0.08f);
                }
            }
            return posicoes;
        }

        private static Vector2[] MontarArvoresSecasEMarcas(Transform pai)
        {
            // 4 primeiras árvores (ForestNature Tree_Bare_*) formam a trilha marcada apontando até o MonteDeTerra em (-7.2, 12.2).
            Vector2 alvoTesouro = new Vector2(-7.2f, 12.2f);
            (string modelo, Vector2 pos, float giro, float escala, bool marcada)[] arvores =
            {
                ("ArvoreSeca_A", new Vector2(-4.5f, -11.5f), 15f, 1.05f, true),
                ("ArvoreSeca_B", new Vector2(-9.5f, -5.5f), 110f, 1.00f, true),
                ("ArvoreSeca_A", new Vector2(-12.5f, 1.5f), 205f, 1.02f, true),
                ("ArvoreSeca_B", new Vector2(-10.5f, 8.2f), 290f, 0.96f, true),

                // 6 árvores secas de ambientação misturando ForestNature Tree_Bare_* e HalloweenBits tree_dead_*
                ("ArvoreSeca_C", new Vector2(-4.4f, 12.4f),  35f, 0.96f, false), // emoldura o recanto do baú enterrado
                ("ArvoreSeca_D", new Vector2(11.0f, -11.0f), 45f, 0.95f, false),
                ("ArvoreSeca_B", new Vector2(15.2f, 5.4f), 170f, 1.05f, false),
                ("ArvoreSeca_C", new Vector2(-15.5f, 3.8f), 255f, 1.00f, false),
                ("ArvoreSeca_D", new Vector2(2.2f, 14.5f), 320f, 0.92f, false),
                ("ArvoreSeca_A", new Vector2(7.5f, 1.2f), 88f, 0.90f, false),
            };

            GameObject prefabMarca = CarregarPrefabSavana("MarcaArvore");
            var posicoes = new Vector2[arvores.Length];

            for (int i = 0; i < arvores.Length; i++)
            {
                var a = arvores[i];
                posicoes[i] = a.pos;
                ColocarNoChao(pai, a.modelo, $"ArvoreSeca_{i + 1}", a.pos, a.giro, a.escala, afundar: 0.24f);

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

        private static void MontarRochasEGrupos(Transform paiNorte, Transform paiSul, List<Vector2> arbustosGrandes)
        {
            // Bloco A1: afloramentos avermelhados (ForestNature + Rocha_Savana.mat) com bases enterradas 38–42% no terreno.
            (int rockIdx, Vector2 pos, float giro, float escala, bool norte, bool comArbusto)[] grupos =
            {
                // Norte: emolduram o recanto do baú enterrado e a duna norte atrás dos totens
                (2, new Vector2(-9.8f, 13.8f),  25f, 1.22f, true,  true),
                (1, new Vector2(-4.4f, 14.5f), 115f, 1.08f, true,  true),
                (4, new Vector2(-6.4f, 16.0f), 200f, 1.00f, true,  false),
                (3, new Vector2( 3.2f, 17.2f),  40f, 1.18f, true,  true),
                (5, new Vector2( 7.2f, 16.0f), 155f, 1.14f, true,  true),
                (2, new Vector2(11.0f, 12.6f), 280f, 1.16f, true,  true),
                (1, new Vector2(-14.8f, 9.6f),  70f, 1.12f, true,  true),
                (4, new Vector2( 0.8f, 10.6f),  15f, 0.86f, true,  true),

                // Sul, Colina Leste e promontórios costeiros (silhueta marcante do mar)
                (5, new Vector2(15.0f,  2.0f),  60f, 1.36f, false, true),
                (1, new Vector2(13.2f,  6.4f), 190f, 1.22f, false, true),
                (3, new Vector2( 9.4f,  4.4f), 310f, 0.92f, false, true),
                (2, new Vector2(16.2f, -6.2f),  85f, 1.16f, false, true),
                (4, new Vector2(-15.8f, -9.0f), 230f, 1.18f, false, true),
                (5, new Vector2(-17.2f, -1.6f), 125f, 1.22f, false, true),
                (3, new Vector2( 5.0f, -15.6f), 340f, 0.88f, false, true),
                (1, new Vector2(-8.2f, -14.8f),  50f, 0.96f, false, true),
            };

            for (int i = 0; i < grupos.Length; i++)
            {
                var g = grupos[i];
                Transform destino = g.norte ? paiNorte : paiSul;
                float fracao = 0.38f + (i % 3) * 0.03f; // 38% a 44% enterrado
                ColocarRochaEnterrada(destino, $"RochedoSavana_{g.rockIdx}", $"Rochedo_{i + 1:00}", g.pos, g.giro, g.escala, fracao);

                // 2 pedregulhos satélites em volta do rochedo principal (também enterrados 38–42%)
                float rad = g.giro * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                Vector2 perp = new Vector2(-dir.y, dir.x);

                int subA = (g.rockIdx % 5) + 1;
                ColocarRochaEnterrada(destino, $"RochedoSavana_{subA}", $"Pedregulho_{i + 1:00}_A",
                    g.pos + dir * (1.85f * g.escala), g.giro + 75f, g.escala * 0.48f, fracaoEnterrada: 0.40f);
                if ((i & 1) == 0)
                {
                    ColocarRochaEnterrada(destino, $"PedrinhaSavana_{(i % 2) + 1}", $"Pedregulho_{i + 1:00}_B",
                        g.pos - perp * (1.65f * g.escala), g.giro + 195f, g.escala * 0.95f, fracaoEnterrada: 0.40f, camadaDetalhe: true);
                }
                if (g.comArbusto)
                {
                    Vector2 posArb = g.pos + perp * (1.60f * g.escala);
                    string modeloArb = (i % 3) == 0 ? "ArbustoSavana_G" : ((i % 3) == 1 ? "ArbustoSavana_M" : "ArbustoSavana_P");
                    if (EhArbustoGrande(modeloArb))
                    {
                        if (PodeColocarArbustoGrande(posArb, arbustosGrandes)) arbustosGrandes.Add(posArb);
                        else modeloArb = "ArbustoSavana_P";
                    }
                    ColocarVegetacaoEnterrada(destino, modeloArb, $"ArbustoRocha_{i + 1:00}", posArb,
                        g.giro + 130f, EscalaVegetacaoDeterministica(100 + i * 13), FracaoEnterradaDeterministica(100 + i * 5));
                }
            }

            // A8-03: muralhas/pilares/entulhos de pedra cinza removidos da Savana;
            // emolduramento sutil atrás da pintura rupestre com rochedos avermelhados do bioma (Rocha_Savana.mat).
            ColocarRochaEnterrada(paiNorte, "RochedoSavana_2", "Santuario_RochaOeste", new Vector2(-4.8f, 7.8f), 28f, 0.58f, fracaoEnterrada: 0.42f);
            ColocarRochaEnterrada(paiNorte, "RochedoSavana_4", "Santuario_RochaLeste", new Vector2( 4.8f, 7.8f), -32f, 0.58f, fracaoEnterrada: 0.42f);

            // Primeiro plano lateral (pedra enterrada + arbustos tingidos enterrados 20-30% na camada 8, fora do eixo da trilha)
            ColocarRochaEnterrada(paiSul, "RochedoSavana_3", "PrimeiroPlano_PedraOeste", new Vector2(-2.2f, -3.4f), 32f, 0.44f, fracaoEnterrada: 0.42f);
            ColocarVegetacaoEnterrada(paiSul, "ArbustoSavana_P", "PrimeiroPlano_ArbustoOeste", new Vector2(-3.1f, -2.8f), 110f, 0.88f, 0.25f);
            MarcarCamadaDetalhe(ColocarNoChao(paiSul, "ToraSavana_B", "PrimeiroPlano_ToraLeste", new Vector2(4.6f, -1.0f), 64f, 0.95f, afundar: 0.08f));
            Vector2 posArbLeste = new Vector2(5.2f, -1.8f);
            string prefArbLeste = PodeColocarArbustoGrande(posArbLeste, arbustosGrandes) ? "ArbustoSavana_M" : "ArbustoSavana_P";
            if (EhArbustoGrande(prefArbLeste)) arbustosGrandes.Add(posArbLeste);
            ColocarVegetacaoEnterrada(paiSul, prefArbLeste, "PrimeiroPlano_ArbustoLeste", posArbLeste, 25f, 0.92f, 0.26f);
        }

        /// <summary>
        /// M1-06: referência de escala humana legível do mar a 80-120 m — acampamento de exploradores
        /// com abrigo, tendas de lona, cerca em arco, fogueira e suprimentos no patamar sudeste da praia.
        /// </summary>
        private static void MontarAcampamentoSavana(Transform pai)
        {
            var setor = new GameObject("Acampamento_Savana");
            setor.transform.SetParent(pai, false);

            // Estruturas principais (escala humana, lona amarela/bege e teto de madeira bem visíveis do mar)
            ColocarNoChao(setor.transform, "AbrigoSavana",      "Acamp_Abrigo",       new Vector2(11.4f, -8.4f), 215f, 1.05f, afundar: 0.10f);
            ColocarNoChao(setor.transform, "TendaGrandeSavana", "Acamp_TendaGrande",  new Vector2( 8.2f, -10.6f), 145f, 1.05f, afundar: 0.08f);
            ColocarNoChao(setor.transform, "TendaAbertaSavana", "Acamp_TendaAberta",  new Vector2(12.8f, -11.6f), 260f, 1.00f, afundar: 0.08f);

            // Centro do acampamento: fogueira, colchonete, balde, barris, caixotes e tora como banco
            ColocarNoChao(setor.transform, "FogueiraSavana",    "Acamp_Fogueira",     new Vector2( 9.8f, -8.4f),  25f, 1.05f, afundar: 0.04f);
            ColocarNoChao(setor.transform, "ColchoneteSavana",  "Acamp_Colchonete",   new Vector2( 9.0f, -9.8f), 150f, 1.00f, afundar: 0.02f);
            ColocarNoChao(setor.transform, "BaldeSavana",       "Acamp_Balde",        new Vector2(10.6f, -9.1f),  40f, 1.00f, afundar: 0.02f);
            ColocarNoChao(setor.transform, "BarrilSavana",      "Acamp_Barril1",      new Vector2(12.4f, -7.2f),  15f, 1.05f, afundar: 0.04f);
            ColocarNoChao(setor.transform, "CaixotesSavana",    "Acamp_Caixotes",     new Vector2(13.2f, -8.6f), 200f, 1.00f, afundar: 0.05f);
            ColocarNoChao(setor.transform, "ToraSavana_A",      "Acamp_BancoTora",    new Vector2( 8.6f, -7.4f),  35f, 0.85f, afundar: 0.06f);
            ColocarNoChao(setor.transform, "PlacaSavana",       "Acamp_PlacaTrilha",  new Vector2( 5.4f, -10.6f), 160f, 1.05f, afundar: 0.06f);

            // Cercado de madeira em arco contornando o acampamento (referência de escala claríssima do mar!)
            (string prefab, Vector2 pos, float giro)[] cercas =
            {
                ("CercaSavana",       new Vector2( 6.2f, -12.6f),  12f),
                ("CercaSavana",       new Vector2( 8.4f, -13.1f),  -8f),
                ("PortaoCercaSavana", new Vector2(10.6f, -13.2f), -18f),
                ("CercaSavana",       new Vector2(12.8f, -12.8f), -35f),
                ("CercaSavana",       new Vector2(14.6f, -11.2f), -72f),
                ("CercaSavana",       new Vector2(15.0f,  -8.9f), -98f),
                // Pequeno marco/cerca na enseada de chegada sul guiando para a trilha
                ("CercaSavana",       new Vector2(-1.8f, -14.2f),  22f),
                ("PlacaSavana",       new Vector2(-0.5f, -14.0f), 188f),
            };
            for (int i = 0; i < cercas.Length; i++)
            {
                ColocarNoChao(setor.transform, cercas[i].prefab, $"Acamp_Cerca_{i + 1:00}",
                    cercas[i].pos, cercas[i].giro, 1.00f, afundar: 0.08f);
            }
        }

        private static void MontarCapimEVegetacaoCosta(Transform paiA, Transform paiB, Vector2[] posBaobas,
            Vector2 posFotoXZ, List<Vector2> arbustosGrandes)
        {
            var sorteio = new System.Random(55101);
            int colocados = 0;
            const int Alvo = 76;

            for (int tentativa = 0; tentativa < 1600 && colocados < Alvo; tentativa++)
            {
                float x = (float)(sorteio.NextDouble() * 40.0 - 20.0);
                float z = (float)(sorteio.NextDouble() * 40.0 - 20.0);
                float y = GerarTerrenoSavana.Altura(x, z);
                if (y < 0.72f) continue; // permite vegetação costeira logo acima da faixa úmida

                Vector2 pos = new Vector2(x, z);

                // Mantém a clareira dos totens, o recanto do baú, o acampamento, o entorno do PontoFotoDentro (≥ 4,8 m) e a trilha limpos.
                if (new Vector2(x, z - 3.0f).sqrMagnitude < 22f) continue;
                if (new Vector2(x + 7.2f, z - 12.2f).sqrMagnitude < 6.25f) continue;
                if (new Vector2(x - 10.6f, z + 9.8f).sqrMagnitude < 20f) continue;
                if ((pos - posFotoXZ).sqrMagnitude < 23.04f) continue; // raio 4,8 m em torno do PontoFotoDentro
                if (DistanciaSegmento2D(pos, new Vector2(1.4f, -6.5f), new Vector2(0.0f, 2.0f)) < 2.2f) continue; // trilha livre

                bool muitoPertoBaoba = false;
                for (int b = 0; b < posBaobas.Length; b++)
                {
                    if ((pos - posBaobas[b]).sqrMagnitude < 4.5f)
                    {
                        muitoPertoBaoba = true;
                        break;
                    }
                }
                if (muitoPertoBaoba) continue;

                int tipo = colocados % 6;
                string modelo = tipo == 0 ? "CapimSeco_A"
                    : tipo == 1 ? "CapimSeco_B"
                    : tipo == 2 ? "CapimSavana_CC0"
                    : tipo == 3 ? "CapimSavana_CC0"
                    : tipo == 4 ? "ArbustoSavana_P"
                    : "ArbustoSavana_M";

                if (EhArbustoGrande(modelo))
                {
                    if (!PodeColocarArbustoGrande(pos, arbustosGrandes)) continue;
                    arbustosGrandes.Add(pos);
                }

                float giro = (float)(sorteio.NextDouble() * 360.0);
                // A8-04: tamanho variado determinístico entre 0,75 e 1,25 e base enterrada 20–30%.
                float escala = 0.75f + (float)(sorteio.NextDouble() * 0.50);
                float fracaoEnterrada = 0.20f + (float)(sorteio.NextDouble() * 0.10);
                Transform pai = colocados < Alvo / 2 ? paiA : paiB;
                ColocarVegetacaoEnterrada(pai, modelo, $"VegSavana_{colocados + 1:00}", pos, giro, escala, fracaoEnterrada);
                colocados++;
            }

            // Grupos costeiros na borda da praia (pedras avermelhadas enterradas + arbustos/grama tingidos enterrados 20-30% na camada 8)
            Vector2[] pontosCosta =
            {
                new Vector2( 2.8f, -15.4f),
                new Vector2(-6.4f, -15.8f),
                new Vector2(-14.6f, -12.6f),
                new Vector2(-18.5f,  4.8f),
                new Vector2(-12.8f, 15.8f),
                new Vector2( 14.5f, 13.6f),
                new Vector2( 19.6f, -2.0f),
                new Vector2( 15.8f, -13.6f),
            };
            for (int i = 0; i < pontosCosta.Length; i++)
            {
                Vector2 p = pontosCosta[i];
                float giro = i * 47f + 15f;
                ColocarRochaEnterrada(paiB, $"RochedoSavana_{(i % 5) + 1}", $"CostaPedra_{i + 1}", p, giro, 0.42f, fracaoEnterrada: 0.40f);
                ColocarVegetacaoEnterrada(paiB, "ArbustoSavana_P", $"CostaArbusto_{i + 1}", p + new Vector2(0.85f, 0.45f),
                    giro + 80f, EscalaVegetacaoDeterministica(300 + i * 7), FracaoEnterradaDeterministica(300 + i * 3));
                ColocarVegetacaoEnterrada(paiB, "CapimSavana_CC0", $"CostaCapim_{i + 1}", p + new Vector2(-0.75f, 0.55f),
                    giro + 140f, EscalaVegetacaoDeterministica(350 + i * 9), FracaoEnterradaDeterministica(350 + i * 5));
                if ((i % 3) == 0)
                    MarcarCamadaDetalhe(ColocarNoChao(paiB, "ToraSavana_B", $"CostaTora_{i + 1}", p + new Vector2(0.4f, -0.9f), giro + 30f, 0.85f, afundar: 0.07f));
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

                // Pedra-símbolo encaixada na face frontal (+Z) do novo Totem KayKit CC0 (profundidade 0,76 m -> z = +0,43 m).
                GameObject pedraEncaixada = (GameObject)PrefabUtility.InstantiatePrefab(CarregarPrefabSavana(s.prefabPedra), totem.transform);
                pedraEncaixada.name = "PedraEncaixada";
                pedraEncaixada.transform.localPosition = new Vector3(0f, 1.34f, 0.43f);
                pedraEncaixada.transform.localRotation = Quaternion.identity;
                pedraEncaixada.transform.localScale = Vector3.one * 1.24f;
                pedraEncaixada.SetActive(false);

                // Tracinhos I, II, III na base frontal (+Z) do totem reforçando a leitura da PinturaRupestre.
                for (int t = 0; t < s.ordem; t++)
                {
                    float offsetX = (t - (s.ordem - 1) * 0.5f) * 0.12f;
                    var traco = (GameObject)PrefabUtility.InstantiatePrefab(prefabTraco, totem.transform);
                    traco.name = $"MarcaOrdem_{t + 1}";
                    traco.transform.localPosition = new Vector3(offsetX, 0.48f, 0.50f);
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

            // Bloco A7: depois de cavar, revela a cova aberta (HalloweenBits floor_dirt_grave) sob o baú
            // e a pá (RPGTools shovel) cravada na terra ao lado, reaproveitando o gancho RecompensaAtivarObjeto.
            GameObject covaAberta = ColocarNoChao(setor.transform, "CovaAbertaSavana", "CovaAberta_Tesouro",
                posTesouro, giroTesouro, 1.0f, afundar: 0.04f);
            covaAberta.SetActive(false);

            Vector2 posPaCova = posTesouro + new Vector2(1.02f, -0.38f);
            GameObject paCova = ColocarNoChao(setor.transform, "Pa", "Pa_AoLadoDaCova",
                posPaCova, giroTesouro + 52f, 1.05f, afundar: 0.14f);
            paCova.transform.localRotation = Quaternion.Euler(20f, giroTesouro + 52f, -16f);
            foreach (Collider colPa in paCova.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(colPa);
            paCova.SetActive(false);

            // Recompensas em ordem: esconde o monte -> mostra baú, cova aberta e pá ao lado -> anima tampa e dá pistola + 2 cartuchos -> 150 XP.
            var recEsconderMonte = setor.AddComponent<RecompensaAtivarObjeto>();
            ConfigurarAtivarObjetos(recEsconderMonte, new[] { monte }, estadoAtivo: false);

            var recMostrarBau = setor.AddComponent<RecompensaAtivarObjeto>();
            ConfigurarAtivarObjetos(recMostrarBau, new[] { bau, covaAberta, paCova }, estadoAtivo: true);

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
            // Pá cravada levemente inclinada no chão perto da 1ª árvore marcada na chegada sul (fácil de encontrar).
            CriarColetavelIlha(pai, "Pa_Ilha", "savana/pa_inicial", "pa", 1, "Pa",
                new Vector2(-3.2f, -12.0f), alturaExtra: -0.06f, rotacao: new Vector3(16f, 35f, 12f),
                escala: 1.0f, matBrilho: matBrilho, alturaBrilho: 0.48f);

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

        /// <summary>
        /// Bloco A1: posiciona uma pedra/rochedo enterrando exatamente <paramref name="fracaoEnterrada"/> (35–45%)
        /// da sua altura real no terreno para eliminar qualquer aspecto de pedra equilibrada na ponta sobre a areia.
        /// </summary>
        private static GameObject ColocarRochaEnterrada(Transform pai, string nomePrefab, string nomeObjeto,
            Vector2 pos, float giroY, float escala, float fracaoEnterrada = 0.40f, bool camadaDetalhe = false)
        {
            GameObject prefab = CarregarPrefabSavana(nomePrefab);
            Bounds b = LimitesLocais(prefab);
            float alturaReal = Mathf.Max(0.4f, b.size.y * escala);
            float afundar = alturaReal * Mathf.Clamp(fracaoEnterrada, 0.35f, 0.45f);
            GameObject obj = ColocarNoChao(pai, nomePrefab, nomeObjeto, pos, giroY, escala, afundar);
            if (camadaDetalhe)
                MarcarCamadaDetalhe(obj);
            return obj;
        }

        /// <summary>
        /// A8-04: posiciona arbusto/capim na camada 8 enterrando 20–30% da altura real e variando tamanho (0,75–1,25).
        /// </summary>
        private static GameObject ColocarVegetacaoEnterrada(Transform pai, string nomePrefab, string nomeObjeto,
            Vector2 pos, float giroY, float escala, float fracaoEnterrada = 0.25f)
        {
            float escalaSegura = Mathf.Clamp(escala, 0.75f, 1.25f);
            GameObject prefab = CarregarPrefabSavana(nomePrefab);
            Bounds b = LimitesLocais(prefab);
            float alturaReal = Mathf.Max(0.25f, b.size.y * escalaSegura);
            float afundar = alturaReal * Mathf.Clamp(fracaoEnterrada, 0.20f, 0.30f);
            GameObject obj = ColocarNoChao(pai, nomePrefab, nomeObjeto, pos, giroY, escalaSegura, afundar);
            MarcarCamadaDetalhe(obj);
            return obj;
        }

        private static bool EhArbustoGrande(string nomePrefab) =>
            nomePrefab == "ArbustoSavana_G" || nomePrefab == "ArbustoSavana_M";

        private static bool PodeColocarArbustoGrande(Vector2 pos, List<Vector2> existentes)
        {
            float minSq = DistanciaMinimaArbustoGrande * DistanciaMinimaArbustoGrande;
            for (int i = 0; i < existentes.Count; i++)
            {
                if ((pos - existentes[i]).sqrMagnitude < minSq)
                    return false;
            }
            return true;
        }

        private static float EscalaVegetacaoDeterministica(int indice)
        {
            uint h = (uint)(indice * 747796405 + 2891336453);
            h = ((h >> ((int)(h >> 28) + 4)) ^ h) * 277803737u;
            float t = ((h ^ (h >> 22)) & 0x00FFFFFFu) / 16777216f;
            return 0.75f + t * 0.50f;
        }

        private static float FracaoEnterradaDeterministica(int indice)
        {
            uint h = (uint)(indice * 1664525 + 1013904223);
            h = (h ^ (h >> 15)) * 2246822519u;
            float t = ((h ^ (h >> 13)) & 0x00FFFFFFu) / 16777216f;
            return 0.20f + t * 0.10f;
        }

        private static float DistanciaSegmento2D(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 1e-6f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>
        /// A8-03/A8-04: valida geometricamente o enquadramento do PontoFotoDentro (FOV 60° vertical / 2,17:1),
        /// garantindo que nenhum renderizador fique a menos de 4 m dentro do quadro e que Trilha, Acácias e Totens
        /// estejam visíveis sem obstrução. Remove enfeites bloqueantes automaticamente (nunca puzzles/colecionáveis/saques).
        /// </summary>
        private static void ConferirELimparPontoFotoDentro(GameObject raizObj, Transform pontoFotoDentro,
            Transform loteBaobas, Transform lotePuzzleTotens)
        {
            const float FovVertical = 60f;
            const float Aspecto = 2340f / 1080f;
            const float DistanciaMinima = 4.0f;

            Transform raiz = raizObj.transform;
            Transform baobaOeste = loteBaobas.Find("Baoba_4");
            Transform baobaLeste = loteBaobas.Find("Baoba_3");
            Transform totemSol = lotePuzzleTotens.Find("Puzzle_TresTotens/Totem_I_Sol");
            Transform totemLua = lotePuzzleTotens.Find("Puzzle_TresTotens/Totem_II_Lua");
            Transform totemOnda = lotePuzzleTotens.Find("Puzzle_TresTotens/Totem_III_Onda");

            if (baobaOeste == null || baobaLeste == null || totemSol == null || totemLua == null || totemOnda == null)
                throw new InvalidOperationException($"{Marca} Alvos obrigatórios do PontoFotoDentro ausentes na cena.");

            Bounds bBaobaOeste = BoundsHierarquiaMundo(baobaOeste);
            Bounds bBaobaLeste = BoundsHierarquiaMundo(baobaLeste);
            Bounds bTotemSol = BoundsHierarquiaMundo(totemSol);
            Bounds bTotemLua = BoundsHierarquiaMundo(totemLua);
            Bounds bTotemOnda = BoundsHierarquiaMundo(totemOnda);

            Vector3 pontoTrilha = new Vector3(0.75f, GerarTerrenoSavana.Altura(0.75f, -1.8f) + 0.15f, -1.8f);
            var alvos = new[]
            {
                new AlvoCamera("Trilha", pontoTrilha, null),
                new AlvoCamera("Acacia_Baoba_4", new Vector3(bBaobaOeste.center.x, Mathf.Lerp(bBaobaOeste.min.y, bBaobaOeste.max.y, 0.72f), bBaobaOeste.center.z), baobaOeste),
                new AlvoCamera("Acacia_Baoba_3", new Vector3(bBaobaLeste.center.x, Mathf.Lerp(bBaobaLeste.min.y, bBaobaLeste.max.y, 0.72f), bBaobaLeste.center.z), baobaLeste),
                new AlvoCamera("Totem_I_Sol", bTotemSol.center, totemSol),
                new AlvoCamera("Totem_II_Lua", bTotemLua.center, totemLua),
                new AlvoCamera("Totem_III_Onda", bTotemOnda.center, totemOnda),
            };

            var alvosProtegidos = new HashSet<Transform> { baobaOeste, baobaLeste, totemSol, totemLua, totemOnda };

            Vector3 olho = pontoFotoDentro.position;
            Vector3 frente = pontoFotoDentro.forward;
            Vector3 direita = pontoFotoDentro.right;
            Vector3 cima = pontoFotoDentro.up;
            float tanMeioV = Mathf.Tan(FovVertical * 0.5f * Mathf.Deg2Rad);
            float tanMeioH = tanMeioV * Aspecto;

            Plane[] planosProximos = CriarPlanosFrustum(olho, frente, direita, cima, tanMeioH * 1.02f, tanMeioV * 1.02f, 0.05f, DistanciaMinima);

            // Passe 1: remove enfeites (nunca puzzles, colecionáveis ou saques) que estejam a < 4 m no quadro ou bloqueando alvos.
            var enfeitesRemover = new HashSet<GameObject>();
            MeshRenderer[] renderers = raizObj.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer r = renderers[i];
                if (!EhRendererVerificavel(r, out MeshFilter mf)) continue;

                Bounds b = BoundsMundo(mf);
                bool obstaculo = (Mathf.Sqrt(b.SqrDistance(olho)) < DistanciaMinima && BoundsCruzaPlanos(b, planosProximos));
                if (!obstaculo)
                {
                    for (int a = 0; a < alvos.Length; a++)
                    {
                        if (alvos[a].RaizAlvo != null && r.transform.IsChildOf(alvos[a].RaizAlvo)) continue;
                        if (SegmentoCruzaBounds(olho, alvos[a].Ponto, b))
                        {
                            obstaculo = true;
                            break;
                        }
                    }
                }

                if (obstaculo && !EhProtegidoDeRemocao(r.transform, raiz, alvosProtegidos))
                {
                    GameObject instancia = ObterInstanciaEnfeite(r.transform, raiz);
                    if (instancia != null) enfeitesRemover.Add(instancia);
                }
            }

            foreach (GameObject enfeite in enfeitesRemover)
            {
                if (enfeite == null) continue;
                Debug.Log($"{Marca} PontoFotoDentro: removendo enfeite bloqueante '{enfeite.name}'.");
                Object.DestroyImmediate(enfeite);
            }

            // Passe 2: conferência final obrigatória.
            renderers = raizObj.GetComponentsInChildren<MeshRenderer>(true);
            var obstaculos = new List<string>();
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer r = renderers[i];
                if (!EhRendererVerificavel(r, out MeshFilter mf)) continue;

                Bounds b = BoundsMundo(mf);
                float dist = Mathf.Sqrt(b.SqrDistance(olho));
                if (dist < DistanciaMinima && BoundsCruzaPlanos(b, planosProximos))
                    obstaculos.Add($"objeto a <4m no quadro: {ObterNomeCaminho(r.transform, raiz)} ({dist:0.00}m)");
            }

            int alvosVisiveis = 0;
            for (int a = 0; a < alvos.Length; a++)
            {
                AlvoCamera alvo = alvos[a];
                if (!PontoNoQuadro(olho, direita, cima, frente, tanMeioH, tanMeioV, alvo.Ponto, margem: 0.96f))
                {
                    obstaculos.Add($"alvo fora do cone 60°/2,17:1: {alvo.Nome}");
                    continue;
                }

                bool bloqueado = false;
                for (int i = 0; i < renderers.Length; i++)
                {
                    MeshRenderer r = renderers[i];
                    if (!EhRendererVerificavel(r, out MeshFilter mf)) continue;
                    if (alvo.RaizAlvo != null && r.transform.IsChildOf(alvo.RaizAlvo)) continue;

                    if (SegmentoCruzaBounds(olho, alvo.Ponto, BoundsMundo(mf)))
                    {
                        obstaculos.Add($"bloqueia {alvo.Nome}: {ObterNomeCaminho(r.transform, raiz)}");
                        bloqueado = true;
                        break;
                    }
                }
                if (!bloqueado) alvosVisiveis++;
            }

            Debug.Log($"{Marca} PontoFotoDentro: alvos visíveis {alvosVisiveis}/{alvos.Length}, obstáculos {obstaculos.Count}");
            if (alvosVisiveis < alvos.Length || obstaculos.Count > 0)
            {
                throw new InvalidOperationException(
                    $"{Marca} PontoFotoDentro reprovado ({alvosVisiveis}/{alvos.Length} alvos visíveis, {obstaculos.Count} obstáculos): " +
                    string.Join(" | ", obstaculos));
            }
        }

        private static bool EhRendererVerificavel(MeshRenderer r, out MeshFilter mf)
        {
            mf = null;
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) return false;
            if (r.gameObject.name.StartsWith("Terreno_", StringComparison.Ordinal)) return false;
            return r.TryGetComponent(out mf) && mf.sharedMesh != null;
        }

        private static bool EhProtegidoDeRemocao(Transform t, Transform raiz, HashSet<Transform> alvosProtegidos)
        {
            Transform cur = t;
            while (cur != null && cur != raiz)
            {
                if (alvosProtegidos.Contains(cur)) return true;
                GameObject go = cur.gameObject;
                string nome = go.name;
                if (nome.StartsWith("Terreno_", StringComparison.Ordinal)
                    || nome == "PontoFotoDentro"
                    || nome == "PontoEstresse"
                    || nome.IndexOf("Puzzle", StringComparison.OrdinalIgnoreCase) >= 0
                    || nome.IndexOf("Chaves", StringComparison.OrdinalIgnoreCase) >= 0
                    || nome.IndexOf("Colecionave", StringComparison.OrdinalIgnoreCase) >= 0
                    || nome.IndexOf("Recursos", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
                if (go.TryGetComponent<ControladorPuzzle>(out _)
                    || go.TryGetComponent<Gatilho>(out _)
                    || go.TryGetComponent<RecompensaPuzzle>(out _)
                    || go.TryGetComponent<IInteragivel>(out _)
                    || go.TryGetComponent<Colecionavel>(out _)
                    || go.TryGetComponent<ColetavelIlha>(out _)
                    || go.TryGetComponent<ZonaCalor>(out _)
                    || go.TryGetComponent<InteragivelPinturaRupestre>(out _))
                {
                    return true;
                }
                cur = cur.parent;
            }
            return false;
        }

        private static GameObject ObterInstanciaEnfeite(Transform t, Transform raiz)
        {
            Transform cur = t;
            while (cur != null && cur.parent != null && cur.parent != raiz)
            {
                string nomePai = cur.parent.name;
                if (nomePai.StartsWith("Lote_", StringComparison.Ordinal) || nomePai == "Acampamento_Savana")
                    return cur.gameObject;
                cur = cur.parent;
            }
            return null;
        }

        private static string ObterNomeCaminho(Transform t, Transform raiz)
        {
            GameObject inst = ObterInstanciaEnfeite(t, raiz);
            return inst != null ? inst.name : t.name;
        }

        private static Bounds BoundsMundo(MeshFilter mf)
        {
            Bounds lb = mf.sharedMesh.bounds;
            Matrix4x4 m = mf.transform.localToWorldMatrix;
            Vector3 c = m.MultiplyPoint3x4(lb.center);
            Vector3 e = new Vector3(
                Mathf.Abs(m.m00) * lb.extents.x + Mathf.Abs(m.m01) * lb.extents.y + Mathf.Abs(m.m02) * lb.extents.z,
                Mathf.Abs(m.m10) * lb.extents.x + Mathf.Abs(m.m11) * lb.extents.y + Mathf.Abs(m.m12) * lb.extents.z,
                Mathf.Abs(m.m20) * lb.extents.x + Mathf.Abs(m.m21) * lb.extents.y + Mathf.Abs(m.m22) * lb.extents.z);
            return new Bounds(c, e * 2f);
        }

        private static Bounds BoundsHierarquiaMundo(Transform raizAlvo)
        {
            Bounds limites = new Bounds(raizAlvo.position, Vector3.zero);
            bool primeiro = true;
            foreach (MeshRenderer r in raizAlvo.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!r.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null) continue;
                Bounds b = BoundsMundo(mf);
                if (primeiro) { limites = b; primeiro = false; }
                else limites.Encapsulate(b);
            }
            return limites;
        }

        private static Plane[] CriarPlanosFrustum(Vector3 olho, Vector3 frente, Vector3 direita, Vector3 cima,
            float tanMeioH, float tanMeioV, float nearDist, float farDist)
        {
            return new[]
            {
                new Plane(frente, olho + frente * nearDist),
                new Plane(-frente, olho + frente * farDist),
                new Plane((frente * tanMeioH + direita).normalized, olho),
                new Plane((frente * tanMeioH - direita).normalized, olho),
                new Plane((frente * tanMeioV + cima).normalized, olho),
                new Plane((frente * tanMeioV - cima).normalized, olho),
            };
        }

        private static bool BoundsCruzaPlanos(Bounds b, Plane[] planos)
        {
            Vector3 c = b.center;
            Vector3 e = b.extents;
            for (int i = 0; i < planos.Length; i++)
            {
                Vector3 n = planos[i].normal;
                Vector3 pMax = new Vector3(
                    c.x + (n.x >= 0f ? e.x : -e.x),
                    c.y + (n.y >= 0f ? e.y : -e.y),
                    c.z + (n.z >= 0f ? e.z : -e.z));
                if (planos[i].GetDistanceToPoint(pMax) < 0f)
                    return false;
            }
            return true;
        }

        private static bool PontoNoQuadro(Vector3 olho, Vector3 direita, Vector3 cima, Vector3 frente,
            float tanMeioH, float tanMeioV, Vector3 ponto, float margem)
        {
            Vector3 d = ponto - olho;
            float z = Vector3.Dot(d, frente);
            if (z <= 0.1f) return false;
            float x = Vector3.Dot(d, direita);
            float y = Vector3.Dot(d, cima);
            return Mathf.Abs(x) <= z * tanMeioH * margem && Mathf.Abs(y) <= z * tanMeioV * margem;
        }

        private static bool SegmentoCruzaBounds(Vector3 inicio, Vector3 fim, Bounds caixa)
        {
            Vector3 dir = fim - inicio;
            float tMin = 0.01f;
            float tMax = 0.96f;
            Vector3 bMin = caixa.min;
            Vector3 bMax = caixa.max;

            for (int eixo = 0; eixo < 3; eixo++)
            {
                float o = inicio[eixo];
                float d = dir[eixo];
                if (Mathf.Abs(d) < 1e-6f)
                {
                    if (o < bMin[eixo] || o > bMax[eixo]) return false;
                }
                else
                {
                    float inv = 1f / d;
                    float t1 = (bMin[eixo] - o) * inv;
                    float t2 = (bMax[eixo] - o) * inv;
                    if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
                    if (t1 > tMin) tMin = t1;
                    if (t2 < tMax) tMax = t2;
                    if (tMin > tMax) return false;
                }
            }
            return tMin <= tMax;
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
            var materiaisToon = new HashSet<Material>();

            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = t.gameObject;
                go.isStatic = false;
                GameObjectUtility.SetStaticEditorFlags(go, 0);

                var renderer = go.GetComponent<MeshRenderer>();
                var filtro = go.GetComponent<MeshFilter>();
                if (renderer != null && renderer.enabled)
                {
                    if (filtro != null && filtro.sharedMesh != null)
                    {
                        Mesh m = filtro.sharedMesh;
                        for (int s = 0; s < m.subMeshCount; s++)
                            triangulos += (int)(m.GetIndexCount(s) / 3);
                    }

                    if (renderer.sharedMaterials != null)
                    {
                        foreach (Material m in renderer.sharedMaterials)
                        {
                            if (m != null && m.shader != null && m.shader.name == "Jogo/Toon")
                                materiaisToon.Add(m);
                        }
                    }
                }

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

            if (materiaisToon.Count > 4)
                Debug.LogWarning($"{Marca} Atenção: cena usa {materiaisToon.Count} materiais Jogo/Toon (limite 4).");
            else
                Debug.Log($"{Marca} Materiais Jogo/Toon na cena: {materiaisToon.Count}/4.");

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
            mat.enableInstancing = true;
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
            mat.enableInstancing = true;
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
