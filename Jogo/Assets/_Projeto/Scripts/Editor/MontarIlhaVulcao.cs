using System;
using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;
using Jogo.Mundo;
using Jogo.Mundo.Caverna;
using Jogo.Mundo.Savana;
using Jogo.Mundo.Vulcao;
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
    /// Fase E12 — Ilha Vulcão + integração com o Farol de Resgate (GDD seções 0.2, 7.2, 8, 9, 14, 23 e 25):
    /// Editor determinístico e compatível com batchmode que gera:
    /// 1. Materiais compartilhados em <c>Materiais/Vulcao/</c> usando o shader novo <c>Jogo/Lava</c>
    ///    (rios de lava, lago da cratera e veios incandescentes), <c>Jogo/Toon</c> (CorDeVertice, terreno, vapor/fumaça)
    ///    e <c>Jogo/Emissivo</c> (runas dos selos, núcleo do farol, brilho dos colecionáveis);
    /// 2. Prefabs dos 25 FBX da ilha em <c>Resources/Modelos/Vulcao/</c> (preservando <c>BoteResgate</c>,
    ///    <c>Resources/Modelos/Estacoes/farol</c> e os itens/receita já criados por <see cref="PrepararFarol"/>)
    ///    + prefabs auxiliares low-poly salvos em disco (nuvens opacas de vapor/fumaça, brasas e relíquias encaixadas);
    /// 3. Terreno vulcânico (<see cref="GerarTerrenoVulcao"/>) e cena aditiva "muda" <c>Cenas/Ilha_Vulcao.unity</c>
    ///    (≤ 60 mil triângulos, 0 Static, exatamente 2 MeshColliders: terreno + cratera, <see cref="RaizIlha"/>
    ///    em 12 lotes, <c>PontoEstresse</c> com rio de lava + cratera à vista, <see cref="ZonaCalor"/> nível 2
    ///    na ilha e nível 3 na lava/cratera/vapor, puzzles "As válvulas" e "Os selos antigos", Câmara do Núcleo
    ///    com <see cref="ColetavelNucleoFarol"/>, 5 colecionáveis e 14 jazidas de obsidiana e titânio);
    /// 4. <see cref="BiomaDefinicao"/> "vulcao" em <c>Resources/Biomas/vulcao.asset</c>
    ///    (nível 18, pré-requisito ["roupa_termica"], neblina quente cinza-alaranjada, calor base 2);
    /// 5. Inclusão de <c>Ilha_Vulcao.unity</c> no <see cref="EditorBuildSettings"/> preservando as demais cenas.
    ///
    /// Uso pelo terminal:
    ///   ferramentas\rodar-no-unity.ps1 -Metodo Jogo.Ferramentas.MontarIlhaVulcao.Montar
    /// </summary>
    public static class MontarIlhaVulcao
    {
        private const string Marca = "[MontarIlhaVulcao]";
        private const string Raiz = "Assets/_Projeto";

        public const string CaminhoCena = Raiz + "/Cenas/Ilha_Vulcao.unity";
        private const string PastaModelosFbx = Raiz + "/Modelos/Vulcao";
        private const string PastaPrefabs = Raiz + "/Resources/Modelos/Vulcao";
        private const string PastaMateriais = Raiz + "/Materiais/Vulcao";
        private const string PastaItens = Raiz + "/Resources/Itens";
        private const string PastaBiomas = Raiz + "/Resources/Biomas";

        private const string CaminhoMatCorVertice = Raiz + "/Materiais/CorDeVertice.mat";
        private const string CaminhoMatTerreno = PastaMateriais + "/TerrenoVulcao.mat";
        private const string CaminhoMatRioLava = PastaMateriais + "/RioLava.mat";
        private const string CaminhoMatLavaCratera = PastaMateriais + "/LavaCratera.mat";
        private const string CaminhoMatLavaVeio = PastaMateriais + "/LavaVeio.mat";
        private const string CaminhoMatRuna = PastaMateriais + "/EmissivoRunaVulcao.mat";
        private const string CaminhoMatBrilho = PastaMateriais + "/BrilhoVulcao.mat";
        private const string CaminhoMatVapor = PastaMateriais + "/VaporVulcao.mat";
        private const string CaminhoMatFumaca = PastaMateriais + "/FumacaVulcao.mat";
        private const string CaminhoBioma = PastaBiomas + "/vulcao.asset";

        private const int LimiteTriangulos = 60000;

        // Posições locais exatas de encaixe de ferramentas/blender/modelar_vulcao.py.
        private static readonly Vector3 EncaixeLavaCratera = new Vector3(0.00f, 16.50f, 0.00f);
        private static readonly Vector3 EncaixeValvulaRosca = new Vector3(0.00f, 0.86f, 0.22f);
        private static readonly Vector3 PontoSaidaVapor = new Vector3(0.00f, 0.96f, 0.08f);
        private static readonly Vector3 EncaixeSeloArtefato = new Vector3(0.00f, 1.32f, 0.00f);
        private static readonly Vector3 EncaixePortaFolhaEsq = new Vector3(-1.50f, 0.00f, 0.00f);
        private static readonly Vector3 EncaixePortaFolhaDir = new Vector3(1.50f, 0.00f, 0.00f);

        private enum TipoMaterialPrefab
        {
            CorVertice,
            SoLavaRio,
            SoLavaCratera,
            MistoLavaVeio,
            MistoRunaEmissiva
        }

        private enum TipoColisorPrefab
        {
            Nenhum,
            MeshCratera,
            CaixaAjustada,
            CaixaValvula,
            CaixaSaidaVapor,
            CaixaSelo,
            MolduraPortaSelos,
            PonteBasalto
        }

        private readonly struct SpecFbx
        {
            public readonly string Nome;
            public readonly TipoMaterialPrefab Material;
            public readonly TipoColisorPrefab Colisor;
            public readonly bool Sombra;

            public SpecFbx(string nome, TipoMaterialPrefab material, TipoColisorPrefab colisor, bool sombra = true)
            {
                Nome = nome;
                Material = material;
                Colisor = colisor;
                Sombra = sombra;
            }
        }

        // Os 25 FBX da Ilha Vulcão (FarolResgate, FarolLampada e BoteResgate pertencem ao PrepararFarol.cs).
        private static readonly SpecFbx[] ModelosVulcao =
        {
            new SpecFbx("Cratera",              TipoMaterialPrefab.MistoLavaVeio,     TipoColisorPrefab.MeshCratera,      sombra: true),
            new SpecFbx("LavaCratera",          TipoMaterialPrefab.SoLavaCratera,     TipoColisorPrefab.Nenhum,           sombra: false),
            new SpecFbx("RioLava_A",            TipoMaterialPrefab.SoLavaRio,         TipoColisorPrefab.Nenhum,           sombra: false),
            new SpecFbx("RioLava_B",            TipoMaterialPrefab.SoLavaRio,         TipoColisorPrefab.Nenhum,           sombra: false),
            new SpecFbx("RochaVulcanica_A",     TipoMaterialPrefab.MistoLavaVeio,     TipoColisorPrefab.CaixaAjustada,    sombra: true),
            new SpecFbx("RochaVulcanica_B",     TipoMaterialPrefab.MistoLavaVeio,     TipoColisorPrefab.CaixaAjustada,    sombra: true),
            new SpecFbx("RochaVulcanica_C",     TipoMaterialPrefab.MistoLavaVeio,     TipoColisorPrefab.CaixaAjustada,    sombra: true),
            new SpecFbx("Obsidiana_A",          TipoMaterialPrefab.CorVertice,        TipoColisorPrefab.Nenhum,           sombra: true),
            new SpecFbx("Obsidiana_B",          TipoMaterialPrefab.CorVertice,        TipoColisorPrefab.Nenhum,           sombra: true),
            new SpecFbx("MinerioTitanio",       TipoMaterialPrefab.CorVertice,        TipoColisorPrefab.Nenhum,           sombra: true),
            new SpecFbx("Valvula",              TipoMaterialPrefab.CorVertice,        TipoColisorPrefab.CaixaValvula,     sombra: true),
            new SpecFbx("Valvula_Rosca",        TipoMaterialPrefab.CorVertice,        TipoColisorPrefab.Nenhum,           sombra: false),
            new SpecFbx("CanoVapor_Reto",       TipoMaterialPrefab.CorVertice,        TipoColisorPrefab.Nenhum,           sombra: true),
            new SpecFbx("CanoVapor_Curva",      TipoMaterialPrefab.CorVertice,        TipoColisorPrefab.Nenhum,           sombra: true),
            new SpecFbx("SaidaVapor",           TipoMaterialPrefab.CorVertice,        TipoColisorPrefab.CaixaSaidaVapor,  sombra: true),
            new SpecFbx("Selo_A",               TipoMaterialPrefab.MistoRunaEmissiva, TipoColisorPrefab.CaixaSelo,        sombra: true),
            new SpecFbx("Selo_B",               TipoMaterialPrefab.MistoRunaEmissiva, TipoColisorPrefab.CaixaSelo,        sombra: true),
            new SpecFbx("Selo_C",               TipoMaterialPrefab.MistoRunaEmissiva, TipoColisorPrefab.CaixaSelo,        sombra: true),
            new SpecFbx("PortaSelos_Moldura",   TipoMaterialPrefab.MistoRunaEmissiva, TipoColisorPrefab.MolduraPortaSelos,sombra: true),
            new SpecFbx("PortaSelos_FolhaEsq",  TipoMaterialPrefab.MistoRunaEmissiva, TipoColisorPrefab.Nenhum,           sombra: true),
            new SpecFbx("PortaSelos_FolhaDir",  TipoMaterialPrefab.MistoRunaEmissiva, TipoColisorPrefab.Nenhum,           sombra: true),
            new SpecFbx("NucleoFarol",          TipoMaterialPrefab.MistoRunaEmissiva, TipoColisorPrefab.Nenhum,           sombra: false),
            new SpecFbx("ArbustoQueimado",      TipoMaterialPrefab.CorVertice,        TipoColisorPrefab.Nenhum,           sombra: false),
            new SpecFbx("CaveiraAnimal",        TipoMaterialPrefab.CorVertice,        TipoColisorPrefab.Nenhum,           sombra: false),
            new SpecFbx("PonteBasalto",         TipoMaterialPrefab.CorVertice,        TipoColisorPrefab.PonteBasalto,     sombra: true),
        };

        [MenuItem("Jogo/Montar Ilha Vulcão (E12)", priority = 59)]
        public static void MontarMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Montar();
        }

        /// <summary>Monta materiais, prefabs, terreno, cena Ilha_Vulcao.unity, bioma e Build Settings.</summary>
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

            Shader shaderLava = Shader.Find("Jogo/Lava")
                ?? AssetDatabase.LoadAssetAtPath<Shader>(Raiz + "/Shaders/Lava.shader");
            if (shaderLava == null)
                throw new InvalidOperationException($"{Marca} Shader 'Jogo/Lava' não encontrado.");

            GarantirPasta(Raiz + "/Cenas");
            GarantirPasta(PastaModelosFbx);
            GarantirPasta(PastaPrefabs);
            GarantirPasta(PastaMateriais);
            GarantirPasta(PastaBiomas);

            // 0. Garante que os assets do PrepararFarol existam (sem sobrescrever se já estiverem prontos).
            GarantirAssetsFarol();

            // 1. Materiais compartilhados
            Material matCorVertice = ObterMaterialCorDeVertice(shaderToon);
            Material matTerreno = ObterMaterialTerreno(shaderToon);
            Material matRioLava = ObterMaterialLava(
                CaminhoMatRioLava, shaderLava, "RioLava",
                corCrosta: new Color(0.22f, 0.04f, 0.02f, 1f),
                corLava: new Color(1.00f, 0.34f, 0.04f, 1f),
                corNucleo: new Color(1.00f, 0.90f, 0.44f, 1f),
                intensidade: 2.15f, fluxoUV: new Vector4(0.02f, -0.22f, 1.30f, 1.30f),
                ruidoEscala: 3.2f, distorcao: 0.46f, limiarCrosta: 0.34f,
                pulsoVel: 1.75f, pulsoAmp: 0.11f, borda: 0.34f, pesoVertice: 0.68f);
            Material matLavaCratera = ObterMaterialLava(
                CaminhoMatLavaCratera, shaderLava, "LavaCratera",
                corCrosta: new Color(0.26f, 0.05f, 0.02f, 1f),
                corLava: new Color(1.00f, 0.38f, 0.05f, 1f),
                corNucleo: new Color(1.00f, 0.92f, 0.48f, 1f),
                intensidade: 2.30f, fluxoUV: new Vector4(0.05f, 0.04f, 1.65f, 1.65f),
                ruidoEscala: 2.6f, distorcao: 0.55f, limiarCrosta: 0.30f,
                pulsoVel: 1.35f, pulsoAmp: 0.14f, borda: 0.38f, pesoVertice: 0.72f);
            Material matLavaVeio = ObterMaterialLava(
                CaminhoMatLavaVeio, shaderLava, "LavaVeio",
                corCrosta: new Color(0.32f, 0.06f, 0.02f, 1f),
                corLava: new Color(1.00f, 0.36f, 0.05f, 1f),
                corNucleo: new Color(1.00f, 0.86f, 0.38f, 1f),
                intensidade: 1.95f, fluxoUV: new Vector4(0.03f, -0.10f, 2.00f, 2.00f),
                ruidoEscala: 3.6f, distorcao: 0.35f, limiarCrosta: 0.28f,
                pulsoVel: 1.50f, pulsoAmp: 0.10f, borda: 0.25f, pesoVertice: 0.50f);
            Material matRuna = ObterMaterialEmissivo(
                CaminhoMatRuna, shaderEmissivo, "EmissivoRunaVulcao",
                new Color(0.95f, 0.88f, 0.72f, 1f), new Color(1.00f, 0.98f, 0.88f, 1f),
                intensidade: 2.05f, rolagem: new Vector4(0.04f, 0.08f, 1.8f, 1.8f),
                ruidoForca: 0.38f, ruidoEscala: 2.8f, pulsoVel: 1.65f, pulsoAmp: 0.12f, borda: 0.42f);
            Material matBrilho = ObterMaterialEmissivo(
                CaminhoMatBrilho, shaderEmissivo, "BrilhoVulcao",
                new Color(1.00f, 0.62f, 0.18f, 1f), new Color(1.00f, 0.95f, 0.64f, 1f),
                intensidade: 1.85f, rolagem: new Vector4(0.06f, 0.14f, 2.0f, 2.0f),
                ruidoForca: 0.45f, ruidoEscala: 3.2f, pulsoVel: 2.1f, pulsoAmp: 0.16f, borda: 0.50f);
            Material matVapor = ObterMaterialSimples(CaminhoMatVapor, shaderToon, "VaporVulcao",
                new Color(0.90f, 0.92f, 0.94f, 1f), suavidade: 0.04f);
            Material matFumaca = ObterMaterialSimples(CaminhoMatFumaca, shaderToon, "FumacaVulcao",
                new Color(0.32f, 0.30f, 0.31f, 1f), suavidade: 0.03f);

            // 2. Prefabs dos 25 FBX + prefabs auxiliares low-poly (vapor, fumaça, brasas, relíquias encaixadas)
            int prefabsFbx = MontarPrefabsVulcao(matCorVertice, matRioLava, matLavaCratera, matLavaVeio, matRuna, out int placeholders);
            CriarPrefabsAuxiliares(matCorVertice, matVapor, matFumaca, matBrilho, matRuna);

            // 3. Terreno vulcânico
            GerarTerrenoVulcao.Gerar();

            // 4. BiomaDefinicao "vulcao"
            CriarBiomaVulcao();

            AssetDatabase.SaveAssets();

            // 5. Cena aditiva Ilha_Vulcao.unity
            MontarCenaAditiva(matTerreno, matBrilho);

            // 6. Build Settings (preservando as demais cenas)
            AdicionarCenaNaBuild(CaminhoCena);

            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} Concluído: {prefabsFbx} prefabs FBX (+{placeholders} placeholders) em {PastaPrefabs}, " +
                      $"bioma {CaminhoBioma} e cena {CaminhoCena}.");
        }

        private static void GarantirAssetsFarol()
        {
            bool faltamAssets =
                AssetDatabase.LoadAssetAtPath<ItemDefinicao>(PastaItens + "/obsidiana.asset") == null
                || AssetDatabase.LoadAssetAtPath<ItemDefinicao>(PastaItens + "/titanio.asset") == null
                || AssetDatabase.LoadAssetAtPath<ItemDefinicao>(PastaItens + "/nucleo_farol.asset") == null
                || AssetDatabase.LoadAssetAtPath<ItemDefinicao>(PastaItens + "/farol.asset") == null
                || AssetDatabase.LoadAssetAtPath<GameObject>(Raiz + "/Resources/Modelos/Estacoes/farol.prefab") == null
                || AssetDatabase.LoadAssetAtPath<GameObject>(PastaPrefabs + "/BoteResgate.prefab") == null;

            if (faltamAssets)
            {
                Debug.Log($"{Marca} Executando PrepararFarol.Preparar() para garantir itens, estação farol e BoteResgate.");
                PrepararFarol.Preparar();
            }
        }

        // ==================== 1. Prefabs dos 25 FBX ====================

        private static int MontarPrefabsVulcao(Material matCorVertice, Material matRioLava, Material matLavaCratera,
            Material matLavaVeio, Material matRuna, out int placeholders)
        {
            int feitos = 0;
            placeholders = 0;

            for (int i = 0; i < ModelosVulcao.Length; i++)
            {
                SpecFbx spec = ModelosVulcao[i];
                string caminhoFbx = PastaModelosFbx + "/" + spec.Nome + ".fbx";
                ConfigurarImportadorFbx(caminhoFbx);
                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);

                var raiz = new GameObject(spec.Nome);
                try
                {
                    if (fbx != null)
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
                            switch (spec.Material)
                            {
                                case TipoMaterialPrefab.SoLavaRio:
                                    for (int m = 0; m < slots; m++) mats[m] = matRioLava;
                                    break;
                                case TipoMaterialPrefab.SoLavaCratera:
                                    for (int m = 0; m < slots; m++) mats[m] = matLavaCratera;
                                    break;
                                case TipoMaterialPrefab.MistoLavaVeio:
                                    mats[0] = matCorVertice;
                                    for (int m = 1; m < slots; m++) mats[m] = matLavaVeio;
                                    break;
                                case TipoMaterialPrefab.MistoRunaEmissiva:
                                    mats[0] = matCorVertice;
                                    for (int m = 1; m < slots; m++) mats[m] = matRuna;
                                    break;
                                default:
                                    for (int m = 0; m < slots; m++) mats[m] = matCorVertice;
                                    break;
                            }

                            desenho.sharedMaterials = mats;
                            desenho.shadowCastingMode = spec.Sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                            desenho.receiveShadows = spec.Material != TipoMaterialPrefab.SoLavaRio
                                                  && spec.Material != TipoMaterialPrefab.SoLavaCratera;
                        }
                        feitos++;
                    }
                    else
                    {
                        Debug.LogWarning($"{Marca} FBX ausente ({caminhoFbx}); salvando placeholder como prefab.");
                        Mesh malhaPh = SalvarMalhaAsset(
                            PastaModelosFbx + "/PH_" + spec.Nome + ".asset",
                            ConstruirMalhaPlaceholder(spec.Nome));
                        var visual = new GameObject("Visual");
                        visual.transform.SetParent(raiz.transform, false);
                        visual.AddComponent<MeshFilter>().sharedMesh = malhaPh;
                        var r = visual.AddComponent<MeshRenderer>();
                        r.sharedMaterial = matCorVertice;
                        r.shadowCastingMode = spec.Sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                        r.receiveShadows = true;
                        placeholders++;
                    }

                    AplicarColisorPrefab(raiz, spec.Colisor);
                    LimparFlagsStatic(raiz);

                    string destino = PastaPrefabs + "/" + spec.Nome + ".prefab";
                    PrefabUtility.SaveAsPrefabAsset(raiz, destino, out bool ok);
                    if (!ok) throw new InvalidOperationException($"{Marca} Falha ao salvar {destino}");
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

        private static void AplicarColisorPrefab(GameObject raiz, TipoColisorPrefab tipo)
        {
            switch (tipo)
            {
                case TipoColisorPrefab.MeshCratera:
                    // Único MeshCollider além do terreno (autorizado para a rampa e cone da Cratera).
                    MeshFilter filtroCratera = raiz.GetComponentInChildren<MeshFilter>(true);
                    if (filtroCratera != null && filtroCratera.sharedMesh != null)
                    {
                        var mc = filtroCratera.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = filtroCratera.sharedMesh;
                    }
                    break;

                case TipoColisorPrefab.CaixaAjustada:
                    Bounds b = LimitesLocais(raiz);
                    if (b.size.sqrMagnitude > 1e-4f)
                        AdicionarCaixaColisor(raiz, b.center, b.size * 0.80f);
                    break;

                case TipoColisorPrefab.CaixaValvula:
                    AdicionarCaixaColisor(raiz, new Vector3(0f, 0.64f, 0.05f), new Vector3(1.18f, 1.28f, 0.72f));
                    break;

                case TipoColisorPrefab.CaixaSaidaVapor:
                    AdicionarCaixaColisor(raiz, new Vector3(0f, 0.50f, 0f), new Vector3(0.68f, 1.00f, 0.72f));
                    break;

                case TipoColisorPrefab.CaixaSelo:
                    AdicionarCaixaColisor(raiz, new Vector3(0f, 0.68f, 0f), new Vector3(1.22f, 1.36f, 1.22f));
                    break;

                case TipoColisorPrefab.MolduraPortaSelos:
                    // Vão livre x in [-1.50, +1.50], y in [0, 3.20] 100% transitável!
                    AdicionarCaixaColisor(raiz, new Vector3(-2.02f, 1.75f, 0f), new Vector3(1.04f, 3.50f, 1.12f));
                    AdicionarCaixaColisor(raiz, new Vector3(2.02f, 1.75f, 0f), new Vector3(1.04f, 3.50f, 1.12f));
                    AdicionarCaixaColisor(raiz, new Vector3(0f, 3.85f, 0f), new Vector3(5.10f, 1.30f, 1.08f));
                    break;

                case TipoColisorPrefab.PonteBasalto:
                    // 3 rampas/pranchas acompanhando o arco da ponte (z = -3.0..+3.0, y topo 0.23..1.55 m)
                    // + 2 guarda-corpos baixos laterais para caminhar sobre a lava sem cair.
                    AdicionarCaixaColisorFilho(raiz, "Col_RampaSul",   new Vector3(0f, 0.74f, -1.92f), new Vector3(2.50f, 0.24f, 2.38f), new Vector3(-26f, 0f, 0f));
                    AdicionarCaixaColisorFilho(raiz, "Col_TopoArco",   new Vector3(0f, 1.44f,  0.00f), new Vector3(2.50f, 0.24f, 1.95f), Vector3.zero);
                    AdicionarCaixaColisorFilho(raiz, "Col_RampaNorte", new Vector3(0f, 0.74f,  1.92f), new Vector3(2.50f, 0.24f, 2.38f), new Vector3( 26f, 0f, 0f));
                    AdicionarCaixaColisorFilho(raiz, "Col_BordaEsq",   new Vector3(-1.32f, 1.35f, 0f), new Vector3(0.28f, 1.15f, 5.40f), Vector3.zero);
                    AdicionarCaixaColisorFilho(raiz, "Col_BordaDir",   new Vector3( 1.32f, 1.35f, 0f), new Vector3(0.28f, 1.15f, 5.40f), Vector3.zero);
                    break;
            }
        }

        private static void AdicionarCaixaColisor(GameObject obj, Vector3 centro, Vector3 tamanho)
        {
            var box = obj.AddComponent<BoxCollider>();
            box.center = centro;
            box.size = tamanho;
        }

        private static void AdicionarCaixaColisorFilho(GameObject pai, string nome, Vector3 pos, Vector3 tamanho, Vector3 rotEuler)
        {
            var filho = new GameObject(nome);
            filho.transform.SetParent(pai.transform, false);
            filho.transform.localPosition = pos;
            filho.transform.localRotation = Quaternion.Euler(rotEuler);
            var box = filho.AddComponent<BoxCollider>();
            box.size = tamanho;
        }

        /// <summary>
        /// Cria prefabs auxiliares low-poly salvos em disco (zero primitivas em runtime, zero transparência):
        /// nuvens opacas de vapor e fumaça, brasas vulcânicas, brilho dos colecionáveis e as 3 relíquias
        /// que acendem no topo dos selos da Savana, Caverna e Ilha Pirata.
        /// </summary>
        private static void CriarPrefabsAuxiliares(Material matCorVertice, Material matVapor, Material matFumaca,
            Material matBrilho, Material matRuna)
        {
            Mesh malhaNuvem = SalvarMalhaAsset(
                PastaModelosFbx + "/NuvemBaixaVulcao.asset",
                ConstruirMalhaIcosaedro("NuvemBaixaVulcao", 0.55f));

            SalvarPrefabDeMalha("NuvemVaporVulcao", malhaNuvem, matVapor, sombra: false, recebeSombra: false);
            SalvarPrefabDeMalha("NuvemFumacaVulcao", malhaNuvem, matFumaca, sombra: false, recebeSombra: false);

            Mesh malhaBrilho = SalvarMalhaAsset(
                PastaModelosFbx + "/BrilhoEsferaVulcao.asset",
                ConstruirMalhaOctaedro("BrilhoEsferaVulcao", 0.5f));
            SalvarPrefabDeMalha("BrilhoEsferaVulcao", malhaBrilho, matBrilho, sombra: false, recebeSombra: false);
            SalvarPrefabDeMalha("BrasaVulcao", malhaBrilho, matBrilho, sombra: false, recebeSombra: false);

            // Réplicas low-poly das 3 relíquias encaixadas nos Selos A, B e C (autossuficientes nesta cena).
            SalvarPrefabDeMalha("ArtefatoEncaixado_Savana",
                SalvarMalhaAsset(PastaModelosFbx + "/ArtefatoEncaixado_Savana.asset", ConstruirMalhaReliquiaSavana()),
                matRuna, sombra: false, recebeSombra: false);

            SalvarPrefabDeMalha("ArtefatoEncaixado_Caverna",
                SalvarMalhaAsset(PastaModelosFbx + "/ArtefatoEncaixado_Caverna.asset", ConstruirMalhaReliquiaCaverna()),
                matRuna, sombra: false, recebeSombra: false);

            SalvarPrefabDeMalha("ArtefatoEncaixado_Pirata",
                SalvarMalhaAsset(PastaModelosFbx + "/ArtefatoEncaixado_Pirata.asset", ConstruirMalhaReliquiaPirata()),
                matRuna, sombra: false, recebeSombra: false);

            SalvarPrefabDeMalha("AltarNucleoVulcao",
                SalvarMalhaAsset(PastaModelosFbx + "/AltarNucleoVulcao.asset", ConstruirMalhaAltarNucleo()),
                matCorVertice, sombra: true, recebeSombra: true);
        }

        private static void SalvarPrefabDeMalha(string nome, Mesh malha, Material mat, bool sombra, bool recebeSombra)
        {
            var raiz = new GameObject(nome);
            try
            {
                raiz.AddComponent<MeshFilter>().sharedMesh = malha;
                var r = raiz.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = recebeSombra;
                LimparFlagsStatic(raiz);
                PrefabUtility.SaveAsPrefabAsset(raiz, PastaPrefabs + "/" + nome + ".prefab");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        // ==================== 2. BiomaDefinicao ====================

        private static void CriarBiomaVulcao()
        {
            var bioma = AssetDatabase.LoadAssetAtPath<BiomaDefinicao>(CaminhoBioma);
            if (bioma == null)
            {
                bioma = ScriptableObject.CreateInstance<BiomaDefinicao>();
                AssetDatabase.CreateAsset(bioma, CaminhoBioma);
            }

            bioma.id = "vulcao";
            bioma.chaveNome = "bioma.vulcao";
            bioma.nivelMinimo = 18;
            bioma.preRequisitos = new[] { "roupa_termica" };
            bioma.nomeCena = "Ilha_Vulcao";
            bioma.raioPraia = GerarTerrenoVulcao.RaioPraiaMedio; // 36 m
            bioma.sobrescreverAmbiente = true;
            bioma.corNeblina = new Color(0.76f, 0.50f, 0.36f, 1f); // neblina quente cinza-alaranjada
            bioma.forcaAmbiente = 0.52f;
            bioma.calorBase = 2;
            bioma.recursos = new[] { "obsidiana", "titanio" };
            bioma.puzzles = new[] { "vulcao/valvulas", "vulcao/selos_antigos" };
            bioma.colecionaveis = new[]
            {
                "vulcao/pista_calor",
                "vulcao/pista_valvulas",
                "vulcao/pista_selos",
                "vulcao/artefato_obsidiana",
                "vulcao/pista_farol",
            };
            bioma.musica = "";

            EditorUtility.SetDirty(bioma);
        }

        // ==================== 3. Cena aditiva Ilha_Vulcao.unity ====================

        private static void MontarCenaAditiva(Material matTerreno, Material matBrilho)
        {
            Scene cena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Cena aditiva "muda" (GDD 0.2): sem câmera, luz, Volume, EventSystem nem RenderSettings próprios.
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.fog = false;

            Mesh malhaTerreno = AssetDatabase.LoadAssetAtPath<Mesh>(GerarTerrenoVulcao.CaminhoAssetMalha);
            matTerreno = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatTerreno);
            matBrilho = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatBrilho);

            var raizObj = new GameObject("Raiz IlhaVulcao");
            var raizIlha = raizObj.AddComponent<RaizIlha>();
            raizIlha.idBioma = "vulcao";
            raizIlha.filhosPorQuadro = 3;

            Transform raiz = raizObj.transform;

            // 12 lotes filhos (ativação progressiva sem travar no S24 FE).
            Transform loteTerreno = CriarLote(raiz, "Lote_01_Terreno_Calor_PontoEstresse");
            Transform loteCratera = CriarLote(raiz, "Lote_02_Cratera_Lava_Fumaca");
            Transform loteRiosLava = CriarLote(raiz, "Lote_03_RiosLava_CalorExtremo");
            Transform lotePontes = CriarLote(raiz, "Lote_04_PontesBasalto");
            Transform loteRochasNorte = CriarLote(raiz, "Lote_05_Rochas_Cratera_Camara");
            Transform loteRochasSul = CriarLote(raiz, "Lote_06_Rochas_Praia_Costao");
            Transform loteDecoracao = CriarLote(raiz, "Lote_07_Arbustos_Caveiras_Cinzas");
            Transform loteCanos = CriarLote(raiz, "Lote_08_TubulacoesVapor");
            Transform lotePuzzleValvulas = CriarLote(raiz, "Lote_09_Puzzle_Valvulas");
            Transform lotePuzzleSelos = CriarLote(raiz, "Lote_10_Puzzle_Selos_CamaraNucleo");
            Transform loteColecionaveis = CriarLote(raiz, "Lote_11_Colecionaveis_5");
            Transform loteRecursos = CriarLote(raiz, "Lote_12_Recursos_Obsidiana_Titanio");

            MontarTerrenoCalorEPontoEstresse(loteTerreno, malhaTerreno, matTerreno);
            MontarCrateraELavaEFumaca(loteCratera);
            MontarRiosDeLavaECalorExtremo(loteRiosLava);
            MontarPontesDeBasalto(lotePontes);
            MontarRochasVulcanicas(loteRochasNorte, loteRochasSul);
            MontarDecoracaoECinzas(loteDecoracao);
            MontarTubulacoesDecorativas(loteCanos);
            MontarPuzzleValvulas(lotePuzzleValvulas);
            MontarPuzzleSelosECamaraNucleo(lotePuzzleSelos, matBrilho);
            MontarColecionaveis(loteColecionaveis, matBrilho);
            MontarRecursos(loteRecursos);

            // Validação: 0 Static, exatamente 2 MeshColliders (Terreno_Vulcao + Cratera) e ≤ 60.000 triângulos.
            ValidarELimparCena(raizObj, out int triangulosTotais, out int meshCollidersTerreno, out int meshCollidersCratera);

            // Salva os lotes filhos desligados para o RaizIlha ligar em lotes sem engasgar (GDD 0.2).
            for (int i = 0; i < raiz.childCount; i++)
                raiz.GetChild(i).gameObject.SetActive(false);
            raizObj.SetActive(true);

            EditorSceneManager.SaveScene(cena, CaminhoCena);
            Debug.Log($"{Marca} Cena salva em {CaminhoCena}: {triangulosTotais} triângulos (limite {LimiteTriangulos}), " +
                      $"{raiz.childCount} lotes, {meshCollidersTerreno} MeshCollider de terreno + {meshCollidersCratera} da cratera, 0 Static.");
        }

        private static void MontarTerrenoCalorEPontoEstresse(Transform pai, Mesh malhaTerreno, Material matTerreno)
        {
            var terreno = new GameObject("Terreno_Vulcao");
            terreno.transform.SetParent(pai, false);
            terreno.AddComponent<MeshFilter>().sharedMesh = malhaTerreno;
            var renderer = terreno.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = matTerreno;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            terreno.AddComponent<MeshCollider>().sharedMesh = malhaTerreno;

            // ZonaCalor nível 2 cobrindo toda a ilha (calor forte; sede acelerada).
            CriarZonaCalor(pai, "ZonaCalor_IlhaVulcao_Nivel2",
                centro: new Vector3(0f, 12f, 4f), tamanho: new Vector3(88f, 36f, 92f),
                nivel: 2, esquentaAoMeioDia: false);

            // PontoEstresse no pior ponto: rio de lava + ponte + válvulas + cratera e fumaça todos à vista!
            var pontoEstresse = new GameObject("PontoEstresse");
            pontoEstresse.transform.SetParent(pai, false);
            float yEstresse = GerarTerrenoVulcao.Altura(0f, -15.5f);
            pontoEstresse.transform.localPosition = new Vector3(0f, yEstresse + 0.1f, -15.5f);
            pontoEstresse.transform.localRotation = Quaternion.identity;
        }

        private static void MontarCrateraELavaEFumaca(Transform pai)
        {
            // Cratera no centro-norte (0, 1.30, +17.5), rotY = 180° -> abertura/rampa virada para o Sul (-Z)!
            // Escala (0.54, 0.46, 0.54): base raio 19.7 m, altura ~15.4 m, rampa ~37.8° 100% caminhável!
            GameObject cratera = InstanciarPrefab(pai, "Cratera", "Cratera_Vulcao",
                new Vector3(GerarTerrenoVulcao.CentroCratera.x, GerarTerrenoVulcao.AlturaBaseCratera - 0.05f, GerarTerrenoVulcao.CentroCratera.y),
                new Vector3(0f, 180f, 0f), new Vector3(0.54f, 0.46f, 0.54f));

            // LavaCratera encaixada exatamente na posição local (0, 16.50, 0) da Cratera.
            InstanciarPrefab(cratera.transform, "LavaCratera", "LavaCratera",
                EncaixeLavaCratera, Vector3.zero, Vector3.one);

            // ZonaCalor nível 3 dentro e no topo da cratera (dano 2/s sem roupa térmica).
            CriarZonaCalor(pai, "ZonaCalor_Cratera_Nivel3",
                centro: new Vector3(0f, 10.5f, 17.5f), tamanho: new Vector3(24f, 14f, 24f),
                nivel: 3, esquentaAoMeioDia: false);

            // Barreira invisível suave no mirante superior para impedir o jogador de escorregar para dentro do poço de lava.
            var guardaCratera = new GameObject("Guarda_BordaCratera");
            guardaCratera.transform.SetParent(pai, false);
            guardaCratera.transform.localPosition = new Vector3(0f, 9.9f, 8.9f);
            var colGuarda = guardaCratera.AddComponent<BoxCollider>();
            colGuarda.size = new Vector3(5.6f, 1.2f, 0.6f);

            // Pluma de fumaça vulcânica leve (6 nuvens opacas low-poly animadas acima da cratera, visíveis acima da neblina!).
            CriarAnimadorNuvenzinhas(pai, "Fumaca_Cratera", "NuvemFumacaVulcao",
                new Vector3(0f, 10.2f, 17.5f), quantidade: 6, alturaSubida: 18.5f,
                velocidadeCiclo: 0.09f, raioDeriva: 4.8f, escalaMin: 2.2f, escalaMax: 6.4f,
                velocidadeGiro: 14f, fase: 0.0f);
        }

        private static void MontarRiosDeLavaECalorExtremo(Transform pai)
        {
            // 5 segmentos de rios de lava (RioLava_A e RioLava_B com shader Jogo/Lava) alinhados aos canais do terreno.
            (string modelo, Vector2 pos, float giroY, Vector3 escala, Vector3 tamCalor)[] rios =
            {
                // 1. Rio principal centro-sul (passa perpendicular sob a PonteBasalto_1 em (0, -10.0)!)
                ("RioLava_A", new Vector2(-0.5f, -10.0f), 123f, new Vector3(1.12f, 1.0f, 1.12f), new Vector3( 6.8f, 4.5f, 13.5f)),
                // 2. Continuação sudeste descendo até perto da praia
                ("RioLava_A", new Vector2( 7.5f, -16.8f), 151f, new Vector3(0.96f, 1.0f, 0.92f), new Vector3( 6.4f, 4.5f, 11.0f)),
                // 3. Nascente noroeste saindo do flanco da cratera até o rio principal
                ("RioLava_A", new Vector2(-7.0f,  -3.2f), 146f, new Vector3(0.96f, 1.0f, 0.90f), new Vector3( 6.2f, 4.5f, 10.5f)),
                // 4. Rio leste (passa perpendicular sob a PonteBasalto_2 em (13.6, -7.5)!)
                ("RioLava_A", new Vector2(13.2f,  -6.5f), 174f, new Vector3(1.02f, 1.0f, 1.28f), new Vector3( 6.6f, 4.5f, 15.5f)),
                // 5. Braço oeste na encosta oeste do vulcão
                ("RioLava_B", new Vector2(-18.4f,  1.0f), 198f, new Vector3(0.95f, 1.0f, 1.12f), new Vector3( 7.5f, 4.5f, 14.5f)),
            };

            for (int i = 0; i < rios.Length; i++)
            {
                var r = rios[i];
                float y = GerarTerrenoVulcao.Altura(r.pos.x, r.pos.y) + 0.08f;
                GameObject rio = InstanciarPrefab(pai, r.modelo, $"RioLava_{i + 1}",
                    new Vector3(r.pos.x, y, r.pos.y), new Vector3(0f, r.giroY, 0f), r.escala);

                // ZonaCalor nível 3 acompanhando cada rio de lava (dano 2/s sem roupa térmica).
                var zona = CriarZonaCalor(rio.transform, $"ZonaCalor_Lava_{i + 1}",
                    centro: new Vector3(0f, 1.8f, 0f), tamanho: r.tamCalor,
                    nivel: 3, esquentaAoMeioDia: false);
                zona.transform.localRotation = Quaternion.identity;
            }
        }

        private static void MontarPontesDeBasalto(Transform pai)
        {
            // Ponte 1: cruza perpendicularmente o Rio Principal ligando a praia sul / PontoEstresse à rampa da Cratera.
            float yPonte1 = GerarTerrenoVulcao.Altura(0.0f, -10.0f) + 0.14f;
            InstanciarPrefab(pai, "PonteBasalto", "PonteBasalto_1_Cratera",
                new Vector3(0.0f, yPonte1, -10.0f), new Vector3(0f, 33f, 0f), new Vector3(1.12f, 1.0f, 1.18f));

            // Ponte 2: cruza perpendicularmente o Rio Leste na rota das válvulas até a rampa da Praça dos Selos.
            float yPonte2 = GerarTerrenoVulcao.Altura(13.6f, -7.5f) + 0.22f;
            InstanciarPrefab(pai, "PonteBasalto", "PonteBasalto_2_Selos",
                new Vector3(13.6f, yPonte2, -7.5f), new Vector3(0f, 84f, 0f), new Vector3(1.10f, 1.0f, 1.22f));
        }

        private static void MontarRochasVulcanicas(Transform paiNorte, Transform paiSul)
        {
            float yPraca = GerarTerrenoVulcao.AlturaPracaSelos;

            // Rochas ao redor da Câmara do Núcleo (fechando laterais e fundo atrás da PortaSelos) + encosta da Cratera.
            (string modelo, Vector3 pos, float giro, float escala, bool absoluto)[] rochasNorte =
            {
                // Paredes da Câmara do Núcleo atrás da PortaSelos (24.5, yPraca, 9.2)
                ("RochaVulcanica_B", new Vector3(20.6f, yPraca - 0.15f, 10.6f),  15f, 1.45f, true),
                ("RochaVulcanica_B", new Vector3(20.4f, yPraca - 0.15f, 14.2f),  78f, 1.48f, true),
                ("RochaVulcanica_B", new Vector3(28.4f, yPraca - 0.15f, 10.6f), -18f, 1.45f, true),
                ("RochaVulcanica_B", new Vector3(28.6f, yPraca - 0.15f, 14.2f), -82f, 1.48f, true),
                ("RochaVulcanica_B", new Vector3(22.4f, yPraca - 0.15f, 16.4f), 165f, 1.50f, true),
                ("RochaVulcanica_B", new Vector3(26.6f, yPraca - 0.15f, 16.4f), 195f, 1.50f, true),
                ("RochaVulcanica_A", new Vector3(24.5f, yPraca - 0.10f, 16.8f), 180f, 1.55f, true),

                // Estreitamento natural na entrada da Praça dos Selos (emoldura a SaidaVapor_3 em (23.0, +0.8)!)
                ("RochaVulcanica_B", new Vector3(18.6f, yPraca - 0.25f,  2.0f),  40f, 1.25f, true),
                ("RochaVulcanica_A", new Vector3(27.8f, yPraca - 0.25f,  1.2f), -55f, 1.32f, true),

                // Flancos da base da Cratera (quebram a transição do cone com o terreno)
                ("RochaVulcanica_A", new Vector3(-16.5f, 0f, 17.0f),  65f, 1.45f, false),
                ("RochaVulcanica_B", new Vector3(-18.5f, 0f, 27.5f), 125f, 1.55f, false),
                ("RochaVulcanica_A", new Vector3( -7.5f, 0f, 36.2f), 170f, 1.60f, false),
                ("RochaVulcanica_B", new Vector3(  8.5f, 0f, 35.8f), 205f, 1.55f, false),
                ("RochaVulcanica_A", new Vector3( 19.0f, 0f, 26.5f), 245f, 1.50f, false),
            };

            for (int i = 0; i < rochasNorte.Length; i++)
            {
                var r = rochasNorte[i];
                float y = r.absoluto ? r.pos.y : GerarTerrenoVulcao.Altura(r.pos.x, r.pos.z) - 0.20f;
                InstanciarPrefab(paiNorte, r.modelo, $"RochaNorte_{i + 1:00}",
                    new Vector3(r.pos.x, y, r.pos.z), new Vector3(0f, r.giro, 0f), r.escala);
            }

            // Rochas costeiras, corredor da SaidaVapor_1 e afloramentos no vale sul/oeste
            // (deixando a vista (4, 3.2, -6) -> (0, 2, 4) do FotografoIlha 100% desobstruída!).
            (string modelo, Vector2 pos, float giro, float escala)[] rochasSul =
            {
                // Emolduram a passagem do Trecho 1 (SaidaVapor_1 em (+6.5, -13.0))
                ("RochaVulcanica_B", new Vector2( 4.2f, -11.4f),  24f, 1.05f),
                ("RochaVulcanica_A", new Vector2( 9.6f, -15.2f), -42f, 1.15f),

                // Margens oeste da praia e promontório oeste
                ("RochaVulcanica_A", new Vector2(-14.5f, -14.8f),  32f, 1.35f),
                ("RochaVulcanica_B", new Vector2(-22.5f,  -8.5f),  88f, 1.48f),
                ("RochaVulcanica_C", new Vector2(-26.0f,   2.5f), 115f, 1.30f),
                ("RochaVulcanica_A", new Vector2(-17.2f, -22.4f),  18f, 1.25f),
                ("RochaVulcanica_C", new Vector2( -8.8f, -25.2f), -25f, 1.15f),

                // Praia sul-leste e costão sob a Praça dos Selos
                ("RochaVulcanica_C", new Vector2(  6.4f, -26.5f),  48f, 1.12f),
                ("RochaVulcanica_A", new Vector2( 16.5f, -20.5f), -65f, 1.38f),
                ("RochaVulcanica_B", new Vector2( 23.8f, -12.8f), -85f, 1.45f),
                ("RochaVulcanica_C", new Vector2( 28.5f,  -4.2f), -110f, 1.32f),

                // Afloramentos baixos perto do rio de lava principal
                ("RochaVulcanica_C", new Vector2( -9.4f,  -6.0f),  72f, 1.05f),
                ("RochaVulcanica_C", new Vector2(  6.2f,  -2.2f), 195f, 0.96f),
            };

            for (int i = 0; i < rochasSul.Length; i++)
            {
                var r = rochasSul[i];
                ColocarNoChao(paiSul, r.modelo, $"RochaSul_{i + 1:00}", r.pos, r.giro, r.escala, afundar: 0.18f);
            }
        }

        private static void MontarDecoracaoECinzas(Transform pai)
        {
            // 11 Arbustos queimados na praia escura, encostas de cinza e bordas das trilhas.
            (Vector2 pos, float giro, float escala)[] arbustos =
            {
                (new Vector2( -5.8f, -20.2f),  18f, 1.05f),
                (new Vector2( -1.6f, -24.0f), 125f, 0.95f),
                (new Vector2(  4.8f, -21.8f), 210f, 1.10f),
                (new Vector2(-12.2f, -18.5f),  68f, 1.00f),
                (new Vector2(-17.8f, -11.4f), 160f, 1.15f),
                (new Vector2(-14.6f,  -1.8f), 290f, 0.92f),
                (new Vector2( 11.4f, -18.6f),  40f, 1.05f),
                (new Vector2( 18.8f, -10.6f), 145f, 0.96f),
                (new Vector2( 24.5f,  -1.6f), 255f, 1.02f),
                (new Vector2( 19.6f,   7.4f),  82f, 0.90f),
                (new Vector2( -4.2f, -14.2f), 315f, 0.88f),
            };
            for (int i = 0; i < arbustos.Length; i++)
                ColocarNoChao(pai, "ArbustoQueimado", $"ArbustoQueimado_{i + 1:00}", arbustos[i].pos, arbustos[i].giro, arbustos[i].escala, afundar: 0.04f);

            // 6 Caveiras animais branqueadas pelo calor vulcânico (storytelling de perigo extremo!).
            (Vector2 pos, float giro, float escala)[] caveiras =
            {
                (new Vector2( -3.2f, -18.4f),  35f, 1.35f),
                (new Vector2(  3.8f, -19.0f), 160f, 1.30f),
                (new Vector2(-11.4f,  -9.6f),  78f, 1.40f),
                (new Vector2( 10.6f, -11.2f), 215f, 1.35f),
                (new Vector2( 20.8f,   3.6f), 185f, 1.25f),
                (new Vector2( -1.8f,  -4.4f),  12f, 1.35f),
            };
            for (int i = 0; i < caveiras.Length; i++)
                ColocarNoChao(pai, "CaveiraAnimal", $"CaveiraAnimal_{i + 1:00}", caveiras[i].pos, caveiras[i].giro, caveiras[i].escala, afundar: 0.02f);

            // 3 pequenos grupos de brasas/cinzas leves flutuando sobre os rios de lava (zero transparência!).
            CriarAnimadorNuvenzinhas(pai, "Brasas_RioPrincipal", "BrasaVulcao",
                new Vector3(-0.5f, GerarTerrenoVulcao.Altura(-0.5f, -9.8f) + 0.35f, -9.8f),
                quantidade: 5, alturaSubida: 3.6f, velocidadeCiclo: 0.24f, raioDeriva: 2.2f,
                escalaMin: 0.04f, escalaMax: 0.14f, velocidadeGiro: 55f, fase: 0.1f);

            CriarAnimadorNuvenzinhas(pai, "Brasas_RioLeste", "BrasaVulcao",
                new Vector3(13.6f, GerarTerrenoVulcao.Altura(13.6f, -6.5f) + 0.35f, -6.5f),
                quantidade: 4, alturaSubida: 3.4f, velocidadeCiclo: 0.22f, raioDeriva: 1.8f,
                escalaMin: 0.04f, escalaMax: 0.13f, velocidadeGiro: 48f, fase: 0.45f);

            CriarAnimadorNuvenzinhas(pai, "Brasas_Cratera", "BrasaVulcao",
                new Vector3(0.0f, 9.4f, 14.5f),
                quantidade: 5, alturaSubida: 5.5f, velocidadeCiclo: 0.20f, raioDeriva: 3.4f,
                escalaMin: 0.06f, escalaMax: 0.18f, velocidadeGiro: 42f, fase: 0.72f);
        }

        private static void MontarTubulacoesDecorativas(Transform pai)
        {
            // Canos industriais enferrujados ligando visualmente cada Válvula à sua Saída de Vapor (leitura sem tutorial!).
            // Linha 1: Valvula_1 (+2.8, -16.2) -> SaidaVapor_1 (+6.5, -13.0)
            ColocarNoChao(pai, "CanoVapor_Reto",  "Cano_L1_1", new Vector2(4.2f, -15.0f), giroY: -40f, escala: 1.0f, afundar: 0.04f);
            ColocarNoChao(pai, "CanoVapor_Reto",  "Cano_L1_2", new Vector2(5.6f, -13.8f), giroY: -40f, escala: 1.0f, afundar: 0.04f);

            // Linha 2: Valvula_2 (+8.6, -8.8) -> SaidaVapor_2 (+11.0, -7.8)
            ColocarNoChao(pai, "CanoVapor_Reto",  "Cano_L2_1", new Vector2(9.8f,  -8.3f), giroY: -22f, escala: 1.0f, afundar: 0.04f);
            ColocarNoChao(pai, "CanoVapor_Curva", "Cano_L2_C", new Vector2(7.6f,  -8.2f), giroY:  90f, escala: 1.0f, afundar: 0.04f);

            // Linha 3: Valvula_3 (+19.8, -2.6) -> SaidaVapor_3 (+22.8, +0.6)
            ColocarNoChao(pai, "CanoVapor_Reto",  "Cano_L3_1", new Vector2(20.9f, -1.4f), giroY: -48f, escala: 1.0f, afundar: 0.04f);
            ColocarNoChao(pai, "CanoVapor_Reto",  "Cano_L3_2", new Vector2(22.1f, -0.2f), giroY: -48f, escala: 1.0f, afundar: 0.04f);
        }

        // ---------- Puzzle 1: "As válvulas" (3 GatilhoValvulaVapor -> desligam 3 ZonaCalor + vapor + bloqueios; Todas) ----------

        private static void MontarPuzzleValvulas(Transform pai)
        {
            var setor = new GameObject("Puzzle_Valvulas");
            setor.transform.SetParent(pai, false);

            (string nome, string idGatilho, Vector2 posValvula, float giroValvula, Vector2 posSaida, float giroSaida,
             Vector3 tamZonaCalor, Vector3 tamBloqueio, float giroBloqueio)[] specs =
            {
                // Válvula 1: libera o corredor leste vindo da praia sul
                ("Valvula_1_Praia", "vulcao/valvulas/valvula_1",
                    new Vector2( 2.8f, -16.2f), 165f,
                    new Vector2( 6.5f, -13.0f), 140f,
                    new Vector3(5.2f, 4.4f, 4.8f), new Vector3(4.2f, 3.0f, 1.4f), -35f),

                // Válvula 2: libera a entrada da PonteBasalto_2 sobre o Rio de Lava Leste
                ("Valvula_2_Ponte", "vulcao/valvulas/valvula_2",
                    new Vector2( 8.6f,  -8.8f), 205f,
                    new Vector2(11.0f,  -7.8f),  84f,
                    new Vector3(4.6f, 4.4f, 4.8f), new Vector3(3.4f, 3.0f, 1.4f),  84f),

                // Válvula 3: libera a entrada da Praça dos Selos diante da PortaSelos
                ("Valvula_3_Selos", "vulcao/valvulas/valvula_3",
                    new Vector2(19.8f,  -2.6f), 155f,
                    new Vector2(22.8f,   0.8f), 180f,
                    new Vector3(5.6f, 4.4f, 4.6f), new Vector3(5.8f, 3.2f, 1.5f),   0f),
            };

            var gatilhos = new GatilhoValvulaVapor[specs.Length];

            for (int i = 0; i < specs.Length; i++)
            {
                var s = specs[i];

                // 1. Corpo da válvula + roda Valvula_Rosca no encaixe exato (0, 0.86, 0.22)
                GameObject valvulaObj = ColocarNoChao(setor.transform, "Valvula", s.nome,
                    s.posValvula, s.giroValvula, escala: 1.08f, afundar: 0.04f);

                GameObject roscaObj = InstanciarPrefab(valvulaObj.transform, "Valvula_Rosca", "Valvula_Rosca",
                    EncaixeValvulaRosca, Vector3.zero, Vector3.one);

                // 2. Saída de vapor + jato animado low-poly + ZonaCalor nível 3 + bloqueio do jato
                GameObject saidaObj = ColocarNoChao(setor.transform, "SaidaVapor", $"SaidaVapor_{i + 1}",
                    s.posSaida, s.giroSaida, escala: 1.10f, afundar: 0.04f);

                GameObject jatoVisual = CriarAnimadorNuvenzinhas(
                    saidaObj.transform, $"VaporAnimado_{i + 1}", "NuvemVaporVulcao",
                    PontoSaidaVapor, quantidade: 4, alturaSubida: 3.1f,
                    velocidadeCiclo: 0.62f, raioDeriva: 0.42f, escalaMin: 0.26f, escalaMax: 1.18f,
                    velocidadeGiro: 46f, fase: i * 0.31f);

                ZonaCalor zonaVapor = CriarZonaCalor(saidaObj.transform, $"ZonaCalor_Vapor_{i + 1}",
                    centro: new Vector3(0f, 1.8f, 0f), tamanho: s.tamZonaCalor,
                    nivel: 3, esquentaAoMeioDia: false);

                // Barreira invisível do jato de vapor sob pressão (desligada assim que a válvula fecha!).
                var bloqueioObj = new GameObject($"Bloqueio_Vapor_{i + 1}");
                bloqueioObj.transform.SetParent(setor.transform, false);
                float ySaida = GerarTerrenoVulcao.Altura(s.posSaida.x, s.posSaida.y);
                bloqueioObj.transform.localPosition = new Vector3(s.posSaida.x, ySaida + 1.5f, s.posSaida.y);
                bloqueioObj.transform.localRotation = Quaternion.Euler(0f, s.giroBloqueio, 0f);
                var colBloqueio = bloqueioObj.AddComponent<BoxCollider>();
                colBloqueio.size = s.tamBloqueio;

                var gatilho = valvulaObj.AddComponent<GatilhoValvulaVapor>();
                var soValv = new SerializedObject(gatilho);
                soValv.FindProperty("id").stringValue = s.idGatilho;
                soValv.FindProperty("valorInicial").intValue = 0;
                soValv.FindProperty("rodaRosca").objectReferenceValue = roscaObj.transform;
                soValv.FindProperty("zonaCalorVapor").objectReferenceValue = zonaVapor;
                soValv.FindProperty("visualVapor").objectReferenceValue = jatoVisual;
                soValv.FindProperty("colisorBloqueioVapor").objectReferenceValue = colBloqueio;
                soValv.FindProperty("anguloFechamentoZ").floatValue = 540f;
                soValv.FindProperty("recuoFechamentoZ").floatValue = -0.05f;
                soValv.FindProperty("duracaoGiro").floatValue = 0.65f;
                soValv.FindProperty("chaveAvisoFechada").stringValue = "vulcao.valvula_fechada";
                soValv.ApplyModifiedPropertiesWithoutUndo();

                // Remove do cone de mira depois de fechada, facilitando a navegação no celular.
                valvulaObj.AddComponent<DesativarInteracaoAoPreencher>();
                gatilhos[i] = gatilho;
            }

            // Recompensas do puzzle "As válvulas": aviso + 150 XP.
            var recAviso = setor.AddComponent<RecompensaAvisoVulcao>();
            ConfigurarAviso(recAviso, "vulcao.valvulas_fechadas");

            var recXP = setor.AddComponent<RecompensaDarXP>();
            ConfigurarDarXP(recXP, 150, FontesXP.Puzzle);

            var controlador = setor.AddComponent<ControladorPuzzle>();
            ConfigurarControlador(
                controlador,
                "vulcao/valvulas",
                "vulcao",
                TipoCondicaoPuzzle.Todas,
                new (Gatilho, int)[]
                {
                    (gatilhos[0], 1),
                    (gatilhos[1], 1),
                    (gatilhos[2], 1),
                },
                new RecompensaPuzzle[] { recAviso, recXP },
                reiniciarAoErrar: false);
        }

        // ---------- Puzzle 2: "Os selos antigos" (3 artefatos das ilhas anteriores -> abre PortaSelos -> Núcleo do Farol) ----------

        private static void MontarPuzzleSelosECamaraNucleo(Transform pai, Material matBrilho)
        {
            var setor = new GameObject("Puzzle_SelosAntigos");
            setor.transform.SetParent(pai, false);

            float yPraca = GerarTerrenoVulcao.AlturaPracaSelos - 0.02f;

            // 1. Os 3 Selos Antigos na Praça dos Selos (frente voltada para quem chega do Sul, rotY = 180°).
            //    IDs conferidos nos montadores das 3 ilhas anteriores:
            //    - Savana: colecionáveis "savana/artefato_estatua" e "savana/artefato_pingente" (fallback item "pedra_sol")
            //    - Caverna: colecionável "caverna/artefato_cristal"
            //    - Pirata: colecionável "pirata/artefato_ancora" ou item "ouro" do Cofre do Capitão
            GatilhoSeloAntigo seloSavana = CriarSeloAntigo(
                setor.transform, "Selo_A_Savana", "Selo_A", "vulcao/selos/savana",
                new Vector3(21.4f, yPraca, 5.4f), giroY: 162f,
                idIlhaOrigem: "savana",
                idsColecionaveis: new[] { "savana/artefato_estatua", "savana/artefato_pingente" },
                idsItens: new[] { "pedra_sol" },
                prefabReliquia: "ArtefatoEncaixado_Savana",
                chaveRotulo: "vulcao.ativar_selo_savana",
                chaveFalta: "vulcao.selo_falta_savana");

            GatilhoSeloAntigo seloCaverna = CriarSeloAntigo(
                setor.transform, "Selo_B_Caverna", "Selo_B", "vulcao/selos/caverna",
                new Vector3(24.5f, yPraca, 4.5f), giroY: 180f,
                idIlhaOrigem: "caverna",
                idsColecionaveis: new[] { "caverna/artefato_cristal" },
                idsItens: Array.Empty<string>(),
                prefabReliquia: "ArtefatoEncaixado_Caverna",
                chaveRotulo: "vulcao.ativar_selo_caverna",
                chaveFalta: "vulcao.selo_falta_caverna");

            GatilhoSeloAntigo seloPirata = CriarSeloAntigo(
                setor.transform, "Selo_C_Pirata", "Selo_C", "vulcao/selos/pirata",
                new Vector3(27.6f, yPraca, 5.4f), giroY: 198f,
                idIlhaOrigem: "pirata",
                idsColecionaveis: new[] { "pirata/artefato_ancora" },
                idsItens: new[] { "ouro" },
                prefabReliquia: "ArtefatoEncaixado_Pirata",
                chaveRotulo: "vulcao.ativar_selo_pirata",
                chaveFalta: "vulcao.selo_falta_pirata");

            // 2. PortaSelos_Moldura + FolhaEsq (-1.50, 0, 0) + FolhaDir (+1.50, 0, 0)
            //    rotY = 180°: face frontal (+Z local) olha para a praça (-Z mundo); folhas giram +95° / -95° para dentro (+Z mundo)!
            GameObject moldura = InstanciarPrefab(setor.transform, "PortaSelos_Moldura", "PortaSelos_Moldura",
                new Vector3(24.5f, yPraca, 9.2f), new Vector3(0f, 180f, 0f), Vector3.one);

            GameObject folhaEsq = InstanciarPrefab(moldura.transform, "PortaSelos_FolhaEsq", "PortaSelos_FolhaEsq",
                EncaixePortaFolhaEsq, Vector3.zero, Vector3.one);

            GameObject folhaDir = InstanciarPrefab(moldura.transform, "PortaSelos_FolhaDir", "PortaSelos_FolhaDir",
                EncaixePortaFolhaDir, Vector3.zero, Vector3.one);

            // Colisor único bloqueando o vão da PortaSelos até o puzzle abrir as duas folhas.
            var bloqueioPorta = new GameObject("Bloqueio_PortaSelos");
            bloqueioPorta.transform.SetParent(moldura.transform, false);
            var colPorta = bloqueioPorta.AddComponent<BoxCollider>();
            colPorta.center = new Vector3(0f, 1.60f, 0f);
            colPorta.size = new Vector3(3.04f, 3.24f, 0.56f);

            // Paredes invisíveis de reforço fechando a Câmara do Núcleo (garante acesso SOMENTE pela PortaSelos).
            var limitesCamara = new GameObject("Limites_CamaraNucleo");
            limitesCamara.transform.SetParent(setor.transform, false);
            AdicionarCaixaColisorFilho(limitesCamara, "Parede_Oeste", new Vector3(20.6f, yPraca + 2.4f, 12.8f), new Vector3(1.2f, 4.8f, 7.6f), Vector3.zero);
            AdicionarCaixaColisorFilho(limitesCamara, "Parede_Leste", new Vector3(28.4f, yPraca + 2.4f, 12.8f), new Vector3(1.2f, 4.8f, 7.6f), Vector3.zero);
            AdicionarCaixaColisorFilho(limitesCamara, "Parede_Fundo", new Vector3(24.5f, yPraca + 2.4f, 16.2f), new Vector3(8.6f, 4.8f, 1.2f), Vector3.zero);
            AdicionarCaixaColisorFilho(limitesCamara, "Teto_Camara",  new Vector3(24.5f, yPraca + 4.9f, 12.8f), new Vector3(8.6f, 0.6f, 7.6f), Vector3.zero);

            // 3. Câmara do Núcleo do Farol: altar + NucleoFarol giratório com ColetavelNucleoFarol.
            GameObject altar = InstanciarPrefab(setor.transform, "AltarNucleoVulcao", "Altar_NucleoFarol",
                new Vector3(24.5f, yPraca, 13.0f), Vector3.zero, Vector3.one);
            AdicionarCaixaColisor(altar, new Vector3(0f, 0.45f, 0f), new Vector3(1.30f, 0.90f, 1.30f));

            var nucleoRaiz = new GameObject("NucleoFarol_Recompensa");
            nucleoRaiz.transform.SetParent(altar.transform, false);
            nucleoRaiz.transform.localPosition = new Vector3(0f, 1.05f, 0f);

            GameObject visualNucleo = InstanciarPrefab(nucleoRaiz.transform, "NucleoFarol", "Visual",
                Vector3.zero, Vector3.zero, Vector3.one * 1.35f);

            GameObject brilhoNucleo = InstanciarBrilho(nucleoRaiz.transform, "BrilhoNucleo",
                new Vector3(0f, 0.38f, 0f), 0.36f, matBrilho);
            brilhoNucleo.SetActive(false);

            var compNucleo = nucleoRaiz.AddComponent<ColetavelNucleoFarol>();
            var soNucleo = new SerializedObject(compNucleo);
            soNucleo.FindProperty("idIlha").stringValue = "vulcao";
            soNucleo.FindProperty("idColeta").stringValue = "vulcao/nucleo_farol";
            soNucleo.FindProperty("idItemNucleo").stringValue = "nucleo_farol";
            soNucleo.FindProperty("idReceitaFarol").stringValue = "farol";
            soNucleo.FindProperty("xpAoColetar").intValue = 150;
            soNucleo.FindProperty("visualGiratorio").objectReferenceValue = visualNucleo.transform;
            soNucleo.ApplyModifiedPropertiesWithoutUndo();

            // 4. Recompensas do puzzle "Os selos antigos":
            //    - Abre FolhaEsq (+95°) e desliga o bloqueio da porta;
            //    - Abre FolhaDir (-95°);
            //    - Acende o brilho do Núcleo do Farol na câmara;
            //    - Aviso temático + 200 XP (FontesXP.Puzzle).
            var recFolhaEsq = folhaEsq.AddComponent<RecompensaAbrirPorta>();
            ConfigurarAbrirPorta(recFolhaEsq, folhaEsq.transform,
                deslocamento: Vector3.zero, rotacaoExtra: new Vector3(0f, 95f, 0f),
                duracao: 1.35f, colisorBloqueio: colPorta);

            var recFolhaDir = folhaDir.AddComponent<RecompensaAbrirPorta>();
            ConfigurarAbrirPorta(recFolhaDir, folhaDir.transform,
                deslocamento: Vector3.zero, rotacaoExtra: new Vector3(0f, -95f, 0f),
                duracao: 1.35f, colisorBloqueio: null);

            var recBrilho = setor.AddComponent<RecompensaAtivarObjeto>();
            ConfigurarAtivarObjetos(recBrilho, new[] { brilhoNucleo }, estadoAtivo: true);

            var recAviso = setor.AddComponent<RecompensaAvisoVulcao>();
            ConfigurarAviso(recAviso, "vulcao.porta_selos_aberta");

            var recXP = setor.AddComponent<RecompensaDarXP>();
            ConfigurarDarXP(recXP, 200, FontesXP.Puzzle);

            var controlador = setor.AddComponent<ControladorPuzzle>();
            ConfigurarControlador(
                controlador,
                "vulcao/selos_antigos",
                "vulcao",
                TipoCondicaoPuzzle.Todas,
                new (Gatilho, int)[]
                {
                    (seloSavana, 1),
                    (seloCaverna, 1),
                    (seloPirata, 1),
                },
                new RecompensaPuzzle[] { recFolhaEsq, recFolhaDir, recBrilho, recAviso, recXP },
                reiniciarAoErrar: false);
        }

        private static GatilhoSeloAntigo CriarSeloAntigo(Transform pai, string nomeObjeto, string prefabSelo,
            string idGatilho, Vector3 pos, float giroY, string idIlhaOrigem, string[] idsColecionaveis,
            string[] idsItens, string prefabReliquia, string chaveRotulo, string chaveFalta)
        {
            GameObject seloObj = InstanciarPrefab(pai, prefabSelo, nomeObjeto, pos, new Vector3(0f, giroY, 0f), Vector3.one);

            GameObject visualReliquia = InstanciarPrefab(seloObj.transform, prefabReliquia, "ReliquiaEncaixada",
                EncaixeSeloArtefato, Vector3.zero, Vector3.one);
            visualReliquia.SetActive(false);

            var gatilho = seloObj.AddComponent<GatilhoSeloAntigo>();
            var so = new SerializedObject(gatilho);
            so.FindProperty("id").stringValue = idGatilho;
            so.FindProperty("valorInicial").intValue = 0;
            so.FindProperty("idIlhaOrigem").stringValue = idIlhaOrigem;
            PreencherArrayString(so.FindProperty("idsColecionaveisAceitos"), idsColecionaveis);
            PreencherArrayString(so.FindProperty("idsItensAceitos"), idsItens);
            so.FindProperty("visualArtefatoEncaixado").objectReferenceValue = visualReliquia;
            so.FindProperty("chaveRotulo").stringValue = chaveRotulo;
            so.FindProperty("chaveAvisoFalta").stringValue = chaveFalta;
            so.FindProperty("chaveAvisoAtivado").stringValue = "vulcao.selo_ativado";
            so.ApplyModifiedPropertiesWithoutUndo();

            seloObj.AddComponent<DesativarInteracaoAoPreencher>();
            return gatilho;
        }

        // ---------- 5 Colecionáveis da Ilha Vulcão (4 pistas + 1 artefato; IDs iguais a BiomaDefinicao.colecionaveis) ----------

        private static void MontarColecionaveis(Transform pai, Material matBrilho)
        {
            (string nome, string id, TipoColecionavel tipo, string prefab, Vector3 pos, float escala, bool relativoChao)[] lista =
            {
                // 1. Pista do calor extremo na praia sul de chegada
                ("Colecionavel_PistaCalor", "vulcao/pista_calor", TipoColecionavel.Pista, "CaveiraAnimal",
                    new Vector3(-4.5f, 0.10f, -21.5f), 1.25f, true),

                // 2. Pista das válvulas perto da Válvula 1
                ("Colecionavel_PistaValvulas", "vulcao/pista_valvulas", TipoColecionavel.Pista, "Valvula_Rosca",
                    new Vector3(1.2f, 0.24f, -15.4f), 0.90f, true),

                // 3. Pista dos selos na entrada da Praça dos Selos
                ("Colecionavel_PistaSelos", "vulcao/pista_selos", TipoColecionavel.Pista, "ArtefatoEncaixado_Savana",
                    new Vector3(20.6f, GerarTerrenoVulcao.AlturaPracaSelos + 0.14f, 3.0f), 0.90f, false),

                // 4. Artefato da cratera (no topo da rampa do vulcão, com vista para a LavaCratera!)
                ("Colecionavel_ArtefatoObsidiana", "vulcao/artefato_obsidiana", TipoColecionavel.Artefato, "Obsidiana_A",
                    new Vector3(0.0f, 9.75f, 7.25f), 0.62f, false),

                // 5. Pista do Farol de Resgate no promontório oeste atrás do rio de lava
                ("Colecionavel_PistaFarol", "vulcao/pista_farol", TipoColecionavel.Pista, "MinerioTitanio",
                    new Vector3(-14.2f, 0.10f, -8.8f), 0.68f, true),
            };

            for (int i = 0; i < lista.Length; i++)
            {
                var c = lista[i];
                var obj = new GameObject(c.nome);
                obj.transform.SetParent(pai, false);
                float y = c.relativoChao ? GerarTerrenoVulcao.Altura(c.pos.x, c.pos.z) + c.pos.y : c.pos.y;
                obj.transform.localPosition = new Vector3(c.pos.x, y, c.pos.z);

                var colisor = obj.AddComponent<SphereCollider>();
                colisor.isTrigger = true;
                colisor.center = new Vector3(0f, 0.38f, 0f);
                colisor.radius = 1.20f;

                GameObject visual = InstanciarPrefab(obj.transform, c.prefab, "Visual",
                    new Vector3(0f, 0.08f, 0f), new Vector3(0f, i * 68f, 0f), Vector3.one * c.escala);
                foreach (Collider colFilho in visual.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(colFilho);

                GameObject brilho = InstanciarBrilho(obj.transform, "Brilho", new Vector3(0f, 0.52f, 0f), 0.26f, matBrilho);
                var comp = obj.AddComponent<Colecionavel>();
                ConfigurarColecionavel(comp, c.id, "vulcao", c.tipo, "colecionavel." + c.id,
                    idItemOuReceita: "", quantidade: 1, xp: 30, distanciaBrilho: 6.5f,
                    rendererBrilho: brilho.GetComponent<Renderer>(), coletarPorProximidade: true);
            }
        }

        // ---------- Recursos coletáveis: 7 Obsidiana + 7 Titânio (receita_farol pede 4 de cada) ----------

        private static void MontarRecursos(Transform pai)
        {
            // 7 jazidas de Obsidiana (perto das margens dos rios de lava e na base da cratera)
            (Vector3 pos, bool absoluto)[] posObsidiana =
            {
                (new Vector3( -7.8f, 0.0f, -15.6f), false),
                (new Vector3( -5.2f, 0.0f,  -4.8f), false),
                (new Vector3(  5.2f, 0.0f,  -8.4f), false),
                (new Vector3(  8.8f, 0.0f, -18.8f), false),
                (new Vector3(-16.2f, 0.0f,  -3.2f), false),
                (new Vector3( 17.6f, 0.0f,  -5.2f), false),
                (new Vector3( -1.8f, 9.65f,  7.1f), true),  // topo da rampa da Cratera
            };
            for (int i = 0; i < posObsidiana.Length; i++)
            {
                string prefab = (i & 1) == 0 ? "Obsidiana_A" : "Obsidiana_B";
                CriarColetavelIlha(pai, $"Obsidiana_{i + 1}", $"vulcao/obsidiana_{i + 1}", "obsidiana", 1,
                    prefab, posObsidiana[i].pos, posObsidiana[i].absoluto,
                    new Vector3(0f, i * 64f, 0f), 0.95f);
            }

            // 7 jazidas de Titânio (afloramentos de basalto, mirante da cratera, Praça dos Selos e Câmara do Núcleo)
            float yPraca = GerarTerrenoVulcao.AlturaPracaSelos;
            (Vector3 pos, bool absoluto)[] posTitanio =
            {
                (new Vector3(-11.6f, 0.0f, -17.4f), false),
                (new Vector3( 11.2f, 0.0f, -12.4f), false),
                (new Vector3( -8.4f, 0.0f,  -1.8f), false),
                (new Vector3( 17.4f, 0.0f,  -9.8f), false),
                (new Vector3(  1.8f, 9.65f,  7.1f), true),             // topo da rampa da Cratera
                (new Vector3( 26.8f, yPraca, 7.6f), true),             // Praça dos Selos
                (new Vector3( 23.0f, yPraca, 14.0f), true),            // dentro da Câmara do Núcleo
            };
            for (int i = 0; i < posTitanio.Length; i++)
            {
                CriarColetavelIlha(pai, $"Titanio_{i + 1}", $"vulcao/titanio_{i + 1}", "titanio", 1,
                    "MinerioTitanio", posTitanio[i].pos, posTitanio[i].absoluto,
                    new Vector3(0f, i * 71f + 18f, 0f), 0.96f);
            }
        }

        private static void CriarColetavelIlha(Transform pai, string nome, string idColeta, string idItem, int qtd,
            string nomePrefab, Vector3 pos, bool yAbsoluto, Vector3 rotacao, float escala)
        {
            var obj = new GameObject(nome);
            obj.transform.SetParent(pai, false);
            float y = yAbsoluto ? pos.y : GerarTerrenoVulcao.Altura(pos.x, pos.z) - 0.02f;
            obj.transform.localPosition = new Vector3(pos.x, y, pos.z);

            GameObject visual = InstanciarPrefab(obj.transform, nomePrefab, "Visual", Vector3.zero, rotacao, Vector3.one * escala);
            foreach (Collider c in visual.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            var comp = obj.AddComponent<ColetavelIlha>();
            var so = new SerializedObject(comp);
            so.FindProperty("idColeta").stringValue = idColeta;
            so.FindProperty("idIlha").stringValue = "vulcao";
            so.FindProperty("idItem").stringValue = idItem;
            so.FindProperty("quantidade").intValue = qtd;
            so.FindProperty("rendererBrilho").objectReferenceValue = null;
            so.FindProperty("distanciaBrilho").floatValue = 6f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ==================== Auxiliares de cena, zonas, animadores e validação ====================

        private static ZonaCalor CriarZonaCalor(Transform pai, string nome, Vector3 centro, Vector3 tamanho,
            int nivel, bool esquentaAoMeioDia)
        {
            var zonaObj = new GameObject(nome);
            zonaObj.transform.SetParent(pai, false);
            zonaObj.transform.localPosition = Vector3.zero;
            var caixa = zonaObj.AddComponent<BoxCollider>();
            caixa.isTrigger = true;
            caixa.center = centro;
            caixa.size = tamanho;

            var calor = zonaObj.AddComponent<ZonaCalor>();
            calor.nivel = nivel;
            calor.esquentaAoMeioDia = esquentaAoMeioDia;
            calor.sombra = false;
            return calor;
        }

        private static GameObject CriarAnimadorNuvenzinhas(Transform pai, string nome, string prefabPeca,
            Vector3 posLocal, int quantidade, float alturaSubida, float velocidadeCiclo, float raioDeriva,
            float escalaMin, float escalaMax, float velocidadeGiro, float fase)
        {
            var raiz = new GameObject(nome);
            raiz.transform.SetParent(pai, false);
            raiz.transform.localPosition = posLocal;

            var pecas = new Transform[quantidade];
            for (int i = 0; i < quantidade; i++)
            {
                GameObject p = InstanciarPrefab(raiz.transform, prefabPeca, $"Peca_{i + 1}",
                    Vector3.zero, Vector3.zero, Vector3.one * escalaMin);
                pecas[i] = p.transform;
            }

            var anim = raiz.AddComponent<AnimadorVaporCinzas>();
            var so = new SerializedObject(anim);
            SerializedProperty propPecas = so.FindProperty("pecas");
            propPecas.arraySize = pecas.Length;
            for (int i = 0; i < pecas.Length; i++)
                propPecas.GetArrayElementAtIndex(i).objectReferenceValue = pecas[i];
            so.FindProperty("alturaSubida").floatValue = alturaSubida;
            so.FindProperty("velocidadeCiclo").floatValue = velocidadeCiclo;
            so.FindProperty("raioDeriva").floatValue = raioDeriva;
            so.FindProperty("escalaMinima").floatValue = escalaMin;
            so.FindProperty("escalaMaxima").floatValue = escalaMax;
            so.FindProperty("velocidadeGiro").floatValue = velocidadeGiro;
            so.FindProperty("deslocamentoFase").floatValue = fase;
            so.ApplyModifiedPropertiesWithoutUndo();

            return raiz;
        }

        private static Transform CriarLote(Transform raiz, string nome)
        {
            var lote = new GameObject(nome);
            lote.transform.SetParent(raiz, false);
            return lote.transform;
        }

        private static GameObject ColocarNoChao(Transform pai, string nomePrefab, string nomeObjeto,
            Vector2 pos, float giroY, float escala, float afundar = 0.05f)
        {
            float y = GerarTerrenoVulcao.Altura(pos.x, pos.y) - afundar;
            return InstanciarPrefab(pai, nomePrefab, nomeObjeto, new Vector3(pos.x, y, pos.y), new Vector3(0f, giroY, 0f), Vector3.one * escala);
        }

        private static GameObject InstanciarPrefab(Transform pai, string nomePrefab, string nomeObjeto,
            Vector3 posLocal, Vector3 rotEuler, float escala)
        {
            return InstanciarPrefab(pai, nomePrefab, nomeObjeto, posLocal, rotEuler, Vector3.one * escala);
        }

        private static GameObject InstanciarPrefab(Transform pai, string nomePrefab, string nomeObjeto,
            Vector3 posLocal, Vector3 rotEuler, Vector3 escala)
        {
            GameObject prefab = CarregarPrefabVulcao(nomePrefab);
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pai);
            obj.name = nomeObjeto;
            obj.transform.localPosition = posLocal;
            obj.transform.localRotation = Quaternion.Euler(rotEuler);
            obj.transform.localScale = escala;
            return obj;
        }

        private static GameObject InstanciarBrilho(Transform pai, string nome, Vector3 posLocal, float diametro, Material matBrilho)
        {
            GameObject brilho = InstanciarPrefab(pai, "BrilhoEsferaVulcao", nome, posLocal, Vector3.zero, Vector3.one * diametro);
            var r = brilho.GetComponent<MeshRenderer>();
            if (r != null && matBrilho != null)
            {
                r.sharedMaterial = matBrilho;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return brilho;
        }

        private static GameObject CarregarPrefabVulcao(string nome)
        {
            string caminho = PastaPrefabs + "/" + nome + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
            if (prefab == null)
                throw new InvalidOperationException($"{Marca} Prefab não encontrado: {caminho}");
            return prefab;
        }

        private static void ValidarELimparCena(GameObject raiz, out int triangulos,
            out int meshCollidersTerreno, out int meshCollidersCratera)
        {
            triangulos = 0;
            meshCollidersTerreno = 0;
            meshCollidersCratera = 0;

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
                    if (go.name == "Terreno_Vulcao")
                    {
                        meshCollidersTerreno++;
                    }
                    else if (PertenceACratera(t))
                    {
                        meshCollidersCratera++;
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
            if (meshCollidersTerreno != 1 || meshCollidersCratera != 1)
                Debug.LogWarning($"{Marca} MeshColliders fora do esperado (terreno={meshCollidersTerreno}, cratera={meshCollidersCratera}).");
        }

        private static bool PertenceACratera(Transform t)
        {
            while (t != null)
            {
                if (t.name == "Cratera_Vulcao") return true;
                t = t.parent;
            }
            return false;
        }

        private static void AdicionarCenaNaBuild(string caminhoCena)
        {
            var cenas = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int indice = cenas.FindIndex(c => string.Equals(c.path, caminhoCena, StringComparison.OrdinalIgnoreCase));
            if (indice >= 0)
                cenas[indice].enabled = true;
            else
                cenas.Add(new EditorBuildSettingsScene(caminhoCena, true));
            EditorBuildSettings.scenes = cenas.ToArray();
        }

        private static void PreencherArrayString(SerializedProperty prop, string[] valores)
        {
            prop.arraySize = valores != null ? valores.Length : 0;
            if (valores == null) return;
            for (int i = 0; i < valores.Length; i++)
                prop.GetArrayElementAtIndex(i).stringValue = valores[i];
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

        private static void ConfigurarAviso(RecompensaAvisoVulcao rec, string chaveAviso)
        {
            var so = new SerializedObject(rec);
            so.FindProperty("chaveAviso").stringValue = chaveAviso;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigurarDarXP(RecompensaDarXP rec, int xp, string fonte)
        {
            var so = new SerializedObject(rec);
            so.FindProperty("xp").intValue = xp;
            so.FindProperty("fonte").stringValue = fonte;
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
                mat = new Material(shaderToon) { name = "TerrenoVulcao" };
                AssetDatabase.CreateAsset(mat, CaminhoMatTerreno);
            }
            mat.shader = shaderToon;
            mat.SetTexture("_BaseMap", null);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Suavidade", 0.06f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material ObterMaterialSimples(string caminho, Shader shaderToon, string nome,
            Color corBase, float suavidade)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (mat == null)
            {
                mat = new Material(shaderToon) { name = nome };
                AssetDatabase.CreateAsset(mat, caminho);
            }
            mat.shader = shaderToon;
            mat.SetTexture("_BaseMap", null);
            mat.SetColor("_BaseColor", corBase);
            mat.SetFloat("_Suavidade", suavidade);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material ObterMaterialLava(string caminho, Shader shaderLava, string nome,
            Color corCrosta, Color corLava, Color corNucleo, float intensidade, Vector4 fluxoUV,
            float ruidoEscala, float distorcao, float limiarCrosta, float pulsoVel, float pulsoAmp,
            float borda, float pesoVertice)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (mat == null)
            {
                mat = new Material(shaderLava) { name = nome };
                AssetDatabase.CreateAsset(mat, caminho);
            }
            mat.shader = shaderLava;
            mat.SetColor("_CorCrosta", corCrosta);
            mat.SetColor("_CorLava", corLava);
            mat.SetColor("_CorNucleo", corNucleo);
            mat.SetFloat("_Intensidade", intensidade);
            mat.SetVector("_FluxoUV", fluxoUV);
            mat.SetFloat("_RuidoEscala", ruidoEscala);
            mat.SetFloat("_Distorcao", distorcao);
            mat.SetFloat("_LimiarCrosta", limiarCrosta);
            mat.SetFloat("_PulsoVelocidade", pulsoVel);
            mat.SetFloat("_PulsoAmplitude", pulsoAmp);
            mat.SetFloat("_BordaForca", borda);
            mat.SetFloat("_PesoCorVertice", pesoVertice);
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
            malha.colors = origem.colors;
            malha.triangles = origem.triangles;
            malha.RecalculateBounds();
            malha.Optimize();
            Object.DestroyImmediate(origem);

            if (existe) EditorUtility.SetDirty(malha);
            else AssetDatabase.CreateAsset(malha, caminho);
            return malha;
        }

        private static Mesh ConstruirMalhaPlaceholder(string nome)
        {
            var c = new ConstrutorMalhaCor("PH_" + nome);
            Color cinza = CorLinear(0x88, 0x8C, 0x94);
            c.AdicionarCaixa(new Vector3(0f, 0.45f, 0f), new Vector3(0.90f, 0.90f, 0.90f), cinza, Vector3.zero);
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaReliquiaSavana()
        {
            // Disco solar dourado estilizado encaixado no Selo_A.
            var c = new ConstrutorMalhaCor("ArtefatoEncaixado_Savana");
            Color ouro = CorLinear(0xFF, 0xC4, 0x3A);
            Color luz = CorLinear(0xFF, 0xF0, 0x9C);
            c.AdicionarCaixa(new Vector3(0f, 0.16f, 0f), new Vector3(0.26f, 0.26f, 0.14f), ouro, new Vector3(0f, 0f, 45f));
            c.AdicionarCaixa(new Vector3(0f, 0.16f, 0f), new Vector3(0.18f, 0.18f, 0.18f), luz, new Vector3(0f, 45f, 0f));
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaReliquiaCaverna()
        {
            // Coração de cristal ciano/lilás encaixado no Selo_B.
            var c = new ConstrutorMalhaCor("ArtefatoEncaixado_Caverna");
            Color ciano = CorLinear(0x4C, 0xE0, 0xFF);
            Color lilas = CorLinear(0xB8, 0x7A, 0xFF);
            c.AdicionarCaixa(new Vector3(0f, 0.22f, 0f), new Vector3(0.14f, 0.36f, 0.14f), ciano, new Vector3(0f, 45f, 0f));
            c.AdicionarCaixa(new Vector3(-0.11f, 0.14f, 0.04f), new Vector3(0.09f, 0.22f, 0.09f), lilas, new Vector3(12f, 20f, 22f));
            c.AdicionarCaixa(new Vector3(0.11f, 0.14f, -0.04f), new Vector3(0.09f, 0.22f, 0.09f), lilas, new Vector3(-12f, -20f, -22f));
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaReliquiaPirata()
        {
            // Medalhão/lingote dourado pirata encaixado no Selo_C.
            var c = new ConstrutorMalhaCor("ArtefatoEncaixado_Pirata");
            Color ambar = CorLinear(0xFF, 0x96, 0x2A);
            Color ouro = CorLinear(0xFF, 0xD6, 0x56);
            c.AdicionarCaixa(new Vector3(0f, 0.08f, 0f), new Vector3(0.30f, 0.10f, 0.22f), ambar, Vector3.zero);
            c.AdicionarCaixa(new Vector3(0f, 0.20f, 0f), new Vector3(0.22f, 0.16f, 0.14f), ouro, new Vector3(0f, 25f, 0f));
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaAltarNucleo()
        {
            // Altar escalonado de pedra antiga + friso dourado para o Núcleo do Farol.
            var c = new ConstrutorMalhaCor("AltarNucleoVulcao");
            Color pedraEsc = CorLinear(0x6E, 0x67, 0x5B);
            Color pedra = CorLinear(0xA6, 0x9E, 0x8D);
            Color ouro = CorLinear(0xC9, 0x9B, 0x36);
            c.AdicionarCaixa(new Vector3(0f, 0.14f, 0f), new Vector3(1.56f, 0.28f, 1.56f), pedraEsc, Vector3.zero);
            c.AdicionarCaixa(new Vector3(0f, 0.56f, 0f), new Vector3(1.12f, 0.56f, 1.12f), pedra, Vector3.zero);
            c.AdicionarCaixa(new Vector3(0f, 0.90f, 0f), new Vector3(1.24f, 0.12f, 1.24f), ouro, Vector3.zero);
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaOctaedro(string nome, float raio)
        {
            Vector3[] p =
            {
                new Vector3(0f, raio, 0f),
                new Vector3(0f, -raio, 0f),
                new Vector3(raio, 0f, 0f),
                new Vector3(-raio, 0f, 0f),
                new Vector3(0f, 0f, raio),
                new Vector3(0f, 0f, -raio),
            };
            int[] f =
            {
                0, 4, 2,  0, 2, 5,  0, 5, 3,  0, 3, 4,
                1, 2, 4,  1, 5, 2,  1, 3, 5,  1, 4, 3,
            };
            return FinalizarPoliedroPlano(nome, p, f);
        }

        private static Mesh ConstruirMalhaIcosaedro(string nome, float raio)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            Vector3[] p =
            {
                new Vector3(-1,  t,  0).normalized * raio,
                new Vector3( 1,  t,  0).normalized * raio,
                new Vector3(-1, -t,  0).normalized * raio,
                new Vector3( 1, -t,  0).normalized * raio,
                new Vector3( 0, -1,  t).normalized * raio,
                new Vector3( 0,  1,  t).normalized * raio,
                new Vector3( 0, -1, -t).normalized * raio,
                new Vector3( 0,  1, -t).normalized * raio,
                new Vector3( t,  0, -1).normalized * raio,
                new Vector3( t,  0,  1).normalized * raio,
                new Vector3(-t,  0, -1).normalized * raio,
                new Vector3(-t,  0,  1).normalized * raio,
            };
            int[] f =
            {
                0,11,5,  0,5,1,  0,1,7,  0,7,10,  0,10,11,
                1,5,9,   5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4,   3,4,2,  3,2,6,  3,6,8,   3,8,9,
                4,9,5,   2,4,11, 6,2,10, 8,6,7,   9,8,1,
            };
            return FinalizarPoliedroPlano(nome, p, f);
        }

        private static Mesh FinalizarPoliedroPlano(string nome, Vector3[] p, int[] f)
        {
            var verts = new Vector3[f.Length];
            var norms = new Vector3[f.Length];
            var cols = new Color[f.Length];
            var tris = new int[f.Length];
            for (int i = 0; i < f.Length; i += 3)
            {
                Vector3 a = p[f[i]], b = p[f[i + 1]], d = p[f[i + 2]];
                Vector3 n = Vector3.Cross(b - a, d - a).normalized;
                if (Vector3.Dot(n, a + b + d) < 0f)
                {
                    Vector3 tmp = b; b = d; d = tmp;
                    n = -n;
                }
                verts[i] = a; verts[i + 1] = b; verts[i + 2] = d;
                norms[i] = n; norms[i + 1] = n; norms[i + 2] = n;
                cols[i] = Color.white; cols[i + 1] = Color.white; cols[i + 2] = Color.white;
                tris[i] = i; tris[i + 1] = i + 1; tris[i + 2] = i + 2;
            }
            var malha = new Mesh { name = nome };
            malha.vertices = verts;
            malha.normals = norms;
            malha.colors = cols;
            malha.triangles = tris;
            malha.RecalculateBounds();
            return malha;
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
