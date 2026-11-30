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
        private const string PastaModelosAssados = PastaModelosFbx + "/Assados";
        private const string PastaModelosCombinados = PastaModelosFbx + "/Combinados";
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
        private const string CaminhoMatFumacaFallback = PastaMateriais + "/FumacaVulcao.mat";
        private const string CaminhoMatParticulaSuave = Raiz + "/Materiais/Particulas/ParticulaSuave.mat";
        private const string CaminhoTexParticulaNuvem = Raiz + "/Texturas/Particulas/ParticulaNuvem.png";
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
            new SpecFbx("Obsidiana_A",          TipoMaterialPrefab.CorVertice,        TipoColisorPrefab.Nenhum,           sombra: false),
            new SpecFbx("Obsidiana_B",          TipoMaterialPrefab.CorVertice,        TipoColisorPrefab.Nenhum,           sombra: false),
            new SpecFbx("MinerioTitanio",       TipoMaterialPrefab.CorVertice,        TipoColisorPrefab.Nenhum,           sombra: false),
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
            // A1/A2/A7: garante pacotes KayKit novos, pacotes CC0 existentes e prefabs das tochas com partículas.
            ImportarPacotesKayKit.GarantirImportados();
            ImportarPacotesCC0.GarantirImportados();
            MontarTochas.GarantirPrefabs();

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
            GarantirPasta(PastaModelosAssados);
            GarantirPasta(PastaPrefabs);
            GarantirPasta(PastaMateriais);
            GarantirPasta(PastaBiomas);

            // 0. Garante que os assets do PrepararFarol existam (sem sobrescrever se já estiverem prontos).
            GarantirAssetsFarol();

            // 1. Materiais compartilhados (exatamente 4 Jogo/Toon: Terreno, CorDeVertice, KayKit_Vulcao, Rocha_Vulcao)
            Material matCorVertice = ObterMaterialCorDeVertice(shaderToon);
            Material matTerreno = ObterMaterialTerreno(shaderToon);
            Material matKayKit = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesCC0.CaminhoMatKayKitVulcao);
            if (matKayKit == null)
                throw new InvalidOperationException($"{Marca} Material ausente: {ImportarPacotesCC0.CaminhoMatKayKitVulcao}");
            Material matRocha = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesCC0.CaminhoMatRochaVulcao);
            if (matRocha == null)
                throw new InvalidOperationException($"{Marca} Material ausente: {ImportarPacotesCC0.CaminhoMatRochaVulcao}");

            // A5: lava com crosta basáltica bem marcada, magma laranja vivo e veios ouro-creme legíveis no Baixo e no Alto.
            Material matRioLava = ObterMaterialLava(
                CaminhoMatRioLava, shaderLava, "RioLava",
                corCrosta: new Color(0.14f, 0.025f, 0.010f, 1f),
                corLava: new Color(1.00f, 0.36f, 0.03f, 1f),
                corNucleo: new Color(1.00f, 0.88f, 0.42f, 1f),
                intensidade: 2.15f, fluxoUV: new Vector4(0.02f, -0.22f, 1.25f, 1.25f),
                ruidoEscala: 3.0f, distorcao: 0.46f, limiarCrosta: 0.28f,
                pulsoVel: 1.70f, pulsoAmp: 0.11f, borda: 0.44f, pesoVertice: 0.62f);
            Material matLavaCratera = ObterMaterialLava(
                CaminhoMatLavaCratera, shaderLava, "LavaCratera",
                corCrosta: new Color(0.16f, 0.028f, 0.012f, 1f),
                corLava: new Color(1.00f, 0.38f, 0.04f, 1f),
                corNucleo: new Color(1.00f, 0.90f, 0.48f, 1f),
                intensidade: 2.30f, fluxoUV: new Vector4(0.05f, 0.04f, 1.55f, 1.55f),
                ruidoEscala: 2.5f, distorcao: 0.54f, limiarCrosta: 0.25f,
                pulsoVel: 1.35f, pulsoAmp: 0.13f, borda: 0.48f, pesoVertice: 0.65f);
            Material matLavaVeio = ObterMaterialLava(
                CaminhoMatLavaVeio, shaderLava, "LavaVeio",
                corCrosta: new Color(0.18f, 0.030f, 0.012f, 1f),
                corLava: new Color(1.00f, 0.40f, 0.04f, 1f),
                corNucleo: new Color(1.00f, 0.92f, 0.50f, 1f),
                intensidade: 2.25f, fluxoUV: new Vector4(0.03f, -0.10f, 1.85f, 1.85f),
                ruidoEscala: 3.4f, distorcao: 0.36f, limiarCrosta: 0.22f,
                pulsoVel: 1.50f, pulsoAmp: 0.10f, borda: 0.42f, pesoVertice: 0.45f);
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
            Material matParticulaSuave = ObterMaterialParticulaSuave();

            // 2. Prefabs da Ilha Vulcão (A1/A5/A7: rochas ForestNature com Rocha_Vulcao, árvores secas Forest+Halloween, ruínas KayKit)
            int prefabsFbx = MontarPrefabsVulcao(matCorVertice, matKayKit, matRocha, matRioLava, matLavaCratera, matLavaVeio, matRuna, out int placeholders);
            int prefabsCC0 = CriarPrefabsCC0Vulcao(matKayKit, matRocha);
            CriarPrefabsAuxiliares(matCorVertice, matKayKit, matLavaCratera, matParticulaSuave, matBrilho, matRuna);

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
            Debug.Log($"{Marca} Concluído: {prefabsFbx} prefabs base (+{placeholders} placeholders) + {prefabsCC0} prefabs CC0/KayKit em {PastaPrefabs}, " +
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

        // ==================== 1. Prefabs dos 25 FBX + CC0 (M1-06) ====================

        private static int MontarPrefabsVulcao(Material matCorVertice, Material matKayKit, Material matRocha,
            Material matRioLava, Material matLavaCratera, Material matLavaVeio, Material matRuna, out int placeholders)
        {
            int feitos = 0;
            placeholders = 0;

            for (int i = 0; i < ModelosVulcao.Length; i++)
            {
                SpecFbx spec = ModelosVulcao[i];

                // A1/A7: substitui peças procedurais por modelos KayKit (ForestNature/HalloweenBits/Dungeon/ResourceBits)
                // preservando nome, encaixes, colisores e a paleta do Vulcão (Rocha_Vulcao nas pedras, KayKit_Vulcao nos demais).
                switch (spec.Nome)
                {
                    case "RochaVulcanica_A":
                    case "RochaVulcanica_B":
                    case "RochaVulcanica_C":
                        CriarPrefabRochaVulcanicaKayKit(spec.Nome, matRocha);
                        feitos++;
                        continue;

                    case "Obsidiana_A":
                        CriarPrefabRecursoCC0Vulcao(ImportarPacotesKayKit.CaminhoFbx(PacoteKayKit.ResourceBits, "Stone_Chunks_Large"),
                            "Obsidiana_A", tamanhoAlvo: 1.15f,
                            CorLinear(0x28, 0x24, 0x3A), CorLinear(0x46, 0x3E, 0x62), CorLinear(0x7E, 0x72, 0xA8),
                            semente: 1103, matCorVertice, sombra: false);
                        feitos++;
                        continue;

                    case "Obsidiana_B":
                        CriarPrefabRecursoCC0Vulcao(ImportarPacotesKayKit.CaminhoFbx(PacoteKayKit.ResourceBits, "Stone_Chunks_Small"),
                            "Obsidiana_B", tamanhoAlvo: 0.92f,
                            CorLinear(0x26, 0x22, 0x38), CorLinear(0x44, 0x3C, 0x5E), CorLinear(0x7A, 0x6E, 0xA4),
                            semente: 1109, matCorVertice, sombra: false);
                        feitos++;
                        continue;

                    case "MinerioTitanio":
                        CriarPrefabRecursoCC0Vulcao(ImportarPacotesKayKit.CaminhoFbx(PacoteKayKit.ResourceBits, "Silver_Nugget_Large"),
                            "MinerioTitanio", tamanhoAlvo: 0.98f,
                            CorLinear(0x5E, 0x6A, 0x78), CorLinear(0x9E, 0xAE, 0xC0), CorLinear(0xD8, 0xE6, 0xF4),
                            semente: 1117, matCorVertice, sombra: false);
                        feitos++;
                        continue;

                    case "ArbustoQueimado":
                        CriarPrefabDetalheKayKit("ArbustoQueimado",
                            PacoteKayKit.HalloweenBits, "tree_dead_small", null,
                            matKayKit, maiorDimensaoAlvo: 1.65f, camadaDetalhe: true, comColisor: false, sombra: false);
                        feitos++;
                        continue;

                    case "PonteBasalto":
                        CriarPrefabPonteBasaltoCC0(matCorVertice);
                        feitos++;
                        continue;

                    case "Selo_A":
                    case "Selo_B":
                    case "Selo_C":
                        CriarPrefabSeloCC0(spec.Nome, matKayKit, matRuna);
                        feitos++;
                        continue;

                    case "PortaSelos_Moldura":
                        CriarPrefabPortaSelosMolduraCC0(matKayKit, matRuna);
                        feitos++;
                        continue;
                }

                string caminhoFbx = PastaModelosFbx + "/" + spec.Nome + ".fbx";
                ConfigurarImportadorFbx(caminhoFbx, suavizarOrganico: spec.Nome == "Cratera");
                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);

                // M1-06: remove da Cratera eventuais caixas de degrau ou pilares retos antigos da rampa,
                // preservando 100% do cone vulcânico, da rampa caminhável e dos veios incandescentes (submesh 1).
                Mesh malhaCrateraLimpa = (spec.Nome == "Cratera" && fbx != null)
                    ? ExtrairCrateraLimpaSemCaixas(caminhoFbx)
                    : null;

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
                            if (malhaCrateraLimpa != null && filtro != null)
                                filtro.sharedMesh = malhaCrateraLimpa;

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

        /// <summary>
        /// A1/A7: RochaVulcanica_A/B/C montadas com pedras orgânicas do KayKit Forest Nature (<c>Rock_*</c>)
        /// usando o material <c>Rocha_Vulcao.mat</c> (basalto escuro com borda quente), em composições
        /// assimétricas largas e estáveis (para enterrar 35–45% no terreno sem equilibrar na ponta).
        /// </summary>
        private static void CriarPrefabRochaVulcanicaKayKit(string nomePrefab, Material matRocha)
        {
            string fbxPrim, fbxSec;
            Vector3 tamPrim, tamSec, posSec, rotSec;
            if (nomePrefab == "RochaVulcanica_A")
            {
                fbxPrim = "Rock_1_A_Color1";
                fbxSec = "Rock_2_A_Color1";
                tamPrim = new Vector3(5.2f, 3.8f, 4.6f);
                tamSec = new Vector3(2.8f, 2.2f, 2.5f);
                posSec = new Vector3(1.85f, -0.18f, 1.15f);
                rotSec = new Vector3(4f, 126f, -5f);
            }
            else if (nomePrefab == "RochaVulcanica_B")
            {
                fbxPrim = "Rock_1_J_Color1";
                fbxSec = "Rock_3_A_Color1";
                tamPrim = new Vector3(4.9f, 4.7f, 4.5f);
                tamSec = new Vector3(2.7f, 2.0f, 2.4f);
                posSec = new Vector3(-1.75f, -0.15f, 1.25f);
                rotSec = new Vector3(-3f, 214f, 6f);
            }
            else
            {
                fbxPrim = "Rock_2_D_Color1";
                fbxSec = "Rock_3_K_Color1";
                tamPrim = new Vector3(4.1f, 2.7f, 3.6f);
                tamSec = new Vector3(2.1f, 1.5f, 1.9f);
                posSec = new Vector3(1.35f, -0.12f, -0.95f);
                rotSec = new Vector3(5f, 64f, -4f);
            }

            GameObject goPrim = CarregarFbxKayKitSeguro(PacoteKayKit.ForestNature, fbxPrim, "Rock_1_A_Color1");
            GameObject goSec = CarregarFbxKayKitSeguro(PacoteKayKit.ForestNature, fbxSec, "Rock_1_A_Color1");

            var raiz = new GameObject(nomePrefab);
            try
            {
                InstanciarNormalizadoBox(goPrim, raiz.transform, "RochedoPrincipal", matRocha,
                    tamPrim, Vector3.zero, Vector3.zero, sombra: true);
                InstanciarNormalizadoBox(goSec, raiz.transform, "RochedoSecundario", matRocha,
                    tamSec, posSec, rotSec, sombra: true);

                AplicarColisorPrefab(raiz, TipoColisorPrefab.CaixaAjustada);
                LimparFlagsStatic(raiz);
                SalvarPrefabVulcao(raiz, nomePrefab);
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        // ==================== M1-01: Construtores CC0 da Ilha Vulcão ====================

        private static void CriarPrefabRecursoCC0Vulcao(string caminhoFbx, string nomePrefab, float tamanhoAlvo,
            Color corSombra, Color corBase, Color corLuz, int semente, Material matCorVertice, bool sombra)
        {
            Mesh malha = SalvarMalhaAsset(
                PastaModelosAssados + "/" + nomePrefab + ".asset",
                CriarMalhaAssadaComCores(caminhoFbx, nomePrefab, tamanhoAlvo,
                    corSombra, corBase, corLuz, semente, calorBase: false));

            var raiz = new GameObject(nomePrefab);
            try
            {
                raiz.AddComponent<MeshFilter>().sharedMesh = malha;
                var r = raiz.AddComponent<MeshRenderer>();
                r.sharedMaterial = matCorVertice;
                r.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
                LimparFlagsStatic(raiz);
                SalvarPrefabVulcao(raiz, nomePrefab);
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        /// <summary>
        /// M1-01: PonteBasalto usando <c>bridge_wood.fbx</c> (Kenney Nature) assada em basalto cinza-escuro
        /// com cinzas no topo e reflexo quente da lava na base, alinhada ao eixo Z (z = -3..+3 m) para acompanhar
        /// os 5 colisores de <see cref="TipoColisorPrefab.PonteBasalto"/>.
        /// </summary>
        private static void CriarPrefabPonteBasaltoCC0(Material matCorVertice)
        {
            string caminhoFbx = ImportarPacotesCC0.CaminhoFbxKenneyNature("bridge_wood");
            Mesh malha = SalvarMalhaAsset(
                PastaModelosAssados + "/PonteBasalto_CC0.asset",
                CriarMalhaPonteBasaltoNormalizada(caminhoFbx, "PonteBasalto_CC0",
                    larguraAlvo: 2.86f, alturaAlvo: 1.60f, comprimentoZAlvo: 6.12f, semente: 1151));

            var raiz = new GameObject("PonteBasalto");
            try
            {
                raiz.AddComponent<MeshFilter>().sharedMesh = malha;
                var r = raiz.AddComponent<MeshRenderer>();
                r.sharedMaterial = matCorVertice;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                AplicarColisorPrefab(raiz, TipoColisorPrefab.PonteBasalto);
                LimparFlagsStatic(raiz);
                SalvarPrefabVulcao(raiz, "PonteBasalto");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        /// <summary>
        /// M1-01: pedestal dos Selos Antigos (<c>Selo_A/B/C</c>) montado com <c>column</c> + <c>pillar_decorated</c>
        /// (KayKit Dungeon, <c>KayKit_Vulcao</c>) + runa emissiva no topo/frente, preservando topo exato em y = 1,32 m
        /// para <see cref="EncaixeSeloArtefato"/> e colisor <see cref="TipoColisorPrefab.CaixaSelo"/>.
        /// </summary>
        private static void CriarPrefabSeloCC0(string nomePrefab, Material matKayKit, Material matRuna)
        {
            GameObject fbxColuna = ImportarPacotesKayKit.CarregarFbx(PacoteKayKit.Dungeon, "column");
            GameObject fbxPilar = ImportarPacotesKayKit.CarregarFbx(PacoteKayKit.Dungeon, "pillar_decorated");
            Mesh malhaRuna = SalvarMalhaAsset(
                PastaModelosAssados + "/RunaSelo_" + nomePrefab + ".asset",
                ConstruirMalhaOctaedro("RunaSelo_" + nomePrefab, 0.22f));

            var raiz = new GameObject(nomePrefab);
            try
            {
                InstanciarNormalizadoBox(fbxColuna, raiz.transform, "Base_KayKit", matKayKit,
                    new Vector3(1.18f, 0.44f, 1.18f), Vector3.zero, Vector3.zero, sombra: true);
                InstanciarNormalizadoBox(fbxPilar, raiz.transform, "Pedestal_KayKit", matKayKit,
                    new Vector3(0.92f, 0.96f, 0.92f), new Vector3(0f, 0.34f, 0f), Vector3.zero, sombra: true);

                // Runa emissiva na face frontal (+Z) e anel brilhante no encaixe (y = 1.30 m)
                var runaFrente = new GameObject("RunaFrontal");
                runaFrente.transform.SetParent(raiz.transform, false);
                runaFrente.transform.localPosition = new Vector3(0f, 0.86f, 0.47f);
                runaFrente.transform.localScale = new Vector3(1.25f, 1.45f, 0.35f);
                runaFrente.AddComponent<MeshFilter>().sharedMesh = malhaRuna;
                var rf = runaFrente.AddComponent<MeshRenderer>();
                rf.sharedMaterial = matRuna;
                rf.shadowCastingMode = ShadowCastingMode.Off;
                rf.receiveShadows = false;

                var runaTopo = new GameObject("RunaEncaixe");
                runaTopo.transform.SetParent(raiz.transform, false);
                runaTopo.transform.localPosition = new Vector3(0f, 1.31f, 0f);
                runaTopo.transform.localScale = new Vector3(1.55f, 0.22f, 1.55f);
                runaTopo.AddComponent<MeshFilter>().sharedMesh = malhaRuna;
                var rt = runaTopo.AddComponent<MeshRenderer>();
                rt.sharedMaterial = matRuna;
                rt.shadowCastingMode = ShadowCastingMode.Off;
                rt.receiveShadows = false;

                AplicarColisorPrefab(raiz, TipoColisorPrefab.CaixaSelo);
                LimparFlagsStatic(raiz);
                SalvarPrefabVulcao(raiz, nomePrefab);
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        /// <summary>
        /// A5/M1-01: moldura da Porta dos Selos com <c>wall_doorway</c> (vão aberto, sem folha embutida!) +
        /// 2 <c>pillar_decorated</c> KayKit + 3 pedras-runa emissivas no lintel, respeitando exatamente o vão
        /// x in [-1.50, +1.50], y in [0, 3.20].
        /// </summary>
        private static void CriarPrefabPortaSelosMolduraCC0(Material matKayKit, Material matRuna)
        {
            GameObject fbxArco = ImportarPacotesKayKit.CarregarFbx(PacoteKayKit.Dungeon, "wall_doorway");
            GameObject fbxPilar = ImportarPacotesKayKit.CarregarFbx(PacoteKayKit.Dungeon, "pillar_decorated");
            Mesh malhaRuna = SalvarMalhaAsset(
                PastaModelosAssados + "/RunaLintelPortaSelos.asset",
                ConstruirMalhaOctaedro("RunaLintelPortaSelos", 0.22f));

            var raiz = new GameObject("PortaSelos_Moldura");
            try
            {
                InstanciarNormalizadoBox(fbxArco, raiz.transform, "ArcoSelos_KayKit", matKayKit,
                    new Vector3(5.04f, 4.50f, 1.12f), Vector3.zero, Vector3.zero, sombra: true, removerPortas: true);
                InstanciarNormalizadoBox(fbxPilar, raiz.transform, "PilarSelosEsq_KayKit", matKayKit,
                    new Vector3(1.08f, 4.55f, 1.24f), new Vector3(-2.02f, 0f, 0f), Vector3.zero, sombra: true);
                InstanciarNormalizadoBox(fbxPilar, raiz.transform, "PilarSelosDir_KayKit", matKayKit,
                    new Vector3(1.08f, 4.55f, 1.24f), new Vector3( 2.02f, 0f, 0f), Vector3.zero, sombra: true);

                // 3 runas emissivas no topo do portal representando os 3 Selos Antigos
                float[] xs = { -0.95f, 0f, 0.95f };
                for (int i = 0; i < xs.Length; i++)
                {
                    var runa = new GameObject($"RunaPortal_{i + 1}");
                    runa.transform.SetParent(raiz.transform, false);
                    runa.transform.localPosition = new Vector3(xs[i], 3.82f, -0.58f);
                    runa.transform.localScale = new Vector3(1.15f, 1.35f, 0.40f);
                    runa.AddComponent<MeshFilter>().sharedMesh = malhaRuna;
                    var rr = runa.AddComponent<MeshRenderer>();
                    rr.sharedMaterial = matRuna;
                    rr.shadowCastingMode = ShadowCastingMode.Off;
                    rr.receiveShadows = false;
                }

                AplicarColisorPrefab(raiz, TipoColisorPrefab.MolduraPortaSelos);
                LimparFlagsStatic(raiz);
                SalvarPrefabVulcao(raiz, "PortaSelos_Moldura");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static void CriarPrefabAltarNucleoCC0(Material matKayKit, Material matCorVertice)
        {
            // Medida antes (ConstruirMalhaAltarNucleo): 1,56 x 0,96 x 1,56 m;
            // Medida nova (KayKit Dungeon floor_tile_large + column, desde M1-01): 2,30 x 1,05 x 2,30 m (topo exato em y = 1,05 m para o NucleoFarol).
            string caminhoPiso = ImportarPacotesKayKit.CaminhoFbx(PacoteKayKit.Dungeon, "floor_tile_large");
            string caminhoColuna = ImportarPacotesKayKit.CaminhoFbx(PacoteKayKit.Dungeon, "column");
            GameObject fbxPiso = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoPiso);
            GameObject fbxColuna = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoColuna);
            if (fbxPiso == null || fbxColuna == null)
            {
                Debug.LogError($"{Marca} FIX-01: modelo KayKit Dungeon ausente para AltarNucleoVulcao ({caminhoPiso} / {caminhoColuna}); mantendo malha antiga como reserva.");
                Mesh malhaReserva = SalvarMalhaAsset(PastaModelosFbx + "/AltarNucleoVulcao.asset", ConstruirMalhaAltarNucleo());
                var raizReserva = new GameObject("AltarNucleoVulcao");
                try
                {
                    raizReserva.AddComponent<MeshFilter>().sharedMesh = malhaReserva;
                    var r = raizReserva.AddComponent<MeshRenderer>();
                    r.sharedMaterial = matCorVertice;
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;
                    AdicionarCaixaColisor(raizReserva, new Vector3(0f, 0.52f, 0f), new Vector3(1.40f, 1.04f, 1.40f));
                    LimparFlagsStatic(raizReserva);
                    SalvarPrefabVulcao(raizReserva, "AltarNucleoVulcao");
                }
                finally { Object.DestroyImmediate(raizReserva); }
                return;
            }

            var raiz = new GameObject("AltarNucleoVulcao");
            try
            {
                InstanciarNormalizadoBox(fbxPiso, raiz.transform, "DegrauBase_KayKit", matKayKit,
                    new Vector3(2.30f, 0.24f, 2.30f), Vector3.zero, Vector3.zero, sombra: true);
                InstanciarNormalizadoBox(fbxColuna, raiz.transform, "PedestalAltar_KayKit", matKayKit,
                    new Vector3(1.24f, 0.84f, 1.24f), new Vector3(0f, 0.21f, 0f), Vector3.zero, sombra: true);

                AdicionarCaixaColisor(raiz, new Vector3(0f, 0.52f, 0f), new Vector3(1.40f, 1.04f, 1.40f));
                LimparFlagsStatic(raiz);
                SalvarPrefabVulcao(raiz, "AltarNucleoVulcao");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static int CriarPrefabsCC0Vulcao(Material matKayKit, Material matRocha)
        {
            int feitos = 0;

            // 1. 6 Rochedos individuais do KayKit Forest Nature (Rocha_Vulcao.mat: basalto escuro com borda quente)
            (string prefab, string fbx, Vector3 tam)[] rochedos =
            {
                ("RochedoVulcao_1", "Rock_1_C_Color1", new Vector3(4.3f, 3.1f, 3.8f)),
                ("RochedoVulcao_2", "Rock_1_G_Color1", new Vector3(4.6f, 3.6f, 4.1f)),
                ("RochedoVulcao_3", "Rock_1_M_Color1", new Vector3(3.9f, 2.7f, 3.5f)),
                ("RochedoVulcao_4", "Rock_2_B_Color1", new Vector3(4.4f, 3.2f, 3.9f)),
                ("RochedoVulcao_5", "Rock_2_F_Color1", new Vector3(4.8f, 3.8f, 4.2f)),
                ("RochedoVulcao_6", "Rock_3_D_Color1", new Vector3(3.6f, 2.4f, 3.3f)),
            };
            for (int i = 0; i < rochedos.Length; i++)
            {
                var r = rochedos[i];
                GameObject fbx = CarregarFbxKayKitSeguro(PacoteKayKit.ForestNature, r.fbx, "Rock_1_A_Color1");
                var raiz = new GameObject(r.prefab);
                try
                {
                    InstanciarNormalizadoBox(fbx, raiz.transform, "Malha_Rocha", matRocha,
                        r.tam, Vector3.zero, Vector3.zero, sombra: true);
                    Bounds b = LimitesLocais(raiz);
                    if (b.size.sqrMagnitude > 1e-4f)
                        AdicionarCaixaColisor(raiz, b.center, b.size * 0.78f);
                    LimparFlagsStatic(raiz);
                    SalvarPrefabVulcao(raiz, r.prefab);
                    feitos++;
                }
                finally { Object.DestroyImmediate(raiz); }
            }

            // 2. 4 Pedras pequenas / pedregulhos de detalhe (ForestNature + Rocha_Vulcao, camada 8, sem sombra, sem colisor)
            (string prefab, string fbx, float tam)[] pedrinhas =
            {
                ("PedraDetalheVulcao_1", "Rock_1_E_Color1", 1.20f),
                ("PedraDetalheVulcao_2", "Rock_2_E_Color1", 0.96f),
                ("PedraDetalheVulcao_3", "Rock_3_H_Color1", 1.32f),
                ("PedraDetalheVulcao_4", "Rock_3_N_Color1", 0.82f),
            };
            for (int i = 0; i < pedrinhas.Length; i++)
            {
                var p = pedrinhas[i];
                CriarPrefabDetalheKayKit(p.prefab, PacoteKayKit.ForestNature, p.fbx, "Rock_1_A_Color1",
                    matRocha, p.tam, camadaDetalhe: true, comColisor: false, sombra: false);
                feitos++;
            }

            // 3. A7: Árvores secas e queimadas (ForestNature Tree_Bare_* + HalloweenBits tree_dead_small/medium/large)
            CriarPrefabArvoreKayKit("ArvoreSecaVulcao_1A", PacoteKayKit.ForestNature,
                "Tree_Bare_1_A_Color1", null, matKayKit, alturaAlvo: 5.0f, camadaDetalhe: false, comColisor: true, sombra: true);
            CriarPrefabArvoreKayKit("ArvoreSecaVulcao_1B", PacoteKayKit.ForestNature,
                "Tree_Bare_1_B_Color1", "Tree_Bare_1_A_Color1", matKayKit, alturaAlvo: 4.3f, camadaDetalhe: false, comColisor: true, sombra: true);
            CriarPrefabArvoreKayKit("ArvoreSecaVulcao_2A", PacoteKayKit.ForestNature,
                "Tree_Bare_2_A_Color1", "Tree_Bare_1_A_Color1", matKayKit, alturaAlvo: 5.4f, camadaDetalhe: false, comColisor: true, sombra: true);
            CriarPrefabArvoreKayKit("ArvoreSecaVulcao_2B", PacoteKayKit.ForestNature,
                "Tree_Bare_2_B_Color1", "Tree_Bare_1_A_Color1", matKayKit, alturaAlvo: 3.9f, camadaDetalhe: false, comColisor: true, sombra: true);

            CriarPrefabArvoreKayKit("ArvoreQueimadaVulcao_P", PacoteKayKit.HalloweenBits,
                "tree_dead_small", null, matKayKit, alturaAlvo: 2.35f, camadaDetalhe: true, comColisor: false, sombra: false);
            CriarPrefabArvoreKayKit("ArvoreQueimadaVulcao_M", PacoteKayKit.HalloweenBits,
                "tree_dead_medium", null, matKayKit, alturaAlvo: 3.85f, camadaDetalhe: false, comColisor: true, sombra: true);
            CriarPrefabArvoreKayKit("ArvoreQueimadaVulcao_G", PacoteKayKit.HalloweenBits,
                "tree_dead_large", null, matKayKit, alturaAlvo: 5.20f, camadaDetalhe: false, comColisor: true, sombra: true);
            feitos += 7;

            // 4. Detalhes pequenos na camada 8 (tora carbonizada ResourceBits + caveira e ossos HalloweenBits)
            CriarPrefabDetalheKayKit("ToraQueimadaVulcao", PacoteKayKit.ResourceBits,
                "Wood_Log_A", null, matKayKit, maiorDimensaoAlvo: 2.20f, camadaDetalhe: true, comColisor: false, sombra: false);
            CriarPrefabDetalheKayKit("CaveiraVulcao", PacoteKayKit.HalloweenBits,
                "skull", null, matKayKit, maiorDimensaoAlvo: 0.44f, camadaDetalhe: true, comColisor: false, sombra: false);
            CriarPrefabDetalheKayKit("OssoVulcao_A", PacoteKayKit.HalloweenBits,
                "bone_A", "skull", matKayKit, maiorDimensaoAlvo: 0.56f, camadaDetalhe: true, comColisor: false, sombra: false);
            CriarPrefabDetalheKayKit("OssoVulcao_B", PacoteKayKit.HalloweenBits,
                "bone_B", "skull", matKayKit, maiorDimensaoAlvo: 0.48f, camadaDetalhe: true, comColisor: false, sombra: false);
            feitos += 4;

            // 5. Escadaria estilizada KayKit (stairs_wide) normalizada para 3,25 x 1,68 x 2,18 m (sobe em +Z, ângulo 37,9° = rampa da cratera!).
            //    Sem colisor: o jogador caminha liso sobre o MeshCollider da rampa da cratera.
            CriarPrefabEscadaVulcaoCC0(matKayKit);
            feitos++;

            // 6. Pórtico/Arco em ruína KayKit (wall_doorway sem porta — vão aberto de verdade!)
            CriarPrefabArcoRuinaVulcaoCC0(matKayKit);
            feitos++;

            // 7. Demais peças de ruína vulcânica KayKit (material único KayKit_Vulcao; entulho pequeno vai para camada 8)
            CriarPrefabKayKitBox("MuroQuebradoVulcao", "wall_broken", matKayKit, new Vector3(4.0f, 3.1f, 1.05f), comColisor: true, sombra: true);
            CriarPrefabKayKitBox("MuroTrincadoVulcao", "wall_cracked", matKayKit, new Vector3(4.0f, 3.4f, 1.05f), comColisor: true, sombra: true);
            CriarPrefabKayKitBox("MuretaVulcao", "wall_half", matKayKit, new Vector3(3.2f, 1.65f, 0.95f), comColisor: true, sombra: true);
            CriarPrefabKayKitBox("PilarDecoradoVulcao", "pillar_decorated", matKayKit, new Vector3(1.12f, 3.85f, 1.12f), comColisor: true, sombra: true);
            CriarPrefabKayKitBox("ColunaVulcao", "column", matKayKit, new Vector3(0.95f, 2.55f, 0.95f), comColisor: true, sombra: true);
            CriarPrefabKayKitUniforme("EntulhoVulcao_G", "rubble_large", matKayKit, 2.45f, comColisor: true, sombra: true, camadaDetalhe: false);
            CriarPrefabKayKitUniforme("EntulhoVulcao_M", "rubble_half", matKayKit, 1.45f, comColisor: false, sombra: false, camadaDetalhe: true);
            feitos += 7;

            return feitos;
        }

        private static void CriarPrefabEscadaVulcaoCC0(Material matKayKit)
        {
            string caminhoFbx = ImportarPacotesKayKit.CaminhoFbx(PacoteKayKit.Dungeon, "stairs_wide");
            GameObject fbx = ImportarPacotesKayKit.CarregarFbx(PacoteKayKit.Dungeon, "stairs_wide");
            bool sobeParaMaisZ = VerificarEscadaSobeMaisZ(caminhoFbx);

            var raiz = new GameObject("EscadaVulcao");
            try
            {
                var container = new GameObject("Malha_Escada");
                container.transform.SetParent(raiz.transform, false);
                GameObject corpo = Object.Instantiate(fbx, container.transform, false);
                corpo.name = "FBX";
                corpo.transform.localPosition = Vector3.zero;
                corpo.transform.localRotation = sobeParaMaisZ ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
                corpo.transform.localScale = Vector3.one;
                AplicarMaterialCC0EmFilhos(corpo, matKayKit, sombra: true);

                Bounds b = LimitesLocais(raiz);
                Vector3 alvo = new Vector3(3.25f, 1.68f, 2.18f);
                float sx = b.size.x > 1e-4f ? alvo.x / b.size.x : 1f;
                float sy = b.size.y > 1e-4f ? alvo.y / b.size.y : 1f;
                float sz = b.size.z > 1e-4f ? alvo.z / b.size.z : 1f;
                container.transform.localScale = new Vector3(sx, sy, sz);

                Bounds b2 = LimitesLocais(raiz);
                container.transform.localPosition = new Vector3(-b2.center.x, -b2.min.y, -b2.center.z);

                LimparFlagsStatic(raiz);
                SalvarPrefabVulcao(raiz, "EscadaVulcao");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static bool VerificarEscadaSobeMaisZ(string caminhoFbx)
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
                float minY = float.MaxValue, maxY = float.MinValue;
                float minZ = float.MaxValue, maxZ = float.MinValue;
                var pontos = new List<Vector3>(256);
                Matrix4x4 inv = fbx.transform.worldToLocalMatrix;
                for (int f = 0; f < filtros.Length; f++)
                {
                    Mesh m = filtros[f].sharedMesh;
                    if (m == null) continue;
                    Matrix4x4 mat = inv * filtros[f].transform.localToWorldMatrix;
                    Vector3[] verts = m.vertices;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        Vector3 p = mat.MultiplyPoint3x4(verts[i]);
                        pontos.Add(p);
                        if (p.y < minY) minY = p.y;
                        if (p.y > maxY) maxY = p.y;
                        if (p.z < minZ) minZ = p.z;
                        if (p.z > maxZ) maxZ = p.z;
                    }
                }
                if (pontos.Count == 0) return true;
                float corteY = minY + (maxY - minY) * 0.72f;
                float centroZ = (minZ + maxZ) * 0.5f;
                float somaZ = 0f;
                int qtd = 0;
                for (int i = 0; i < pontos.Count; i++)
                {
                    if (pontos[i].y >= corteY)
                    {
                        somaZ += pontos[i].z;
                        qtd++;
                    }
                }
                return qtd == 0 || (somaZ / qtd) >= centroZ;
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

        private static void CriarPrefabArcoRuinaVulcaoCC0(Material matKayKit)
        {
            // A5: wall_doorway tem vão aberto de passagem (o antigo wall_arched era parede fechada!).
            GameObject fbxArco = ImportarPacotesKayKit.CarregarFbx(PacoteKayKit.Dungeon, "wall_doorway");
            GameObject fbxPilar = ImportarPacotesKayKit.CarregarFbx(PacoteKayKit.Dungeon, "pillar_decorated");

            var raiz = new GameObject("ArcoRuinaVulcao");
            try
            {
                InstanciarNormalizadoBox(fbxArco, raiz.transform, "Arco_KayKit", matKayKit,
                    new Vector3(4.80f, 4.45f, 1.18f), Vector3.zero, Vector3.zero, sombra: true, removerPortas: true);
                InstanciarNormalizadoBox(fbxPilar, raiz.transform, "PilarEsq_KayKit", matKayKit,
                    new Vector3(1.12f, 4.85f, 1.32f), new Vector3(-2.15f, 0f, 0f), Vector3.zero, sombra: true);
                InstanciarNormalizadoBox(fbxPilar, raiz.transform, "PilarDir_KayKit", matKayKit,
                    new Vector3(1.12f, 4.85f, 1.32f), new Vector3(2.15f, 0f, 0f), Vector3.zero, sombra: true);

                // Colisores só nas ombreiras laterais e verga superior: vão livre x in [-1.55, +1.55], y in [0, 3.10] 100% transitável!
                AdicionarCaixaColisor(raiz, new Vector3(-2.15f, 2.40f, 0f), new Vector3(1.18f, 4.80f, 1.30f));
                AdicionarCaixaColisor(raiz, new Vector3( 2.15f, 2.40f, 0f), new Vector3(1.18f, 4.80f, 1.30f));
                AdicionarCaixaColisor(raiz, new Vector3( 0.00f, 3.95f, 0f), new Vector3(3.40f, 1.10f, 1.18f));

                LimparFlagsStatic(raiz);
                SalvarPrefabVulcao(raiz, "ArcoRuinaVulcao");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static GameObject CarregarFbxKayKitSeguro(PacoteKayKit pacote, string nome, string nomeReserva)
        {
            if (string.IsNullOrEmpty(nomeReserva) || nome == nomeReserva)
                return ImportarPacotesKayKit.CarregarFbx(pacote, nome);

            string caminho = ImportarPacotesKayKit.CaminhoFbx(pacote, nome);
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
            if (fbx != null) return fbx;

            Debug.LogWarning($"{Marca} Modelo {pacote}/{nome} ausente em {caminho}; usando reserva {nomeReserva}.");
            return ImportarPacotesKayKit.CarregarFbx(pacote, nomeReserva);
        }

        private static void CriarPrefabDetalheKayKit(string nomePrefab, PacoteKayKit pacote,
            string nomeFbx, string nomeReserva, Material mat, float maiorDimensaoAlvo,
            bool camadaDetalhe, bool comColisor, bool sombra)
        {
            GameObject fbx = CarregarFbxKayKitSeguro(pacote, nomeFbx, nomeReserva);
            var raiz = new GameObject(nomePrefab);
            try
            {
                GameObject corpo = Object.Instantiate(fbx, raiz.transform, false);
                corpo.name = "Malha_KayKit";
                corpo.transform.localPosition = Vector3.zero;
                corpo.transform.localRotation = Quaternion.identity;
                corpo.transform.localScale = Vector3.one;
                AplicarMaterialCC0EmFilhos(corpo, mat, sombra);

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
                        AdicionarCaixaColisor(raiz, bCol.center, bCol.size * 0.80f);
                }
                if (camadaDetalhe)
                    DefinirCamadaRecursivo(raiz, RaizIlha.CamadaDetalhe);
                LimparFlagsStatic(raiz);
                SalvarPrefabVulcao(raiz, nomePrefab);
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static void CriarPrefabArvoreKayKit(string nomePrefab, PacoteKayKit pacote,
            string nomeFbx, string nomeReserva, Material mat, float alturaAlvo,
            bool camadaDetalhe, bool comColisor, bool sombra)
        {
            GameObject fbx = CarregarFbxKayKitSeguro(pacote, nomeFbx, nomeReserva);
            var raiz = new GameObject(nomePrefab);
            try
            {
                GameObject corpo = Object.Instantiate(fbx, raiz.transform, false);
                corpo.name = "Malha_Arvore";
                corpo.transform.localPosition = Vector3.zero;
                corpo.transform.localRotation = Quaternion.identity;
                corpo.transform.localScale = Vector3.one;
                AplicarMaterialCC0EmFilhos(corpo, mat, sombra);

                Bounds b = LimitesLocais(raiz);
                if (b.size.y > 1e-4f)
                    corpo.transform.localScale = Vector3.one * (alturaAlvo / b.size.y);
                Bounds b2 = LimitesLocais(raiz);
                corpo.transform.localPosition = new Vector3(-b2.center.x, -b2.min.y, -b2.center.z);

                if (comColisor)
                {
                    var cap = raiz.AddComponent<CapsuleCollider>();
                    cap.center = new Vector3(0f, Mathf.Min(1.6f, alturaAlvo * 0.35f), 0f);
                    cap.radius = 0.34f;
                    cap.height = Mathf.Min(3.2f, alturaAlvo * 0.70f);
                }
                if (camadaDetalhe)
                    DefinirCamadaRecursivo(raiz, RaizIlha.CamadaDetalhe);
                LimparFlagsStatic(raiz);
                SalvarPrefabVulcao(raiz, nomePrefab);
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static void DefinirCamadaRecursivo(GameObject raiz, int camada)
        {
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = camada;
        }

        private static void CriarPrefabKayKitBox(string nomePrefab, string arquivoDungeon, Material matKayKit,
            Vector3 tamanhoAlvo, bool comColisor, bool sombra)
        {
            GameObject fbx = ImportarPacotesKayKit.CarregarFbx(PacoteKayKit.Dungeon, arquivoDungeon);
            var raiz = new GameObject(nomePrefab);
            try
            {
                InstanciarNormalizadoBox(fbx, raiz.transform, "Malha_KayKit", matKayKit,
                    tamanhoAlvo, Vector3.zero, Vector3.zero, sombra);
                if (comColisor)
                {
                    Bounds b = LimitesLocais(raiz);
                    if (b.size.sqrMagnitude > 1e-4f)
                        AdicionarCaixaColisor(raiz, b.center, b.size * 0.84f);
                }
                LimparFlagsStatic(raiz);
                SalvarPrefabVulcao(raiz, nomePrefab);
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static void CriarPrefabKayKitUniforme(string nomePrefab, string arquivoDungeon, Material matKayKit,
            float maiorDimensaoAlvo, bool comColisor, bool sombra, bool camadaDetalhe = false)
        {
            GameObject fbx = ImportarPacotesKayKit.CarregarFbx(PacoteKayKit.Dungeon, arquivoDungeon);
            var raiz = new GameObject(nomePrefab);
            try
            {
                GameObject corpo = Object.Instantiate(fbx, raiz.transform, false);
                corpo.name = "Malha_KayKit";
                corpo.transform.localPosition = Vector3.zero;
                corpo.transform.localRotation = Quaternion.identity;
                corpo.transform.localScale = Vector3.one;
                AplicarMaterialCC0EmFilhos(corpo, matKayKit, sombra);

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
                        AdicionarCaixaColisor(raiz, bCol.center, bCol.size * 0.84f);
                }
                if (camadaDetalhe)
                    DefinirCamadaRecursivo(raiz, RaizIlha.CamadaDetalhe);
                LimparFlagsStatic(raiz);
                SalvarPrefabVulcao(raiz, nomePrefab);
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        /// <summary>
        /// M1-06: remove do submesh 0 da Cratera.fbx os componentes conectados pequenos que são as 13 caixas
        /// de degrau soltas e os 2 pares de pilares retos da rampa (+Z), preservando o cone principal caminhável,
        /// os contrafortes, a coroa e todo o submesh 1 (veios de lava).
        /// </summary>
        private static Mesh ExtrairCrateraLimpaSemCaixas(string caminhoFbx)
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
                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
                MeshFilter mf = fbx != null ? fbx.GetComponentInChildren<MeshFilter>(true) : null;
                Mesh orig = mf != null ? mf.sharedMesh : null;
                if (orig == null) return null;

                Vector3[] verts = orig.vertices;
                Vector3[] norms = orig.normals;
                Vector2[] uvs = orig.uv;
                Color[] cores = orig.colors;
                int subCount = Math.Max(1, orig.subMeshCount);
                int[] trisSub0 = orig.GetTriangles(0);
                int numTris0 = trisSub0.Length / 3;

                // Union-Find dos triângulos do submesh 0 por vértices coincidentes (quantizados em 2 mm)
                var paiTri = new int[numTris0];
                for (int t = 0; t < numTris0; t++) paiTri[t] = t;

                int Achar(int x)
                {
                    while (paiTri[x] != x) { paiTri[x] = paiTri[paiTri[x]]; x = paiTri[x]; }
                    return x;
                }
                void Unir(int a, int b)
                {
                    int ra = Achar(a), rb = Achar(b);
                    if (ra != rb) paiTri[ra] = rb;
                }

                var mapaPos = new Dictionary<Vector3Int, int>(verts.Length);
                for (int t = 0; t < numTris0; t++)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 v = verts[trisSub0[t * 3 + k]];
                        var chave = new Vector3Int(
                            Mathf.RoundToInt(v.x * 500f),
                            Mathf.RoundToInt(v.y * 500f),
                            Mathf.RoundToInt(v.z * 500f));
                        if (mapaPos.TryGetValue(chave, out int triAnterior))
                            Unir(t, triAnterior);
                        else
                            mapaPos[chave] = t;
                    }
                }

                // Acumula contagem e centroide de cada componente conectado
                var contagem = new Dictionary<int, int>();
                var somaCentro = new Dictionary<int, Vector3>();
                for (int t = 0; t < numTris0; t++)
                {
                    int r = Achar(t);
                    Vector3 c = (verts[trisSub0[t * 3]] + verts[trisSub0[t * 3 + 1]] + verts[trisSub0[t * 3 + 2]]) * (1f / 3f);
                    contagem.TryGetValue(r, out int q);
                    contagem[r] = q + 1;
                    somaCentro.TryGetValue(r, out Vector3 sc);
                    somaCentro[r] = sc + c;
                }

                // Marca para remoção os componentes pequenos na faixa da rampa (+Z em espaço Unity da Cratera: degraus e pilares)
                Matrix4x4 matParaRaiz = fbx.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                var removerComp = new HashSet<int>();
                foreach (KeyValuePair<int, int> par in contagem)
                {
                    int r = par.Key;
                    int q = par.Value;
                    if (q > 40) continue; // nunca toca o cone principal (> 800 tri)!
                    Vector3 centroLocal = somaCentro[r] / q;
                    Vector3 centroUnity = matParaRaiz.MultiplyPoint3x4(centroLocal);

                    // Em modelar_vulcao.py a rampa e seus 2 pares de pilares ficam estritamente em +Z (z > 16.5 m).
                    float absX = Mathf.Abs(centroUnity.x);
                    bool ehDegrauCaixa = q <= 16 && absX < 4.8f && centroUnity.z > 17.0f && centroUnity.z < 41.0f;
                    bool ehPilarRampa = q <= 36 && absX > 2.4f && absX < 9.2f && centroUnity.z > 16.5f && centroUnity.z < 40.0f;
                    if (ehDegrauCaixa || ehPilarRampa)
                        removerComp.Add(r);
                }

                var novosTris0 = new List<int>(trisSub0.Length);
                for (int t = 0; t < numTris0; t++)
                {
                    if (removerComp.Contains(Achar(t))) continue;
                    novosTris0.Add(trisSub0[t * 3]);
                    novosTris0.Add(trisSub0[t * 3 + 1]);
                    novosTris0.Add(trisSub0[t * 3 + 2]);
                }

                var copia = new Mesh { name = "CrateraLimpa" };
                copia.indexFormat = verts.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                copia.vertices = verts;
                if (norms != null && norms.Length == verts.Length) copia.normals = norms;
                if (uvs != null && uvs.Length == verts.Length) copia.uv = uvs;
                if (cores != null && cores.Length == verts.Length) copia.colors = cores;
                copia.subMeshCount = subCount;
                copia.SetTriangles(novosTris0, 0);
                for (int s = 1; s < subCount; s++)
                    copia.SetTriangles(orig.GetTriangles(s), s);
                copia.RecalculateBounds();

                return SalvarMalhaAssetMultiSubmesh(PastaModelosAssados + "/CrateraLimpa.asset", copia);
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

        private static Mesh CriarMalhaAssadaComCores(string caminhoFbx, string nomeDestino, float tamanhoAlvo,
            Color corSombra, Color corBase, Color corLuz, int semente, bool calorBase)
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
                var uvs = new List<Vector2>(256);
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
                    Vector2[] muv = m.uv;
                    int[] mt = m.triangles;
                    int baseIdx = verts.Count;
                    bool temN = mn != null && mn.Length == mv.Length;
                    bool temUv = muv != null && muv.Length == mv.Length;

                    for (int i = 0; i < mv.Length; i++)
                    {
                        verts.Add(mat.MultiplyPoint3x4(mv[i]));
                        Vector3 n = temN ? matNorm.MultiplyVector(mn[i]) : Vector3.up;
                        norms.Add(n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up);
                        uvs.Add(temUv ? muv[i] : Vector2.zero);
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

                Color corCalor = CorLinear(0xB4, 0x4E, 0x24);

                var cores = new Color[verts.Count];
                for (int i = 0; i < verts.Count; i++)
                {
                    Vector3 p = (verts[i] - centroBase) * escala;
                    verts[i] = p;

                    float hNorm = Mathf.Clamp01(p.y / alturaFinal);
                    float tAo = Mathf.Clamp01(1f - p.y / (alturaFinal * 0.36f)) * 0.38f;
                    float tTopo = Mathf.Clamp01(hNorm * 0.65f + Mathf.Max(0f, norms[i].y) * 0.35f) * 0.54f;

                    Color c = Color.Lerp(corBase, corLuz, tTopo);
                    c = Color.Lerp(c, corSombra, tAo);

                    if (calorBase)
                    {
                        float tCal = Mathf.Clamp01(1f - p.y / (alturaFinal * 0.36f)) * 0.42f;
                        c = Color.Lerp(c, corCalor, tCal);
                    }

                    float h = Mathf.Sin(p.x * 12.9898f + p.y * 78.233f + p.z * 37.719f + semente) * 43758.5453f;
                    float variacao = 0.92f + (h - Mathf.Floor(h)) * 0.16f;
                    cores[i] = new Color(Mathf.Clamp01(c.r * variacao), Mathf.Clamp01(c.g * variacao), Mathf.Clamp01(c.b * variacao), 1f);
                }

                var malha = new Mesh { name = nomeDestino };
                malha.SetVertices(verts);
                malha.SetNormals(norms);
                malha.SetUVs(0, uvs);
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

        private static Mesh CriarMalhaPonteBasaltoNormalizada(string caminhoFbx, string nomeDestino,
            float larguraAlvo, float alturaAlvo, float comprimentoZAlvo, int semente)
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
                var uvs = new List<Vector2>(256);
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
                    Vector2[] muv = m.uv;
                    int[] mt = m.triangles;
                    int baseIdx = verts.Count;
                    bool temN = mn != null && mn.Length == mv.Length;
                    bool temUv = muv != null && muv.Length == mv.Length;

                    for (int i = 0; i < mv.Length; i++)
                    {
                        verts.Add(mat.MultiplyPoint3x4(mv[i]));
                        Vector3 n = temN ? matNorm.MultiplyVector(mn[i]) : Vector3.up;
                        norms.Add(n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up);
                        uvs.Add(temUv ? muv[i] : Vector2.zero);
                    }
                    for (int i = 0; i < mt.Length; i++)
                        tris.Add(baseIdx + mt[i]);
                }

                if (verts.Count == 0)
                    throw new InvalidOperationException($"{Marca} FBX de ponte sem vértices: {caminhoFbx}");

                // Garante que o vão mais longo da ponte cruze ao longo do eixo Z (como os colisores de PonteBasalto).
                Vector3 min = verts[0], max = verts[0];
                for (int i = 1; i < verts.Count; i++) { min = Vector3.Min(min, verts[i]); max = Vector3.Max(max, verts[i]); }
                if ((max.x - min.x) > (max.z - min.z))
                {
                    Quaternion rot = Quaternion.Euler(0f, 90f, 0f);
                    for (int i = 0; i < verts.Count; i++)
                    {
                        verts[i] = rot * verts[i];
                        norms[i] = (rot * norms[i]).normalized;
                    }
                    min = verts[0]; max = verts[0];
                    for (int i = 1; i < verts.Count; i++) { min = Vector3.Min(min, verts[i]); max = Vector3.Max(max, verts[i]); }
                }

                Vector3 dim = max - min;
                float sx = dim.x > 1e-4f ? larguraAlvo / dim.x : 1f;
                float sy = dim.y > 1e-4f ? alturaAlvo / dim.y : 1f;
                float sz = dim.z > 1e-4f ? comprimentoZAlvo / dim.z : 1f;
                Vector3 centroBase = new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);

                Color corSombra = CorLinear(0x3E, 0x3D, 0x46);
                Color corBase = CorLinear(0x62, 0x64, 0x70);
                Color corCinza = CorLinear(0x92, 0x94, 0x9E);
                Color corCalor = CorLinear(0xBE, 0x52, 0x24);

                var cores = new Color[verts.Count];
                for (int i = 0; i < verts.Count; i++)
                {
                    Vector3 d = verts[i] - centroBase;
                    Vector3 p = new Vector3(d.x * sx, d.y * sy, d.z * sz);
                    verts[i] = p;

                    float hNorm = Mathf.Clamp01(p.y / Mathf.Max(0.25f, alturaAlvo));
                    float tTopo = Mathf.Clamp01(hNorm * 0.58f + Mathf.Max(0f, norms[i].y) * 0.42f) * 0.58f;
                    float tCal = Mathf.Clamp01(1f - hNorm * 1.4f) * 0.46f;
                    Color c = Color.Lerp(corBase, corCinza, tTopo);
                    c = Color.Lerp(c, corSombra, (1f - hNorm) * 0.25f);
                    c = Color.Lerp(c, corCalor, tCal);

                    float h = Mathf.Sin(p.x * 12.9898f + p.y * 78.233f + p.z * 37.719f + semente) * 43758.5453f;
                    float variacao = 0.93f + (h - Mathf.Floor(h)) * 0.14f;
                    cores[i] = new Color(Mathf.Clamp01(c.r * variacao), Mathf.Clamp01(c.g * variacao), Mathf.Clamp01(c.b * variacao), 1f);
                }

                var malha = new Mesh { name = nomeDestino };
                malha.SetVertices(verts);
                malha.SetNormals(norms);
                malha.SetUVs(0, uvs);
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

        private static GameObject CarregarFbxObrigatorio(string caminhoFbx)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
            if (fbx == null)
                throw new InvalidOperationException($"{Marca} FBX CC0 ausente: {caminhoFbx}. Rode Jogo > Importar pacotes CC0 (M1).");
            return fbx;
        }

        private static void SalvarPrefabVulcao(GameObject raiz, string nomePrefab)
        {
            string destino = PastaPrefabs + "/" + nomePrefab + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(raiz, destino, out bool ok);
            if (!ok) throw new InvalidOperationException($"{Marca} Falha ao salvar {destino}");
        }

        private static void InstanciarNormalizadoBox(GameObject fbx, Transform pai, string nome, Material mat,
            Vector3 tamanhoAlvo, Vector3 posLocal, Vector3 rotEuler, bool sombra, bool removerPortas = false)
        {
            var container = new GameObject(nome);
            container.transform.SetParent(pai, false);
            container.transform.localPosition = posLocal;
            container.transform.localRotation = Quaternion.Euler(rotEuler);

            GameObject corpo = Object.Instantiate(fbx, container.transform, false);
            corpo.name = "Malha";
            corpo.transform.localPosition = Vector3.zero;
            corpo.transform.localRotation = Quaternion.identity;
            corpo.transform.localScale = Vector3.one;

            if (removerPortas)
            {
                var remover = new List<GameObject>();
                foreach (Transform t in corpo.GetComponentsInChildren<Transform>(true))
                {
                    if (t != corpo.transform &&
                        (t.name.IndexOf("door", StringComparison.OrdinalIgnoreCase) >= 0
                         || t.name.IndexOf("gate", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        remover.Add(t.gameObject);
                    }
                }
                for (int i = 0; i < remover.Count; i++)
                    if (remover[i] != null) Object.DestroyImmediate(remover[i]);
            }

            AplicarMaterialCC0EmFilhos(corpo, mat, sombra);

            Bounds b = LimitesLocais(container);
            float sx = b.size.x > 1e-4f ? tamanhoAlvo.x / b.size.x : 1f;
            float sy = b.size.y > 1e-4f ? tamanhoAlvo.y / b.size.y : 1f;
            float sz = b.size.z > 1e-4f ? tamanhoAlvo.z / b.size.z : 1f;
            corpo.transform.localScale = new Vector3(sx, sy, sz);

            Bounds b2 = LimitesLocais(container);
            corpo.transform.localPosition = new Vector3(-b2.center.x, -b2.min.y, -b2.center.z);
        }

        private static void AplicarMaterialCC0EmFilhos(GameObject corpo, Material mat, bool sombra)
        {
            foreach (Collider c in corpo.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);
            foreach (MeshRenderer r in corpo.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.TryGetComponent(out MeshFilter f);
                int slots = f != null && f.sharedMesh != null && f.sharedMesh.subMeshCount > 0
                    ? f.sharedMesh.subMeshCount : Math.Max(1, r.sharedMaterials.Length);
                Material[] originais = r.sharedMaterials;
                var mats = new Material[slots];
                for (int m = 0; m < slots; m++)
                {
                    Material atual = originais != null && m < originais.Length ? originais[m] : null;
                    mats[m] = EhExcecaoUvKayKit(atual) ? atual : mat;
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
        }

        private static bool EhExcecaoUvKayKit(Material matAtual)
        {
            if (matAtual == null || matAtual.shader == null || matAtual.shader.name != "Jogo/Toon")
                return false;
            Texture tex = matAtual.HasProperty("_BaseMap") ? matAtual.GetTexture("_BaseMap") : null;
            if (tex == null) return false;
            string caminhoTex = AssetDatabase.GetAssetPath(tex);
            return !string.IsNullOrEmpty(caminhoTex)
                && !string.Equals(caminhoTex, ImportarPacotesKayKit.CaminhoAtlas, StringComparison.Ordinal)
                && caminhoTex.StartsWith(ImportarPacotesKayKit.PastaModelos + "/", StringComparison.Ordinal);
        }

        private static Mesh SalvarMalhaAssetMultiSubmesh(string caminho, Mesh origem)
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
            malha.subMeshCount = origem.subMeshCount;
            for (int s = 0; s < origem.subMeshCount; s++)
                malha.SetTriangles(origem.GetTriangles(s), s);
            malha.RecalculateBounds();
            malha.Optimize();
            Object.DestroyImmediate(origem);

            if (existe) EditorUtility.SetDirty(malha);
            else AssetDatabase.CreateAsset(malha, caminho);
            return malha;
        }

        private static void ConfigurarImportadorFbx(string caminhoFbx, bool suavizarOrganico = false)
        {
            var importador = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter;
            if (importador == null) return;

            ModelImporterNormals modoNormais = suavizarOrganico
                ? ModelImporterNormals.Calculate
                : ModelImporterNormals.Import;

            bool mudou = importador.materialImportMode != ModelImporterMaterialImportMode.None
                || importador.importCameras
                || importador.importLights
                || importador.importAnimation
                || importador.animationType != ModelImporterAnimationType.None
                || importador.meshCompression != ModelImporterMeshCompression.Medium
                || importador.addCollider
                || importador.isReadable
                || (suavizarOrganico && (importador.importNormals != modoNormais || Mathf.Abs(importador.normalSmoothingAngle - 52f) > 0.5f));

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
            if (suavizarOrganico)
            {
                importador.importNormals = ModelImporterNormals.Calculate;
                importador.normalSmoothingAngle = 52f;
            }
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
        /// Cria prefabs auxiliares salvos em disco: emissores de partículas macias (M1-09: fumaça cinza-quente
        /// da cratera e jatos de vapor, ≤ 12 partículas por emissor com quad suave e limite de overdraw),
        /// brasas vulcânicas, brilho dos colecionáveis e as 3 relíquias encaixadas nos selos.
        /// </summary>
        private static void CriarPrefabsAuxiliares(Material matCorVertice, Material matKayKit, Material matLavaCratera,
            Material matParticulaSuave, Material matBrilho, Material matRuna)
        {
            CriarPrefabFumacaCratera(matParticulaSuave);
            CriarPrefabVaporSaida(matParticulaSuave);

            // A5: poça/lago de lava para os desníveis do terreno (64 triângulos, UVs radiais + vertex color quente no centro).
            Mesh malhaPocaLava = SalvarMalhaAssetMultiSubmesh(
                PastaModelosAssados + "/PocaLavaVulcao.asset",
                ConstruirMalhaPocaLava("PocaLavaVulcao"));
            SalvarPrefabDeMalha("PocaLavaVulcao", malhaPocaLava, matLavaCratera, sombra: false, recebeSombra: false);

            Mesh malhaBrilho = SalvarMalhaAsset(
                PastaModelosFbx + "/BrilhoEsferaVulcao.asset",
                ConstruirMalhaOctaedro("BrilhoEsferaVulcao", 0.5f));
            SalvarPrefabDeMalha("BrilhoEsferaVulcao", malhaBrilho, matBrilho, sombra: false, recebeSombra: false);
            SalvarPrefabDeMalha("BrasaVulcao", malhaBrilho, matBrilho, sombra: false, recebeSombra: false);

            // FIX-01: relíquias encaixadas nos Selos A, B e C trocadas por modelos CC0 (KayKit RPGTools / ResourceBits / Dungeon),
            // assadas em cor de vértice com o mesmo material emissivo EmissivoRunaVulcao (matRuna, 0 materiais novos) e fallback seguro.
            // Savana — antes: 0,37 x 0,37 x 0,25 m (maior lado 0,37 m); nova: RPGTools/compass_base com maior lado 0,37 m (0%).
            CriarPrefabReliquiaCC0("ArtefatoEncaixado_Savana",
                PacoteKayKit.RPGTools, "compass_base", tamanhoAlvo: 0.37f,
                CorLinear(0xD8, 0x92, 0x1E), CorLinear(0xFF, 0xC4, 0x3A), CorLinear(0xFF, 0xF0, 0x9C),
                semente: 1201, matRuna, ConstruirMalhaReliquiaSavana);

            // Caverna — antes: 0,34 x 0,37 x 0,22 m (maior lado 0,37 m); nova: ResourceBits/Gold_Nugget_Large com maior lado 0,37 m (0%).
            CriarPrefabReliquiaCC0("ArtefatoEncaixado_Caverna",
                PacoteKayKit.ResourceBits, "Gold_Nugget_Large", tamanhoAlvo: 0.37f,
                CorLinear(0x78, 0x52, 0xD8), CorLinear(0x4C, 0xE0, 0xFF), CorLinear(0xB8, 0x7A, 0xFF),
                semente: 1213, matRuna, ConstruirMalhaReliquiaCaverna);

            // Pirata — antes: 0,30 x 0,25 x 0,22 m (maior lado 0,30 m); nova: Dungeon/chest_gold com maior lado 0,30 m (0%).
            CriarPrefabReliquiaCC0("ArtefatoEncaixado_Pirata",
                PacoteKayKit.Dungeon, "chest_gold", tamanhoAlvo: 0.30f,
                CorLinear(0xC8, 0x6A, 0x14), CorLinear(0xFF, 0x96, 0x2A), CorLinear(0xFF, 0xD6, 0x56),
                semente: 1223, matRuna, ConstruirMalhaReliquiaPirata);

            // M1-01 + FIX-01: Altar do Núcleo do Farol montado com peças KayKit Dungeon (topo em y = 1,05 m) e fallback seguro.
            CriarPrefabAltarNucleoCC0(matKayKit, matCorVertice);
        }

        private static void CriarPrefabReliquiaCC0(string nomePrefab, PacoteKayKit pacote, string nomeFbx,
            float tamanhoAlvo, Color corSombra, Color corBase, Color corLuz, int semente,
            Material matRuna, Func<Mesh> criarReserva)
        {
            string caminhoFbx = ImportarPacotesKayKit.CaminhoFbx(pacote, nomeFbx);
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
            if (fbx == null)
            {
                Debug.LogError($"{Marca} FIX-01: modelo {pacote}/{nomeFbx} ausente em {caminhoFbx}; mantendo malha antiga de {nomePrefab} como reserva.");
                SalvarPrefabDeMalha(nomePrefab,
                    SalvarMalhaAsset(PastaModelosFbx + "/" + nomePrefab + ".asset", criarReserva()),
                    matRuna, sombra: false, recebeSombra: false);
                return;
            }

            Mesh malha = SalvarMalhaAssetMultiSubmesh(
                PastaModelosAssados + "/" + nomePrefab + ".asset",
                CriarMalhaAssadaComCores(caminhoFbx, nomePrefab, tamanhoAlvo,
                    corSombra, corBase, corLuz, semente, calorBase: false));
            SalvarPrefabDeMalha(nomePrefab, malha, matRuna, sombra: false, recebeSombra: false);
        }

        /// <summary>
        /// Constrói um disco orgânico de lava (raio nominal 1 m, 2 anéis, 16 setores = 48 triângulos no topo)
        /// com UVs contínuas para <c>Jogo/Lava</c> e cor de vértice mais quente no miolo e crosta nas bordas.
        /// </summary>
        private static Mesh ConstruirMalhaPocaLava(string nome)
        {
            const int lados = 16;
            var verts = new List<Vector3>(1 + lados * 2);
            var norms = new List<Vector3>(1 + lados * 2);
            var uvs = new List<Vector2>(1 + lados * 2);
            var cores = new List<Color>(1 + lados * 2);
            var tris = new List<int>(lados * 3 * 3);

            Color corCentro = CorLinear(0xFF, 0xEC, 0x8A);
            Color corMeio = CorLinear(0xFF, 0x7A, 0x18);
            Color corBorda = CorLinear(0x68, 0x1A, 0x0B);

            verts.Add(new Vector3(0f, 0.08f, 0f));
            norms.Add(Vector3.up);
            uvs.Add(new Vector2(0.5f, 0.5f));
            cores.Add(corCentro);

            for (int anel = 0; anel < 2; anel++)
            {
                float rBase = anel == 0 ? 0.52f : 1.00f;
                float y = anel == 0 ? 0.06f : -0.18f;
                Color corAnel = anel == 0 ? corMeio : corBorda;
                for (int j = 0; j < lados; j++)
                {
                    float ang = j * (Mathf.PI * 2f) / lados;
                    float irreg = 1f + 0.14f * Mathf.Sin(ang * 3f + 0.5f) + 0.08f * Mathf.Cos(ang * 5f - 0.8f);
                    float r = rBase * irreg;
                    float x = Mathf.Cos(ang) * r;
                    float z = Mathf.Sin(ang) * r;
                    verts.Add(new Vector3(x, y, z));
                    norms.Add(Vector3.up);
                    uvs.Add(new Vector2(0.5f + x * 0.45f, 0.5f + z * 0.45f));
                    cores.Add(corAnel);
                }
            }

            // Miolo -> anel 0
            for (int j = 0; j < lados; j++)
            {
                int k = (j + 1) % lados;
                tris.Add(0);
                tris.Add(1 + k);
                tris.Add(1 + j);
            }
            // Anel 0 -> anel 1 (borda descendo na bacia para nunca mostrar fresta)
            int base1 = 1 + lados;
            for (int j = 0; j < lados; j++)
            {
                int k = (j + 1) % lados;
                tris.Add(1 + j);
                tris.Add(1 + k);
                tris.Add(base1 + k);

                tris.Add(1 + j);
                tris.Add(base1 + k);
                tris.Add(base1 + j);
            }

            var malha = new Mesh { name = nome };
            malha.SetVertices(verts);
            malha.SetNormals(norms);
            malha.SetUVs(0, uvs);
            malha.SetColors(cores);
            malha.SetTriangles(tris, 0);
            malha.RecalculateBounds();
            return malha;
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
            bioma.corNeblina = new Color(0.72f, 0.58f, 0.46f, 1f); // M1-03: cinza-âmbar (cinza vulcânica com brilho quente)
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

            // A5: ponto de foto "de dentro" na raiz da ilha (altura de jogador), enquadrando a ponte/rio de lava,
            // o pórtico aberto, a escadaria de subida e a cratera com fumaça (sem parede colada na câmera!).
            CriarPontoFotoDentro(raiz);

            // A2: aquece por cor de vértice as pedras/estruturas vizinhas às tochas acesas ANTES de combinar malhas.
            MontarTochas.AquecerVizinhos(raiz);
            // Garante que suportes/cabos de tochas compartilhem KayKit_Vulcao.mat (mantendo ≤ 4 materiais Jogo/Toon na ilha).
            UnificarMaterialToonDasTochas(raiz, AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesCC0.CaminhoMatKayKitVulcao));

            // M5-01: combina malhas estáticas não-interativas por setor 40×40 m e material (detalhes na camada 8 sem sombra;
            // lava, fumaça, brasas animadas, tochas, válvulas, selos, colecionáveis e recursos permanecem separados).
            CombinadorIlha.CombinarIlha(raizObj, PastaModelosCombinados, "Vulcao", tamanhoSetor: 40f, usarLodNosDetalhes: true, distanciaLodDetalhes: 60f);
            CombinadorIlha.DesligarSombraEmPropsPequenosFora(raizObj, limiteTamanho: 1.6f);

            // Validação: 0 Static, exatamente 2 MeshColliders (Terreno_Vulcao + Cratera) e ≤ 60.000 triângulos.
            ValidarELimparCena(raizObj, out int triangulosTotais, out int meshCollidersTerreno, out int meshCollidersCratera);

            // Salva os lotes filhos desligados para o RaizIlha ligar em lotes sem engasgar (GDD 0.2),
            // mantendo o marcador vazio PontoFotoDentro ativo na raiz.
            for (int i = 0; i < raiz.childCount; i++)
            {
                GameObject filho = raiz.GetChild(i).gameObject;
                if (filho.name != "PontoFotoDentro")
                    filho.SetActive(false);
            }
            raizObj.SetActive(true);

            EditorSceneManager.SaveScene(cena, CaminhoCena);
            Debug.Log($"{Marca} Cena salva em {CaminhoCena}: {triangulosTotais} triângulos (limite {LimiteTriangulos}), " +
                      $"{raiz.childCount} lotes, {meshCollidersTerreno} MeshCollider de terreno + {meshCollidersCratera} da cratera, 0 Static.");
        }

        private static void CriarPontoFotoDentro(Transform raizIlha)
        {
            var ponto = new GameObject("PontoFotoDentro");
            ponto.transform.SetParent(raizIlha, false);
            float yChao = GerarTerrenoVulcao.Altura(-3.6f, -15.0f);
            Vector3 posLocal = new Vector3(-3.6f, yChao + 1.75f, -15.0f);
            Vector3 alvoLocal = new Vector3(0.2f, 6.4f, 10.5f);
            ponto.transform.localPosition = posLocal;
            ponto.transform.localRotation = Quaternion.LookRotation(alvoLocal - posLocal, Vector3.up);
            ponto.transform.localScale = Vector3.one;
        }

        private static void UnificarMaterialToonDasTochas(Transform raizIlha, Material matKayKit)
        {
            if (matKayKit == null) return;
            foreach (MeshRenderer r in raizIlha.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name.IndexOf("Tocha", StringComparison.OrdinalIgnoreCase) < 0
                    && (r.transform.parent == null || r.transform.parent.name.IndexOf("Tocha", StringComparison.OrdinalIgnoreCase) < 0))
                {
                    bool dentroDeTocha = false;
                    for (Transform p = r.transform; p != null && p != raizIlha; p = p.parent)
                    {
                        if (p.name.IndexOf("Tocha", StringComparison.OrdinalIgnoreCase) >= 0) { dentroDeTocha = true; break; }
                    }
                    if (!dentroDeTocha) continue;
                }

                Material[] mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                bool trocou = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && mats[i].shader != null && mats[i].shader.name == "Jogo/Toon" && mats[i] != matKayKit)
                    {
                        mats[i] = matKayKit;
                        trocou = true;
                    }
                }
                if (trocou)
                {
                    r.sharedMaterials = mats;
                    if (PrefabUtility.IsPartOfPrefabInstance(r))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
            }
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

            // Pluma de fumaça vulcânica macia (M1-09: partículas suaves cinza-quente, ≤ 10 partículas, pool fixo).
            InstanciarPrefab(pai, "FumacaCrateraVulcao", "Fumaca_Cratera",
                new Vector3(0f, 11.4f, 17.5f), Vector3.zero, Vector3.one);

            // M1-06: Escadaria e Ruína Monumental CC0 (referência de escala humana legível do mar a 80-120 m,
            // substituindo os antigos degraus e pilares em caixa da Cratera).
            var ruinaSubida = new GameObject("Ruina_EscadariaCratera");
            ruinaSubida.transform.SetParent(pai, false);

            // 1. Pórtico antigo em ruína no pé da subida (z = -2.85, agora com vão aberto wall_doorway e tochas A2!)
            float yBaseSubida = GerarTerrenoVulcao.Altura(0f, -2.8f);
            InstanciarPrefab(ruinaSubida.transform, "ArcoRuinaVulcao", "PorticoCratera_Arco",
                new Vector3(0f, yBaseSubida - 0.12f, -2.85f), Vector3.zero, Vector3.one);
            InstanciarPrefab(ruinaSubida.transform, "MuroQuebradoVulcao", "PorticoCratera_MuroOeste",
                new Vector3(-4.15f, GerarTerrenoVulcao.Altura(-4.15f, -2.2f) - 0.16f, -2.2f), new Vector3(0f, 22f, 0f), 0.92f);
            InstanciarPrefab(ruinaSubida.transform, "MuroQuebradoVulcao", "PorticoCratera_MuroLeste",
                new Vector3( 4.15f, GerarTerrenoVulcao.Altura( 4.15f, -2.2f) - 0.16f, -2.2f), new Vector3(0f, -22f, 0f), 0.92f);
            MontarTochas.InstanciarTochaParede(ruinaSubida.transform,
                new Vector3(-2.15f, yBaseSubida + 2.35f, -3.55f), Quaternion.Euler(0f, 180f, 0f), acesa: true, nome: "PorticoCratera_TochaEsq");
            MontarTochas.InstanciarTochaParede(ruinaSubida.transform,
                new Vector3( 2.15f, yBaseSubida + 2.35f, -3.55f), Quaternion.Euler(0f, 180f, 0f), acesa: true, nome: "PorticoCratera_TochaDir");
            InstanciarPrefab(ruinaSubida.transform, "EntulhoVulcao_G", "PorticoCratera_EntulhoEsq",
                new Vector3(-3.35f, GerarTerrenoVulcao.Altura(-3.35f, -3.7f) - 0.14f, -3.7f), new Vector3(0f, 38f, 0f), 0.95f);
            InstanciarPrefab(ruinaSubida.transform, "EntulhoVulcao_G", "PorticoCratera_EntulhoDir",
                new Vector3( 3.45f, GerarTerrenoVulcao.Altura( 3.45f, -3.6f) - 0.14f, -3.6f), new Vector3(0f, 145f, 0f), 0.90f);

            // 2. 5 lances contínuos de EscadaVulcao (stairs_wide CC0, sem colisor -> anda liso no MeshCollider da rampa!)
            //    Rampa da Cratera: z_mundo vai de -3.34 (y=1.41) até +7.24 (y=9.63), inclinação 37.8°.
            for (int k = 0; k < 5; k++)
            {
                float t = 0.09f + k * 0.185f;
                float zEsc = Mathf.Lerp(-3.15f, 7.05f, t);
                float yEsc = Mathf.Lerp(1.38f, 9.48f, t) - 0.72f;
                InstanciarPrefab(ruinaSubida.transform, "EscadaVulcao", $"EscadaCratera_{k + 1}",
                    new Vector3(0f, yEsc, zEsc), Vector3.zero, Vector3.one);
            }

            // 3. Pilares/colunas em ruína acompanhando a encosta e coroando o mirante superior da cratera
            (string prefab, Vector3 pos, float giro, float escala)[] pilaresSubida =
            {
                ("ColunaVulcao",        new Vector3(-2.45f, 3.85f,  0.45f),  15f, 1.00f),
                ("ColunaVulcao",        new Vector3( 2.45f, 3.85f,  0.45f), -18f, 0.94f),
                ("PilarDecoradoVulcao", new Vector3(-2.55f, 6.25f,  3.60f),  24f, 0.92f),
                ("PilarDecoradoVulcao", new Vector3( 2.55f, 6.25f,  3.60f), -20f, 0.88f),
                ("PilarDecoradoVulcao", new Vector3(-2.85f, 9.25f,  7.55f),  12f, 1.05f),
                ("PilarDecoradoVulcao", new Vector3( 2.85f, 9.25f,  7.55f), -12f, 1.05f),
            };
            for (int i = 0; i < pilaresSubida.Length; i++)
            {
                var p = pilaresSubida[i];
                InstanciarPrefab(ruinaSubida.transform, p.prefab, $"Subida_Pilar_{i + 1}", p.pos, new Vector3(0f, p.giro, 0f), p.escala);
            }
            MontarTochas.InstanciarTochaParede(ruinaSubida.transform,
                new Vector3(-2.85f, 11.45f, 6.95f), Quaternion.Euler(0f, 180f, 0f), acesa: true, nome: "MiranteCratera_TochaEsq");
            MontarTochas.InstanciarTochaParede(ruinaSubida.transform,
                new Vector3( 2.85f, 11.45f, 6.95f), Quaternion.Euler(0f, 180f, 0f), acesa: true, nome: "MiranteCratera_TochaDir");
        }

        private static void MontarRiosDeLavaECalorExtremo(Transform pai)
        {
            // A5: 5 segmentos de rios de lava mais largos e visíveis (RioLava_A/B com Jogo/Lava)
            // alinhados aos canais rebaixados do terreno, mantendo vão livre sob as duas pontes de basalto.
            (string modelo, Vector2 pos, float giroY, Vector3 escala, Vector3 tamCalor)[] rios =
            {
                // 1. Rio principal centro-sul (passa perpendicular sob a PonteBasalto_1 em (0, -10.0)!)
                ("RioLava_A", new Vector2(-0.5f, -10.0f), 123f, new Vector3(1.78f, 2.20f, 1.18f), new Vector3( 7.8f, 4.5f, 14.2f)),
                // 2. Continuação sudeste descendo até perto da praia
                ("RioLava_A", new Vector2( 7.5f, -16.8f), 151f, new Vector3(1.70f, 2.20f, 1.10f), new Vector3( 7.4f, 4.5f, 12.2f)),
                // 3. Nascente noroeste saindo do flanco da cratera até o rio principal
                ("RioLava_A", new Vector2(-7.0f,  -3.2f), 146f, new Vector3(1.66f, 2.20f, 1.10f), new Vector3( 7.2f, 4.5f, 11.6f)),
                // 4. Rio leste (passa perpendicular sob a PonteBasalto_2 em (13.6, -7.5)!)
                ("RioLava_A", new Vector2(13.2f,  -6.5f), 174f, new Vector3(1.68f, 2.20f, 1.34f), new Vector3( 7.6f, 4.5f, 16.2f)),
                // 5. Braço oeste na encosta oeste do vulcão
                ("RioLava_B", new Vector2(-18.4f,  1.0f), 198f, new Vector3(1.52f, 2.20f, 1.34f), new Vector3( 8.4f, 4.5f, 15.6f)),
            };

            for (int i = 0; i < rios.Length; i++)
            {
                var r = rios[i];
                float y = GerarTerrenoVulcao.Altura(r.pos.x, r.pos.y) + 0.18f;
                GameObject rio = InstanciarPrefab(pai, r.modelo, $"RioLava_{i + 1}",
                    new Vector3(r.pos.x, y, r.pos.y), new Vector3(0f, r.giroY, 0f), r.escala);

                // Compensa a escala da malha do rio para manter a caixa de ZonaCalor exata em metros no mundo.
                Vector3 centroCalor = new Vector3(0f, 1.8f / r.escala.y, 0f);
                Vector3 tamanhoCalor = new Vector3(
                    r.tamCalor.x / r.escala.x,
                    r.tamCalor.y / r.escala.y,
                    r.tamCalor.z / r.escala.z);

                // ZonaCalor nível 3 acompanhando cada rio de lava (dano 2/s sem roupa térmica).
                var zona = CriarZonaCalor(rio.transform, $"ZonaCalor_Lava_{i + 1}",
                    centro: centroCalor, tamanho: tamanhoCalor,
                    nivel: 3, esquentaAoMeioDia: false);
                zona.transform.localRotation = Quaternion.identity;
            }

            // A5: 3 poças de lava nos desníveis (Norte-Oeste, Nordeste e Sudoeste), garantindo lava visível do mar em 360°!
            for (int i = 0; i < GerarTerrenoVulcao.PocasLava.Length; i++)
            {
                Vector3 spec = GerarTerrenoVulcao.PocasLava[i];
                float raio = spec.z;
                float yPoca = GerarTerrenoVulcao.Altura(spec.x, spec.y) + 0.30f;
                Vector3 escalaPoca = new Vector3(raio * 1.12f, 1.0f, raio * 0.96f);

                GameObject poca = InstanciarPrefab(pai, "PocaLavaVulcao", $"PocaLava_{i + 1}",
                    new Vector3(spec.x, yPoca, spec.y), new Vector3(0f, i * 67f + 24f, 0f), escalaPoca);

                float diam = raio * 1.85f;
                var zonaPoca = CriarZonaCalor(poca.transform, $"ZonaCalor_PocaLava_{i + 1}",
                    centro: new Vector3(0f, 1.6f, 0f),
                    tamanho: new Vector3(diam / escalaPoca.x, 3.6f, diam / escalaPoca.z),
                    nivel: 3, esquentaAoMeioDia: false);
                zonaPoca.transform.localRotation = Quaternion.identity;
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

            // A1: paredes da Câmara do Núcleo atrás da PortaSelos (enterradas 36% no platô da Praça dos Selos).
            (string modelo, Vector2 pos, float giro, float escala)[] paredesCamara =
            {
                ("RochaVulcanica_B", new Vector2(20.4f, 10.6f),  15f, 1.38f),
                ("RochaVulcanica_B", new Vector2(20.2f, 14.3f),  78f, 1.42f),
                ("RochaVulcanica_B", new Vector2(28.6f, 10.6f), -18f, 1.38f),
                ("RochaVulcanica_B", new Vector2(28.8f, 14.3f), -82f, 1.42f),
                ("RochaVulcanica_B", new Vector2(22.3f, 16.6f), 165f, 1.44f),
                ("RochaVulcanica_B", new Vector2(26.7f, 16.6f), 195f, 1.44f),
                ("RochaVulcanica_A", new Vector2(24.5f, 17.0f), 180f, 1.48f),
                // Estreitamento natural na entrada da Praça dos Selos (emoldura a SaidaVapor_3 em (22.8, +0.8)!)
                ("RochaVulcanica_B", new Vector2(18.4f,  2.1f),  40f, 1.18f),
                ("RochaVulcanica_A", new Vector2(28.0f,  1.2f), -55f, 1.24f),
            };
            for (int i = 0; i < paredesCamara.Length; i++)
            {
                var r = paredesCamara[i];
                ColocarRochaEnterradaEmY(paiNorte, r.modelo, $"RochaCamara_{i + 1:00}", r.pos, yPraca,
                    r.giro, Vector3.one * r.escala, fracaoEnterrar: 0.36f, inclinacaoMax: 3f);
            }

            // A1/A5: afloramentos assimétricos ao redor dos flancos da Cratera e nos promontórios Norte/NO/NE
            // (eliminam completamente a antiga "panqueca" vazia nas vistas ilha-vulcao-00, 01, 03 e 10!).
            (string modelo, Vector2 pos, float giro, Vector3 escala, float enterrar)[] rochasNorteTerreno =
            {
                // Flanco oeste e noroeste da cratera (paredão assimétrico denso)
                ("RochaVulcanica_A", new Vector2(-17.8f, 16.5f),  62f, new Vector3(1.42f, 1.28f, 1.38f), 0.40f),
                ("RochaVulcanica_B", new Vector2(-20.4f, 26.8f), 124f, new Vector3(1.48f, 1.32f, 1.40f), 0.42f),
                ("RochedoVulcao_5",  new Vector2(-24.8f, 20.6f), 148f, new Vector3(1.35f, 1.18f, 1.30f), 0.42f),
                ("RochedoVulcao_2",  new Vector2(-16.2f, 34.4f),  88f, new Vector3(1.40f, 1.22f, 1.35f), 0.41f),

                // Espigão Norte e entorno das duas poças de lava do Norte ((-11.8, 29.8) e (13.4, 27.6))
                ("RochaVulcanica_A", new Vector2( -5.2f, 36.8f), 172f, new Vector3(1.52f, 1.25f, 1.44f), 0.41f),
                ("RochedoVulcao_4",  new Vector2(  2.6f, 38.6f), 214f, new Vector3(1.38f, 1.15f, 1.32f), 0.42f),
                ("RochaVulcanica_C", new Vector2( -8.6f, 34.2f), 142f, new Vector3(1.22f, 1.05f, 1.18f), 0.40f),
                ("RochaVulcanica_B", new Vector2(  9.4f, 35.6f), 205f, new Vector3(1.44f, 1.24f, 1.36f), 0.41f),
                ("RochedoVulcao_1",  new Vector2( 18.8f, 31.8f), 238f, new Vector3(1.36f, 1.20f, 1.30f), 0.42f),
                ("RochaVulcanica_A", new Vector2( 19.6f, 24.4f), 262f, new Vector3(1.34f, 1.16f, 1.28f), 0.40f),
                ("RochedoVulcao_6",  new Vector2( 10.6f, 22.8f), 310f, new Vector3(1.18f, 1.05f, 1.15f), 0.42f),
                ("RochedoVulcao_3",  new Vector2(-14.4f, 24.6f),  35f, new Vector3(1.12f, 1.00f, 1.10f), 0.41f),
            };
            for (int i = 0; i < rochasNorteTerreno.Length; i++)
            {
                var r = rochasNorteTerreno[i];
                ColocarRochaEnterrada(paiNorte, r.modelo, $"RochaNorte_{i + 1:00}", r.pos, r.giro, r.escala,
                    fracaoEnterrar: r.enterrar, raioPegada: 2.2f);

                // Grupo satélite assimétrico: 1 rochedo médio + 2 pedrinhas na camada 8
                float rad = (r.giro + 48f) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                if ((i % 2) == 0)
                {
                    ColocarRochaEnterrada(paiNorte, $"RochedoVulcao_{(i % 6) + 1}", $"RochaNorteSat_{i + 1:00}",
                        r.pos + dir * 3.1f, r.giro + 115f, Vector3.one * 0.62f, fracaoEnterrar: 0.42f, raioPegada: 1.1f);
                }
                ColocarRochaEnterrada(paiNorte, $"PedraDetalheVulcao_{(i % 4) + 1}", $"PedraNorteDetA_{i + 1:00}",
                    r.pos - dir * 2.5f, r.giro + 195f, Vector3.one * (0.95f + (i % 3) * 0.16f), fracaoEnterrar: 0.40f, raioPegada: 0.5f);
                ColocarRochaEnterrada(paiNorte, $"PedraDetalheVulcao_{((i + 2) % 4) + 1}", $"PedraNorteDetB_{i + 1:00}",
                    r.pos + new Vector2(-dir.y, dir.x) * 2.3f, r.giro + 72f, Vector3.one * 0.85f, fracaoEnterrar: 0.42f, raioPegada: 0.45f);
            }

            // M1-06 + A2: ruínas antigas KayKit emoldurando a Praça dos Selos + tochas A2 com partículas!
            InstanciarPrefab(paiNorte, "MuroQuebradoVulcao", "PracaSelos_MuroOeste",
                new Vector3(19.0f, yPraca - 0.12f, 5.8f), new Vector3(0f, 92f, 0f), 0.95f);
            InstanciarPrefab(paiNorte, "MuroQuebradoVulcao", "PracaSelos_MuroLeste",
                new Vector3(29.8f, yPraca - 0.12f, 5.8f), new Vector3(0f, -88f, 0f), 0.95f);
            InstanciarPrefab(paiNorte, "PilarDecoradoVulcao", "PracaSelos_PilarEntradaEsq",
                new Vector3(20.2f, yPraca - 0.10f, 1.8f), new Vector3(0f, 15f, 0f), 0.96f);
            InstanciarPrefab(paiNorte, "PilarDecoradoVulcao", "PracaSelos_PilarEntradaDir",
                new Vector3(26.4f, yPraca - 0.10f, 1.8f), new Vector3(0f, -15f, 0f), 0.96f);
            MontarTochas.InstanciarTochaParede(paiNorte,
                new Vector3(20.2f, yPraca + 2.15f, 1.2f), Quaternion.Euler(0f, 180f, 0f), acesa: true, nome: "PracaSelos_TochaEsq");
            MontarTochas.InstanciarTochaParede(paiNorte,
                new Vector3(26.4f, yPraca + 2.15f, 1.2f), Quaternion.Euler(0f, 180f, 0f), acesa: true, nome: "PracaSelos_TochaDir");
            InstanciarPrefab(paiNorte, "EntulhoVulcao_M", "PracaSelos_Entulho1",
                new Vector3(21.4f, yPraca - 0.04f, 8.2f), new Vector3(0f, 40f, 0f), 0.95f);
            InstanciarPrefab(paiNorte, "EntulhoVulcao_M", "PracaSelos_Entulho2",
                new Vector3(27.8f, yPraca - 0.04f, 8.0f), new Vector3(0f, 210f, 0f), 0.92f);

            // A1: rochas costeiras, corredor da SaidaVapor_1 e afloramentos assimétricos no vale sul/oeste/leste
            // (deixando o corredor visual de PontoFotoDentro (-3.6, -15.0) -> (0.2, 6.4, 10.5) 100% desobstruído!).
            (string modelo, Vector2 pos, float giro, Vector3 escala, float enterrar)[] rochasSul =
            {
                // Emolduram a passagem do Trecho 1 (SaidaVapor_1 em (+6.5, -13.0))
                ("RochaVulcanica_B", new Vector2(  4.5f, -11.6f),  24f, new Vector3(1.02f, 0.96f, 1.00f), 0.39f),
                ("RochaVulcanica_A", new Vector2(  9.8f, -15.4f), -42f, new Vector3(1.16f, 1.06f, 1.12f), 0.40f),

                // Margens oeste da praia e promontório oeste (emoldurando a poça sudoeste (-14.6, -15.4))
                ("RochaVulcanica_A", new Vector2(-19.2f, -15.2f),  32f, new Vector3(1.36f, 1.18f, 1.32f), 0.41f),
                ("RochaVulcanica_B", new Vector2(-23.2f,  -8.2f),  88f, new Vector3(1.44f, 1.24f, 1.38f), 0.42f),
                ("RochaVulcanica_C", new Vector2(-26.4f,   2.8f), 115f, new Vector3(1.34f, 1.15f, 1.28f), 0.41f),
                ("RochaVulcanica_A", new Vector2(-17.8f, -22.2f),  18f, new Vector3(1.28f, 1.12f, 1.24f), 0.40f),
                ("RochaVulcanica_C", new Vector2( -9.4f, -25.4f), -25f, new Vector3(1.18f, 1.02f, 1.14f), 0.41f),

                // Praia sul-leste e costão sob a Praça dos Selos
                ("RochaVulcanica_C", new Vector2(  6.8f, -26.2f),  48f, new Vector3(1.16f, 1.00f, 1.10f), 0.40f),
                ("RochaVulcanica_A", new Vector2( 16.8f, -20.4f), -65f, new Vector3(1.38f, 1.20f, 1.34f), 0.41f),
                ("RochaVulcanica_B", new Vector2( 24.0f, -12.6f), -85f, new Vector3(1.42f, 1.22f, 1.36f), 0.42f),
                ("RochaVulcanica_C", new Vector2( 28.8f,  -4.2f), -110f, new Vector3(1.32f, 1.14f, 1.26f), 0.41f),

                // Afloramentos baixos perto do rio de lava principal (fora do corredor visual)
                ("RochaVulcanica_C", new Vector2( -9.8f,  -6.4f),  72f, new Vector3(1.06f, 0.92f, 1.04f), 0.40f),
                ("RochaVulcanica_C", new Vector2(  6.6f,  -2.4f), 195f, new Vector3(0.98f, 0.88f, 0.96f), 0.40f),
            };

            for (int i = 0; i < rochasSul.Length; i++)
            {
                var r = rochasSul[i];
                ColocarRochaEnterrada(paiSul, r.modelo, $"RochaSul_{i + 1:00}", r.pos, r.giro, r.escala,
                    fracaoEnterrar: r.enterrar, raioPegada: 2.0f);

                float rad = r.giro * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                if ((i % 2) == 0)
                {
                    ColocarRochaEnterrada(paiSul, $"RochedoVulcao_{(i % 6) + 1}", $"PedregulhoSul_{i + 1:00}",
                        r.pos + dir * 2.65f, r.giro + 95f, Vector3.one * 0.56f, fracaoEnterrar: 0.42f, raioPegada: 1.0f);
                    ColocarNoChao(paiSul, "EntulhoVulcao_M", $"EntulhoSul_{i + 1:00}",
                        r.pos - dir * 2.25f, r.giro + 185f, 0.92f, afundar: 0.14f);
                }
                else
                {
                    ColocarRochaEnterrada(paiSul, $"PedraDetalheVulcao_{(i % 4) + 1}", $"PedraSulDet_{i + 1:00}",
                        r.pos + dir * 2.35f, r.giro + 135f, Vector3.one * 1.05f, fracaoEnterrar: 0.40f, raioPegada: 0.5f);
                }
            }

            // A1/A5: grupos costeiros assimétricos quebrando a borda da praia preta nos 4 lados (enterrados 40–44%!)
            (int rockIdx, Vector2 pos, float giro, Vector3 escala)[] gruposCosta =
            {
                (2, new Vector2(-24.4f, -16.8f),  40f, new Vector3(1.34f, 1.12f, 1.28f)),
                (4, new Vector2(-13.0f, -27.4f), 135f, new Vector3(1.18f, 0.98f, 1.14f)),
                (1, new Vector2( 12.8f, -25.8f), 210f, new Vector3(1.24f, 1.04f, 1.20f)),
                (5, new Vector2( 25.6f, -18.2f), 285f, new Vector3(1.38f, 1.16f, 1.32f)),
                (3, new Vector2( 31.2f,   3.5f),  65f, new Vector3(1.32f, 1.10f, 1.26f)),
                (2, new Vector2(-28.4f,  12.4f), 160f, new Vector3(1.40f, 1.18f, 1.34f)),
                (6, new Vector2(-11.4f,  -1.0f),  88f, new Vector3(1.08f, 0.92f, 1.04f)),
                (5, new Vector2(  9.0f,  -1.6f), 245f, new Vector3(1.04f, 0.90f, 1.00f)),
                (1, new Vector2(-27.8f,  23.4f), 118f, new Vector3(1.32f, 1.10f, 1.24f)),
                (4, new Vector2( 25.2f,  23.8f), 255f, new Vector3(1.28f, 1.08f, 1.22f)),
            };
            for (int i = 0; i < gruposCosta.Length; i++)
            {
                var g = gruposCosta[i];
                ColocarRochaEnterrada(paiSul, $"RochedoVulcao_{g.rockIdx}", $"CostaoVulcao_{i + 1:00}",
                    g.pos, g.giro, g.escala, fracaoEnterrar: 0.42f, raioPegada: 1.9f);
                ColocarRochaEnterrada(paiSul, $"RochedoVulcao_{(g.rockIdx % 6) + 1}", $"CostaoPedra_{i + 1:00}",
                    g.pos + new Vector2(2.1f, -1.4f), g.giro + 112f, g.escala * 0.50f, fracaoEnterrar: 0.44f, raioPegada: 0.95f);
                ColocarRochaEnterrada(paiSul, $"PedraDetalheVulcao_{(i % 4) + 1}", $"CostaoDetalhe_{i + 1:00}",
                    g.pos + new Vector2(-1.8f, 1.6f), g.giro + 220f, Vector3.one * 0.95f, fracaoEnterrar: 0.42f, raioPegada: 0.45f);
            }
        }

        private static void MontarDecoracaoECinzas(Transform pai)
        {
            // A7: 22 árvores secas e queimadas (ForestNature Tree_Bare_* + HalloweenBits tree_dead_small/medium/large)
            // distribuídas em grupos assimétricos pelos 4 quadrantes (dando escala real ao vulcão sem bloquear trilhas nem PontoFotoDentro!).
            (string prefab, Vector2 pos, float giro, float escala)[] arvores =
            {
                // Emolduram a vista PontoFotoDentro (-3.6, -15.0) -> (0.2, 6.4, 10.5) pelos lados!
                ("ArvoreSecaVulcao_1A",     new Vector2( -8.2f, -12.6f),  28f, 1.08f),
                ("ArvoreQueimadaVulcao_P",  new Vector2( -9.4f, -14.2f), 145f, 0.96f),
                ("ArvoreSecaVulcao_2A",     new Vector2(  6.2f, -10.2f), 210f, 1.02f),
                ("ArvoreQueimadaVulcao_M",  new Vector2( -7.4f, -21.8f),  76f, 1.05f),
                ("ArvoreSecaVulcao_1B",     new Vector2(  4.8f, -23.4f), 315f, 0.95f),

                // Encosta e promontório Oeste / Noroeste
                ("ArvoreQueimadaVulcao_G",  new Vector2(-20.6f, -11.4f),  44f, 1.06f),
                ("ArvoreSecaVulcao_2B",     new Vector2(-18.2f,  -7.6f), 178f, 1.00f),
                ("ArvoreQueimadaVulcao_P",  new Vector2(-21.8f,  -4.8f), 262f, 1.08f),
                ("ArvoreSecaVulcao_1A",     new Vector2(-24.2f,   9.6f), 112f, 1.10f),
                ("ArvoreQueimadaVulcao_M",  new Vector2(-22.4f,  17.2f), 240f, 1.02f),

                // Quadrante Norte / Norte-Oeste / Norte-Leste (dá escala e quebra a base nas vistas 00, 01, 03, 10!)
                ("ArvoreSecaVulcao_2A",     new Vector2(-17.4f,  31.6f),  52f, 1.04f),
                ("ArvoreQueimadaVulcao_P",  new Vector2(-15.2f,  32.8f), 184f, 0.94f),
                ("ArvoreQueimadaVulcao_G",  new Vector2( -1.8f,  39.4f), 128f, 1.00f),
                ("ArvoreSecaVulcao_1B",     new Vector2(  5.4f,  37.6f), 296f, 1.06f),
                ("ArvoreSecaVulcao_2B",     new Vector2( 16.4f,  32.4f),  18f, 1.02f),
                ("ArvoreQueimadaVulcao_M",  new Vector2( 22.8f,  21.4f), 156f, 0.98f),

                // Quadrante Leste / Sudeste / Praça dos Selos
                ("ArvoreSecaVulcao_1A",     new Vector2( 19.6f, -15.8f),  84f, 1.05f),
                ("ArvoreQueimadaVulcao_P",  new Vector2( 21.4f, -17.4f), 220f, 0.92f),
                ("ArvoreQueimadaVulcao_G",  new Vector2( 27.6f,  -8.4f), 305f, 1.04f),
                ("ArvoreSecaVulcao_2A",     new Vector2( 29.4f,   1.8f),  66f, 0.96f),
                ("ArvoreSecaVulcao_1B",     new Vector2( 17.8f,   8.6f), 192f, 0.94f),
                ("ArvoreQueimadaVulcao_M",  new Vector2( 12.6f, -22.8f), 132f, 0.98f),
            };
            for (int i = 0; i < arvores.Length; i++)
            {
                var a = arvores[i];
                ColocarNoChao(pai, a.prefab, $"ArvoreVulcao_{i + 1:00}", a.pos, a.giro, a.escala, afundar: 0.24f);
            }

            // 11 Arbustos queimados (HalloweenBits tree_dead_small em escala baixa, camada 8, sem sombra)
            (Vector2 pos, float giro, float escala)[] arbustos =
            {
                (new Vector2( -6.2f, -20.4f),  18f, 1.05f),
                (new Vector2( -1.6f, -24.0f), 125f, 0.95f),
                (new Vector2(  4.8f, -21.8f), 210f, 1.10f),
                (new Vector2(-12.2f, -18.5f),  68f, 1.00f),
                (new Vector2(-17.8f, -11.4f), 160f, 1.15f),
                (new Vector2(-14.6f,  -1.8f), 290f, 0.92f),
                (new Vector2( 11.4f, -18.6f),  40f, 1.05f),
                (new Vector2( 18.8f, -10.6f), 145f, 0.96f),
                (new Vector2( 24.5f,  -1.6f), 255f, 1.02f),
                (new Vector2( 19.6f,   7.4f),  82f, 0.90f),
                (new Vector2( -7.8f, -16.0f), 315f, 0.88f),
            };
            for (int i = 0; i < arbustos.Length; i++)
                ColocarNoChao(pai, "ArbustoQueimado", $"ArbustoQueimado_{i + 1:00}", arbustos[i].pos, arbustos[i].giro, arbustos[i].escala, afundar: 0.14f);

            // 6 Caveiras animais branqueadas pelo calor vulcânico (camada 8, sem sombra; storytelling de perigo extremo!).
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
            {
                GameObject cav = ColocarNoChao(pai, "CaveiraAnimal", $"CaveiraAnimal_{i + 1:00}", caveiras[i].pos, caveiras[i].giro, caveiras[i].escala, afundar: 0.04f);
                DefinirCamadaRecursivo(cav, RaizIlha.CamadaDetalhe);
            }

            // A7 + A2: vestígios silenciosos de exploradores anteriores (caveira + ossos HalloweenBits na camada 8 + 2 tochas apagadas no chão)
            (Vector2 pos, float giro)[] vestigios =
            {
                (new Vector2( -6.4f, -19.6f),  42f),
                (new Vector2(  7.8f, -11.6f), 196f),
                (new Vector2( 19.2f,  -0.4f), 285f),
            };
            for (int i = 0; i < vestigios.Length; i++)
            {
                Vector2 p = vestigios[i].pos;
                float g = vestigios[i].giro;
                ColocarNoChao(pai, "CaveiraVulcao", $"VestigioCaveira_{i + 1:00}", p, g, 1.0f, afundar: 0.03f);
                ColocarNoChao(pai, "OssoVulcao_A", $"VestigioOssoA_{i + 1:00}", p + new Vector2(0.55f, 0.30f), g + 48f, 1.0f, afundar: 0.02f);
                ColocarNoChao(pai, "OssoVulcao_B", $"VestigioOssoB_{i + 1:00}", p + new Vector2(-0.42f, 0.45f), g + 132f, 0.95f, afundar: 0.02f);
                if (i < 2)
                {
                    Vector2 pt = p + new Vector2(0.85f, -0.55f);
                    float yt = GerarTerrenoVulcao.Altura(pt.x, pt.y) + 0.03f;
                    MontarTochas.InstanciarTochaApagadaChao(pai, new Vector3(pt.x, yt, pt.y),
                        Quaternion.Euler(0f, g + 25f, 0f), $"TochaApagadaChao_{i + 1:00}");
                }
            }

            // Toras carbonizadas e entulho vulcânico na camada 8 (quebram o chão vazio sem bloquear a câmera!)
            (Vector2 pos, float giro, float escala)[] toras =
            {
                (new Vector2(-6.2f,  -7.2f),  32f, 0.95f),
                (new Vector2( 6.6f,  -5.4f), 148f, 0.90f),
                (new Vector2(-9.6f, -18.8f),  75f, 1.05f),
                (new Vector2( 8.2f, -22.2f), 215f, 1.00f),
                (new Vector2(18.6f, -14.2f), 110f, 0.95f),
                (new Vector2(-18.4f, -4.6f), 290f, 1.02f),
            };
            for (int i = 0; i < toras.Length; i++)
                ColocarNoChao(pai, "ToraQueimadaVulcao", $"ToraQueimada_{i + 1:00}", toras[i].pos, toras[i].giro, toras[i].escala, afundar: 0.08f);

            (Vector2 pos, float giro, float escala)[] entulhos =
            {
                (new Vector2(-5.4f,  -5.8f),  20f, 0.85f),
                (new Vector2( 5.4f,  -3.6f), 115f, 0.88f),
                (new Vector2( 2.2f, -12.8f), 205f, 0.92f),
                (new Vector2(-7.2f, -13.6f), 310f, 0.90f),
                (new Vector2(-1.4f, -21.2f),  55f, 1.00f),
                (new Vector2(14.8f, -13.4f), 170f, 0.95f),
            };
            for (int i = 0; i < entulhos.Length; i++)
                ColocarNoChao(pai, "EntulhoVulcao_M", $"EntulhoVale_{i + 1:00}", entulhos[i].pos, entulhos[i].giro, entulhos[i].escala, afundar: 0.12f);

            // A1/A7: pedregulhos pequenos (ForestNature + Rocha_Vulcao, camada 8) espalhados nas trilhas e margens das poças
            (Vector2 pos, float giro, float escala)[] pedrinhasChao =
            {
                (new Vector2( -1.8f, -17.6f),  15f, 0.92f),
                (new Vector2(  2.6f, -18.8f), 108f, 1.05f),
                (new Vector2( -6.8f, -10.8f), 220f, 0.95f),
                (new Vector2(  4.2f,  -6.8f),  64f, 0.88f),
                (new Vector2(-11.4f, -13.2f), 152f, 1.12f),
                (new Vector2(-16.2f, -12.2f), 288f, 1.02f),
                (new Vector2( -8.8f,  26.8f),  38f, 1.15f),
                (new Vector2(-14.6f,  32.4f), 174f, 1.08f),
                (new Vector2( 10.6f,  29.8f), 245f, 1.10f),
                (new Vector2( 16.2f,  25.4f),  92f, 0.96f),
                (new Vector2( 15.6f,  -3.2f), 312f, 1.00f),
                (new Vector2( 22.2f,  -5.4f), 134f, 0.94f),
            };
            for (int i = 0; i < pedrinhasChao.Length; i++)
            {
                var pd = pedrinhasChao[i];
                ColocarRochaEnterrada(pai, $"PedraDetalheVulcao_{(i % 4) + 1}", $"PedraChao_{i + 1:00}",
                    pd.pos, pd.giro, Vector3.one * pd.escala, fracaoEnterrar: 0.42f, raioPegada: 0.45f);
            }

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

        /// <summary>
        /// A1: posiciona uma pedra/rochedo amostrando o menor nível do terreno sob sua pegada (5 amostras)
        /// e enterrando <paramref name="fracaoEnterrar"/> (35–45%) de sua altura real no solo — elimina
        /// pedras equilibradas na ponta ou flutuando em encostas.
        /// </summary>
        private static GameObject ColocarRochaEnterrada(Transform pai, string nomePrefab, string nomeObjeto,
            Vector2 pos, float giroY, Vector3 escala, float fracaoEnterrar = 0.40f, float raioPegada = 1.6f)
        {
            float yBase = GerarTerrenoVulcao.Altura(pos.x, pos.y);
            if (raioPegada > 0.1f)
            {
                yBase = Mathf.Min(yBase, GerarTerrenoVulcao.Altura(pos.x + raioPegada, pos.y));
                yBase = Mathf.Min(yBase, GerarTerrenoVulcao.Altura(pos.x - raioPegada, pos.y));
                yBase = Mathf.Min(yBase, GerarTerrenoVulcao.Altura(pos.x, pos.y + raioPegada));
                yBase = Mathf.Min(yBase, GerarTerrenoVulcao.Altura(pos.x, pos.y - raioPegada));
            }
            return ColocarRochaEnterradaEmY(pai, nomePrefab, nomeObjeto, pos, yBase, giroY, escala, fracaoEnterrar, inclinacaoMax: 5f);
        }

        private static GameObject ColocarRochaEnterradaEmY(Transform pai, string nomePrefab, string nomeObjeto,
            Vector2 pos, float ySolo, float giroY, Vector3 escala, float fracaoEnterrar, float inclinacaoMax)
        {
            float h = Mathf.Sin(pos.x * 12.9898f + pos.y * 78.233f + giroY * 0.37f) * 43758.5453f;
            float f1 = h - Mathf.Floor(h);
            float h2 = Mathf.Sin(pos.x * 39.346f - pos.y * 11.135f + giroY * 0.71f) * 43758.5453f;
            float f2 = h2 - Mathf.Floor(h2);
            float pitch = (f1 - 0.5f) * 2f * inclinacaoMax;
            float roll = (f2 - 0.5f) * 2f * inclinacaoMax;

            GameObject obj = InstanciarPrefab(pai, nomePrefab, nomeObjeto,
                new Vector3(pos.x, ySolo, pos.y), new Vector3(pitch, giroY, roll), escala);

            Bounds b = LimitesLocais(obj);
            float alturaReal = Mathf.Max(0.4f, b.size.y * Mathf.Abs(escala.y));
            float enterrar = alturaReal * Mathf.Clamp(fracaoEnterrar, 0.35f, 0.45f);
            obj.transform.localPosition = new Vector3(pos.x, ySolo - enterrar, pos.y);
            return obj;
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

                // 2. Saída de vapor + jato de partículas macias + ZonaCalor nível 3 + bloqueio do jato
                GameObject saidaObj = ColocarNoChao(setor.transform, "SaidaVapor", $"SaidaVapor_{i + 1}",
                    s.posSaida, s.giroSaida, escala: 1.10f, afundar: 0.04f);

                GameObject jatoVisual = InstanciarPrefab(
                    saidaObj.transform, "VaporSaidaVulcao", $"VaporAnimado_{i + 1}",
                    PontoSaidaVapor, Vector3.zero, Vector3.one);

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

            if (materiaisToon.Count > 4)
                Debug.LogWarning($"{Marca} Atenção: cena usa {materiaisToon.Count} materiais Jogo/Toon (limite 4).");
            else
                Debug.Log($"{Marca} Materiais Jogo/Toon na cena: {materiaisToon.Count}/4.");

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
            mat.enableInstancing = true;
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
            mat.SetColor("_CorSombra", new Color(0.58f, 0.50f, 0.56f, 1f));
            mat.SetFloat("_Suavidade", 0.08f);
            mat.SetFloat("_BordaForca", 0.14f);
            mat.SetColor("_BordaCor", new Color(1.00f, 0.70f, 0.42f, 1f));
            mat.SetFloat("_RimForca", 0.22f);
            mat.SetFloat("_RimPotencia", 3.4f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material ObterMaterialParticulaSuave()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatParticulaSuave);
            if (mat != null) return mat;

            // Garante a textura/material do P7 caso MontarIlhaVulcao rode antes de MontarEfeitos.
            MontarEfeitos.Montar();
            mat = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatParticulaSuave);
            if (mat != null) return mat;

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
                throw new InvalidOperationException($"{Marca} Shader 'Universal Render Pipeline/Particles/Unlit' não encontrado.");

            mat = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatFumacaFallback);
            if (mat == null)
            {
                mat = new Material(shader) { name = "FumacaVulcao" };
                AssetDatabase.CreateAsset(mat, CaminhoMatFumacaFallback);
            }
            mat.shader = shader;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetColor("_BaseColor", Color.white);
            Texture2D texNuvem = AssetDatabase.LoadAssetAtPath<Texture2D>(CaminhoTexParticulaNuvem);
            if (texNuvem != null) mat.SetTexture("_BaseMap", texNuvem);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void CriarPrefabFumacaCratera(Material matParticulaSuave)
        {
            const int maxParticulas = 10; // ≤ 12 por emissor (M1-09)
            const float taxaBase = 1.15f;

            var raiz = new GameObject("FumacaCrateraVulcao");
            try
            {
                var ps = raiz.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                ParticleSystem.MainModule principal = ps.main;
                principal.loop = true;
                principal.prewarm = true;
                principal.playOnAwake = true;
                principal.duration = 10f;
                principal.startLifetime = new ParticleSystem.MinMaxCurve(7.5f, 9.5f);
                principal.startSpeed = new ParticleSystem.MinMaxCurve(1.9f, 2.6f);
                principal.startSize = new ParticleSystem.MinMaxCurve(5.2f, 7.0f);
                principal.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                principal.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.88f, 0.84f, 0.80f, 0.90f),
                    new Color(1.00f, 0.96f, 0.92f, 1.00f));
                principal.gravityModifier = 0f;
                principal.maxParticles = maxParticulas;
                principal.simulationSpace = ParticleSystemSimulationSpace.Local;

                ParticleSystem.EmissionModule emissao = ps.emission;
                emissao.enabled = true;
                emissao.rateOverTime = taxaBase;

                ParticleSystem.ShapeModule forma = ps.shape;
                forma.enabled = true;
                forma.shapeType = ParticleSystemShapeType.Cone;
                forma.angle = 13f;
                forma.radius = 2.5f;
                forma.rotation = new Vector3(-90f, 0f, 0f);

                // Deriva leve pelo vento: cria coluna inclinada natural e espalha quads para reduzir overdraw.
                ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
                vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.z = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);

                // Cor cinza-quente com leve reflexo térmico da lava na base, dissipando suave no topo.
                ParticleSystem.ColorOverLifetimeModule cor = ps.colorOverLifetime;
                cor.enabled = true;
                var gradiente = new Gradient();
                gradiente.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(0.56f, 0.44f, 0.37f), 0.00f),
                        new GradientColorKey(new Color(0.60f, 0.55f, 0.52f), 0.30f),
                        new GradientColorKey(new Color(0.68f, 0.64f, 0.61f), 0.70f),
                        new GradientColorKey(new Color(0.76f, 0.72f, 0.69f), 1.00f),
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.00f, 0.00f),
                        new GradientAlphaKey(0.54f, 0.15f),
                        new GradientAlphaKey(0.42f, 0.55f),
                        new GradientAlphaKey(0.18f, 0.85f),
                        new GradientAlphaKey(0.00f, 1.00f),
                    });
                cor.color = gradiente;

                ParticleSystem.SizeOverLifetimeModule tamanho = ps.sizeOverLifetime;
                tamanho.enabled = true;
                var curvaTamanho = new AnimationCurve(
                    new Keyframe(0.00f, 0.62f),
                    new Keyframe(0.45f, 1.15f),
                    new Keyframe(1.00f, 1.75f));
                tamanho.size = new ParticleSystem.MinMaxCurve(1f, curvaTamanho);

                ParticleSystem.RotationOverLifetimeModule giro = ps.rotationOverLifetime;
                giro.enabled = true;
                giro.z = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);

                ConfigurarRenderizadorParticulaVulcao(raiz, matParticulaSuave, maxParticleSize: 0.35f);
                ConfigurarEmissorFumaca(raiz, maxParticulas, taxaBase, tempoPreAquecimento: 9.5f,
                    forcaTinturaCeu: 0.38f, brilhoMinimoNoite: 0.42f);

                LimparFlagsStatic(raiz);
                string destino = PastaPrefabs + "/FumacaCrateraVulcao.prefab";
                PrefabUtility.SaveAsPrefabAsset(raiz, destino, out bool ok);
                if (!ok) throw new InvalidOperationException($"{Marca} Falha ao salvar {destino}");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static void CriarPrefabVaporSaida(Material matParticulaSuave)
        {
            const int maxParticulas = 8; // ≤ 12 por emissor (M1-09)
            const float taxaBase = 4.2f;

            var raiz = new GameObject("VaporSaidaVulcao");
            try
            {
                var ps = raiz.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                ParticleSystem.MainModule principal = ps.main;
                principal.loop = true;
                principal.prewarm = true;
                principal.playOnAwake = true;
                principal.duration = 2.5f;
                principal.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 1.9f);
                principal.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 2.5f);
                principal.startSize = new ParticleSystem.MinMaxCurve(0.85f, 1.25f);
                principal.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                principal.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.90f, 0.89f, 0.86f, 0.85f),
                    new Color(0.98f, 0.97f, 0.95f, 0.95f));
                principal.gravityModifier = 0f;
                principal.maxParticles = maxParticulas;
                principal.simulationSpace = ParticleSystemSimulationSpace.Local;

                ParticleSystem.EmissionModule emissao = ps.emission;
                emissao.enabled = true;
                emissao.rateOverTime = taxaBase;

                ParticleSystem.ShapeModule forma = ps.shape;
                forma.enabled = true;
                forma.shapeType = ParticleSystemShapeType.Cone;
                forma.angle = 11f;
                forma.radius = 0.14f;
                forma.rotation = new Vector3(-90f, 0f, 0f);

                ParticleSystem.ColorOverLifetimeModule cor = ps.colorOverLifetime;
                cor.enabled = true;
                var gradiente = new Gradient();
                gradiente.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(0.94f, 0.93f, 0.90f), 0.00f),
                        new GradientColorKey(new Color(0.88f, 0.86f, 0.84f), 1.00f),
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.00f, 0.00f),
                        new GradientAlphaKey(0.58f, 0.15f),
                        new GradientAlphaKey(0.36f, 0.65f),
                        new GradientAlphaKey(0.00f, 1.00f),
                    });
                cor.color = gradiente;

                ParticleSystem.SizeOverLifetimeModule tamanho = ps.sizeOverLifetime;
                tamanho.enabled = true;
                var curvaTamanho = new AnimationCurve(
                    new Keyframe(0.00f, 0.45f),
                    new Keyframe(0.60f, 1.35f),
                    new Keyframe(1.00f, 1.95f));
                tamanho.size = new ParticleSystem.MinMaxCurve(1f, curvaTamanho);

                ParticleSystem.RotationOverLifetimeModule giro = ps.rotationOverLifetime;
                giro.enabled = true;
                giro.z = new ParticleSystem.MinMaxCurve(-0.55f, 0.55f);

                ConfigurarRenderizadorParticulaVulcao(raiz, matParticulaSuave, maxParticleSize: 0.25f);
                ConfigurarEmissorFumaca(raiz, maxParticulas, taxaBase, tempoPreAquecimento: 2.5f,
                    forcaTinturaCeu: 0.28f, brilhoMinimoNoite: 0.48f);

                LimparFlagsStatic(raiz);
                string destino = PastaPrefabs + "/VaporSaidaVulcao.prefab";
                PrefabUtility.SaveAsPrefabAsset(raiz, destino, out bool ok);
                if (!ok) throw new InvalidOperationException($"{Marca} Falha ao salvar {destino}");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static void ConfigurarRenderizadorParticulaVulcao(GameObject objeto, Material material, float maxParticleSize)
        {
            var desenho = objeto.GetComponent<ParticleSystemRenderer>();
            desenho.renderMode = ParticleSystemRenderMode.Billboard;
            desenho.shadowCastingMode = ShadowCastingMode.Off;
            desenho.receiveShadows = false;
            desenho.maxParticleSize = maxParticleSize;
            desenho.sharedMaterial = material;
        }

        private static void ConfigurarEmissorFumaca(GameObject objeto, int maxParticulas, float taxaBase,
            float tempoPreAquecimento, float forcaTinturaCeu, float brilhoMinimoNoite)
        {
            var emissor = objeto.AddComponent<EmissorFumacaVulcao>();
            var so = new SerializedObject(emissor);
            so.FindProperty("maxParticulas").intValue = maxParticulas;
            so.FindProperty("taxaEmissaoBase").floatValue = taxaBase;
            so.FindProperty("tempoPreAquecimento").floatValue = tempoPreAquecimento;
            so.FindProperty("fatorQualidadeMedia").floatValue = 0.85f;
            so.FindProperty("fatorQualidadeBaixa").floatValue = 0.72f;
            so.FindProperty("seguirLuzDoDia").boolValue = true;
            so.FindProperty("forcaTinturaCeu").floatValue = forcaTinturaCeu;
            so.FindProperty("brilhoMinimoNoite").floatValue = brilhoMinimoNoite;
            so.ApplyModifiedPropertiesWithoutUndo();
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
            mat.enableInstancing = true;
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
            mat.enableInstancing = true;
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
