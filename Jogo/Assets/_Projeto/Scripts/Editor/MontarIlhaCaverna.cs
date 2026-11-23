using System;
using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;
using Jogo.Mundo;
using Jogo.Mundo.Caverna;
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
    /// Fase E8 — Ilha Caverna (GDD seções 0.2, 7.2, 8, 23 e 25):
    /// Editor determinístico e compatível com batchmode que gera:
    /// 1. Prefabs em <c>Resources/Modelos/Caverna/</c> a partir dos 21 FBX do Blender
    ///    (slot 0 = CorDeVertice / Jogo/Toon; slot 1 nos brilhantes = Jogo/Emissivo; colisores simples)
    ///    + prefabs auxiliares low-poly (abóbada, chama, água da poça, símbolos, itens e TochaEquipada com LuzTocha);
    /// 2. Itens (<c>ItemDefinicao</c> v2 em <c>Resources/Itens/</c>): minerio_ferro, minerio_cobre, salitre,
    ///    cogumelo (comida), carvao, polvora, engrenagem_grande, engrenagem_pequena, tanque_oxigenio, nadadeiras,
    ///    blueprints (cartucho, oxigênio, nadadeiras) e receitas (carvao, polvora, cartucho, tanque_oxigenio, nadadeiras);
    /// 3. Terreno rochoso esculpido (<c>Modelos/Caverna/TerrenoCaverna.asset</c>) e a cena aditiva "muda"
    ///    <c>Cenas/Ilha_Caverna.unity</c> com <see cref="RaizIlha"/>, ativação em 12 lotes, <see cref="ZonaEscuridaoCaverna"/>,
    ///    32 cristais emissivos, cogumelos luminosos, puzzles "Braseiros" (Sequência -> Portao + blueprint cartucho)
    ///    e "Engrenagens" (Todas -> PonteLevadica + blueprints oxigênio e nadadeiras), 6 colecionáveis e recursos (≤ 60 mil tri);
    /// 4. <see cref="BiomaDefinicao"/> "caverna" em <c>Resources/Biomas/caverna.asset</c> (nível 8, pré-req "tocha");
    /// 5. Inclusão de <c>Ilha_Caverna.unity</c> no <see cref="EditorBuildSettings"/> preservando as demais cenas.
    ///
    /// Uso pelo terminal:
    ///   ferramentas\rodar-no-unity.ps1 -Metodo Jogo.Ferramentas.MontarIlhaCaverna.Montar
    /// </summary>
    public static class MontarIlhaCaverna
    {
        private const string Marca = "[MontarIlhaCaverna]";
        private const string Raiz = "Assets/_Projeto";

        public const string CaminhoCena = Raiz + "/Cenas/Ilha_Caverna.unity";
        private const string PastaModelosFbx = Raiz + "/Modelos/Caverna";
        private const string PastaModelosSavanaFbx = Raiz + "/Modelos/Savana";
        private const string PastaPrefabs = Raiz + "/Resources/Modelos/Caverna";
        private const string PastaMateriais = Raiz + "/Materiais/Caverna";
        private const string PastaItens = Raiz + "/Resources/Itens";
        private const string PastaReceitas = Raiz + "/Resources/Receitas";
        private const string PastaBiomas = Raiz + "/Resources/Biomas";

        private const string CaminhoMatCorVertice = Raiz + "/Materiais/CorDeVertice.mat";
        private const string CaminhoMatTerreno = PastaMateriais + "/TerrenoCaverna.mat";
        private const string CaminhoMatEmissivoCristal = PastaMateriais + "/EmissivoCristal.mat";
        private const string CaminhoMatEmissivoCogumelo = PastaMateriais + "/EmissivoCogumelo.mat";
        private const string CaminhoMatEmissivoChama = PastaMateriais + "/EmissivoChama.mat";
        private const string CaminhoMatBrilho = PastaMateriais + "/BrilhoCaverna.mat";
        private const string CaminhoMatAguaPoca = PastaMateriais + "/AguaPocaCaverna.mat";
        private const string CaminhoBioma = PastaBiomas + "/caverna.asset";

        private const string CaminhoMalhaTerreno = PastaModelosFbx + "/TerrenoCaverna.asset";
        private const string CaminhoMalhaAbobada = PastaModelosFbx + "/AbobadaCaverna.asset";
        private const string CaminhoMalhaChama = PastaModelosFbx + "/ChamaCaverna.asset";
        private const string CaminhoMalhaAguaPoca = PastaModelosFbx + "/AguaPocaCaverna.asset";
        private const string CaminhoMalhaAguaFenda = PastaModelosFbx + "/AguaFendaCaverna.asset";
        private const string CaminhoMalhaCarvao = PastaModelosFbx + "/CarvaoCaverna.asset";
        private const string CaminhoMalhaPolvora = PastaModelosFbx + "/PolvoraCaverna.asset";
        private const string CaminhoMalhaOxigenio = PastaModelosFbx + "/TanqueOxigenioCaverna.asset";
        private const string CaminhoMalhaNadadeiras = PastaModelosFbx + "/NadadeirasCaverna.asset";
        private const string CaminhoMalhaTraco = PastaModelosFbx + "/TracoRomanoCaverna.asset";

        private const float AlturaPisoSalao = 1.65f;
        private const int LimiteTriangulos = 60000;

        private enum TipoColisorPrefab
        {
            Nenhum,
            CaixaAjustada,
            CapsulaEstalagmite,
            ArcoEntrada,
            CaixaBraseiro,
            CaixaMecanismo,
            FolhaPortao,
            MolduraPortao,
            PisoPonte
        }

        private enum TipoEmissivoPrefab
        {
            Nenhum,
            Cristal,
            Cogumelo,
            Chama
        }

        private readonly struct SpecFbx
        {
            public readonly string Nome;
            public readonly TipoColisorPrefab Colisor;
            public readonly TipoEmissivoPrefab Emissivo;
            public readonly bool Sombra;

            public SpecFbx(string nome, TipoColisorPrefab colisor,
                TipoEmissivoPrefab emissivo = TipoEmissivoPrefab.Nenhum, bool sombra = true)
            {
                Nome = nome;
                Colisor = colisor;
                Emissivo = emissivo;
                Sombra = sombra;
            }
        }

        // Todos os 21 FBX gerados por ferramentas/blender/modelar_caverna.py.
        private static readonly SpecFbx[] ModelosCaverna =
        {
            new SpecFbx("RochaCaverna_A", TipoColisorPrefab.CaixaAjustada),
            new SpecFbx("RochaCaverna_B", TipoColisorPrefab.CaixaAjustada),
            new SpecFbx("RochaCaverna_C", TipoColisorPrefab.CaixaAjustada),
            new SpecFbx("Estalactite", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("Estalagmite", TipoColisorPrefab.CapsulaEstalagmite),
            new SpecFbx("EntradaCaverna", TipoColisorPrefab.ArcoEntrada),
            new SpecFbx("Cristal_A", TipoColisorPrefab.Nenhum, TipoEmissivoPrefab.Cristal, sombra: false),
            new SpecFbx("Cristal_B", TipoColisorPrefab.Nenhum, TipoEmissivoPrefab.Cristal, sombra: false),
            new SpecFbx("Cogumelo_A", TipoColisorPrefab.Nenhum, TipoEmissivoPrefab.Cogumelo, sombra: false),
            new SpecFbx("Cogumelo_B", TipoColisorPrefab.Nenhum, TipoEmissivoPrefab.Cogumelo, sombra: false),
            new SpecFbx("MinerioFerro", TipoColisorPrefab.Nenhum),
            new SpecFbx("MinerioCobre", TipoColisorPrefab.Nenhum),
            new SpecFbx("PedraSalitre", TipoColisorPrefab.Nenhum),
            new SpecFbx("Braseiro", TipoColisorPrefab.CaixaBraseiro),
            new SpecFbx("Engrenagem_Grande", TipoColisorPrefab.Nenhum),
            new SpecFbx("Engrenagem_Pequena", TipoColisorPrefab.Nenhum),
            new SpecFbx("Mecanismo", TipoColisorPrefab.CaixaMecanismo),
            new SpecFbx("Portao", TipoColisorPrefab.FolhaPortao),
            new SpecFbx("Portao_Moldura", TipoColisorPrefab.MolduraPortao),
            new SpecFbx("PonteLevadica", TipoColisorPrefab.PisoPonte),
            new SpecFbx("TochaParede", TipoColisorPrefab.Nenhum, TipoEmissivoPrefab.Chama, sombra: false),
        };

        private static readonly (string nome, byte r, byte g, byte b)[] CoresSimbolos =
        {
            ("SimboloCor_Ciano", 0x38, 0xEC, 0xFF),
            ("SimboloCor_Ambar", 0xFF, 0xA8, 0x26),
            ("SimboloCor_Lilas", 0xC6, 0x72, 0xFF),
            ("SimboloCor_Verde", 0x3A, 0xF2, 0xA8),
        };

        [MenuItem("Jogo/Montar Ilha Caverna (E8)", priority = 55)]
        public static void MontarMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Montar();
        }

        /// <summary>Monta prefabs, itens, receitas, terreno, cena Ilha_Caverna.unity, bioma e Build Settings.</summary>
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
            Material matCristal = ObterMaterialEmissivo(
                CaminhoMatEmissivoCristal, shaderEmissivo, "EmissivoCristal",
                new Color(0.86f, 0.92f, 1.00f, 1f), new Color(1.00f, 1.00f, 1.00f, 1f),
                intensidade: 2.05f, rolagem: new Vector4(0.05f, 0.10f, 2.0f, 2.0f),
                ruidoForca: 0.45f, ruidoEscala: 3.2f, pulsoVel: 1.35f, pulsoAmp: 0.10f, borda: 0.45f);
            Material matCogumelo = ObterMaterialEmissivo(
                CaminhoMatEmissivoCogumelo, shaderEmissivo, "EmissivoCogumelo",
                new Color(0.82f, 1.00f, 0.94f, 1f), new Color(0.98f, 1.00f, 1.00f, 1f),
                intensidade: 1.85f, rolagem: new Vector4(0.03f, 0.06f, 1.8f, 1.8f),
                ruidoForca: 0.35f, ruidoEscala: 2.8f, pulsoVel: 1.0f, pulsoAmp: 0.08f, borda: 0.38f);
            Material matChama = ObterMaterialEmissivo(
                CaminhoMatEmissivoChama, shaderEmissivo, "EmissivoChama",
                new Color(1.00f, 0.88f, 0.72f, 1f), new Color(1.00f, 0.99f, 0.90f, 1f),
                intensidade: 2.30f, rolagem: new Vector4(0.06f, 0.62f, 2.2f, 2.2f),
                ruidoForca: 0.62f, ruidoEscala: 4.0f, pulsoVel: 4.0f, pulsoAmp: 0.18f, borda: 0.35f);
            Material matBrilho = ObterMaterialEmissivo(
                CaminhoMatBrilho, shaderEmissivo, "BrilhoCaverna",
                new Color(0.28f, 0.86f, 0.98f, 1f), new Color(0.86f, 0.98f, 1.00f, 1f),
                intensidade: 1.75f, rolagem: new Vector4(0.05f, 0.10f, 1.8f, 1.8f),
                ruidoForca: 0.45f, ruidoEscala: 3.0f, pulsoVel: 1.8f, pulsoAmp: 0.14f, borda: 0.48f);
            Material matAguaPoca = ObterMaterialAguaPoca(shaderToon);

            // 2. Prefabs dos 21 FBX da Caverna + prefabs auxiliares (abóbada, chama, símbolos, itens, TochaEquipada)
            int prefabsFeitos = MontarPrefabsCaverna(matCorVertice, matCristal, matCogumelo, matChama);
            CriarPrefabsAuxiliares(matCorVertice, matCristal, matChama, matAguaPoca);
            CriarPrefabTochaEquipada(matCorVertice, matChama);

            // 3. Itens (ItemDefinicao v2), Blueprints e Receitas da Caverna
            CriarItensEReceitasCaverna();

            // 4. Malha do terreno da Caverna (praia, rocha costeira, musgo/capim, cascalho)
            GerarTerrenoCaverna.GerarTerreno(CaminhoMalhaTerreno);

            // 5. BiomaDefinicao "caverna"
            CriarBiomaCaverna();

            AssetDatabase.SaveAssets();

            // 6. Cena aditiva Ilha_Caverna.unity
            MontarCenaAditiva(matTerreno, matBrilho);

            // 7. Build Settings (preservando as cenas já existentes)
            AdicionarCenaNaBuild(CaminhoCena);

            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} Concluído: {prefabsFeitos} prefabs FBX em {PastaPrefabs}, itens/receitas, bioma {CaminhoBioma} e cena {CaminhoCena}.");
        }

        // ==================== 1. Prefabs dos 21 FBX ====================

        private static int MontarPrefabsCaverna(Material matCorVertice, Material matCristal,
            Material matCogumelo, Material matChama)
        {
            int feitos = 0;
            for (int i = 0; i < ModelosCaverna.Length; i++)
            {
                SpecFbx spec = ModelosCaverna[i];
                string caminhoFbx = PastaModelosFbx + "/" + spec.Nome + ".fbx";
                ConfigurarImportadorFbx(caminhoFbx);

                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
                if (fbx == null)
                    throw new InvalidOperationException($"{Marca} FBX ausente: {caminhoFbx}");

                Material matEmissivo = spec.Emissivo switch
                {
                    TipoEmissivoPrefab.Cristal => matCristal,
                    TipoEmissivoPrefab.Cogumelo => matCogumelo,
                    TipoEmissivoPrefab.Chama => matChama,
                    _ => null,
                };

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
                        mats[0] = matCorVertice;
                        for (int m = 1; m < slots; m++)
                            mats[m] = matEmissivo != null ? matEmissivo : matCorVertice;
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
                case TipoColisorPrefab.CaixaAjustada:
                    Bounds b = LimitesLocais(raiz);
                    var box = raiz.AddComponent<BoxCollider>();
                    box.center = b.center;
                    box.size = b.size * 0.82f;
                    break;

                case TipoColisorPrefab.CapsulaEstalagmite:
                    var cap = raiz.AddComponent<CapsuleCollider>();
                    cap.radius = 0.32f;
                    cap.height = 1.48f;
                    cap.center = new Vector3(0f, 0.74f, 0f);
                    break;

                case TipoColisorPrefab.ArcoEntrada:
                    // Deixa o vão livre da EntradaCaverna (x in [-1.9, +1.9], y in [0, 3.45]) 100% transitável!
                    AdicionarCaixaColisor(raiz, new Vector3(-3.15f, 2.40f, 0f), new Vector3(2.20f, 4.80f, 3.20f));
                    AdicionarCaixaColisor(raiz, new Vector3(3.15f, 2.40f, 0f), new Vector3(2.20f, 4.80f, 3.20f));
                    AdicionarCaixaColisor(raiz, new Vector3(0f, 4.90f, 0f), new Vector3(4.80f, 1.80f, 3.20f));
                    break;

                case TipoColisorPrefab.CaixaBraseiro:
                    AdicionarCaixaColisor(raiz, new Vector3(0f, 0.52f, 0f), new Vector3(0.92f, 1.04f, 0.92f));
                    break;

                case TipoColisorPrefab.CaixaMecanismo:
                    AdicionarCaixaColisor(raiz, new Vector3(0f, 0.76f, 0f), new Vector3(1.52f, 1.52f, 0.74f));
                    break;

                case TipoColisorPrefab.FolhaPortao:
                    // Colisor único desligado por RecompensaAbrirPorta quando o portão sobe.
                    AdicionarCaixaColisor(raiz, new Vector3(0f, 1.44f, 0f), new Vector3(2.40f, 2.88f, 0.34f));
                    break;

                case TipoColisorPrefab.MolduraPortao:
                    // Vão livre x in [-1.22, +1.22], y in [0, 3.00].
                    AdicionarCaixaColisor(raiz, new Vector3(-1.66f, 1.75f, 0f), new Vector3(0.88f, 3.50f, 0.72f));
                    AdicionarCaixaColisor(raiz, new Vector3(1.66f, 1.75f, 0f), new Vector3(0.88f, 3.50f, 0.72f));
                    AdicionarCaixaColisor(raiz, new Vector3(0f, 3.36f, 0f), new Vector3(3.40f, 0.72f, 0.72f));
                    break;

                case TipoColisorPrefab.PisoPonte:
                    // Piso plano em y = 0 estendendo-se de z = 0 até z = 4.20 m.
                    AdicionarCaixaColisor(raiz, new Vector3(0f, -0.09f, 2.10f), new Vector3(2.54f, 0.18f, 4.20f));
                    break;
            }
        }

        private static void AdicionarCaixaColisor(GameObject obj, Vector3 centro, Vector3 tamanho)
        {
            var box = obj.AddComponent<BoxCollider>();
            box.center = centro;
            box.size = tamanho;
        }

        /// <summary>
        /// Cria assets low-poly complementares salvos em disco (zero primitivas em tempo de execução):
        /// abóbada fechada da caverna, chama dos braseiros/tocha, água da poça e da fenda,
        /// 4 símbolos coloridos emissivos + traço romano, e modelos dos itens novos (carvão, pólvora, oxigênio, nadadeiras).
        /// </summary>
        private static void CriarPrefabsAuxiliares(Material matCorVertice, Material matCristal,
            Material matChama, Material matAguaPoca)
        {
            Mesh malhaAbobada = GerarTerrenoCaverna.GerarMorroCaverna(CaminhoMalhaAbobada);
            SalvarPrefabDeMalha("AbobadaCaverna", malhaAbobada, matCorVertice,
                sombra: true, recebeSombra: true, adicionarMeshCollider: true);

            Mesh malhaChama = SalvarMalhaAsset(CaminhoMalhaChama, ConstruirMalhaChama());
            SalvarPrefabDeMalha("ChamaBraseiro", malhaChama, matChama, sombra: false, recebeSombra: false);

            Mesh malhaPoca = SalvarMalhaAsset(CaminhoMalhaAguaPoca, ConstruirMalhaDiscoAgua("AguaPocaCaverna", 2.05f, 14));
            SalvarPrefabDeMalha("AguaPoca", malhaPoca, matAguaPoca, sombra: false, recebeSombra: false);

            Mesh malhaFenda = SalvarMalhaAsset(CaminhoMalhaAguaFenda, ConstruirMalhaPlanoAgua("AguaFendaCaverna", 9.4f, 4.6f));
            SalvarPrefabDeMalha("AguaFenda", malhaFenda, matAguaPoca, sombra: false, recebeSombra: false);

            for (int i = 0; i < CoresSimbolos.Length; i++)
            {
                var s = CoresSimbolos[i];
                string caminho = PastaModelosFbx + "/" + s.nome + ".asset";
                Mesh malhaSimbolo = SalvarMalhaAsset(caminho, ConstruirMalhaSimboloCor(s.nome, CorLinear(s.r, s.g, s.b)));
                SalvarPrefabDeMalha(s.nome, malhaSimbolo, matCristal, sombra: false, recebeSombra: false);
            }

            Mesh malhaTraco = SalvarMalhaAsset(CaminhoMalhaTraco, ConstruirMalhaTracoRomano());
            SalvarPrefabDeMalha("TracoRomanoCaverna", malhaTraco, matCristal, sombra: false, recebeSombra: false);

            Mesh malhaCarvao = SalvarMalhaAsset(CaminhoMalhaCarvao, ConstruirMalhaCarvao());
            SalvarPrefabDeMalha("Carvao", malhaCarvao, matCorVertice, sombra: true, recebeSombra: true);

            Mesh malhaPolvora = SalvarMalhaAsset(CaminhoMalhaPolvora, ConstruirMalhaPolvora());
            SalvarPrefabDeMalha("Polvora", malhaPolvora, matCorVertice, sombra: true, recebeSombra: true);

            Mesh malhaOxigenio = SalvarMalhaAsset(CaminhoMalhaOxigenio, ConstruirMalhaTanqueOxigenio());
            SalvarPrefabDeMalha("TanqueOxigenio", malhaOxigenio, matCorVertice, sombra: true, recebeSombra: true);

            Mesh malhaNadadeiras = SalvarMalhaAsset(CaminhoMalhaNadadeiras, ConstruirMalhaNadadeiras());
            SalvarPrefabDeMalha("Nadadeiras", malhaNadadeiras, matCorVertice, sombra: true, recebeSombra: true);
        }

        /// <summary>
        /// Monta o prefab TochaEquipada (malha da Savana + chama emissiva + LuzTocha + ControladorTochaMao)
        /// para que segurar a tocha na mão ilumine automaticamente a caverna pelo shader Jogo/Toon.
        /// </summary>
        private static void CriarPrefabTochaEquipada(Material matCorVertice, Material matChama)
        {
            string caminhoFbxTocha = PastaModelosSavanaFbx + "/Tocha.fbx";
            GameObject fbxTocha = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbxTocha);
            GameObject prefabChama = CarregarPrefabCaverna("ChamaBraseiro");

            var raiz = new GameObject("TochaEquipada");
            try
            {
                if (fbxTocha != null)
                {
                    GameObject corpo = Object.Instantiate(fbxTocha, raiz.transform, false);
                    corpo.name = "Malha";
                    corpo.transform.localPosition = Vector3.zero;
                    corpo.transform.localRotation = Quaternion.identity;
                    corpo.transform.localScale = Vector3.one;
                    foreach (Collider c in corpo.GetComponentsInChildren<Collider>(true))
                        Object.DestroyImmediate(c);
                    foreach (MeshRenderer r in corpo.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        int slots = Math.Max(1, r.sharedMaterials.Length);
                        var mats = new Material[slots];
                        for (int m = 0; m < slots; m++) mats[m] = matCorVertice;
                        r.sharedMaterials = mats;
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        r.receiveShadows = true;
                    }
                }
                else
                {
                    // Fallback limpo caso MontarIlhaSavana ainda não tenha os FBX no momento de teste.
                    GameObject corpo = (GameObject)PrefabUtility.InstantiatePrefab(CarregarPrefabCaverna("TochaParede"), raiz.transform);
                    corpo.name = "Malha";
                    corpo.transform.localPosition = Vector3.zero;
                    corpo.transform.localRotation = Quaternion.identity;
                }

                // Ponta da Tocha.fbx fica em y = 0.52 m (modelar_savana.py).
                GameObject chama = (GameObject)PrefabUtility.InstantiatePrefab(prefabChama, raiz.transform);
                chama.name = "ChamaTocha";
                chama.transform.localPosition = new Vector3(0f, 0.50f, 0f);
                chama.transform.localScale = Vector3.one * 0.42f;
                foreach (MeshRenderer r in chama.GetComponentsInChildren<MeshRenderer>(true))
                    r.sharedMaterial = matChama;

                var luz = raiz.AddComponent<LuzTocha>();
                var soLuz = new SerializedObject(luz);
                soLuz.FindProperty("cor").colorValue = new Color(1.00f, 0.70f, 0.34f, 1f);
                soLuz.FindProperty("intensidade").floatValue = 2.0f;
                soLuz.FindProperty("raio").floatValue = 16f;
                soLuz.FindProperty("deslocamentoLocal").vector3Value = new Vector3(0f, 0.56f, 0.12f);
                soLuz.FindProperty("amplitudeCintilacao").floatValue = 0.09f;
                soLuz.FindProperty("velocidadeCintilacao").floatValue = 7.5f;
                soLuz.ApplyModifiedPropertiesWithoutUndo();

                var ctrl = raiz.AddComponent<ControladorTochaMao>();
                var soCtrl = new SerializedObject(ctrl);
                soCtrl.FindProperty("luzTocha").objectReferenceValue = luz;
                soCtrl.FindProperty("visualChama").objectReferenceValue = chama;
                soCtrl.ApplyModifiedPropertiesWithoutUndo();

                LimparFlagsStatic(raiz);
                PrefabUtility.SaveAsPrefabAsset(raiz, PastaPrefabs + "/TochaEquipada.prefab");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static void SalvarPrefabDeMalha(string nome, Mesh malha, Material mat,
            bool sombra, bool recebeSombra, bool adicionarMeshCollider = false)
        {
            var raiz = new GameObject(nome);
            try
            {
                raiz.AddComponent<MeshFilter>().sharedMesh = malha;
                var r = raiz.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = recebeSombra;
                if (adicionarMeshCollider)
                    raiz.AddComponent<MeshCollider>().sharedMesh = malha;
                LimparFlagsStatic(raiz);
                PrefabUtility.SaveAsPrefabAsset(raiz, PastaPrefabs + "/" + nome + ".prefab");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        // ==================== 2. Itens (v2), Blueprints e Receitas ====================

        private static void CriarItensEReceitasCaverna()
        {
            GameObject pFerro = CarregarPrefabCaverna("MinerioFerro");
            GameObject pCobre = CarregarPrefabCaverna("MinerioCobre");
            GameObject pSalitre = CarregarPrefabCaverna("PedraSalitre");
            GameObject pCogumelo = CarregarPrefabCaverna("Cogumelo_A");
            GameObject pCarvao = CarregarPrefabCaverna("Carvao");
            GameObject pPolvora = CarregarPrefabCaverna("Polvora");
            GameObject pEngGrande = CarregarPrefabCaverna("Engrenagem_Grande");
            GameObject pEngPequena = CarregarPrefabCaverna("Engrenagem_Pequena");
            GameObject pOxigenio = CarregarPrefabCaverna("TanqueOxigenio");
            GameObject pNadadeiras = CarregarPrefabCaverna("Nadadeiras");
            GameObject pTochaEquipada = CarregarPrefabCaverna("TochaEquipada");

            Sprite icPedra = AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/UI/Icones/ic_pedra.png");
            Sprite icSinalizador = AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/UI/Icones/ic_sinalizador.png");
            Sprite icMotor = AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/UI/Icones/ic_peca_motor.png");
            Sprite icBatata = AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/UI/Icones/ic_batata.png");
            Sprite icPlastico = AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/UI/Icones/ic_plastico.png");

            // Todos os nomes batem caractere por caractere com item.<id> em Resources/Textos/pt-BR.json.
            SalvarItem("minerio_ferro", "Minério de ferro", new Color(0.56f, 0.62f, 0.68f),
                CategoriaItem.Material, pilha: 99, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pFerro, icone: icPedra);

            SalvarItem("minerio_cobre", "Minério de cobre", new Color(0.84f, 0.46f, 0.24f),
                CategoriaItem.Material, pilha: 99, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pCobre, icone: icPedra);

            SalvarItem("salitre", "Salitre", new Color(0.90f, 0.87f, 0.74f),
                CategoriaItem.Material, pilha: 99, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pSalitre, icone: icPedra);

            ItemDefinicao itemCogumelo = SalvarItem("cogumelo", "Cogumelo luminoso", new Color(0.28f, 0.88f, 0.72f),
                CategoriaItem.Alimento, pilha: 99, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pCogumelo, icone: icBatata, fome: 16f, sede: 4f);
            GarantirEfeito<EfeitoComerBeber>(itemCogumelo, "Efeito cogumelo", e => { e.fome = 16f; e.sede = 4f; });

            SalvarItem("carvao", "Carvão", new Color(0.22f, 0.24f, 0.28f),
                CategoriaItem.Material, pilha: 99, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pCarvao, icone: icPedra);

            SalvarItem("polvora", "Pólvora", new Color(0.30f, 0.30f, 0.34f),
                CategoriaItem.Material, pilha: 99, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pPolvora, icone: icSinalizador);

            SalvarItem("engrenagem_grande", "Engrenagem grande", new Color(0.46f, 0.50f, 0.55f),
                CategoriaItem.Material, pilha: 2, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pEngGrande, icone: icMotor);

            SalvarItem("engrenagem_pequena", "Engrenagem pequena", new Color(0.62f, 0.52f, 0.36f),
                CategoriaItem.Material, pilha: 2, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pEngPequena, icone: icMotor);

            // Equipamentos de mergulho (itens fabricáveis após os blueprints; efeito no mergulho entra depois).
            SalvarItem("tanque_oxigenio", "Tanque de oxigênio", new Color(0.24f, 0.72f, 0.86f),
                CategoriaItem.Equipamento, pilha: 1, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pOxigenio, icone: icPlastico);

            SalvarItem("nadadeiras", "Nadadeiras", new Color(0.18f, 0.62f, 0.78f),
                CategoriaItem.Equipamento, pilha: 1, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pNadadeiras, icone: icPlastico);

            // Blueprints aprendidos nos dois puzzles da Ilha Caverna.
            ItemDefinicao bpCartucho = SalvarItem("blueprint_cartucho", "Projeto do cartucho", new Color(0.90f, 0.58f, 0.32f),
                CategoriaItem.Receita, pilha: 1, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pPolvora, icone: icSinalizador);
            GarantirEfeito<EfeitoAprenderReceita>(bpCartucho, "Efeito blueprint_cartucho", e => e.receita = "cartucho");

            ItemDefinicao bpOxigenio = SalvarItem("blueprint_oxigenio", "Projeto do tanque de oxigênio", new Color(0.44f, 0.84f, 0.94f),
                CategoriaItem.Receita, pilha: 1, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pOxigenio, icone: icPlastico);
            GarantirEfeito<EfeitoAprenderReceita>(bpOxigenio, "Efeito blueprint_oxigenio", e => e.receita = "tanque_oxigenio");

            ItemDefinicao bpNadadeiras = SalvarItem("blueprint_nadadeiras", "Projeto das nadadeiras", new Color(0.36f, 0.80f, 0.88f),
                CategoriaItem.Receita, pilha: 1, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pNadadeiras, icone: icPlastico);
            GarantirEfeito<EfeitoAprenderReceita>(bpNadadeiras, "Efeito blueprint_nadadeiras", e => e.receita = "nadadeiras");

            // Atualiza a tocha (criada na E5) para usar TochaEquipada com LuzTocha + chama emissiva na mão.
            string caminhoTocha = PastaItens + "/tocha.asset";
            ItemDefinicao itemTocha = AssetDatabase.LoadAssetAtPath<ItemDefinicao>(caminhoTocha);
            if (itemTocha == null)
            {
                itemTocha = SalvarItem("tocha", "Tocha", new Color(0.90f, 0.56f, 0.22f),
                    CategoriaItem.Ferramenta, pilha: 1, equipavel: true, ordemBarra: 30, acao: AcaoPrincipal.Nenhuma,
                    prefab: pTochaEquipada, icone: null);
                GarantirEfeito<EfeitoEquipar>(itemTocha, "Efeito tocha", null);
            }
            else if (pTochaEquipada != null)
            {
                itemTocha.prefabVisual = pTochaEquipada;
                EditorUtility.SetDirty(itemTocha);
            }

            // Garante cartucho (criado na E5) caso a Savana ainda não tenha sido montada.
            if (AssetDatabase.LoadAssetAtPath<ItemDefinicao>(PastaItens + "/cartucho.asset") == null)
            {
                SalvarItem("cartucho", "Cartucho sinalizador", new Color(0.86f, 0.26f, 0.22f),
                    CategoriaItem.Material, pilha: 20, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                    prefab: pPolvora, icone: icSinalizador);
            }

            // Receitas da Caverna
            SalvarReceita("carvao", quantidade: 2, ordem: 14, precisaBlueprint: false,
                new Ingrediente("tabua", 2));

            SalvarReceita("polvora", quantidade: 2, ordem: 15, precisaBlueprint: false,
                new Ingrediente("carvao", 1),
                new Ingrediente("salitre", 2));

            SalvarReceita("cartucho", quantidade: 2, ordem: 16, precisaBlueprint: true,
                new Ingrediente("polvora", 1),
                new Ingrediente("plastico", 2));

            SalvarReceita("tanque_oxigenio", quantidade: 1, ordem: 17, precisaBlueprint: true,
                new Ingrediente("minerio_ferro", 3),
                new Ingrediente("minerio_cobre", 2),
                new Ingrediente("plastico", 2),
                new Ingrediente("corda", 2));

            SalvarReceita("nadadeiras", quantidade: 1, ordem: 18, precisaBlueprint: true,
                new Ingrediente("plastico", 4),
                new Ingrediente("minerio_cobre", 2),
                new Ingrediente("corda", 2));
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

            Sprite iconeProprio = AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/UI/Icones/ic_" + id + ".png");
            item.icone = iconeProprio != null ? iconeProprio : icone;

            EditorUtility.SetDirty(item);
            return item;
        }

        private static void SalvarReceita(string idResultado, int quantidade, int ordem, bool precisaBlueprint,
            params Ingrediente[] ingredientes)
        {
            string caminho = PastaReceitas + "/receita_" + idResultado + ".asset";
            var receita = AssetDatabase.LoadAssetAtPath<ReceitaDefinicao>(caminho);
            if (receita == null)
            {
                receita = ScriptableObject.CreateInstance<ReceitaDefinicao>();
                AssetDatabase.CreateAsset(receita, caminho);
            }

            receita.resultado = idResultado;
            receita.quantidade = Mathf.Max(1, quantidade);
            receita.ordem = ordem;
            receita.precisaBlueprint = precisaBlueprint;
            receita.ingredientes = ingredientes;
            EditorUtility.SetDirty(receita);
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

        private static void CriarBiomaCaverna()
        {
            var bioma = AssetDatabase.LoadAssetAtPath<BiomaDefinicao>(CaminhoBioma);
            if (bioma == null)
            {
                bioma = ScriptableObject.CreateInstance<BiomaDefinicao>();
                AssetDatabase.CreateAsset(bioma, CaminhoBioma);
            }

            bioma.id = "caverna";
            bioma.chaveNome = "bioma.caverna";
            bioma.nivelMinimo = 8;
            bioma.preRequisitos = new[] { "tocha" };
            bioma.nomeCena = "Ilha_Caverna";
            bioma.raioPraia = GerarTerrenoCaverna.RaioPraiaMedio; // 24 m
            bioma.sobrescreverAmbiente = true;
            bioma.corNeblina = new Color(0.56f, 0.72f, 0.86f, 1f); // neblina costeira fria suave
            bioma.forcaAmbiente = 0.42f;
            bioma.calorBase = 0;
            bioma.recursos = new[] { "minerio_ferro", "minerio_cobre", "salitre", "cogumelo", "carvao" };
            bioma.puzzles = new[] { "caverna/braseiros", "caverna/engrenagens" };
            bioma.colecionaveis = new[]
            {
                "caverna/pista_entrada",
                "caverna/pista_reflexo",
                "caverna/pista_engrenagem_oeste",
                "caverna/pista_engrenagem_galeria",
                "caverna/pista_mergulho",
                "caverna/artefato_cristal",
            };
            bioma.musica = "";

            EditorUtility.SetDirty(bioma);
        }

        // ==================== 4. Cena aditiva Ilha_Caverna.unity ====================

        private static void MontarCenaAditiva(Material matTerreno, Material matBrilho)
        {
            Scene cena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Cena aditiva "muda" (GDD 0.2): sem câmera, luz, Volume, EventSystem nem RenderSettings próprios.
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.fog = false;

            // Recarrega assets do disco após abrir a cena nova.
            Mesh malhaTerreno = AssetDatabase.LoadAssetAtPath<Mesh>(CaminhoMalhaTerreno);
            matTerreno = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatTerreno);
            matBrilho = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatBrilho);

            var raizObj = new GameObject("Raiz IlhaCaverna");
            var raizIlha = raizObj.AddComponent<RaizIlha>();
            raizIlha.idBioma = "caverna";
            raizIlha.filhosPorQuadro = 3;

            Transform raiz = raizObj.transform;

            // 12 lotes filhos (ativados em lotes pelo RaizIlha sem travar no S24 FE).
            Transform loteTerreno = CriarLote(raiz, "Lote_01_Terreno_Escuridao");
            Transform loteEntrada = CriarLote(raiz, "Lote_02_Entrada_Abobada");
            Transform loteParedesSalao = CriarLote(raiz, "Lote_03_Paredes_Salao");
            Transform loteParedesGaleria = CriarLote(raiz, "Lote_04_Paredes_Galeria_Penhascos");
            Transform loteFormacoes = CriarLote(raiz, "Lote_05_Estalactites_Estalagmites");
            Transform loteCristaisA = CriarLote(raiz, "Lote_06_Cristais_A");
            Transform loteCristaisB = CriarLote(raiz, "Lote_07_Cristais_B");
            Transform loteCogumelos = CriarLote(raiz, "Lote_08_Cogumelos");
            Transform lotePuzzleBraseiros = CriarLote(raiz, "Lote_09_Puzzle_Braseiros");
            Transform lotePuzzleEngrenagens = CriarLote(raiz, "Lote_10_Puzzle_Engrenagens");
            Transform loteChavesColecionaveis = CriarLote(raiz, "Lote_11_Chaves_Colecionaveis");
            Transform loteRecursos = CriarLote(raiz, "Lote_12_Recursos");

            MontarTerrenoEEscuridao(loteTerreno, malhaTerreno, matTerreno);
            MontarEntradaEAbobada(loteEntrada);
            MontarParedesSalao(loteParedesSalao);
            MontarParedesGaleriaEPenhascos(loteParedesGaleria);
            MontarEstalactitesEEstalagmites(loteFormacoes);
            MontarCristaisEmissivos(loteCristaisA, loteCristaisB);
            MontarCogumelosDecorativos(loteCogumelos);
            MontarPuzzleBraseiros(lotePuzzleBraseiros);
            MontarPuzzleEngrenagens(lotePuzzleEngrenagens);
            MontarChavesEColecionaveis(loteChavesColecionaveis, matBrilho);
            MontarRecursos(loteRecursos);

            // Validação: zero Static, 1 MeshCollider de terreno (+ MeshCollider próprio do morro) e orçamento ≤ 60.000 triângulos.
            ValidarELimparCena(raizObj, out int triangulosTotais, out int meshCollidersTerreno, out int meshCollidersMorro);

            // Salva os lotes filhos desligados para o RaizIlha ligar em lotes sem travar (GDD 0.2).
            for (int i = 0; i < raiz.childCount; i++)
                raiz.GetChild(i).gameObject.SetActive(false);
            raizObj.SetActive(true);

            EditorSceneManager.SaveScene(cena, CaminhoCena);
            Debug.Log($"{Marca} Cena salva em {CaminhoCena}: {triangulosTotais} triângulos (limite {LimiteTriangulos}), " +
                      $"{raiz.childCount} lotes, {meshCollidersTerreno} MeshCollider de terreno + {meshCollidersMorro} do morro, 0 Static.");
        }

        private static void MontarTerrenoEEscuridao(Transform pai, Mesh malhaTerreno, Material matTerreno)
        {
            var terreno = new GameObject("Terreno_Caverna");
            terreno.transform.SetParent(pai, false);
            terreno.AddComponent<MeshFilter>().sharedMesh = malhaTerreno;
            var renderer = terreno.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = matTerreno;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            // 1 MeshCollider de terreno (GDD seção 24).
            terreno.AddComponent<MeshCollider>().sharedMesh = malhaTerreno;

            // Zona de escuridão cobrindo SOMENTE o interior da caverna (z de +0.6 até +24.2),
            // com transição espacial de 4 m logo depois da boca (de z = 0.6 até z = 4.6).
            var zonaObj = new GameObject("ZonaEscuridao_Caverna");
            zonaObj.transform.SetParent(pai, false);
            var caixa = zonaObj.AddComponent<BoxCollider>();
            caixa.isTrigger = true;
            caixa.center = new Vector3(0f, 4.1f, 12.4f);
            caixa.size = new Vector3(27.6f, 8.2f, 23.6f);
            var zonaComp = zonaObj.AddComponent<ZonaEscuridaoCaverna>();
            var soZona = new SerializedObject(zonaComp);
            soZona.FindProperty("distanciaTransicaoEntrada").floatValue = 4.0f;
            soZona.FindProperty("velocidadeTransicao").floatValue = 3.5f;
            soZona.ApplyModifiedPropertiesWithoutUndo();

            // PontoEstresse no meio do salão principal (o APK de estresse posiciona o jogador aqui com a tocha).
            var pontoEstresse = new GameObject("PontoEstresse");
            pontoEstresse.transform.SetParent(pai, false);
            pontoEstresse.transform.localPosition = new Vector3(0f, AlturaPisoSalao, 7.0f);
            pontoEstresse.transform.localRotation = Quaternion.identity;

            // Lâmina d'água da Poça do Reflexo (centro do Salão Principal) e água escura no fundo da fenda da ponte.
            InstanciarPrefab(pai, "AguaPoca", "Agua_PocaReflexo", new Vector3(0f, 1.56f, 4.5f), Vector3.zero, 1f);
            InstanciarPrefab(pai, "AguaFenda", "Agua_FendaPonte", new Vector3(0f, 0.08f, 17.1f), Vector3.zero, 1f);
        }

        private static void MontarEntradaEAbobada(Transform pai)
        {
            // Boca da caverna virada para o Sul (-Z), encaixada na face Sul do morro rochoso.
            InstanciarPrefab(pai, "EntradaCaverna", "EntradaCaverna",
                new Vector3(0f, AlturaPisoSalao - 0.08f, -1.0f), new Vector3(0f, 180f, 0f), 1.0f);

            // Morro rochoso esculpido (10–16 m) + casca interna estanque, com seu próprio MeshCollider.
            InstanciarPrefab(pai, "AbobadaCaverna", "AbobadaCaverna", Vector3.zero, Vector3.zero, 1.0f);

            // Guarda-corpos laterais da fenda da ponte (impede o jogador de cair de lado na fenda).
            var limites = new GameObject("Limites_Caverna");
            limites.transform.SetParent(pai, false);
            AdicionarLimite(limites.transform, "Borda_Fenda_Oeste", new Vector3(-4.2f, 2.8f, 17.1f), new Vector3(5.6f, 4.0f, 4.2f));
            AdicionarLimite(limites.transform, "Borda_Fenda_Leste", new Vector3(4.2f, 2.8f, 17.1f), new Vector3(5.6f, 4.0f, 4.2f));

            // 6 Tochas de parede (emissivas) marcando a entrada, o portão e o mecanismo.
            (string nome, Vector3 pos, float giroY)[] tochas =
            {
                ("TochaParede_Entrada_Esq", new Vector3(-2.35f, AlturaPisoSalao + 1.95f, -2.55f), 195f),
                ("TochaParede_Entrada_Dir", new Vector3(2.35f, AlturaPisoSalao + 1.95f, -2.55f), 165f),
                ("TochaParede_Portao_Esq",  new Vector3(-1.85f, AlturaPisoSalao + 2.15f, 10.15f), 180f),
                ("TochaParede_Portao_Dir",  new Vector3(1.85f, AlturaPisoSalao + 2.15f, 10.15f), 180f),
                ("TochaParede_Mecanismo",   new Vector3(-5.80f, AlturaPisoSalao + 2.05f, 13.80f), 90f),
                ("TochaParede_Tesouro",     new Vector3(0.00f, AlturaPisoSalao + 2.20f, 22.85f), 180f),
            };
            for (int i = 0; i < tochas.Length; i++)
                InstanciarPrefab(pai, "TochaParede", tochas[i].nome, tochas[i].pos, new Vector3(0f, tochas[i].giroY, 0f), 1.15f);
        }

        private static void AdicionarLimite(Transform pai, string nome, Vector3 centro, Vector3 tamanho)
        {
            var obj = new GameObject(nome);
            obj.transform.SetParent(pai, false);
            var box = obj.AddComponent<BoxCollider>();
            box.center = centro;
            box.size = tamanho;
        }

        private static void MontarParedesSalao(Transform pai)
        {
            // Blocos orgânicos RochaCaverna_A/B/C revestindo o interior do Salão Principal e Alcovas.
            (string modelo, Vector3 pos, float giro, float escala)[] rochas =
            {
                // Parede sul interna (flanqueando a entrada por dentro)
                ("RochaCaverna_A", new Vector3(-5.2f, 1.50f, 0.2f), 15f, 1.15f),
                ("RochaCaverna_B", new Vector3(-9.6f, 1.45f, 1.4f), 52f, 1.10f),
                ("RochaCaverna_A", new Vector3(5.2f, 1.50f, 0.2f), -18f, 1.15f),
                ("RochaCaverna_B", new Vector3(9.6f, 1.45f, 1.4f), -50f, 1.10f),

                // Alcova Oeste (parede externa da alcova dos cristais lilás)
                ("RochaCaverna_B", new Vector3(-12.6f, 1.45f, 4.6f), 85f, 1.15f),
                ("RochaCaverna_A", new Vector3(-12.8f, 1.45f, 8.2f), 102f, 1.15f),
                ("RochaCaverna_C", new Vector3(-9.6f, 1.50f, 10.4f), 155f, 1.10f),

                // Alcova Leste (parede da alcova dos cogumelos e cobre)
                ("RochaCaverna_B", new Vector3(12.6f, 1.45f, 4.6f), -82f, 1.15f),
                ("RochaCaverna_A", new Vector3(12.8f, 1.45f, 8.2f), -98f, 1.15f),
                ("RochaCaverna_C", new Vector3(9.6f, 1.50f, 10.4f), -155f, 1.10f),

                // Paredes divisórias encostadas na moldura do Portão
                ("RochaCaverna_B", new Vector3(-4.6f, 1.50f, 10.5f), 174f, 1.18f),
                ("RochaCaverna_B", new Vector3(4.6f, 1.50f, 10.5f), 186f, 1.18f),
            };

            for (int i = 0; i < rochas.Length; i++)
            {
                var r = rochas[i];
                InstanciarPrefab(pai, r.modelo, $"ParedeSalao_{i + 1}", r.pos, new Vector3(0f, r.giro, 0f), r.escala);
            }
        }

        private static void MontarParedesGaleriaEPenhascos(Transform pai)
        {
            // Galeria Norte, paredes da fenda, Câmara do Tesouro e anel de rochas na base do morro
            // quebrando a silhueta em 360° (mantendo livres a entrada Sul e a câmera do FotografoIlha em (4, 3.2, -6)).
            (string modelo, Vector3 pos, Vector3 rot, float escala)[] rochas =
            {
                // Galeria Norte, margens da fenda e fundo da Câmara do Tesouro (internas)
                ("RochaCaverna_A", new Vector3(-6.4f, 1.45f, 13.4f), new Vector3(0f, 86f, 0f), 1.12f),
                ("RochaCaverna_A", new Vector3(6.4f, 1.45f, 13.4f), new Vector3(0f, -86f, 0f), 1.12f),
                ("RochaCaverna_B", new Vector3(-3.8f, 0.20f, 17.1f), new Vector3(0f, 92f, 0f), 1.25f),
                ("RochaCaverna_B", new Vector3(3.8f, 0.20f, 17.1f), new Vector3(0f, -92f, 0f), 1.25f),
                ("RochaCaverna_A", new Vector3(-5.8f, 1.45f, 21.2f), new Vector3(0f, 115f, 0f), 1.12f),
                ("RochaCaverna_A", new Vector3(5.8f, 1.45f, 21.2f), new Vector3(0f, -115f, 0f), 1.12f),
                ("RochaCaverna_B", new Vector3(0.0f, 1.40f, 23.4f), new Vector3(0f, 180f, 0f), 1.32f),

                // Face Sul: rochas abraçando a EntradaCaverna e os ombros da encosta Sul
                ("RochaCaverna_B", PosBaseMorro(-5.6f, -2.4f, 0.45f), new Vector3(4f, 22f, -6f), 1.30f),
                ("RochaCaverna_A", PosBaseMorro(-9.6f, -3.6f, 0.50f), new Vector3(-3f, 44f, 4f), 1.45f),
                ("RochaCaverna_C", PosBaseMorro(-14.2f, -1.8f, 0.55f), new Vector3(5f, 68f, -4f), 1.55f),
                ("RochaCaverna_B", PosBaseMorro(6.1f, -2.2f, 0.45f), new Vector3(3f, -24f, 5f), 1.26f),
                ("RochaCaverna_A", PosBaseMorro(10.2f, -3.4f, 0.50f), new Vector3(-4f, -48f, -4f), 1.44f),
                ("RochaCaverna_C", PosBaseMorro(14.4f, -1.2f, 0.55f), new Vector3(4f, -72f, 5f), 1.54f),

                // Flanco Oeste (base oeste do morro rochoso)
                ("RochaCaverna_B", PosBaseMorro(-17.8f, 2.8f, 0.55f), new Vector3(-4f, 84f, 6f), 1.65f),
                ("RochaCaverna_A", PosBaseMorro(-18.8f, 7.8f, 0.60f), new Vector3(5f, 102f, -5f), 1.72f),
                ("RochaCaverna_C", PosBaseMorro(-17.2f, 12.8f, 0.55f), new Vector3(-3f, 124f, 4f), 1.60f),
                ("RochaCaverna_B", PosBaseMorro(-13.4f, 17.6f, 0.55f), new Vector3(4f, 142f, -5f), 1.55f),

                // Flanco Leste (base leste do morro rochoso)
                ("RochaCaverna_B", PosBaseMorro(17.8f, 3.2f, 0.55f), new Vector3(4f, -86f, -6f), 1.65f),
                ("RochaCaverna_A", PosBaseMorro(18.6f, 8.2f, 0.60f), new Vector3(-5f, -104f, 5f), 1.72f),
                ("RochaCaverna_C", PosBaseMorro(17.0f, 13.0f, 0.55f), new Vector3(3f, -126f, -4f), 1.60f),
                ("RochaCaverna_B", PosBaseMorro(13.2f, 17.8f, 0.55f), new Vector3(-4f, -144f, 5f), 1.55f),

                // Península Norte (base norte do morro e costão da Câmara do Tesouro)
                ("RochaCaverna_A", PosBaseMorro(-9.8f, 22.0f, 0.55f), new Vector3(3f, 158f, 4f), 1.54f),
                ("RochaCaverna_A", PosBaseMorro(9.8f, 22.2f, 0.55f), new Vector3(-3f, -158f, -4f), 1.54f),
                ("RochaCaverna_B", PosBaseMorro(-5.2f, 25.4f, 0.55f), new Vector3(5f, 172f, -5f), 1.50f),
                ("RochaCaverna_C", PosBaseMorro(5.4f, 25.2f, 0.55f), new Vector3(-4f, -170f, 5f), 1.48f),
                ("RochaCaverna_B", PosBaseMorro(0.2f, 26.4f, 0.60f), new Vector3(4f, 184f, 3f), 1.58f),

                // Afloramentos baixos na transição da praia Sul / costões laterais
                ("RochaCaverna_C", PosBaseMorro(-11.8f, -9.8f, 0.35f), new Vector3(0f, 32f, 0f), 1.18f),
                ("RochaCaverna_C", PosBaseMorro(12.4f, -9.2f, 0.35f), new Vector3(0f, -38f, 0f), 1.16f),
                ("RochaCaverna_C", PosBaseMorro(-8.4f, -14.6f, 0.30f), new Vector3(0f, 18f, 0f), 0.92f),
                ("RochaCaverna_C", PosBaseMorro(9.8f, -14.0f, 0.30f), new Vector3(0f, -28f, 0f), 0.90f),
            };

            for (int i = 0; i < rochas.Length; i++)
            {
                var r = rochas[i];
                InstanciarPrefab(pai, r.modelo, $"RochaCaverna_{i + 1}", r.pos, r.rot, r.escala);
            }
        }

        private static Vector3 PosBaseMorro(float x, float z, float afundar)
        {
            return new Vector3(x, GerarTerrenoCaverna.Altura(x, z) - afundar, z);
        }

        private static void MontarEstalactitesEEstalagmites(Transform pai)
        {
            // 14 Estalactites pendendo do teto interno da caverna (assentadas exatamente no teto sem flutuar).
            (Vector2 posXZ, float giro, float escala)[] estalactites =
            {
                (new Vector2(-3.8f, 2.2f), 15f, 1.15f),
                (new Vector2(3.6f, 2.6f), 120f, 1.05f),
                (new Vector2(-7.8f, 5.4f), 210f, 1.20f),
                (new Vector2(7.6f, 5.8f), 48f, 1.15f),
                (new Vector2(-1.4f, 6.4f), 300f, 0.95f),
                (new Vector2(2.2f, 7.8f), 85f, 1.10f),
                (new Vector2(-4.5f, 9.2f), 175f, 1.00f),
                (new Vector2(4.8f, 9.0f), 260f, 1.05f),
                (new Vector2(-3.4f, 13.2f), 35f, 1.00f),
                (new Vector2(3.2f, 13.8f), 195f, 1.05f),
                (new Vector2(-1.6f, 17.0f), 90f, 1.25f),
                (new Vector2(1.8f, 17.4f), 240f, 1.15f),
                (new Vector2(-3.0f, 21.4f), 140f, 1.10f),
                (new Vector2(2.8f, 21.6f), 315f, 1.10f),
            };
            for (int i = 0; i < estalactites.Length; i++)
            {
                var e = estalactites[i];
                float yTeto = GerarTerrenoCaverna.AlturaTetoInterno(e.posXZ.x, e.posXZ.y) + 0.16f;
                InstanciarPrefab(pai, "Estalactite", $"Estalactite_{i + 1}",
                    new Vector3(e.posXZ.x, yTeto, e.posXZ.y), new Vector3(0f, e.giro, 0f), e.escala);
            }

            // 12 Estalagmites no chão (fora dos corredores principais, dando silhueta e cobertura para chaves).
            (Vector2 pos, float giro, float escala)[] estalagmites =
            {
                (new Vector2(-3.6f, -3.4f), 25f, 0.95f),
                (new Vector2(3.4f, -3.2f), 145f, 0.85f),
                (new Vector2(-8.2f, 2.8f), 70f, 1.15f),
                (new Vector2(8.4f, 2.9f), 220f, 1.10f),
                (new Vector2(-9.6f, 6.4f), 310f, 1.20f),
                (new Vector2(9.8f, 6.8f), 115f, 1.05f),
                (new Vector2(-8.2f, 9.2f), 40f, 0.95f),
                (new Vector2(8.0f, 9.2f), 190f, 1.00f),
                (new Vector2(4.2f, 12.6f), 280f, 1.15f),
                (new Vector2(-4.8f, 12.2f), 60f, 1.05f),
                (new Vector2(-4.0f, 21.6f), 160f, 1.15f),
                (new Vector2(4.0f, 21.8f), 340f, 1.15f),
            };
            for (int i = 0; i < estalagmites.Length; i++)
            {
                var e = estalagmites[i];
                float y = GerarTerrenoCaverna.Altura(e.pos.x, e.pos.y) - 0.06f;
                InstanciarPrefab(pai, "Estalagmite", $"Estalagmite_{i + 1}",
                    new Vector3(e.pos.x, y, e.pos.y), new Vector3(0f, e.giro, 0f), e.escala);
            }
        }

        private static void MontarCristaisEmissivos(Transform paiA, Transform paiB)
        {
            // 32 cristais emissivos (~30 pedidos; 18 Cristal_A ciano + 14 Cristal_B lilás),
            // espalhados da entrada até a Câmara do Tesouro — principal fonte visual de leitura no escuro.
            (string modelo, Vector3 pos, Vector3 rot, float escala)[] cristais =
            {
                // Boca da caverna (4) — visíveis já do lado de fora e na vista 20_ilha_de_dentro.png
                ("Cristal_A", new Vector3(-2.8f, AlturaPisoSalao - 0.06f, -2.6f), new Vector3(0f, 25f, 0f), 1.15f),
                ("Cristal_B", new Vector3(2.9f, AlturaPisoSalao - 0.06f, -2.5f), new Vector3(0f, -30f, 0f), 1.05f),
                ("Cristal_A", new Vector3(-2.3f, AlturaPisoSalao - 0.04f, 0.6f), new Vector3(0f, 65f, 0f), 0.95f),
                ("Cristal_A", new Vector3(2.4f, AlturaPisoSalao - 0.04f, 0.8f), new Vector3(0f, 140f, 0f), 0.95f),

                // Salão Principal (12)
                ("Cristal_A", new Vector3(-6.8f, AlturaPisoSalao - 0.05f, 1.8f), new Vector3(0f, 40f, 0f), 1.25f),
                ("Cristal_B", new Vector3(6.8f, AlturaPisoSalao - 0.05f, 1.9f), new Vector3(0f, 210f, 0f), 1.20f),
                ("Cristal_A", new Vector3(-3.4f, AlturaPisoSalao - 0.04f, 4.6f), new Vector3(0f, 95f, 0f), 0.82f),
                ("Cristal_A", new Vector3(3.4f, AlturaPisoSalao - 0.04f, 4.8f), new Vector3(0f, 260f, 0f), 0.85f),
                ("Cristal_B", new Vector3(-7.6f, AlturaPisoSalao - 0.05f, 5.2f), new Vector3(0f, 12f, 0f), 1.30f),
                ("Cristal_A", new Vector3(7.8f, AlturaPisoSalao - 0.05f, 5.6f), new Vector3(0f, 185f, 0f), 1.25f),
                ("Cristal_B", new Vector3(-7.2f, AlturaPisoSalao - 0.05f, 9.4f), new Vector3(0f, 78f, 0f), 1.15f),
                ("Cristal_A", new Vector3(7.2f, AlturaPisoSalao - 0.05f, 9.4f), new Vector3(0f, 305f, 0f), 1.15f),
                ("Cristal_A", new Vector3(-2.6f, AlturaPisoSalao - 0.04f, 9.7f), new Vector3(0f, 20f, 0f), 1.05f),
                ("Cristal_B", new Vector3(2.6f, AlturaPisoSalao - 0.04f, 9.7f), new Vector3(0f, 160f, 0f), 1.05f),
                ("Cristal_A", new Vector3(-4.2f, 3.60f, 0.9f), new Vector3(28f, 30f, -52f), 0.95f),
                ("Cristal_B", new Vector3(4.2f, 3.60f, 0.9f), new Vector3(28f, -30f, 52f), 0.95f),

                // Alcova Oeste — cristais lilás marcando a pista da Engrenagem Grande (4)
                ("Cristal_B", new Vector3(-11.4f, AlturaPisoSalao - 0.05f, 4.2f), new Vector3(0f, 55f, 0f), 1.35f),
                ("Cristal_B", new Vector3(-11.8f, AlturaPisoSalao - 0.05f, 6.8f), new Vector3(0f, 115f, 0f), 1.40f),
                ("Cristal_B", new Vector3(-10.8f, AlturaPisoSalao - 0.05f, 9.0f), new Vector3(0f, 200f, 0f), 1.25f),
                ("Cristal_A", new Vector3(-11.2f, 3.30f, 6.4f), new Vector3(0f, 0f, -68f), 1.00f),

                // Alcova Leste (3)
                ("Cristal_A", new Vector3(11.4f, AlturaPisoSalao - 0.05f, 4.4f), new Vector3(0f, 240f, 0f), 1.25f),
                ("Cristal_A", new Vector3(11.6f, AlturaPisoSalao - 0.05f, 7.6f), new Vector3(0f, 315f, 0f), 1.30f),
                ("Cristal_B", new Vector3(10.6f, 3.20f, 6.2f), new Vector3(0f, 0f, 65f), 0.95f),

                // Galeria do Mecanismo e Fenda (4)
                ("Cristal_A", new Vector3(-5.2f, AlturaPisoSalao - 0.05f, 12.6f), new Vector3(0f, 45f, 0f), 1.15f),
                ("Cristal_A", new Vector3(5.2f, AlturaPisoSalao - 0.05f, 12.4f), new Vector3(0f, 225f, 0f), 1.15f),
                ("Cristal_B", new Vector3(-4.6f, AlturaPisoSalao - 0.05f, 14.8f), new Vector3(0f, 80f, 0f), 1.00f),
                ("Cristal_A", new Vector3(4.8f, AlturaPisoSalao - 0.05f, 14.6f), new Vector3(0f, 280f, 0f), 1.10f),

                // Câmara do Tesouro além da Ponte Levadiça (5)
                ("Cristal_A", new Vector3(-4.6f, AlturaPisoSalao - 0.05f, 20.0f), new Vector3(0f, 35f, 0f), 1.30f),
                ("Cristal_B", new Vector3(4.6f, AlturaPisoSalao - 0.05f, 20.0f), new Vector3(0f, 145f, 0f), 1.30f),
                ("Cristal_B", new Vector3(-3.2f, AlturaPisoSalao - 0.05f, 22.2f), new Vector3(0f, 95f, 0f), 1.45f),
                ("Cristal_A", new Vector3(3.2f, AlturaPisoSalao - 0.05f, 22.2f), new Vector3(0f, 265f, 0f), 1.45f),
                ("Cristal_B", new Vector3(0.0f, AlturaPisoSalao - 0.05f, 22.6f), new Vector3(0f, 180f, 0f), 1.55f),
            };

            int metade = cristais.Length / 2;
            for (int i = 0; i < cristais.Length; i++)
            {
                var c = cristais[i];
                Transform destino = i < metade ? paiA : paiB;
                InstanciarPrefab(destino, c.modelo, $"Cristal_{i + 1:00}", c.pos, c.rot, c.escala);
            }
        }

        private static void MontarCogumelosDecorativos(Transform pai)
        {
            // 10 aglomerados emissivos decorativos (além dos 6 cogumelos coletáveis no lote de recursos).
            (string modelo, Vector2 pos, float giro, float escala)[] cogumelos =
            {
                ("Cogumelo_A", new Vector2(-3.2f, -1.8f), 20f, 1.10f),
                ("Cogumelo_B", new Vector2(3.1f, -1.6f), 140f, 1.05f),
                ("Cogumelo_B", new Vector2(-2.2f, 3.6f), 75f, 0.95f),
                ("Cogumelo_A", new Vector2(2.3f, 5.4f), 220f, 1.00f),
                ("Cogumelo_A", new Vector2(10.2f, 5.2f), 310f, 1.25f),
                ("Cogumelo_B", new Vector2(10.8f, 8.2f), 45f, 1.20f),
                ("Cogumelo_B", new Vector2(-9.2f, 8.6f), 180f, 1.15f),
                ("Cogumelo_A", new Vector2(-3.6f, 14.4f), 90f, 1.00f),
                ("Cogumelo_B", new Vector2(3.6f, 14.4f), 260f, 1.00f),
                ("Cogumelo_A", new Vector2(-2.4f, 21.8f), 130f, 1.15f),
            };

            for (int i = 0; i < cogumelos.Length; i++)
            {
                var c = cogumelos[i];
                float y = GerarTerrenoCaverna.Altura(c.pos.x, c.pos.y) - 0.03f;
                InstanciarPrefab(pai, c.modelo, $"CogumeloDecor_{i + 1:00}",
                    new Vector3(c.pos.x, y, c.pos.y), new Vector3(0f, c.giro, 0f), c.escala);
            }
        }

        // ---------- Puzzle 1: "Braseiros" (Sequência: Ciano -> Âmbar -> Lilás -> Verde => abre Portão + blueprint cartucho) ----------

        private static void MontarPuzzleBraseiros(Transform pai)
        {
            var setor = new GameObject("Puzzle_Braseiros");
            setor.transform.SetParent(pai, false);

            // 1. Poça do Reflexo: 4 símbolos emissivos na margem sul da poça + reflexo dentro da água + traços I..IV.
            var pistaObj = new GameObject("Pista_ReflexoPoca");
            pistaObj.transform.SetParent(setor.transform, false);
            pistaObj.transform.localPosition = new Vector3(0f, 1.66f, 2.75f);
            pistaObj.AddComponent<InteragivelPocaReflexo>();

            GameObject prefabTraco = CarregarPrefabCaverna("TracoRomanoCaverna");
            for (int i = 0; i < CoresSimbolos.Length; i++)
            {
                float x = (i - 1.5f) * 0.85f;
                string nomeSimbolo = CoresSimbolos[i].nome;

                // Pedra-símbolo na borda da poça (ordem I, II, III, IV da esquerda para a direita).
                InstanciarPrefab(pistaObj.transform, nomeSimbolo, $"SimboloBorda_{i + 1}",
                    new Vector3(x, 0.02f, 0f), new Vector3(0f, i * 28f, 0f), 1.0f);

                // Reflexo correspondente brilhando dentro da superfície da poça (z local +1.35 -> z mundo 4.10).
                InstanciarPrefab(pistaObj.transform, nomeSimbolo, $"ReflexoAgua_{i + 1}",
                    new Vector3(x * 0.92f, -0.09f, 1.35f), new Vector3(0f, 180f + i * 28f, 0f), 0.78f);

                // Tracinhos I, II, III, IV à frente do símbolo.
                int qtdTracos = i + 1;
                for (int t = 0; t < qtdTracos; t++)
                {
                    float dx = (t - (qtdTracos - 1) * 0.5f) * 0.09f;
                    var traco = (GameObject)PrefabUtility.InstantiatePrefab(prefabTraco, pistaObj.transform);
                    traco.name = $"Traco_{i + 1}_{t + 1}";
                    traco.transform.localPosition = new Vector3(x + dx, 0.03f, -0.34f);
                    traco.transform.localRotation = Quaternion.identity;
                }
            }

            // 2. Os 4 Braseiros nos cantos do Salão Principal (não em ordem linear para a pista do reflexo ter sentido!).
            (string nome, string idGatilho, string prefabCor, Vector3 pos, float giroY)[] braseirosSpec =
            {
                ("Braseiro_1_Ciano", "caverna/braseiros/ciano", "SimboloCor_Ciano", new Vector3(-5.2f, AlturaPisoSalao - 0.03f, 3.6f), 35f),
                ("Braseiro_2_Ambar", "caverna/braseiros/ambar", "SimboloCor_Ambar", new Vector3(5.2f,  AlturaPisoSalao - 0.03f, 8.2f), 215f),
                ("Braseiro_3_Lilas", "caverna/braseiros/lilas", "SimboloCor_Lilas", new Vector3(-5.2f, AlturaPisoSalao - 0.03f, 8.2f), 145f),
                ("Braseiro_4_Verde", "caverna/braseiros/verde", "SimboloCor_Verde", new Vector3(5.2f,  AlturaPisoSalao - 0.03f, 3.6f), -35f),
            };

            GameObject prefabChama = CarregarPrefabCaverna("ChamaBraseiro");
            var gatilhos = new GatilhoBraseiro[braseirosSpec.Length];

            for (int i = 0; i < braseirosSpec.Length; i++)
            {
                var b = braseirosSpec[i];
                GameObject obj = InstanciarPrefab(setor.transform, "Braseiro", b.nome, b.pos, new Vector3(0f, b.giroY, 0f), 1.0f);

                // Encaixe exato da chama no Braseiro.fbx: localPosition = (0.0, 0.90, 0.0).
                GameObject chama = (GameObject)PrefabUtility.InstantiatePrefab(prefabChama, obj.transform);
                chama.name = "Chama";
                chama.transform.localPosition = new Vector3(0f, 0.90f, 0f);
                chama.transform.localRotation = Quaternion.identity;
                chama.transform.localScale = Vector3.one * 0.95f;
                chama.SetActive(false);

                // Pedra-cor emissiva no pedestal do braseiro identificando qual cor ele representa (mesmo no escuro!).
                InstanciarPrefab(obj.transform, b.prefabCor, "MarcaCor",
                    new Vector3(0f, 0.20f, 0.44f), new Vector3(68f, 0f, 0f), 0.72f);

                var braseiro = obj.AddComponent<GatilhoBraseiro>();
                ConfigurarGatilhoBraseiro(braseiro, b.idGatilho, itemExigido: "tocha", permiteApagar: false, visualChama: chama);
                gatilhos[i] = braseiro;
            }

            // 3. Portao_Moldura + Portao na passagem Norte do Salão (mesma origem (0, AlturaPisoSalao, 10.6)).
            Vector3 posPortao = new Vector3(0f, AlturaPisoSalao - 0.02f, 10.6f);
            InstanciarPrefab(setor.transform, "Portao_Moldura", "Portao_Moldura", posPortao, Vector3.zero, 1.0f);
            GameObject portaoObj = InstanciarPrefab(setor.transform, "Portao", "Portao_Movel", posPortao, Vector3.zero, 1.0f);
            Collider colisorPortao = portaoObj.GetComponent<BoxCollider>();

            var recPortao = portaoObj.AddComponent<RecompensaAbrirPorta>();
            ConfigurarAbrirPorta(recPortao, portaoObj.transform,
                deslocamento: new Vector3(0f, 2.70f, 0f), rotacaoExtra: Vector3.zero,
                duracao: 1.15f, colisorBloqueio: colisorPortao);

            // Recompensa: blueprint do cartucho de sinalizador + 150 XP.
            var recBlueprintCartucho = setor.AddComponent<RecompensaDarBlueprint>();
            ConfigurarRecompensaBlueprint(recBlueprintCartucho, "cartucho", "blueprint_cartucho",
                aprenderNaHora: true, Array.Empty<string>());

            var recXP = setor.AddComponent<RecompensaDarXP>();
            ConfigurarDarXP(recXP, 150, FontesXP.Puzzle);

            var controlador = setor.AddComponent<ControladorPuzzle>();
            ConfigurarControlador(
                controlador,
                "caverna/braseiros",
                "caverna",
                TipoCondicaoPuzzle.Sequencia,
                new (Gatilho, int)[] { (gatilhos[0], 1), (gatilhos[1], 1), (gatilhos[2], 1), (gatilhos[3], 1) },
                new RecompensaPuzzle[] { recPortao, recBlueprintCartucho, recXP },
                reiniciarAoErrar: true);
        }

        // ---------- Puzzle 2: "Engrenagens" (Todas: 2 GatilhoEncaixe no Mecanismo -> move PonteLevadica + blueprints oxigênio e nadadeiras) ----------

        private static void MontarPuzzleEngrenagens(Transform pai)
        {
            var setor = new GameObject("Puzzle_Engrenagens");
            setor.transform.SetParent(pai, false);

            // 1. Mecanismo na ante-câmara norte (de frente para quem passa pelo Portão).
            GameObject mecanismo = InstanciarPrefab(setor.transform, "Mecanismo", "Mecanismo_Ponte",
                new Vector3(-2.45f, AlturaPisoSalao - 0.03f, 13.75f), new Vector3(0f, 162f, 0f), 1.0f);

            // Eixos exatos do Mecanismo.fbx: (-0.28, 0.86, 0.24) para Engrenagem_Grande e (+0.32, 0.86, 0.24) para Engrenagem_Pequena.
            GatilhoEncaixe encGrande = CriarEncaixeEngrenagem(
                mecanismo.transform, "Encaixe_EngrenagemGrande", "caverna/engrenagens/grande",
                "engrenagem_grande", "Engrenagem_Grande",
                new Vector3(-0.28f, 0.86f, 0.24f), Vector3.zero, out Transform tfEngGrande);

            GatilhoEncaixe encPequena = CriarEncaixeEngrenagem(
                mecanismo.transform, "Encaixe_EngrenagemPequena", "caverna/engrenagens/pequena",
                "engrenagem_pequena", "Engrenagem_Pequena",
                new Vector3(0.32f, 0.86f, 0.24f), new Vector3(0f, 0f, 22.5f), out Transform tfEngPequena);

            // 2. PonteLevadica cruzando a fenda de z = 15.0 até z = 19.2 (4.20 m em +Z).
            // Começa erguida em -70° em X (modelar_caverna.py); ao resolver gira +70° para 0° (horizontal transitável).
            GameObject ponteObj = InstanciarPrefab(setor.transform, "PonteLevadica", "PonteLevadica",
                new Vector3(0f, AlturaPisoSalao + 0.04f, 15.0f), new Vector3(-70f, 0f, 0f), 1.0f);

            // Barreira invisível na borda da fenda antes da ponte descer (desligada pela RecompensaAbrirPorta).
            var bloqueioObj = new GameObject("Bloqueio_Fenda");
            bloqueioObj.transform.SetParent(setor.transform, false);
            bloqueioObj.transform.localPosition = new Vector3(0f, AlturaPisoSalao + 1.4f, 15.15f);
            var colisorFenda = bloqueioObj.AddComponent<BoxCollider>();
            colisorFenda.size = new Vector3(3.4f, 3.0f, 0.5f);

            var recPonte = ponteObj.AddComponent<RecompensaAbrirPorta>();
            ConfigurarAbrirPorta(recPonte, ponteObj.transform,
                deslocamento: Vector3.zero, rotacaoExtra: new Vector3(70f, 0f, 0f),
                duracao: 1.45f, colisorBloqueio: colisorFenda);

            var recGirar = mecanismo.AddComponent<RecompensaGirarEngrenagens>();
            var soGirar = new SerializedObject(recGirar);
            soGirar.FindProperty("engrenagemGrande").objectReferenceValue = tfEngGrande;
            soGirar.FindProperty("engrenagemPequena").objectReferenceValue = tfEngPequena;
            soGirar.FindProperty("grausPorSegundoGrande").floatValue = 32f;
            soGirar.ApplyModifiedPropertiesWithoutUndo();

            // Recompensas: blueprints de oxigênio e nadadeiras + 200 XP.
            var recBpOxigenio = setor.AddComponent<RecompensaDarBlueprint>();
            ConfigurarRecompensaBlueprint(recBpOxigenio, "tanque_oxigenio", "blueprint_oxigenio",
                aprenderNaHora: true, Array.Empty<string>());

            var recBpNadadeiras = setor.AddComponent<RecompensaDarBlueprint>();
            ConfigurarRecompensaBlueprint(recBpNadadeiras, "nadadeiras", "blueprint_nadadeiras",
                aprenderNaHora: true, Array.Empty<string>());

            var recXP = setor.AddComponent<RecompensaDarXP>();
            ConfigurarDarXP(recXP, 200, FontesXP.Puzzle);

            var controlador = setor.AddComponent<ControladorPuzzle>();
            ConfigurarControlador(
                controlador,
                "caverna/engrenagens",
                "caverna",
                TipoCondicaoPuzzle.Todas,
                new (Gatilho, int)[] { (encGrande, 1), (encPequena, 1) },
                new RecompensaPuzzle[] { recPonte, recGirar, recBpOxigenio, recBpNadadeiras, recXP },
                reiniciarAoErrar: false);
        }

        private static GatilhoEncaixe CriarEncaixeEngrenagem(Transform paiMecanismo, string nome, string idGatilho,
            string idItem, string prefabEngrenagem, Vector3 posLocal, Vector3 rotVisual, out Transform tfVisual)
        {
            var encaixeObj = new GameObject(nome);
            encaixeObj.transform.SetParent(paiMecanismo, false);
            encaixeObj.transform.localPosition = posLocal;
            encaixeObj.transform.localRotation = Quaternion.identity;

            var col = encaixeObj.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.50f, 0.56f, 0.36f);

            GameObject visual = InstanciarPrefab(encaixeObj.transform, prefabEngrenagem, "VisualEncaixado",
                Vector3.zero, rotVisual, 1.0f);
            visual.SetActive(false);
            tfVisual = visual.transform;

            var encaixe = encaixeObj.AddComponent<GatilhoEncaixe>();
            ConfigurarGatilhoEncaixe(encaixe, idGatilho, idItem, valorAlvo: 1, consumirItem: true, visualEncaixado: visual);
            // Desliga o InteragivelPuzzle deste eixo assim que preenchido, facilitando mirar no outro eixo no celular.
            encaixeObj.AddComponent<DesativarInteracaoAoPreencher>();
            return encaixe;
        }

        // ---------- 2 Engrenagens Escondidas + 6 Colecionáveis (contados no Diário) ----------

        private static void MontarChavesEColecionaveis(Transform pai, Material matBrilho)
        {
            // 1. As 2 engrenagens escondidas (coletáveis com brilho sutil a 6 m, salvas em coletados para não alterar o 6/6 do Diário).
            // Engrenagem Grande: escondida na Alcova Oeste, entre os cristais lilás.
            CriarColetavelIlha(pai, "Chave_EngrenagemGrande", "caverna/chave_engrenagem_grande", "engrenagem_grande", 1,
                "Engrenagem_Grande", new Vector2(-10.4f, 7.2f), alturaExtra: 0.42f,
                rotacao: new Vector3(14f, 65f, 12f), escala: 1.0f, matBrilho: matBrilho, alturaBrilho: 0.32f);

            // Engrenagem Pequena: escondida no nicho direito atrás do Portão, junto às estalagmites da Galeria Norte.
            CriarColetavelIlha(pai, "Chave_EngrenagemPequena", "caverna/chave_engrenagem_pequena", "engrenagem_pequena", 1,
                "Engrenagem_Pequena", new Vector2(4.9f, 13.5f), alturaExtra: 0.34f,
                rotacao: new Vector3(-16f, 215f, 8f), escala: 1.05f, matBrilho: matBrilho, alturaBrilho: 0.28f);

            // 2. Os 6 Colecionáveis da Ilha Caverna (5 pistas + 1 artefato; IDs idênticos a BiomaDefinicao.colecionaveis).
            (string nome, string id, TipoColecionavel tipo, string prefabModelo, Vector2 pos, float escala)[] lista =
            {
                ("Colecionavel_PistaEntrada",    "caverna/pista_entrada",            TipoColecionavel.Pista,    "PedraSalitre",      new Vector2(-2.9f, -4.4f),  0.65f),
                ("Colecionavel_PistaReflexo",    "caverna/pista_reflexo",            TipoColecionavel.Pista,    "Cristal_A",         new Vector2(2.6f,  2.4f),   0.46f),
                ("Colecionavel_PistaEngOeste",   "caverna/pista_engrenagem_oeste",   TipoColecionavel.Pista,    "Cristal_B",         new Vector2(-8.6f, 4.2f),   0.46f),
                ("Colecionavel_PistaEngGaleria", "caverna/pista_engrenagem_galeria", TipoColecionavel.Pista,    "MinerioFerro",      new Vector2(-4.4f, 12.2f),  0.52f),
                ("Colecionavel_PistaMergulho",   "caverna/pista_mergulho",           TipoColecionavel.Pista,    "TanqueOxigenio",    new Vector2(10.0f, 6.2f),   0.78f),
                ("Colecionavel_ArtefatoCristal", "caverna/artefato_cristal",         TipoColecionavel.Artefato, "Cristal_B",         new Vector2(0.0f,  21.4f),  0.72f),
            };

            for (int i = 0; i < lista.Length; i++)
            {
                var c = lista[i];
                var obj = new GameObject(c.nome);
                obj.transform.SetParent(pai, false);
                float y = GerarTerrenoCaverna.Altura(c.pos.x, c.pos.y);
                obj.transform.localPosition = new Vector3(c.pos.x, y + 0.08f, c.pos.y);

                var colisor = obj.AddComponent<SphereCollider>();
                colisor.isTrigger = true;
                colisor.center = new Vector3(0f, 0.38f, 0f);
                colisor.radius = 1.15f;

                GameObject visual = InstanciarPrefab(obj.transform, c.prefabModelo, "Visual",
                    new Vector3(0f, 0.10f, 0f), new Vector3(0f, i * 62f, 0f), c.escala);
                foreach (Collider colFilho in visual.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(colFilho);

                GameObject brilho = CriarEsferaBrilho(obj.transform, "Brilho", new Vector3(0f, 0.55f, 0f), 0.24f, matBrilho);
                var comp = obj.AddComponent<Colecionavel>();
                ConfigurarColecionavel(comp, c.id, "caverna", c.tipo, "colecionavel." + c.id,
                    idItemOuReceita: "", quantidade: 1, xp: 30, distanciaBrilho: 6f,
                    rendererBrilho: brilho.GetComponent<Renderer>(), coletarPorProximidade: true);
            }
        }

        // ---------- Recursos da Caverna (minerio_ferro, minerio_cobre, salitre, cogumelo, carvao) ----------

        private static void MontarRecursos(Transform pai)
        {
            // 5 veios de Minério de ferro (alcova oeste, galeria e câmara do tesouro)
            Vector2[] posFerro =
            {
                new Vector2(-10.2f, 5.4f),
                new Vector2(-9.8f,  8.8f),
                new Vector2(-5.4f, 13.8f),
                new Vector2(-2.6f, 20.6f),
                new Vector2(2.8f,  20.4f),
            };
            for (int i = 0; i < posFerro.Length; i++)
            {
                CriarColetavelIlha(pai, $"MinerioFerro_{i + 1}", $"caverna/ferro_{i + 1}", "minerio_ferro", 1,
                    "MinerioFerro", posFerro[i], alturaExtra: -0.02f,
                    rotacao: new Vector3(0f, i * 73f, 0f), escala: 0.92f, matBrilho: null, alturaBrilho: 0f);
            }

            // 5 veios de Minério de cobre (alcova leste, galeria e câmara do tesouro)
            Vector2[] posCobre =
            {
                new Vector2(10.2f, 4.6f),
                new Vector2(10.6f, 7.6f),
                new Vector2(3.6f,  12.4f),
                new Vector2(-1.6f, 22.0f),
                new Vector2(1.8f,  21.8f),
            };
            for (int i = 0; i < posCobre.Length; i++)
            {
                CriarColetavelIlha(pai, $"MinerioCobre_{i + 1}", $"caverna/cobre_{i + 1}", "minerio_cobre", 1,
                    "MinerioCobre", posCobre[i], alturaExtra: -0.02f,
                    rotacao: new Vector3(0f, i * 67f + 22f, 0f), escala: 0.92f, matBrilho: null, alturaBrilho: 0f);
            }

            // 5 pedras de Salitre (perto da entrada, salão e câmara final)
            Vector2[] posSalitre =
            {
                new Vector2(-3.8f, -5.8f),
                new Vector2(3.8f,  -4.8f),
                new Vector2(-7.8f, 7.6f),
                new Vector2(8.0f,  4.4f),
                new Vector2(0.0f,  19.8f),
            };
            for (int i = 0; i < posSalitre.Length; i++)
            {
                CriarColetavelIlha(pai, $"Salitre_{i + 1}", $"caverna/salitre_{i + 1}", "salitre", 1,
                    "PedraSalitre", posSalitre[i], alturaExtra: -0.02f,
                    rotacao: new Vector3(0f, i * 81f, 0f), escala: 1.0f, matBrilho: null, alturaBrilho: 0f);
            }

            // 6 Cogumelos luminosos coletáveis (comida)
            Vector2[] posCogumelos =
            {
                new Vector2(-1.8f, 1.4f),
                new Vector2(2.0f,  6.8f),
                new Vector2(9.2f,  6.8f),
                new Vector2(-8.8f, 5.8f),
                new Vector2(2.6f,  13.8f),
                new Vector2(-3.2f, 20.0f),
            };
            for (int i = 0; i < posCogumelos.Length; i++)
            {
                string prefab = (i & 1) == 0 ? "Cogumelo_A" : "Cogumelo_B";
                CriarColetavelIlha(pai, $"Cogumelo_{i + 1}", $"caverna/cogumelo_{i + 1}", "cogumelo", 1,
                    prefab, posCogumelos[i], alturaExtra: -0.02f,
                    rotacao: new Vector3(0f, i * 59f, 0f), escala: 0.95f, matBrilho: null, alturaBrilho: 0f);
            }

            // 4 montes de Carvão perto dos braseiros e da entrada (para fabricar pólvora na hora!)
            Vector2[] posCarvao =
            {
                new Vector2(-4.1f, 3.2f),
                new Vector2(4.2f,  7.5f),
                new Vector2(-4.1f, 7.6f),
                new Vector2(1.4f,  12.4f),
            };
            for (int i = 0; i < posCarvao.Length; i++)
            {
                CriarColetavelIlha(pai, $"Carvao_{i + 1}", $"caverna/carvao_{i + 1}", "carvao", 1,
                    "Carvao", posCarvao[i], alturaExtra: 0.02f,
                    rotacao: new Vector3(0f, i * 88f, 0f), escala: 1.0f, matBrilho: null, alturaBrilho: 0f);
            }
        }

        private static void CriarColetavelIlha(Transform pai, string nome, string idColeta, string idItem, int qtd,
            string nomePrefab, Vector2 pos, float alturaExtra, Vector3 rotacao, float escala, Material matBrilho, float alturaBrilho)
        {
            var obj = new GameObject(nome);
            obj.transform.SetParent(pai, false);
            float y = GerarTerrenoCaverna.Altura(pos.x, pos.y);
            obj.transform.localPosition = new Vector3(pos.x, y + alturaExtra, pos.y);

            GameObject visual = InstanciarPrefab(obj.transform, nomePrefab, "Visual", Vector3.zero, rotacao, escala);
            foreach (Collider c in visual.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            Renderer rendererBrilho = null;
            if (matBrilho != null)
            {
                GameObject brilho = CriarEsferaBrilho(obj.transform, "Brilho", new Vector3(0f, alturaBrilho, 0f), 0.22f, matBrilho);
                rendererBrilho = brilho.GetComponent<Renderer>();
            }

            var comp = obj.AddComponent<ColetavelIlha>();
            var so = new SerializedObject(comp);
            so.FindProperty("idColeta").stringValue = idColeta;
            so.FindProperty("idIlha").stringValue = "caverna";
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

        private static GameObject InstanciarPrefab(Transform pai, string nomePrefab, string nomeObjeto,
            Vector3 posLocal, Vector3 rotEuler, float escala)
        {
            GameObject prefab = CarregarPrefabCaverna(nomePrefab);
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pai);
            obj.name = nomeObjeto;
            obj.transform.localPosition = posLocal;
            obj.transform.localRotation = Quaternion.Euler(rotEuler);
            obj.transform.localScale = Vector3.one * escala;
            return obj;
        }

        private static GameObject CriarEsferaBrilho(Transform pai, string nome, Vector3 posLocal, float diametro, Material matBrilho)
        {
            GameObject esfera = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            esfera.name = nome;
            esfera.transform.SetParent(pai, false);
            esfera.transform.localPosition = posLocal;
            esfera.transform.localScale = Vector3.one * diametro;
            Object.DestroyImmediate(esfera.GetComponent<Collider>());
            var r = esfera.GetComponent<MeshRenderer>();
            r.sharedMaterial = matBrilho;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return esfera;
        }

        private static GameObject CarregarPrefabCaverna(string nome)
        {
            string caminho = PastaPrefabs + "/" + nome + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
            if (prefab == null)
                throw new InvalidOperationException($"{Marca} Prefab não encontrado: {caminho}");
            return prefab;
        }

        private static void ValidarELimparCena(GameObject raiz, out int triangulos, out int meshCollidersTerreno, out int meshCollidersMorro)
        {
            triangulos = 0;
            meshCollidersTerreno = 0;
            meshCollidersMorro = 0;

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
                    if (go.name == "Terreno_Caverna")
                    {
                        meshCollidersTerreno++;
                    }
                    else if (go.name == "AbobadaCaverna")
                    {
                        meshCollidersMorro++;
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
                cenas.Add(new EditorBuildSettingsScene(caminhoCena, true));
            }
            EditorBuildSettings.scenes = cenas.ToArray();
        }

        private static void ConfigurarGatilhoBraseiro(GatilhoBraseiro gatilho, string id, string itemExigido,
            bool permiteApagar, GameObject visualChama)
        {
            var so = new SerializedObject(gatilho);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("valorInicial").intValue = 0;
            so.FindProperty("itemExigido").stringValue = itemExigido;
            so.FindProperty("permiteApagar").boolValue = permiteApagar;
            so.FindProperty("visualChama").objectReferenceValue = visualChama;
            so.ApplyModifiedPropertiesWithoutUndo();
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

        private static void ConfigurarAbrirPorta(RecompensaAbrirPorta rec, Transform alvo,
            Vector3 deslocamento, Vector3 rotacaoExtra, float duracao, Collider colisorBloqueio)
        {
            var so = new SerializedObject(rec);
            so.FindProperty("alvo").objectReferenceValue = alvo;
            so.FindProperty("deslocamentoLocal").vector3Value = deslocamento;
            so.FindProperty("rotacaoLocalExtra").vector3Value = rotacaoExtra;
            so.FindProperty("duracao").floatValue = duracao;
            so.FindProperty("colisorBloqueio").objectReferenceValue = colisorBloqueio;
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

        // ==================== Materiais ====================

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
                mat = new Material(shaderToon) { name = "TerrenoCaverna" };
                AssetDatabase.CreateAsset(mat, CaminhoMatTerreno);
            }
            mat.shader = shaderToon;
            mat.SetTexture("_BaseMap", null);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Suavidade", 0.08f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material ObterMaterialAguaPoca(Shader shaderToon)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatAguaPoca);
            if (mat == null)
            {
                mat = new Material(shaderToon) { name = "AguaPocaCaverna" };
                AssetDatabase.CreateAsset(mat, CaminhoMatAguaPoca);
            }
            mat.shader = shaderToon;
            mat.SetTexture("_BaseMap", null);
            mat.SetColor("_BaseColor", new Color(0.10f, 0.22f, 0.30f, 1f));
            mat.SetFloat("_Suavidade", 0.80f);
            mat.SetFloat("_BordaForca", 0.32f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material ObterMaterialEmissivo(string caminho, Shader shaderEmissivo, string nome,
            Color corBase, Color corBrilho, float intensidade, Vector4 rolagem,
            float ruidoForca, float ruidoEscala, float pulsoVel, float pulsoAmp, float borda)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (mat == null)
            {
                mat = new Material(shaderEmissivo) { name = nome };
                AssetDatabase.CreateAsset(mat, caminho);
            }
            mat.shader = shaderEmissivo;
            mat.SetColor("_CorBase", corBase);
            mat.SetColor("_CorBrilho", corBrilho);
            mat.SetFloat("_Intensidade", intensidade);
            mat.SetVector("_RolagemUV", rolagem);
            mat.SetFloat("_RuidoForca", ruidoForca);
            mat.SetFloat("_RuidoEscala", ruidoEscala);
            mat.SetFloat("_PulsoVelocidade", pulsoVel);
            mat.SetFloat("_PulsoAmplitude", pulsoAmp);
            mat.SetFloat("_BordaForca", borda);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ==================== Malhas Auxiliares Low-Poly ====================

        private static Mesh SalvarMalhaAsset(string caminho, Mesh origem)
        {
            Mesh malha = AssetDatabase.LoadAssetAtPath<Mesh>(caminho);
            bool existe = malha != null;
            if (existe) malha.Clear(false);
            else malha = new Mesh();

            malha.name = origem.name;
            malha.indexFormat = origem.vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            malha.vertices = origem.vertices;
            malha.normals = origem.normals;
            malha.uv = origem.uv;
            malha.colors = origem.colors;
            malha.triangles = origem.triangles;
            malha.RecalculateBounds();
            malha.Optimize();
            Object.DestroyImmediate(origem);

            if (existe) EditorUtility.SetDirty(malha);
            else AssetDatabase.CreateAsset(malha, caminho);
            return malha;
        }

        /// <summary>Chama facetada em duas línguas com cor de vértice laranja->amarelo para Jogo/Emissivo.</summary>
        private static Mesh ConstruirMalhaChama()
        {
            var c = new ConstrutorMalhaCor("ChamaCaverna");
            Color baseFogo = CorLinear(0xFF, 0x56, 0x16);
            Color meioFogo = CorLinear(0xFF, 0xA4, 0x24);
            Color pontaFogo = CorLinear(0xFF, 0xF2, 0x9C);

            // Língua central alta
            c.AdicionarPiramide(new Vector3(0f, 0f, 0f), 0.16f, 0.22f, baseFogo, meioFogo, invertida: true);
            c.AdicionarPiramide(new Vector3(0f, 0.18f, 0f), 0.17f, 0.42f, meioFogo, pontaFogo, invertida: false);
            // Duas línguas menores laterais dando volume orgânico
            c.AdicionarPiramide(new Vector3(0.09f, 0.12f, 0.05f), 0.09f, 0.26f, baseFogo, meioFogo, invertida: false);
            c.AdicionarPiramide(new Vector3(-0.08f, 0.10f, -0.06f), 0.08f, 0.24f, baseFogo, pontaFogo, invertida: false);
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaDiscoAgua(string nome, float raio, int lados)
        {
            var c = new ConstrutorMalhaCor(nome);
            Color centro = CorLinear(0x16, 0x3A, 0x4E);
            Color borda = CorLinear(0x0D, 0x22, 0x30);
            for (int i = 0; i < lados; i++)
            {
                float a0 = (i / (float)lados) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)lados) * Mathf.PI * 2f;
                Vector3 p0 = Vector3.zero;
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * raio, 0f, Mathf.Sin(a1) * raio);
                Vector3 p2 = new Vector3(Mathf.Cos(a0) * raio, 0f, Mathf.Sin(a0) * raio);
                c.AdicionarTriangulo(p0, p1, p2, centro, borda, borda);
            }
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaPlanoAgua(string nome, float largura, float profundidade)
        {
            var c = new ConstrutorMalhaCor(nome);
            Color cor = CorLinear(0x0C, 0x1E, 0x2B);
            float hx = largura * 0.5f;
            float hz = profundidade * 0.5f;
            c.AdicionarQuad(
                new Vector3(-hx, 0f, -hz), new Vector3(hx, 0f, -hz),
                new Vector3(hx, 0f, hz), new Vector3(-hx, 0f, hz),
                cor, inverterNormal: true);
            return c.Finalizar();
        }

        /// <summary>Cristal/laje losangular plana emissiva colorida para o reflexo da poça e marcação dos braseiros.</summary>
        private static Mesh ConstruirMalhaSimboloCor(string nome, Color cor)
        {
            var c = new ConstrutorMalhaCor(nome);
            Color corClara = Color.Lerp(cor, Color.white, 0.35f);
            c.AdicionarCaixa(new Vector3(0f, 0.04f, 0f), new Vector3(0.32f, 0.08f, 0.32f), cor, new Vector3(0f, 45f, 0f));
            c.AdicionarPiramide(new Vector3(0f, 0.08f, 0f), 0.14f, 0.14f, cor, corClara, invertida: false);
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaTracoRomano()
        {
            var c = new ConstrutorMalhaCor("TracoRomanoCaverna");
            Color cor = CorLinear(0xC8, 0xEC, 0xFA);
            c.AdicionarCaixa(Vector3.zero, new Vector3(0.04f, 0.03f, 0.22f), cor, Vector3.zero);
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaCarvao()
        {
            var c = new ConstrutorMalhaCor("CarvaoCaverna");
            Color esc = CorLinear(0x1E, 0x20, 0x26);
            Color cinza = CorLinear(0x32, 0x35, 0x3E);
            Color brasa = CorLinear(0x5A, 0x2B, 0x1D);
            c.AdicionarCaixa(new Vector3(-0.08f, 0.06f, 0.02f), new Vector3(0.18f, 0.12f, 0.16f), esc, new Vector3(8f, 22f, 6f));
            c.AdicionarCaixa(new Vector3(0.10f, 0.05f, -0.05f), new Vector3(0.16f, 0.10f, 0.14f), cinza, new Vector3(-6f, -35f, 10f));
            c.AdicionarCaixa(new Vector3(0.02f, 0.12f, 0.06f), new Vector3(0.13f, 0.09f, 0.13f), brasa, new Vector3(14f, 48f, -8f));
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaPolvora()
        {
            var c = new ConstrutorMalhaCor("PolvoraCaverna");
            Color saco = CorLinear(0x8A, 0x6F, 0x4E);
            Color corda = CorLinear(0xD2, 0xB8, 0x84);
            Color po = CorLinear(0x28, 0x2A, 0x30);
            c.AdicionarCaixa(new Vector3(0f, 0.12f, 0f), new Vector3(0.24f, 0.22f, 0.22f), saco, new Vector3(0f, 12f, 0f));
            c.AdicionarCaixa(new Vector3(0f, 0.24f, 0f), new Vector3(0.14f, 0.05f, 0.14f), corda, Vector3.zero);
            c.AdicionarCaixa(new Vector3(0f, 0.29f, 0f), new Vector3(0.16f, 0.06f, 0.16f), po, new Vector3(0f, 35f, 0f));
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaTanqueOxigenio()
        {
            var c = new ConstrutorMalhaCor("TanqueOxigenioCaverna");
            Color azul = CorLinear(0x2B, 0x8C, 0xB8);
            Color metal = CorLinear(0xB4, 0xC0, 0xCC);
            Color cinta = CorLinear(0x36, 0x3C, 0x44);
            // Dois cilindros prismáticos lado a lado + válvula + mangueira
            c.AdicionarCaixa(new Vector3(-0.085f, 0.26f, 0f), new Vector3(0.14f, 0.48f, 0.14f), azul, Vector3.zero);
            c.AdicionarCaixa(new Vector3(0.085f, 0.26f, 0f), new Vector3(0.14f, 0.48f, 0.14f), azul, Vector3.zero);
            c.AdicionarCaixa(new Vector3(0f, 0.16f, 0f), new Vector3(0.34f, 0.06f, 0.17f), cinta, Vector3.zero);
            c.AdicionarCaixa(new Vector3(0f, 0.36f, 0f), new Vector3(0.34f, 0.06f, 0.17f), cinta, Vector3.zero);
            c.AdicionarCaixa(new Vector3(0f, 0.54f, 0f), new Vector3(0.24f, 0.07f, 0.07f), metal, Vector3.zero);
            c.AdicionarCaixa(new Vector3(0f, 0.60f, 0f), new Vector3(0.07f, 0.07f, 0.07f), metal, Vector3.zero);
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaNadadeiras()
        {
            var c = new ConstrutorMalhaCor("NadadeirasCaverna");
            Color azul = CorLinear(0x1E, 0x7A, 0x9C);
            Color tira = CorLinear(0x26, 0x30, 0x3B);
            for (int lado = -1; lado <= 1; lado += 2)
            {
                float x = lado * 0.14f;
                c.AdicionarCaixa(new Vector3(x, 0.05f, -0.10f), new Vector3(0.14f, 0.09f, 0.22f), tira, new Vector3(0f, lado * 8f, 0f));
                c.AdicionarCaixa(new Vector3(x, 0.03f, 0.16f), new Vector3(0.19f, 0.035f, 0.36f), azul, new Vector3(0f, lado * 8f, 0f));
            }
            return c.Finalizar();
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
                Vector3 centro = m.MultiplyPoint3x4(b.center);
                Vector3 e = new Vector3(
                    Mathf.Abs(m.m00) * b.extents.x + Mathf.Abs(m.m01) * b.extents.y + Mathf.Abs(m.m02) * b.extents.z,
                    Mathf.Abs(m.m10) * b.extents.x + Mathf.Abs(m.m11) * b.extents.y + Mathf.Abs(m.m12) * b.extents.z,
                    Mathf.Abs(m.m20) * b.extents.x + Mathf.Abs(m.m21) * b.extents.y + Mathf.Abs(m.m22) * b.extents.z);
                var local = new Bounds(centro, e * 2f);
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

        // ==================== Construtor de malha com cor de vértice e UV ====================

        private sealed class ConstrutorMalhaCor
        {
            private readonly string nome;
            private readonly List<Vector3> vertices = new List<Vector3>(256);
            private readonly List<Vector3> normais = new List<Vector3>(256);
            private readonly List<Vector2> uvs = new List<Vector2>(256);
            private readonly List<Color> cores = new List<Color>(256);
            private readonly List<int> indices = new List<int>(384);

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

            private static readonly Vector2[] UvQuad =
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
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
                        uvs.Add(UvQuad[c]);
                        cores.Add(cor);
                    }
                    indices.Add(b); indices.Add(b + 1); indices.Add(b + 2);
                    indices.Add(b); indices.Add(b + 2); indices.Add(b + 3);
                }
            }

            public void AdicionarQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color cor, bool inverterNormal)
            {
                if (inverterNormal)
                {
                    Vector3 tmp = b; b = d; d = tmp;
                }
                Vector3 n = Vector3.Cross(b - a, c - a);
                n = n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up;
                int baseIdx = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                normais.Add(n); normais.Add(n); normais.Add(n); normais.Add(n);
                uvs.Add(new Vector2(a.x * 0.25f, a.y * 0.25f + a.z * 0.25f));
                uvs.Add(new Vector2(b.x * 0.25f, b.y * 0.25f + b.z * 0.25f));
                uvs.Add(new Vector2(c.x * 0.25f, c.y * 0.25f + c.z * 0.25f));
                uvs.Add(new Vector2(d.x * 0.25f, d.y * 0.25f + d.z * 0.25f));
                cores.Add(cor); cores.Add(cor); cores.Add(cor); cores.Add(cor);
                indices.Add(baseIdx); indices.Add(baseIdx + 1); indices.Add(baseIdx + 2);
                indices.Add(baseIdx); indices.Add(baseIdx + 2); indices.Add(baseIdx + 3);
            }

            public void AdicionarTriangulo(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                n = n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up;
                int baseIdx = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                normais.Add(n); normais.Add(n); normais.Add(n);
                uvs.Add(new Vector2(a.x, a.z)); uvs.Add(new Vector2(b.x, b.z)); uvs.Add(new Vector2(c.x, c.z));
                cores.Add(ca); cores.Add(cb); cores.Add(cc);
                indices.Add(baseIdx); indices.Add(baseIdx + 1); indices.Add(baseIdx + 2);
            }

            public void AdicionarPiramide(Vector3 baseCentro, float raio, float altura, Color corBase, Color corPonta, bool invertida)
            {
                Vector3 ponta = baseCentro + new Vector3(0f, invertida ? 0f : altura, 0f);
                float yBase = invertida ? baseCentro.y + altura : baseCentro.y;
                Vector3[] cantos =
                {
                    new Vector3(baseCentro.x - raio, yBase, baseCentro.z - raio),
                    new Vector3(baseCentro.x + raio, yBase, baseCentro.z - raio),
                    new Vector3(baseCentro.x + raio, yBase, baseCentro.z + raio),
                    new Vector3(baseCentro.x - raio, yBase, baseCentro.z + raio),
                };

                for (int i = 0; i < 4; i++)
                {
                    Vector3 p0 = cantos[i];
                    Vector3 p1 = cantos[(i + 1) & 3];
                    if (invertida) AdicionarTriangulo(p0, p1, ponta, corPonta, corPonta, corBase);
                    else AdicionarTriangulo(p1, p0, ponta, corBase, corBase, corPonta);
                }
            }

            public Mesh Finalizar()
            {
                var malha = new Mesh { name = nome };
                malha.SetVertices(vertices);
                malha.SetNormals(normais);
                malha.SetUVs(0, uvs);
                malha.SetColors(cores);
                malha.SetTriangles(indices, 0);
                malha.RecalculateBounds();
                return malha;
            }
        }
    }
}
