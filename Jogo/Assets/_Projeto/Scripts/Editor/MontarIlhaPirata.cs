using System;
using System.Collections.Generic;
using Jogo.Core;
using Jogo.Interacao;
using Jogo.Itens;
using Jogo.Mundo;
using Jogo.Mundo.Caverna;
using Jogo.Mundo.Pirata;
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
    /// Fase E10 — Ilha Pirata (GDD seções 0.2, 7.2, 8, 23 e 25):
    /// Editor determinístico e compatível com batchmode que gera:
    /// 1. Prefabs em <c>Resources/Modelos/IlhaPirata/</c> a partir dos 34 FBX do Blender
    ///    (CorDeVertice / Jogo/Toon; algas com _ONDULAR; colisores simples transitáveis; fallback placeholder se algum FBX faltar)
    ///    + prefabs auxiliares low-poly salvos em disco (tecido, sucata rara, ouro, diário, roupa térmica, marca de alavanca);
    /// 2. Itens (<c>ItemDefinicao</c> v2 em <c>Resources/Itens/</c>): tecido (se não existir), sucata_rara, ouro,
    ///    diario_capitao, pedaco_mapa_a/b/c, roupa_termica, blueprint_roupa_termica e blueprint_besta;
    ///    Receitas: <c>receita_roupa_termica</c> (precisaBlueprint = true) e marca <c>precisaBlueprint = true</c> em <c>receita_besta</c>;
    /// 3. Terreno em meia-lua (<see cref="GerarTerrenoPirata"/>) com praia clara, colina do forte e BAÍA RASA (2–8 m de fundo),
    ///    e cena aditiva "muda" <c>Cenas/Ilha_Pirata.unity</c> (≤ 60 mil triângulos, 0 Static, 1 MeshCollider de terreno,
    ///    <see cref="RaizIlha"/> com 12 lotes, <c>PontoEstresse</c>, puzzles "O mapa rasgado" e "O cofre do capitão",
    ///    7 colecionáveis com 3 submersos, baú submerso interativo e recursos coletáveis);
    /// 4. <see cref="BiomaDefinicao"/> "pirata" em <c>Resources/Biomas/pirata.asset</c>
    ///    (nível 13, pré-requisitos ["tanque_oxigenio", "nadadeiras"], neblina quente levemente dourada, calor 0);
    /// 5. Inclusão de <c>Ilha_Pirata.unity</c> no <see cref="EditorBuildSettings"/> preservando as demais cenas.
    ///
    /// Uso pelo terminal:
    ///   ferramentas\rodar-no-unity.ps1 -Metodo Jogo.Ferramentas.MontarIlhaPirata.Montar
    /// </summary>
    public static class MontarIlhaPirata
    {
        private const string Marca = "[MontarIlhaPirata]";
        private const string Raiz = "Assets/_Projeto";

        public const string CaminhoCena = Raiz + "/Cenas/Ilha_Pirata.unity";
        private const string PastaModelosFbx = Raiz + "/Modelos/IlhaPirata";
        private const string PastaModelosAssados = PastaModelosFbx + "/Assados";
        private const string PastaModelosTingidos = PastaModelosFbx + "/Tingidas";
        private const string PastaModelosCombinados = PastaModelosFbx + "/Combinados";
        private const string PastaPrefabs = Raiz + "/Resources/Modelos/IlhaPirata";
        private const string PastaMateriais = Raiz + "/Materiais/IlhaPirata";
        private const string PastaItens = Raiz + "/Resources/Itens";
        private const string PastaReceitas = Raiz + "/Resources/Receitas";
        private const string PastaBiomas = Raiz + "/Resources/Biomas";

        private const string CaminhoMatCorVertice = Raiz + "/Materiais/CorDeVertice.mat";
        private const string CaminhoMatTerreno = PastaMateriais + "/TerrenoPirata.mat";
        private const string CaminhoMatAlga = PastaMateriais + "/AlgaPirata.mat";
        private const string CaminhoMatBrilho = PastaMateriais + "/BrilhoPirata.mat";
        private const string CaminhoMatMarca = PastaMateriais + "/MarcaAlavancaPirata.mat";
        private const string CaminhoBioma = PastaBiomas + "/pirata.asset";

        private const int LimiteTriangulos = 60000;
        private const float DistanciaMinimaArbustoGrande = 3.0f;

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

        // Posições de encaixe exatas de ferramentas/blender/modelar_ilha_pirata.py (espaço local Unity).
        private static readonly Vector3 EncaixeCofrePorta = new Vector3(-0.40f, 0.52f, 0.365f);
        private static readonly Vector3 EncaixeCofreDisco1 = new Vector3(0.31f, 0.23f, 0.048f);
        private static readonly Vector3 EncaixeCofreDisco2 = new Vector3(0.31f, 0.00f, 0.048f);
        private static readonly Vector3 EncaixeCofreDisco3 = new Vector3(0.31f, -0.23f, 0.048f);
        private static readonly Vector3 EncaixeAlavancaHaste = new Vector3(0.00f, 0.24f, 0.00f);
        private static readonly Vector3 EncaixeMapaA = new Vector3(-0.32f, 0.855f, 0.00f);
        private static readonly Vector3 EncaixeMapaB = new Vector3(0.00f, 0.855f, 0.00f);
        private static readonly Vector3 EncaixeMapaC = new Vector3(0.32f, 0.855f, 0.00f);
        private static readonly Vector3 EncaixeBauSubTampa = new Vector3(0.00f, 0.42f, -0.28f);

        private enum TipoColisorPrefab
        {
            Nenhum,
            CascoProa,
            CascoPopa,
            MuroReto,
            MuroBrecha,
            ArcoForte,
            TorreOca,
            CaixaAjustada,
            CaixaCofre,
            CaixaAlavanca,
            CaixaMesaMapa,
            CaixaBauSubmerso,
            CapsulaPalmeira,
            CaixaCanhao
        }

        private readonly struct SpecFbx
        {
            public readonly string Nome;
            public readonly TipoColisorPrefab Colisor;
            public readonly bool Sombra;
            public readonly bool UsarAlgaOndulada;

            public SpecFbx(string nome, TipoColisorPrefab colisor, bool sombra = true, bool usarAlgaOndulada = false)
            {
                Nome = nome;
                Colisor = colisor;
                Sombra = sombra;
                UsarAlgaOndulada = usarAlgaOndulada;
            }
        }

        // Todos os 34 FBX de ferramentas/blender/modelar_ilha_pirata.py.
        private static readonly SpecFbx[] ModelosPirata =
        {
            new SpecFbx("NavioNaufragado_Proa", TipoColisorPrefab.CascoProa),
            new SpecFbx("NavioNaufragado_Popa", TipoColisorPrefab.CascoPopa),
            new SpecFbx("RuinaMuro_A", TipoColisorPrefab.MuroReto),
            new SpecFbx("RuinaMuro_B", TipoColisorPrefab.MuroBrecha),
            new SpecFbx("RuinaArco", TipoColisorPrefab.ArcoForte),
            new SpecFbx("TorreForte", TipoColisorPrefab.TorreOca),
            new SpecFbx("CanhaoVelho", TipoColisorPrefab.CaixaCanhao),
            new SpecFbx("Cofre_Corpo", TipoColisorPrefab.CaixaCofre),
            new SpecFbx("Cofre_Porta", TipoColisorPrefab.Nenhum),
            new SpecFbx("Cofre_Disco_1", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("Cofre_Disco_2", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("Cofre_Disco_3", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("Alavanca_Base", TipoColisorPrefab.CaixaAlavanca),
            new SpecFbx("Alavanca_Haste", TipoColisorPrefab.Nenhum),
            new SpecFbx("PedacoMapa_A", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("PedacoMapa_B", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("PedacoMapa_C", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("MesaMapa", TipoColisorPrefab.CaixaMesaMapa),
            new SpecFbx("DestrocoSubmerso_A", TipoColisorPrefab.CaixaAjustada),
            new SpecFbx("DestrocoSubmerso_B", TipoColisorPrefab.CaixaAjustada),
            new SpecFbx("BauSubmerso_Base", TipoColisorPrefab.CaixaBauSubmerso),
            new SpecFbx("BauSubmerso_Tampa", TipoColisorPrefab.Nenhum),
            new SpecFbx("Ancora", TipoColisorPrefab.CaixaAjustada),
            new SpecFbx("Coral_A", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("Coral_B", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("Coral_C", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("Alga_A", TipoColisorPrefab.Nenhum, sombra: false, usarAlgaOndulada: true),
            new SpecFbx("Alga_B", TipoColisorPrefab.Nenhum, sombra: false, usarAlgaOndulada: true),
            new SpecFbx("Concha", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("PalmeiraTorta", TipoColisorPrefab.CapsulaPalmeira),
            new SpecFbx("Caveira", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("BandeiraRasgada", TipoColisorPrefab.Nenhum),
            new SpecFbx("BarrilQuebrado", TipoColisorPrefab.CaixaAjustada),
            new SpecFbx("CordaEnrolada", TipoColisorPrefab.Nenhum, sombra: false),
        };

        [MenuItem("Jogo/Montar Ilha Pirata (E10)", priority = 57)]
        public static void MontarMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Montar();
        }

        /// <summary>Monta prefabs, itens, receitas, terreno, cena Ilha_Pirata.unity, bioma e Build Settings.</summary>
        public static void Montar()
        {
            // Bloco A (A1 + A2 + A7): garante que os modelos CC0/KayKit, materiais do bioma e prefabs de tocha existam.
            ImportarPacotesCC0.GarantirImportados();
            ImportarPacotesKayKit.GarantirImportados();
            MontarTochas.GarantirPrefabs();

            Shader shaderToon = Shader.Find("Jogo/Toon")
                ?? AssetDatabase.LoadAssetAtPath<Shader>(Raiz + "/Shaders/Toon.shader");
            if (shaderToon == null)
                throw new InvalidOperationException($"{Marca} Shader 'Jogo/Toon' não encontrado.");

            Shader shaderEmissivo = Shader.Find("Jogo/Emissivo")
                ?? AssetDatabase.LoadAssetAtPath<Shader>(Raiz + "/Shaders/Emissivo.shader");
            if (shaderEmissivo == null)
                throw new InvalidOperationException($"{Marca} Shader 'Jogo/Emissivo' não encontrado.");

            GarantirPasta(Raiz + "/Cenas");
            GarantirPasta(PastaModelosFbx);
            GarantirPasta(PastaModelosAssados);
            GarantirPasta(PastaModelosTingidos);
            GarantirPasta(PastaPrefabs);
            GarantirPasta(PastaMateriais);
            GarantirPasta(PastaItens);
            GarantirPasta(PastaReceitas);
            GarantirPasta(PastaBiomas);

            // 1. Materiais compartilhados (exatamente 4 materiais Jogo/Toon na ilha:
            //    CorDeVertice [terreno + naufrágio + puzzles + corais/algas], KayKit_Pirata [forte + vegetação + túmulos + mapas + props],
            //    Rocha_Pirata [pedras calcárias claras], Kenney_pirate-kit [palmeiras + cais + canhões + bandeiras]).
            Material matCorVertice = ObterMaterialCorDeVertice(shaderToon);
            ObterMaterialTerreno(shaderToon);
            ObterMaterialAlga(shaderToon);
            Material matKayKit = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesCC0.CaminhoMatKayKitPirata);
            if (matKayKit == null)
                throw new InvalidOperationException($"{Marca} Material ausente: {ImportarPacotesCC0.CaminhoMatKayKitPirata}");
            Material matRocha = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesCC0.CaminhoMatRochaPirata);
            if (matRocha == null)
                throw new InvalidOperationException($"{Marca} Material ausente: {ImportarPacotesCC0.CaminhoMatRochaPirata}");
            Material matKenneyPirate = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesCC0.CaminhoMatKenneyPirate);
            if (matKenneyPirate == null)
                throw new InvalidOperationException($"{Marca} Material ausente: {ImportarPacotesCC0.CaminhoMatKenneyPirate}");

            Material matBrilho = ObterMaterialEmissivo(
                CaminhoMatBrilho, shaderEmissivo, "BrilhoPirata",
                new Color(0.98f, 0.78f, 0.24f, 1f), new Color(1.00f, 0.96f, 0.72f, 1f),
                intensidade: 1.75f, rolagem: new Vector4(0.05f, 0.10f, 1.8f, 1.8f),
                ruidoForca: 0.45f, ruidoEscala: 3.0f, pulsoVel: 1.9f, pulsoAmp: 0.16f, borda: 0.48f);
            Material matMarca = ObterMaterialEmissivo(
                CaminhoMatMarca, shaderEmissivo, "MarcaAlavancaPirata",
                new Color(1.00f, 0.64f, 0.18f, 1f), new Color(1.00f, 0.95f, 0.62f, 1f),
                intensidade: 2.15f, rolagem: new Vector4(0.04f, 0.18f, 2.0f, 2.0f),
                ruidoForca: 0.48f, ruidoEscala: 3.2f, pulsoVel: 2.6f, pulsoAmp: 0.20f, borda: 0.55f);

            // 2. Prefabs base (Ruínas do Forte, Mapas, Caveira, Barris e Palmeiras em KayKit/CC0) + prefabs CC0 extras + auxiliares
            int prefabsFbx = MontarPrefabsPirata(matCorVertice, matKayKit, matKenneyPirate, out int placeholders);
            int prefabsCC0 = CriarPrefabsCC0Pirata(matKayKit, matRocha, matKenneyPirate);
            CriarPrefabsAuxiliares(matCorVertice, matKayKit, matMarca, matBrilho);

            // 3. Itens (v2), Blueprints e Receitas (roupa térmica + besta com precisaBlueprint = true)
            CriarItensEReceitasPirata();

            // 4. Malha do terreno da Ilha Pirata (normais suavizadas + silhueta reforçada)
            GerarTerrenoPirata.Gerar();

            // 5. BiomaDefinicao "pirata"
            CriarBiomaPirata();

            AssetDatabase.SaveAssets();

            // 6. Cena aditiva Ilha_Pirata.unity (usa CorDeVertice no terreno e nas algas para manter 4/4 materiais Jogo/Toon)
            MontarCenaAditiva(matCorVertice, matBrilho);

            // 7. Build Settings (preservando as cenas já existentes)
            AdicionarCenaNaBuild(CaminhoCena);

            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} Concluído: {prefabsFbx} prefabs base (+{placeholders} placeholders) + {prefabsCC0} prefabs CC0 em {PastaPrefabs}, " +
                      $"itens/receitas, bioma {CaminhoBioma} e cena {CaminhoCena}.");
        }

        // ==================== 1. Prefabs dos 34 FBX + CC0 (M1-06 + Bloco A) ====================

        private static int MontarPrefabsPirata(Material matCorVertice,
            Material matKayKit, Material matKenneyPirate, out int placeholders)
        {
            int feitos = 0;
            placeholders = 0;

            for (int i = 0; i < ModelosPirata.Length; i++)
            {
                SpecFbx spec = ModelosPirata[i];

                // M1-06 + Bloco A: peças do Forte, Mapas, Caveira, Palmeiras, Naufrágio/Destroços, Canhão, Bandeira, Barril, Mesa e Corais em CC0/KayKit.
                switch (spec.Nome)
                {
                    case "RuinaMuro_A":
                        CriarPrefabRuinaMuroACC0(matKayKit);
                        feitos++;
                        continue;
                    case "RuinaMuro_B":
                        CriarPrefabRuinaMuroBCC0(matKayKit);
                        feitos++;
                        continue;
                    case "RuinaArco":
                        CriarPrefabRuinaArcoCC0(matKayKit);
                        feitos++;
                        continue;
                    case "TorreForte":
                        CriarPrefabTorreForteCC0(matKayKit);
                        feitos++;
                        continue;
                    case "PedacoMapa_A":
                        CriarPrefabKayKitComTipoColisor(
                            CarregarFbxKayKit(PacoteKayKit.RPGTools, "map", "map_rolled"),
                            "PedacoMapa_A", matKayKit, maiorDimensaoAlvo: 0.34f,
                            TipoColisorPrefab.Nenhum, sombra: false);
                        feitos++;
                        continue;
                    case "PedacoMapa_B":
                        CriarPrefabKayKitComTipoColisor(
                            CarregarFbxKayKit(PacoteKayKit.RPGTools, "map_rolled", "map"),
                            "PedacoMapa_B", matKayKit, maiorDimensaoAlvo: 0.34f,
                            TipoColisorPrefab.Nenhum, sombra: false);
                        feitos++;
                        continue;
                    case "PedacoMapa_C":
                        CriarPrefabKayKitComTipoColisor(
                            CarregarFbxKayKit(PacoteKayKit.RPGTools, "map", "map_empty", "map_rolled"),
                            "PedacoMapa_C", matKayKit, maiorDimensaoAlvo: 0.32f,
                            TipoColisorPrefab.Nenhum, sombra: false);
                        feitos++;
                        continue;
                    case "Caveira":
                        CriarPrefabKayKitComTipoColisor(
                            CarregarFbxKayKit(PacoteKayKit.HalloweenBits, "skull"),
                            "Caveira", matKayKit, maiorDimensaoAlvo: 0.40f,
                            TipoColisorPrefab.Nenhum, sombra: false);
                        feitos++;
                        continue;
                    case "PalmeiraTorta":
                        CriarPrefabPalmeiraCC0("PalmeiraTorta", "palm-detailed-bend", matKenneyPirate, alturaAlvo: 6.8f);
                        feitos++;
                        continue;
                    case "CanhaoVelho":
                        CriarPrefabCC0ComTipoColisor(
                            ImportarPacotesCC0.CaminhoFbxKenneyPirate("cannon-mobile"),
                            "CanhaoVelho", matKenneyPirate, maiorDimensaoAlvo: 1.85f,
                            TipoColisorPrefab.CaixaCanhao, sombra: true);
                        feitos++;
                        continue;
                    case "BandeiraRasgada":
                        CriarPrefabCC0ComTipoColisor(
                            ImportarPacotesCC0.CaminhoFbxKenneyPirate("flag-pirate-high"),
                            "BandeiraRasgada", matKenneyPirate, maiorDimensaoAlvo: 3.35f,
                            TipoColisorPrefab.Nenhum, sombra: true);
                        feitos++;
                        continue;
                    case "BarrilQuebrado":
                        CriarPrefabKayKitComTipoColisor(
                            CarregarFbxKayKit(PacoteKayKit.MedievalHexagon, "barrel"),
                            "BarrilQuebrado", matKayKit, maiorDimensaoAlvo: 0.96f,
                            TipoColisorPrefab.CaixaAjustada, sombra: true);
                        feitos++;
                        continue;
                    case "MesaMapa":
                        CriarPrefabMesaMapaCC0(matKayKit);
                        feitos++;
                        continue;
                    case "DestrocoSubmerso_A":
                        CriarPrefabCC0ComTipoColisor(
                            ImportarPacotesCC0.CaminhoFbxKenneyPirate("ship-wreck"),
                            "DestrocoSubmerso_A", matKenneyPirate, maiorDimensaoAlvo: 5.4f,
                            TipoColisorPrefab.CaixaAjustada, sombra: true);
                        feitos++;
                        continue;
                    case "DestrocoSubmerso_B":
                        CriarPrefabCC0ComTipoColisor(
                            ImportarPacotesCC0.CaminhoFbxKenneyPirate("boat-row-small"),
                            "DestrocoSubmerso_B", matKenneyPirate, maiorDimensaoAlvo: 3.6f,
                            TipoColisorPrefab.CaixaAjustada, sombra: true);
                        feitos++;
                        continue;
                    case "Coral_A":
                        CriarPrefabMalhaAssada(
                            ImportarPacotesCC0.CaminhoFbxKenneyNature("plant_bushDetailed"),
                            "Coral_A", tamanhoAlvo: 1.35f,
                            CorLinear(0xB8, 0x3C, 0x3E), CorLinear(0xF0, 0x6C, 0x62), CorLinear(0xFF, 0x9E, 0x8A),
                            semente: 911, matCorVertice, comColisor: false, sombra: false);
                        feitos++;
                        continue;
                    case "Coral_B":
                        CriarPrefabMalhaAssada(
                            ImportarPacotesCC0.CaminhoFbxKenneyNature("plant_bush"),
                            "Coral_B", tamanhoAlvo: 1.25f,
                            CorLinear(0x6E, 0x38, 0x94), CorLinear(0xAA, 0x64, 0xD8), CorLinear(0xD8, 0x9A, 0xFF),
                            semente: 919, matCorVertice, comColisor: false, sombra: false);
                        feitos++;
                        continue;
                    case "Coral_C":
                        CriarPrefabMalhaAssada(
                            ImportarPacotesCC0.CaminhoFbxKenneyNature("plant_bushLarge"),
                            "Coral_C", tamanhoAlvo: 1.30f,
                            CorLinear(0xB8, 0x7A, 0x20), CorLinear(0xEE, 0xB4, 0x38), CorLinear(0xFF, 0xDF, 0x72),
                            semente: 929, matCorVertice, comColisor: false, sombra: false);
                        feitos++;
                        continue;
                }

                string caminhoFbx = PastaModelosFbx + "/" + spec.Nome + ".fbx";
                Material matUsado = matCorVertice;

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
                            for (int m = 0; m < slots; m++) mats[m] = matUsado;
                            desenho.sharedMaterials = mats;
                            desenho.shadowCastingMode = spec.Sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                            desenho.receiveShadows = true;
                        }
                        feitos++;
                    }
                    else
                    {
                        // Fallback limpo (GDD 24): salva malha placeholder em disco dentro do prefab.
                        Debug.LogWarning($"{Marca} FBX ausente ({caminhoFbx}); salvando placeholder como prefab.");
                        Mesh malhaPh = SalvarMalhaAsset(
                            PastaModelosFbx + "/PH_" + spec.Nome + ".asset",
                            ConstruirMalhaPlaceholder(spec.Nome));
                        var visual = new GameObject("Visual");
                        visual.transform.SetParent(raiz.transform, false);
                        visual.AddComponent<MeshFilter>().sharedMesh = malhaPh;
                        var r = visual.AddComponent<MeshRenderer>();
                        r.sharedMaterial = matUsado;
                        r.shadowCastingMode = spec.Sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                        r.receiveShadows = true;
                        placeholders++;
                    }

                    AplicarColisorSimples(raiz, spec.Colisor);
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

        private static void CriarPrefabRuinaMuroACC0(Material matKayKit)
        {
            // Bloco A7: muralha principal do MedievalHexagon + pilar e entulho para textura e silhueta de forte costeiro.
            GameObject fbxMuro = CarregarFbxKayKit(PacoteKayKit.MedievalHexagon, "wall_straight");
            GameObject fbxPilar = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("pillar"));
            GameObject fbxEntulho = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("rubble_half"));

            var raiz = new GameObject("RuinaMuro_A");
            try
            {
                InstanciarNormalizadoBox(fbxMuro, raiz.transform, "Muro_Hex", matKayKit,
                    new Vector3(4.06f, 3.25f, 1.04f), Vector3.zero, Vector3.zero, sombra: true);
                InstanciarNormalizadoBox(fbxPilar, raiz.transform, "Pilar_KayKit", matKayKit,
                    new Vector3(0.92f, 3.55f, 1.16f), new Vector3(-1.92f, 0f, 0f), Vector3.zero, sombra: true);
                InstanciarNormalizadoBox(fbxEntulho, raiz.transform, "Entulho_KayKit", matKayKit,
                    new Vector3(1.40f, 0.58f, 1.15f), new Vector3(1.10f, -0.04f, 0.52f), new Vector3(0f, 22f, 0f), sombra: false);

                AplicarColisorSimples(raiz, TipoColisorPrefab.MuroReto);
                LimparFlagsStatic(raiz);
                SalvarPrefabPirata(raiz, "RuinaMuro_A");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static void CriarPrefabRuinaMuroBCC0(Material matKayKit)
        {
            // Bloco A7: muro quebrado com grade arrebentada do HalloweenBits na brecha e entulho na base.
            GameObject fbxQuebrado = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("wall_broken"));
            GameObject fbxGradeQuebrada = CarregarFbxKayKitComPrefixo(PacoteKayKit.HalloweenBits, "fence_broken", "fence",
                "fence_pillar_broken", "fence");
            GameObject fbxEntulho = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("rubble_large"));

            var raiz = new GameObject("RuinaMuro_B");
            try
            {
                InstanciarNormalizadoBox(fbxQuebrado, raiz.transform, "MuroQuebrado_KayKit", matKayKit,
                    new Vector3(4.08f, 3.05f, 1.02f), Vector3.zero, Vector3.zero, sombra: true);
                InstanciarNormalizadoBox(fbxGradeQuebrada, raiz.transform, "GradeBrecha_Halloween", matKayKit,
                    new Vector3(1.75f, 1.15f, 0.34f), new Vector3(0f, 0.85f, 0f), Vector3.zero, sombra: false);
                InstanciarNormalizadoBox(fbxEntulho, raiz.transform, "EntulhoBrecha_KayKit", matKayKit,
                    new Vector3(1.80f, 0.72f, 1.35f), new Vector3(0.15f, -0.06f, 0.35f), new Vector3(0f, 15f, 0f), sombra: false);

                AplicarColisorSimples(raiz, TipoColisorPrefab.MuroBrecha);
                LimparFlagsStatic(raiz);
                SalvarPrefabPirata(raiz, "RuinaMuro_B");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static void CriarPrefabRuinaArcoCC0(Material matKayKit)
        {
            // Bloco A7: portal do forte combinando wall_straight_gate (MedievalHexagon) + arch_gate (HalloweenBits)
            // mantendo o vão livre transitável (x in [-1.05, +1.05], y in [0, 2.55]).
            GameObject fbxPortao = CarregarFbxKayKit(PacoteKayKit.MedievalHexagon, "wall_straight_gate", "wall_straight");
            GameObject fbxArco = CarregarFbxKayKit(PacoteKayKit.HalloweenBits, "arch_gate", "arch");
            GameObject fbxEstandarte = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("banner_patternA_red"));

            var raiz = new GameObject("RuinaArco");
            try
            {
                InstanciarNormalizadoBox(fbxPortao, raiz.transform, "PortaoForte_Hex", matKayKit,
                    new Vector3(4.12f, 3.95f, 1.14f), Vector3.zero, Vector3.zero, sombra: true, removerPortas: true);
                InstanciarNormalizadoBox(fbxArco, raiz.transform, "ArcoForte_Halloween", matKayKit,
                    new Vector3(4.24f, 4.35f, 0.86f), new Vector3(0f, 0f, -0.18f), Vector3.zero, sombra: true, removerPortas: true);
                InstanciarNormalizadoBox(fbxEstandarte, raiz.transform, "Estandarte_KayKit", matKayKit,
                    new Vector3(0.75f, 1.55f, 0.22f), new Vector3(-1.82f, 1.65f, -0.68f), new Vector3(0f, 180f, 0f), sombra: false);

                AplicarColisorSimples(raiz, TipoColisorPrefab.ArcoForte);
                LimparFlagsStatic(raiz);
                SalvarPrefabPirata(raiz, "RuinaArco");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static void CriarPrefabTorreForteCC0(Material matKayKit)
        {
            GameObject fbxArco = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("wall_arched"));
            GameObject fbxJanela = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("wall_archedwindow_open"));
            GameObject fbxMuro = CarregarFbxKayKit(PacoteKayKit.MedievalHexagon, "wall_straight");
            GameObject fbxQuebrado = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("wall_broken"));
            GameObject fbxMeio = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("wall_half"));
            GameObject fbxPilar = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("pillar_decorated"));
            GameObject fbxPiso = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("floor_tile_large"));
            GameObject fbxTorreTopo = CarregarFbxKayKitComPrefixo(PacoteKayKit.MedievalHexagon, "building_tower_A", "building_tower",
                "building_tower_B", "building_tower_base");

            var raiz = new GameObject("TorreForte");
            try
            {
                // Piso de lajes de pedra no interior da torre (y = 0..0.14 m)
                InstanciarNormalizadoBox(fbxPiso, raiz.transform, "PisoTorre_KayKit", matKayKit,
                    new Vector3(4.50f, 0.16f, 4.50f), Vector3.zero, Vector3.zero, sombra: false);

                // 1º andar: portal em +Z aberto (para o Cofre do Capitão!), janelas nas laterais e parede forte atrás
                InstanciarNormalizadoBox(fbxArco, raiz.transform, "Frente_Arco", matKayKit,
                    new Vector3(4.40f, 3.65f, 0.88f), new Vector3(0f, 0f, 2.12f), Vector3.zero, sombra: true, removerPortas: true);
                InstanciarNormalizadoBox(fbxMuro, raiz.transform, "Fundo_Muro", matKayKit,
                    new Vector3(4.40f, 3.65f, 0.88f), new Vector3(0f, 0f, -2.12f), Vector3.zero, sombra: true);
                InstanciarNormalizadoBox(fbxJanela, raiz.transform, "LadoOeste", matKayKit,
                    new Vector3(4.40f, 3.65f, 0.88f), new Vector3(-2.12f, 0f, 0f), new Vector3(0f, 90f, 0f), sombra: true);
                InstanciarNormalizadoBox(fbxJanela, raiz.transform, "LadoLeste", matKayKit,
                    new Vector3(4.40f, 3.65f, 0.88f), new Vector3(2.12f, 0f, 0f), new Vector3(0f, 90f, 0f), sombra: true);

                // 2º andar em ruínas + torreão assimétrico MedievalHexagon (silhueta icônica legível a 120 m do mar)
                InstanciarNormalizadoBox(fbxQuebrado, raiz.transform, "TopoFundo", matKayKit,
                    new Vector3(4.40f, 2.35f, 0.86f), new Vector3(0f, 3.55f, -2.12f), Vector3.zero, sombra: true);
                InstanciarNormalizadoBox(fbxQuebrado, raiz.transform, "TopoOeste", matKayKit,
                    new Vector3(4.40f, 2.20f, 0.86f), new Vector3(-2.12f, 3.55f, 0f), new Vector3(0f, 90f, 0f), sombra: true);
                InstanciarNormalizadoBox(fbxMeio, raiz.transform, "TopoFrente", matKayKit,
                    new Vector3(4.40f, 1.85f, 0.86f), new Vector3(0f, 3.55f, 2.12f), Vector3.zero, sombra: true);
                InstanciarNormalizadoBox(fbxMeio, raiz.transform, "TopoLeste", matKayKit,
                    new Vector3(4.40f, 1.75f, 0.86f), new Vector3(2.12f, 3.55f, 0f), new Vector3(0f, 90f, 0f), sombra: true);
                InstanciarNormalizadoBox(fbxTorreTopo, raiz.transform, "TorreaoTopo_Hex", matKayKit,
                    new Vector3(2.50f, 3.40f, 2.50f), new Vector3(-1.35f, 3.55f, -1.35f), new Vector3(0f, 30f, 0f), sombra: true);

                // 4 pilares de canto robustos amarrando a torre
                Vector3[] cantos =
                {
                    new Vector3(-2.15f, 0f, -2.15f),
                    new Vector3( 2.15f, 0f, -2.15f),
                    new Vector3(-2.15f, 0f,  2.15f),
                    new Vector3( 2.15f, 0f,  2.15f),
                };
                for (int c = 0; c < cantos.Length; c++)
                {
                    float altPilar = c < 2 ? 6.05f : 5.45f;
                    InstanciarNormalizadoBox(fbxPilar, raiz.transform, $"PilarCanto_{c + 1}", matKayKit,
                        new Vector3(1.06f, altPilar, 1.06f), cantos[c], Vector3.zero, sombra: true);
                }

                AplicarColisorSimples(raiz, TipoColisorPrefab.TorreOca);
                LimparFlagsStatic(raiz);
                SalvarPrefabPirata(raiz, "TorreForte");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static void CriarPrefabPalmeiraCC0(string nomePrefab, string arquivoKenneyPirate,
            Material matKenneyPirate, float alturaAlvo)
        {
            GameObject fbx = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxKenneyPirate(arquivoKenneyPirate));
            var raiz = new GameObject(nomePrefab);
            try
            {
                InstanciarNormalizadoUniforme(fbx, raiz.transform, "Malha_Kenney", matKenneyPirate, alturaAlvo, sombra: true);
                AplicarColisorSimples(raiz, TipoColisorPrefab.CapsulaPalmeira);
                LimparFlagsStatic(raiz);
                SalvarPrefabPirata(raiz, nomePrefab);
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static int CriarPrefabsCC0Pirata(Material matKayKit, Material matRocha, Material matKenneyPirate)
        {
            int feitos = 0;

            // 1. Bloco A1: 5 Rochedos calcários claros (ForestNature Rock_* + Rocha_Pirata.mat) + 2 pedrinhas de camada 8
            (string nome, string fbx, string alt, float tam)[] rochedos =
            {
                ("RochedoPirata_1", "Rock_3_A_Color1", "Rock_3_B_Color1", 3.4f),
                ("RochedoPirata_2", "Rock_3_D_Color1", "Rock_3_C_Color1", 3.3f),
                ("RochedoPirata_3", "Rock_2_A_Color1", "Rock_2_B_Color1", 3.2f),
                ("RochedoPirata_4", "Rock_2_D_Color1", "Rock_2_C_Color1", 3.0f),
                ("RochedoPirata_5", "Rock_1_A_Color1", "Rock_1_B_Color1", 2.9f),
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
                CarregarFbxKayKit(PacoteKayKit.ForestNature, "Rock_1_D_Color1", "Rock_1_C_Color1"),
                "PedrinhaPirata_1", matRocha, 1.05f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.ForestNature, "Rock_1_G_Color1", "Rock_1_E_Color1"),
                "PedrinhaPirata_2", matRocha, 0.85f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true);
            feitos += 2;

            // 2. Bloco A1 + A7 + A8-04: Folhagem real (ForestNature Bush_*/Grass_* tingidos em verde tropical fundo via TingidorBioma, camada 8, KayKit_Pirata.mat)
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.ForestNature, "Bush_2_C_Color1", "Bush_2_A_Color1", "Bush_1_A_Color1"),
                "ArbustoPirata_P", matKayKit, 1.35f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true,
                tingimento: ModoTingimento.Folhagem, sementeTingimento: 301);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.ForestNature, "Bush_3_A_Color1", "Bush_1_A_Color1", "Bush_2_B_Color1"),
                "ArbustoPirata_M", matKayKit, 1.70f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true,
                tingimento: ModoTingimento.Folhagem, sementeTingimento: 302);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.ForestNature, "Bush_4_A_Color1", "Bush_1_B_Color1", "Bush_2_C_Color1"),
                "ArbustoPirata_G", matKayKit, 2.15f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true,
                tingimento: ModoTingimento.Folhagem, sementeTingimento: 303);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.ForestNature, "Grass_1_A_Color1", "Grass_1_B_Color1"),
                "CapimPirata_CC0", matKayKit, 0.90f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true,
                tingimento: ModoTingimento.Folhagem, sementeTingimento: 311);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.ForestNature, "Grass_2_A_Color1", "Grass_2_B_Color1", "Grass_1_C_Color1"),
                "CapimPirata_B", matKayKit, 0.85f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true,
                tingimento: ModoTingimento.Folhagem, sementeTingimento: 312);
            feitos += 5;

            // 3. Bloco A7: Ruínas extras do Forte (MedievalHexagon + HalloweenBits)
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKitComPrefixo(PacoteKayKit.MedievalHexagon, "wall_corner_A_outside", "wall_corner",
                    "wall_corner_B_outside", "wall_corner_A_inside", "wall_corner_outside"),
                "ForteCantoPirata", matKayKit, 3.6f, TipoColisorPrefab.CaixaAjustada, sombra: true);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKitComPrefixo(PacoteKayKit.MedievalHexagon, "building_tower_B", "building_tower",
                    "building_tower_A", "building_tower_base"),
                "ForteTorreVigia", matKayKit, 5.4f, TipoColisorPrefab.CaixaAjustada, sombra: true);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.MedievalHexagon, "building_destroyed"),
                "ForteRuinaDestruida", matKayKit, 4.2f, TipoColisorPrefab.CaixaAjustada, sombra: true);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKitComPrefixo(PacoteKayKit.HalloweenBits, "fence", "fence",
                    "fence_seperate", "fence_pillar"),
                "ForteGrade_Inteira", matKayKit, 2.4f, TipoColisorPrefab.CaixaAjustada, sombra: true);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKitComPrefixo(PacoteKayKit.HalloweenBits, "fence_broken", "fence",
                    "fence_pillar_broken", "fence"),
                "ForteGrade_Quebrada", matKayKit, 2.2f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.HalloweenBits, "arch", "arch_gate"),
                "ForteArcoCemiterio", matKayKit, 3.4f, TipoColisorPrefab.Nenhum, sombra: true);
            feitos += 6;

            // 4. Bloco A7: Árvore seca decorada (marco único) + Túmulos de náufragos (HalloweenBits)
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.HalloweenBits, "tree_dead_large_decorated", "tree_dead_large"),
                "ArvoreSecaPirata", matKayKit, 5.8f, TipoColisorPrefab.CapsulaPalmeira, sombra: true);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.HalloweenBits, "grave_A"),
                "TumuloPirata_A", matKayKit, 1.65f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.HalloweenBits, "grave_B", "grave_A_destroyed"),
                "TumuloPirata_B", matKayKit, 1.65f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.HalloweenBits, "gravestone"),
                "LapidePirata", matKayKit, 1.15f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.HalloweenBits, "gravemarker_A"),
                "MarcoTumulo_A", matKayKit, 1.05f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.HalloweenBits, "gravemarker_B"),
                "MarcoTumulo_B", matKayKit, 1.00f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.HalloweenBits, "post_skull", "skull"),
                "PosteCaveiraPirata", matKayKit, 1.95f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true);
            feitos += 7;

            // 5. Palmeira reta extra + Cais quebrado + Barco a remo (Kenney Pirate Kit, material único Kenney_pirate-kit)
            CriarPrefabPalmeiraCC0("PalmeiraRetaPirata", "palm-detailed-straight", matKenneyPirate, alturaAlvo: 6.2f);
            CriarPrefabCaisCaminhavel("CaisGrandePirata", "structure-platform-dock", matKenneyPirate, larguraAlvo: 4.1f);
            CriarPrefabCaisCaminhavel("CaisPequenoPirata", "structure-platform-dock-small", matKenneyPirate, larguraAlvo: 3.1f);
            CriarPrefabCC0Simples(ImportarPacotesCC0.CaminhoFbxKenneyPirate("structure-roof"), "AbrigoCaisPirata", matKenneyPirate, 4.2f, comColisor: false, sombra: true);
            CriarPrefabCC0Simples(ImportarPacotesCC0.CaminhoFbxKenneyPirate("boat-row-small"), "BarcoRemoPirata", matKenneyPirate, 3.1f, comColisor: true, sombra: true);
            feitos += 5;

            // 6. Escada, entulho, pilares (Dungeon) + barris, caixotes e sacos (MedievalHexagon) -> material único KayKit_Pirata
            CriarPrefabCC0Simples(ImportarPacotesCC0.CaminhoFbxDungeon("stairs_wide"), "EscadaFortePirata", matKayKit, 3.8f, comColisor: false, sombra: true);
            CriarPrefabCC0Simples(ImportarPacotesCC0.CaminhoFbxDungeon("wall_half"), "MuretaFortePirata", matKayKit, 3.0f, comColisor: true, sombra: true);
            CriarPrefabCC0Simples(ImportarPacotesCC0.CaminhoFbxDungeon("pillar_decorated"), "PilarFortePirata", matKayKit, 3.2f, comColisor: true, sombra: true);
            CriarPrefabCC0Simples(ImportarPacotesCC0.CaminhoFbxDungeon("rubble_large"), "EntulhoForte_G", matKayKit, 2.3f, comColisor: true, sombra: true);
            CriarPrefabCC0Simples(ImportarPacotesCC0.CaminhoFbxDungeon("rubble_half"), "EntulhoForte_M", matKayKit, 1.4f, comColisor: false, sombra: false);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.MedievalHexagon, "barrel"),
                "BarrilPirataCC0", matKayKit, 1.02f, TipoColisorPrefab.CaixaAjustada, sombra: true);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKitComPrefixo(PacoteKayKit.MedievalHexagon, "crate_A_big", "crate",
                    "crate_B_big", "crate_A_small", "crates_A"),
                "CaixotesPirataCC0", matKayKit, 1.25f, TipoColisorPrefab.CaixaAjustada, sombra: true);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKitComPrefixo(PacoteKayKit.MedievalHexagon, "crate_B_small", "crate",
                    "crate_A_small", "crate_A_big"),
                "CaixotePequenoPirata", matKayKit, 0.85f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true);
            CriarPrefabKayKitComTipoColisor(
                CarregarFbxKayKit(PacoteKayKit.MedievalHexagon, "sack"),
                "SacoPirataCC0", matKayKit, 0.78f, TipoColisorPrefab.Nenhum, sombra: false, camadaDetalhe: true);
            feitos += 9;

            return feitos;
        }

        private static GameObject CarregarFbxKayKit(PacoteKayKit pacote, string nomePreferido, params string[] alternativas)
        {
            return CarregarFbxKayKitComPrefixo(pacote, nomePreferido, prefixoBusca: null, alternativas);
        }

        private static GameObject CarregarFbxKayKitComPrefixo(PacoteKayKit pacote, string nomePreferido, string prefixoBusca,
            params string[] alternativas)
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
            if (!string.IsNullOrEmpty(prefixoBusca))
            {
                string pastaPacote = $"Assets/_Projeto/Modelos/KayKit/{pacote}";
                if (AssetDatabase.IsValidFolder(pastaPacote))
                {
                    string[] guids = AssetDatabase.FindAssets("t:Model", new[] { pastaPacote });
                    for (int i = 0; i < guids.Length; i++)
                    {
                        string caminho = AssetDatabase.GUIDToAssetPath(guids[i]);
                        string nomeArq = System.IO.Path.GetFileNameWithoutExtension(caminho);
                        if (nomeArq.StartsWith(prefixoBusca, StringComparison.OrdinalIgnoreCase))
                        {
                            fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
                            if (fbx != null)
                            {
                                Debug.LogWarning($"{Marca} Modelo '{nomePreferido}' ausente em {pacote}; usando '{nomeArq}' encontrado por prefixo.");
                                return fbx;
                            }
                        }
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
                InstanciarNormalizadoUniforme(fbx, raiz.transform, "Malha_KayKit", mat, maiorDimensaoAlvo, sombra,
                    tingimento, nomePrefab, sementeTingimento);
                AplicarColisorSimples(raiz, tipoColisor);
                if (camadaDetalhe)
                    MarcarCamadaDetalhe(raiz);
                LimparFlagsStatic(raiz);
                SalvarPrefabPirata(raiz, nomePrefab);
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static void MarcarCamadaDetalhe(GameObject raiz)
        {
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = RaizIlha.CamadaDetalhe;
        }

        private static void CriarPrefabCaisCaminhavel(string nomePrefab, string arquivoKenneyPirate, Material mat, float larguraAlvo)
        {
            GameObject fbx = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxKenneyPirate(arquivoKenneyPirate));
            var raiz = new GameObject(nomePrefab);
            try
            {
                InstanciarNormalizadoUniforme(fbx, raiz.transform, "Malha_Cais", mat, larguraAlvo, sombra: true);
                Bounds b = LimitesLocais(raiz);
                // Colisor plano no tablado superior do cais para o jogador caminhar por cima sem tropeçar!
                AdicionarCaixaColisor(raiz,
                    new Vector3(b.center.x, b.max.y - 0.14f, b.center.z),
                    new Vector3(b.size.x * 0.94f, 0.28f, b.size.z * 0.94f));
                LimparFlagsStatic(raiz);
                SalvarPrefabPirata(raiz, nomePrefab);
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static void CriarPrefabCC0Simples(string caminhoFbx, string nomePrefab, Material mat,
            float maiorDimensaoAlvo, bool comColisor, bool sombra)
        {
            CriarPrefabCC0ComTipoColisor(caminhoFbx, nomePrefab, mat, maiorDimensaoAlvo,
                comColisor ? TipoColisorPrefab.CaixaAjustada : TipoColisorPrefab.Nenhum, sombra);
        }

        private static void CriarPrefabCC0ComTipoColisor(string caminhoFbx, string nomePrefab, Material mat,
            float maiorDimensaoAlvo, TipoColisorPrefab tipoColisor, bool sombra)
        {
            GameObject fbx = CarregarFbxObrigatorio(caminhoFbx);
            var raiz = new GameObject(nomePrefab);
            try
            {
                InstanciarNormalizadoUniforme(fbx, raiz.transform, "Malha_CC0", mat, maiorDimensaoAlvo, sombra);
                AplicarColisorSimples(raiz, tipoColisor);
                LimparFlagsStatic(raiz);
                SalvarPrefabPirata(raiz, nomePrefab);
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        /// <summary>
        /// M1-01: MesaMapa usando <c>table_medium.fbx</c> do KayKit Dungeon normalizada com tampo EXATAMENTE em
        /// y = 0,855 m para os 3 encaixes (<see cref="EncaixeMapaA"/>, B e C) pousarem perfeitamente sobre a mesa.
        /// </summary>
        private static void CriarPrefabMesaMapaCC0(Material matKayKit)
        {
            GameObject fbxMesa = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("table_medium"));
            var raiz = new GameObject("MesaMapa");
            try
            {
                InstanciarNormalizadoBox(fbxMesa, raiz.transform, "Mesa_KayKit", matKayKit,
                    new Vector3(1.64f, 0.855f, 0.96f), Vector3.zero, Vector3.zero, sombra: true);
                AplicarColisorSimples(raiz, TipoColisorPrefab.CaixaMesaMapa);
                LimparFlagsStatic(raiz);
                SalvarPrefabPirata(raiz, "MesaMapa");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static GameObject CarregarFbxObrigatorio(string caminhoFbx)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
            if (fbx == null)
                throw new InvalidOperationException($"{Marca} FBX CC0 ausente: {caminhoFbx}. Rode Jogo > Importar pacotes CC0 (M1).");
            return fbx;
        }

        private static void SalvarPrefabPirata(GameObject raiz, string nomePrefab)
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
                RemoverSubobjetosPorta(corpo);

            AplicarMaterialCC0EmFilhos(corpo, mat, sombra);

            Bounds b = LimitesLocais(container);
            float sx = b.size.x > 1e-4f ? tamanhoAlvo.x / b.size.x : 1f;
            float sy = b.size.y > 1e-4f ? tamanhoAlvo.y / b.size.y : 1f;
            float sz = b.size.z > 1e-4f ? tamanhoAlvo.z / b.size.z : 1f;
            corpo.transform.localScale = new Vector3(sx, sy, sz);

            Bounds b2 = LimitesLocais(container);
            corpo.transform.localPosition = new Vector3(-b2.center.x, -b2.min.y, -b2.center.z);
        }

        private static void InstanciarNormalizadoUniforme(GameObject fbx, Transform pai, string nome, Material mat,
            float maiorDimensaoAlvo, bool sombra,
            ModoTingimento tingimento = ModoTingimento.Nenhum, string nomePrefabTingido = null, int sementeTingimento = 0)
        {
            GameObject corpo = Object.Instantiate(fbx, pai, false);
            corpo.name = nome;
            corpo.transform.localPosition = Vector3.zero;
            corpo.transform.localRotation = Quaternion.identity;
            corpo.transform.localScale = Vector3.one;

            if (tingimento != ModoTingimento.Nenhum)
            {
                MeshRenderer[] renderers = corpo.GetComponentsInChildren<MeshRenderer>(true);
                string baseNome = string.IsNullOrEmpty(nomePrefabTingido) ? nome : nomePrefabTingido;
                int idxMalha = 0;
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (!renderers[i].TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null) continue;
                    string sufixo = renderers.Length > 1 ? $"_{idxMalha}" : string.Empty;
                    string caminhoAsset = $"{PastaModelosTingidos}/{baseNome}{sufixo}.asset";
                    mf.sharedMesh = tingimento == ModoTingimento.Folhagem
                        ? TingidorBioma.AssarFolhagem(mf.sharedMesh, TingidorBioma.Bioma.Pirata, caminhoAsset, sementeTingimento + idxMalha * 17)
                        : TingidorBioma.AssarMadeiraSeca(mf.sharedMesh, TingidorBioma.Bioma.Pirata, caminhoAsset, sementeTingimento + idxMalha * 17);
                    idxMalha++;
                }
            }

            AplicarMaterialCC0EmFilhos(corpo, mat, sombra);

            Bounds b = LimitesLocais(pai.gameObject);
            float maior = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (maior > 1e-4f)
                corpo.transform.localScale = Vector3.one * (maiorDimensaoAlvo / maior);

            Bounds b2 = LimitesLocais(pai.gameObject);
            corpo.transform.localPosition = new Vector3(-b2.center.x, -b2.min.y, -b2.center.z);
        }

        private static void RemoverSubobjetosPorta(GameObject corpo)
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

        private static void CriarPrefabMalhaAssada(string caminhoFbx, string nomePrefab, float tamanhoAlvo,
            Color corSombra, Color corBase, Color corLuz, int semente, Material matCorVertice,
            bool comColisor, bool sombra)
        {
            Mesh malha = ExtrairMalhaNormalizadaComCor(caminhoFbx, nomePrefab, tamanhoAlvo, corSombra, corBase, corLuz, semente);
            Mesh malhaAsset = SalvarMalhaAsset(PastaModelosAssados + "/" + nomePrefab + ".asset", malha);

            var raiz = new GameObject(nomePrefab);
            try
            {
                raiz.AddComponent<MeshFilter>().sharedMesh = malhaAsset;
                var r = raiz.AddComponent<MeshRenderer>();
                r.sharedMaterial = matCorVertice;
                r.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;

                if (comColisor)
                {
                    Bounds b = malhaAsset.bounds;
                    AdicionarCaixaColisor(raiz, b.center, b.size * 0.80f);
                }

                LimparFlagsStatic(raiz);
                SalvarPrefabPirata(raiz, nomePrefab);
            }
            finally { Object.DestroyImmediate(raiz); }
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
                    float tAo = Mathf.Clamp01(1f - p.y / (alturaFinal * 0.36f)) * 0.56f;
                    float tLuz = Mathf.Clamp01(hNorm * 0.72f + Mathf.Max(0f, norms[i].y) * 0.28f) * 0.50f;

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
                case TipoColisorPrefab.CascoProa:
                    // Deixa a seção partida (z = 0) e o rombo lateral de estibordo abertos para entrar andando!
                    AdicionarCaixaColisorFilho(raiz, "Col_Piso", new Vector3(0.00f, 0.80f, 3.60f), new Vector3(4.10f, 0.30f, 7.40f), new Vector3(-4f, 0f, 14f));
                    AdicionarCaixaColisorFilho(raiz, "Col_RampaEntrada", new Vector3(0.00f, 0.45f, -0.35f), new Vector3(3.40f, 0.24f, 1.40f), new Vector3(-16f, 0f, 10f));
                    AdicionarCaixaColisorFilho(raiz, "Col_ParedeBombordo", new Vector3(-2.65f, 2.05f, 3.80f), new Vector3(0.45f, 2.50f, 7.60f), new Vector3(-4f, 0f, 14f));
                    AdicionarCaixaColisorFilho(raiz, "Col_ParedeEstibordoFrente", new Vector3(2.00f, 2.40f, 6.20f), new Vector3(0.45f, 2.50f, 4.40f), new Vector3(-4f, 0f, 14f));
                    AdicionarCaixaColisorFilho(raiz, "Col_Bico", new Vector3(0.00f, 2.40f, 8.70f), new Vector3(1.80f, 3.20f, 1.30f), new Vector3(-4f, 0f, 14f));
                    break;

                case TipoColisorPrefab.CascoPopa:
                    // Seção partida (z = 0) aberta + interior da cabine caminhável até o Diário do Capitão!
                    AdicionarCaixaColisorFilho(raiz, "Col_Piso", new Vector3(0.00f, 0.85f, -4.10f), new Vector3(4.10f, 0.30f, 8.20f), new Vector3(4f, 0f, -15f));
                    AdicionarCaixaColisorFilho(raiz, "Col_RampaEntrada", new Vector3(0.00f, 0.46f, 0.35f), new Vector3(3.40f, 0.24f, 1.40f), new Vector3(16f, 0f, -10f));
                    AdicionarCaixaColisorFilho(raiz, "Col_ParedeEstibordo", new Vector3(2.65f, 2.15f, -4.20f), new Vector3(0.45f, 2.60f, 8.20f), new Vector3(4f, 0f, -15f));
                    AdicionarCaixaColisorFilho(raiz, "Col_ParedeBombordoFundo", new Vector3(-2.40f, 2.35f, -6.20f), new Vector3(0.45f, 2.80f, 5.20f), new Vector3(4f, 0f, -15f));
                    AdicionarCaixaColisorFilho(raiz, "Col_EspelhoPopa", new Vector3(0.00f, 2.65f, -8.80f), new Vector3(4.60f, 3.80f, 0.60f), new Vector3(4f, 0f, -15f));
                    break;

                case TipoColisorPrefab.MuroReto:
                    AdicionarCaixaColisor(raiz, new Vector3(0f, 1.45f, 0f), new Vector3(4.00f, 2.90f, 0.96f));
                    break;

                case TipoColisorPrefab.MuroBrecha:
                    // Dois blocos laterais altos + mureta baixa no meio (possível pular a brecha).
                    AdicionarCaixaColisor(raiz, new Vector3(-1.35f, 1.35f, 0f), new Vector3(1.30f, 2.70f, 0.94f));
                    AdicionarCaixaColisor(raiz, new Vector3(1.35f, 1.35f, 0f), new Vector3(1.30f, 2.70f, 0.94f));
                    AdicionarCaixaColisor(raiz, new Vector3(0f, 0.52f, 0f), new Vector3(1.50f, 1.04f, 0.90f));
                    break;

                case TipoColisorPrefab.ArcoForte:
                    // Vão livre x in [-1.05, +1.05], y in [0, 2.55] 100% transitável!
                    AdicionarCaixaColisor(raiz, new Vector3(-1.53f, 1.75f, 0f), new Vector3(0.95f, 3.50f, 1.00f));
                    AdicionarCaixaColisor(raiz, new Vector3(1.53f, 1.75f, 0f), new Vector3(0.95f, 3.50f, 1.00f));
                    AdicionarCaixaColisor(raiz, new Vector3(0f, 3.18f, 0f), new Vector3(2.20f, 0.95f, 1.00f));
                    break;

                case TipoColisorPrefab.TorreOca:
                    // Interior oco com abertura da porta em +Z (x in [-1.05, +1.05], y in [0, 2.55]) 100% transitável!
                    AdicionarCaixaColisor(raiz, new Vector3(-2.15f, 2.90f, 0.00f), new Vector3(0.85f, 5.80f, 4.40f));
                    AdicionarCaixaColisor(raiz, new Vector3(2.15f, 2.90f, 0.00f), new Vector3(0.85f, 5.80f, 4.40f));
                    AdicionarCaixaColisor(raiz, new Vector3(0.00f, 2.90f, -2.15f), new Vector3(4.20f, 5.80f, 0.85f));
                    AdicionarCaixaColisor(raiz, new Vector3(-1.55f, 2.90f, 2.10f), new Vector3(1.10f, 5.80f, 0.80f));
                    AdicionarCaixaColisor(raiz, new Vector3(1.55f, 2.90f, 2.10f), new Vector3(1.10f, 5.80f, 0.80f));
                    AdicionarCaixaColisor(raiz, new Vector3(0.00f, 4.30f, 2.10f), new Vector3(2.40f, 3.00f, 0.80f));
                    break;

                case TipoColisorPrefab.CaixaAjustada:
                    Bounds b = LimitesLocais(raiz);
                    if (b.size.sqrMagnitude > 1e-4f)
                        AdicionarCaixaColisor(raiz, b.center, b.size * 0.84f);
                    break;

                case TipoColisorPrefab.CaixaCofre:
                    AdicionarCaixaColisor(raiz, new Vector3(0f, 0.54f, 0f), new Vector3(1.00f, 1.08f, 0.78f));
                    break;

                case TipoColisorPrefab.CaixaAlavanca:
                    AdicionarCaixaColisor(raiz, new Vector3(0f, 0.45f, 0f), new Vector3(0.62f, 0.90f, 0.62f));
                    break;

                case TipoColisorPrefab.CaixaMesaMapa:
                    AdicionarCaixaColisor(raiz, new Vector3(0f, 0.46f, 0f), new Vector3(1.60f, 0.92f, 1.04f));
                    break;

                case TipoColisorPrefab.CaixaBauSubmerso:
                    AdicionarCaixaColisor(raiz, new Vector3(0f, 0.34f, 0f), new Vector3(0.98f, 0.68f, 0.62f));
                    break;

                case TipoColisorPrefab.CapsulaPalmeira:
                    var cap = raiz.AddComponent<CapsuleCollider>();
                    cap.radius = 0.32f;
                    cap.height = 4.6f;
                    cap.center = new Vector3(0.15f, 2.3f, 0f);
                    break;

                case TipoColisorPrefab.CaixaCanhao:
                    AdicionarCaixaColisor(raiz, new Vector3(0f, 0.46f, 0.08f), new Vector3(1.00f, 0.92f, 1.85f));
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
        /// Cria pequenos assets low-poly salvos em disco (zero primitivas em runtime) para os itens exclusivos
        /// da E10 e os marcadores das alavancas nas ruínas.
        /// </summary>
        private static void CriarPrefabsAuxiliares(Material matCorVertice, Material matKayKit, Material matMarca, Material matBrilho)
        {
            // M1-01: recursos da Ilha Pirata trocados por peças CC0 (KayKit Resource Bits) assadas em CorDeVertice.mat.
            SalvarPrefabDeMalha("TecidoPirata",
                SalvarMalhaAsset(PastaModelosFbx + "/TecidoPirata.asset",
                    ExtrairMalhaNormalizadaComCor(ImportarPacotesCC0.CaminhoFbxResourceBits("Textiles_Stack_Small"),
                        "TecidoPirata", 0.62f,
                        CorLinear(0x9E, 0x90, 0x76), CorLinear(0xDC, 0xD2, 0xBA), CorLinear(0xF6, 0xF0, 0xDE), 937)),
                matCorVertice, sombra: true, recebeSombra: true);

            SalvarPrefabDeMalha("SucataRaraPirata",
                SalvarMalhaAsset(PastaModelosFbx + "/SucataRaraPirata.asset",
                    ExtrairMalhaNormalizadaComCor(ImportarPacotesCC0.CaminhoFbxResourceBits("Parts_Pile_Small"),
                        "SucataRaraPirata", 0.60f,
                        CorLinear(0x52, 0x48, 0x38), CorLinear(0x9C, 0x84, 0x52), CorLinear(0xD2, 0xB8, 0x76), 941)),
                matCorVertice, sombra: true, recebeSombra: true);

            SalvarPrefabDeMalha("OuroPirata",
                SalvarMalhaAsset(PastaModelosFbx + "/OuroPirata.asset",
                    ExtrairMalhaNormalizadaComCor(ImportarPacotesCC0.CaminhoFbxResourceBits("Gold_Bar"),
                        "OuroPirata", 0.50f,
                        CorLinear(0xA4, 0x72, 0x12), CorLinear(0xEE, 0xB8, 0x24), CorLinear(0xFF, 0xEA, 0x6E), 947)),
                matCorVertice, sombra: true, recebeSombra: true);

            // FIX-01: Diário do Capitão trocado por KayKit RPG Tools (journal_closed), deitado sobre a capa como o original.
            // Medida antes (ConstruirMalhaDiarioCapitao): 0,335 x 0,070 x 0,420 m (maior lado 0,42 m).
            // Medida nova (journal_closed normalizado): maior lado 0,42 m (0% de diferença), pivô na base centrada em XZ.
            CriarPrefabDiarioCapitaoCC0(matKayKit, matCorVertice);

            // FIX-01: mantida a malha própria de RoupaTermica (nenhum pacote CC0 do projeto possui modelo real de roupa térmica).
            SalvarPrefabDeMalha("RoupaTermica",
                SalvarMalhaAsset(PastaModelosFbx + "/RoupaTermica.asset", ConstruirMalhaRoupaTermica()),
                matCorVertice, sombra: true, recebeSombra: true);

            SalvarPrefabDeMalha("MarcaAlavanca",
                SalvarMalhaAsset(PastaModelosFbx + "/MarcaAlavancaPirata.asset", ConstruirMalhaMarcaAlavanca()),
                matMarca, sombra: false, recebeSombra: false);

            SalvarPrefabDeMalha("BrilhoEsferaPirata",
                SalvarMalhaAsset(PastaModelosFbx + "/BrilhoEsferaPirata.asset", ConstruirMalhaOctaedro("BrilhoEsferaPirata", 0.5f)),
                matBrilho, sombra: false, recebeSombra: false);
        }

        private static void CriarPrefabDiarioCapitaoCC0(Material matKayKit, Material matCorVertice)
        {
            string caminhoFbx = ImportarPacotesKayKit.CaminhoFbx(PacoteKayKit.RPGTools, "journal_closed");
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
            if (fbx == null)
            {
                Debug.LogError($"{Marca} FIX-01: modelo RPGTools/journal_closed ausente em {caminhoFbx}; mantendo malha antiga de DiarioCapitao como reserva.");
                SalvarPrefabDeMalha("DiarioCapitao",
                    SalvarMalhaAsset(PastaModelosFbx + "/DiarioCapitao.asset", ConstruirMalhaDiarioCapitao()),
                    matCorVertice, sombra: true, recebeSombra: true);
                return;
            }

            // Medida antes: 0,335 x 0,070 x 0,420 m (maior lado = 0,42 m) -> nova: maior lado = 0,42 m, deitado sobre a capa (rot Z = 90°).
            const float maiorLadoAlvo = 0.42f;
            var raiz = new GameObject("DiarioCapitao");
            try
            {
                GameObject corpo = Object.Instantiate(fbx, raiz.transform, false);
                corpo.name = "Malha_KayKit";
                corpo.transform.localPosition = Vector3.zero;
                corpo.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                corpo.transform.localScale = Vector3.one;
                AplicarMaterialCC0EmFilhos(corpo, matKayKit, sombra: true);

                Bounds b = LimitesLocais(raiz);
                float maior = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (maior > 1e-4f)
                    corpo.transform.localScale = Vector3.one * (maiorLadoAlvo / maior);

                Bounds b2 = LimitesLocais(raiz);
                corpo.transform.localPosition = new Vector3(-b2.center.x, -b2.min.y, -b2.center.z);

                LimparFlagsStatic(raiz);
                SalvarPrefabPirata(raiz, "DiarioCapitao");
            }
            finally { Object.DestroyImmediate(raiz); }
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

        // ==================== 2. Itens (v2), Blueprints e Receitas ====================

        private static void CriarItensEReceitasPirata()
        {
            GameObject pTecido = CarregarPrefabPirata("TecidoPirata");
            GameObject pSucata = CarregarPrefabPirata("SucataRaraPirata");
            GameObject pOuro = CarregarPrefabPirata("OuroPirata");
            GameObject pDiario = CarregarPrefabPirata("DiarioCapitao");
            GameObject pRoupa = CarregarPrefabPirata("RoupaTermica");
            GameObject pMapaA = CarregarPrefabPirata("PedacoMapa_A");
            GameObject pMapaB = CarregarPrefabPirata("PedacoMapa_B");
            GameObject pMapaC = CarregarPrefabPirata("PedacoMapa_C");

            Sprite icFolha = AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/UI/Icones/ic_folha.png");
            Sprite icMotor = AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/UI/Icones/ic_peca_motor.png");
            Sprite icDiario = AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/UI/Icones/ic_diario.png");
            Sprite icPlastico = AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/UI/Icones/ic_plastico.png");
            Sprite icSinalizador = AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/UI/Icones/ic_sinalizador.png");
            Sprite icLanca = AssetDatabase.LoadAssetAtPath<Sprite>(Raiz + "/UI/Icones/ic_lanca.png");

            // Todos os nomes batem caractere por caractere com item.<id> em Resources/Textos/pt-BR.json (TextosTestes).
            if (AssetDatabase.LoadAssetAtPath<ItemDefinicao>(PastaItens + "/tecido.asset") == null)
            {
                SalvarItem("tecido", "Tecido", new Color(0.86f, 0.80f, 0.66f),
                    CategoriaItem.Material, pilha: 99, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                    prefab: pTecido, icone: icFolha);
            }

            SalvarItem("sucata_rara", "Sucata rara", new Color(0.76f, 0.60f, 0.30f),
                CategoriaItem.Material, pilha: 99, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pSucata, icone: icMotor);

            SalvarItem("ouro", "Ouro pirata", new Color(0.96f, 0.78f, 0.22f),
                CategoriaItem.Material, pilha: 99, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pOuro, icone: icMotor);

            SalvarItem("diario_capitao", "Diário do capitão", new Color(0.56f, 0.34f, 0.20f),
                CategoriaItem.Material, pilha: 1, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: MontarItensMao.VisualOu("diario_capitao", pDiario),
                icone: MontarItensMao.IconeOu("diario_capitao", icDiario != null ? icDiario : icFolha));

            SalvarItem("pedaco_mapa_a", "Pedaço do mapa (oeste)", new Color(0.88f, 0.78f, 0.56f),
                CategoriaItem.Material, pilha: 1, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pMapaA,
                icone: MontarItensMao.IconeOu("pedaco_mapa_a", icDiario != null ? icDiario : icFolha));

            SalvarItem("pedaco_mapa_b", "Pedaço do mapa (centro)", new Color(0.86f, 0.76f, 0.54f),
                CategoriaItem.Material, pilha: 1, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pMapaB,
                icone: MontarItensMao.IconeOu("pedaco_mapa_b", icDiario != null ? icDiario : icFolha));

            SalvarItem("pedaco_mapa_c", "Pedaço do mapa (submerso)", new Color(0.84f, 0.74f, 0.52f),
                CategoriaItem.Material, pilha: 1, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pMapaC,
                icone: MontarItensMao.IconeOu("pedaco_mapa_c", icDiario != null ? icDiario : icFolha));

            // Roupa térmica (protege contra o calor nível 3 da Ilha Vulcão; ProtecaoCalor.RoupaTermica).
            SalvarItem("roupa_termica", "Roupa térmica", new Color(0.92f, 0.44f, 0.18f),
                CategoriaItem.Equipamento, pilha: 1, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                prefab: pRoupa, icone: icPlastico);

            // Blueprints entregues pelo Cofre do Capitão.
            ItemDefinicao bpRoupa = SalvarItem("blueprint_roupa_termica", "Projeto da roupa térmica",
                new Color(0.94f, 0.54f, 0.24f), CategoriaItem.Receita, pilha: 1, equipavel: false,
                ordemBarra: 0, acao: AcaoPrincipal.Nenhuma, prefab: pRoupa, icone: icPlastico);
            GarantirEfeito<EfeitoAprenderReceita>(bpRoupa, "Efeito blueprint_roupa_termica", e => e.receita = "roupa_termica");

            ItemDefinicao itemBestaExistente = AssetDatabase.LoadAssetAtPath<ItemDefinicao>(PastaItens + "/besta.asset");
            GameObject prefabBesta = itemBestaExistente != null && itemBestaExistente.prefabVisual != null
                ? itemBestaExistente.prefabVisual : pSucata;
            Sprite iconeBesta = itemBestaExistente != null && itemBestaExistente.icone != null
                ? itemBestaExistente.icone : icLanca;

            ItemDefinicao bpBesta = SalvarItem("blueprint_besta", "Projeto da besta",
                new Color(0.76f, 0.62f, 0.36f), CategoriaItem.Receita, pilha: 1, equipavel: false,
                ordemBarra: 0, acao: AcaoPrincipal.Nenhuma, prefab: prefabBesta, icone: iconeBesta);
            GarantirEfeito<EfeitoAprenderReceita>(bpBesta, "Efeito blueprint_besta", e => e.receita = "besta");

            // Garante polvora e cartucho caso a Caverna/Savana ainda não tenham rodado neste workspace.
            if (AssetDatabase.LoadAssetAtPath<ItemDefinicao>(PastaItens + "/polvora.asset") == null)
            {
                SalvarItem("polvora", "Pólvora", new Color(0.30f, 0.30f, 0.34f),
                    CategoriaItem.Material, pilha: 99, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                    prefab: pSucata, icone: icSinalizador);
            }
            if (AssetDatabase.LoadAssetAtPath<ItemDefinicao>(PastaItens + "/cartucho.asset") == null)
            {
                SalvarItem("cartucho", "Cartucho sinalizador", new Color(0.86f, 0.26f, 0.22f),
                    CategoriaItem.Material, pilha: 20, equipavel: false, ordemBarra: 0, acao: AcaoPrincipal.Nenhuma,
                    prefab: pSucata, icone: icSinalizador);
            }

            // Receita da roupa térmica (exige blueprint do Cofre do Capitão)
            SalvarReceita("roupa_termica", quantidade: 1, ordem: 19, precisaBlueprint: true, // M6-02: custos revisados
                new Ingrediente("tecido", 4),
                new Ingrediente("sucata_rara", 3),
                new Ingrediente("corda", 3));

            // Receita da besta (já existe pela E6): marcar precisaBlueprint = true; se faltar, criar.
            string caminhoReceitaBesta = PastaReceitas + "/receita_besta.asset";
            var receitaBesta = AssetDatabase.LoadAssetAtPath<ReceitaDefinicao>(caminhoReceitaBesta);
            if (receitaBesta != null)
            {
                if (!receitaBesta.precisaBlueprint)
                {
                    receitaBesta.precisaBlueprint = true;
                    EditorUtility.SetDirty(receitaBesta);
                }
            }
            else
            {
                SalvarReceita("besta", quantidade: 1, ordem: 50, precisaBlueprint: true, // M6-02: custos revisados
                    new Ingrediente("tabua", 6),
                    new Ingrediente("peca_motor", 6),
                    new Ingrediente("corda", 4));
            }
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

        private static void CriarBiomaPirata()
        {
            var bioma = AssetDatabase.LoadAssetAtPath<BiomaDefinicao>(CaminhoBioma);
            if (bioma == null)
            {
                bioma = ScriptableObject.CreateInstance<BiomaDefinicao>();
                AssetDatabase.CreateAsset(bioma, CaminhoBioma);
            }

            bioma.id = "pirata";
            bioma.chaveNome = "bioma.pirata";
            bioma.nivelMinimo = 13;
            bioma.preRequisitos = new[] { "tanque_oxigenio", "nadadeiras" };
            bioma.nomeCena = "Ilha_Pirata";
            bioma.raioPraia = GerarTerrenoPirata.RaioPraiaMedio; // 25 m
            bioma.sobrescreverAmbiente = true;
            bioma.corNeblina = new Color(0.66f, 0.90f, 0.86f, 1f); // M1-03: tropical saturado (água-marinha clara)
            bioma.forcaAmbiente = 0.42f;
            bioma.calorBase = 0;
            bioma.recursos = new[] { "sucata_rara", "tecido", "polvora", "cartucho", "corda" };
            bioma.puzzles = new[] { "pirata/mapa_rasgado", "pirata/cofre_capitao" };
            bioma.colecionaveis = new[]
            {
                "pirata/mapa_a",
                "pirata/mapa_b",
                "pirata/mapa_c",
                "pirata/pista_casco",
                "pirata/pista_baia",
                "pirata/artefato_ancora",
                "pirata/pista_vulcao",
            };
            bioma.musica = "";

            EditorUtility.SetDirty(bioma);
        }

        // ==================== 4. Cena aditiva Ilha_Pirata.unity ====================

        private static void MontarCenaAditiva(Material matTerreno, Material matBrilho)
        {
            Scene cena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Cena aditiva "muda" (GDD 0.2): sem câmera, luz, Volume, EventSystem nem RenderSettings próprios.
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.fog = false;

            Mesh malhaTerreno = AssetDatabase.LoadAssetAtPath<Mesh>(GerarTerrenoPirata.CaminhoAssetMalha);
            matTerreno = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatCorVertice);
            matBrilho = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatBrilho);

            var raizObj = new GameObject("Raiz IlhaPirata");
            var raizIlha = raizObj.AddComponent<RaizIlha>();
            raizIlha.idBioma = "pirata";
            raizIlha.filhosPorQuadro = 3;

            Transform raiz = raizObj.transform;

            // A8-04: ponto da câmera de dentro (altura de jogador: chão + 1,65 m via GerarTerrenoPirata.Altura)
            // enquadrando o forte (arco com tochas, muralhas e torre principal), a MesaMapa e o entorno sem nada a < 4 m na frente.
            var pontoFotoDentro = new GameObject("PontoFotoDentro");
            pontoFotoDentro.transform.SetParent(raiz, false);
            // Dentro da ilha, adiante do cais: quem sai do lugar para a foto é a câmera, nunca o cenário.
            // Ponto de partida: o definitivo sai da grade de EscolherPontoFotoDentro, com a ilha já montada.
            Vector2 posFotoXZ = new Vector2(2.6f, -4.6f);
            Vector3 posFoto = new Vector3(posFotoXZ.x, GerarTerrenoPirata.Altura(posFotoXZ.x, posFotoXZ.y) + 1.65f, posFotoXZ.y);
            Vector3 alvoFoto = new Vector3(3.6f, GerarTerrenoPirata.AlturaPatioForte + 1.45f, 12.6f);
            pontoFotoDentro.transform.localPosition = posFoto;
            pontoFotoDentro.transform.localRotation = Quaternion.LookRotation((alvoFoto - posFoto).normalized, Vector3.up);

            // 12 lotes filhos (ativação progressiva pelo RaizIlha sem engasgar no S24 FE).
            Transform loteTerreno = CriarLote(raiz, "Lote_01_Terreno_PontoEstresse");
            Transform loteNaufragio = CriarLote(raiz, "Lote_02_NavioNaufragado");
            Transform loteForte = CriarLote(raiz, "Lote_03_Forte_Muralhas");
            Transform loteDestrocosBaia = CriarLote(raiz, "Lote_04_Baia_Destrocos");
            Transform loteCorais = CriarLote(raiz, "Lote_05_Baia_Corais");
            Transform loteAlgas = CriarLote(raiz, "Lote_06_Baia_Algas");
            Transform lotePalmeiras = CriarLote(raiz, "Lote_07_Palmeiras_Bandeiras");
            Transform loteDecorPraia = CriarLote(raiz, "Lote_08_Decoracao_Praia");
            Transform lotePuzzleMapa = CriarLote(raiz, "Lote_09_Puzzle_MapaRasgado");
            Transform lotePuzzleCofre = CriarLote(raiz, "Lote_10_Puzzle_CofreCapitao");
            Transform loteColecionaveis = CriarLote(raiz, "Lote_11_Colecionaveis_7");
            Transform loteRecursos = CriarLote(raiz, "Lote_12_Recursos");

            var arbustosGrandes = new List<Vector2>(48);

            MontarTerrenoEPontoEstresse(loteTerreno, malhaTerreno, matTerreno);
            MontarNavioNaufragadoEDiario(loteNaufragio, matBrilho);
            MontarRuinasDoForte(loteForte);
            MontarTochasForte(loteForte);
            MontarCaisQuebrado(loteDecorPraia);
            MontarFalesiasERochasCosta(loteForte, loteDecorPraia, arbustosGrandes);
            MontarDestrocosEBauSubmerso(loteDestrocosBaia, matBrilho);
            MontarCorais(loteCorais);
            MontarAlgas(loteAlgas);
            MontarPalmeirasEBandeiras(lotePalmeiras, arbustosGrandes);
            MontarMarcoArvoreETumulos(loteDecorPraia);
            MontarDecoracaoPraiaEForte(loteDecorPraia, posFotoXZ, arbustosGrandes);

            // Monta o Cofre + 3 Alavancas primeiro para entregar as 3 marcas luminosas ao puzzle do Mapa Rasgado.
            GameObject[] marcasAlavancas = MontarPuzzleCofreCapitao(lotePuzzleCofre, matBrilho);
            MontarPuzzleMapaRasgado(lotePuzzleMapa, marcasAlavancas);

            MontarColecionaveis(loteColecionaveis, matBrilho);
            MontarRecursos(loteRecursos);

            // A8-04: confere enquadramento do PontoFotoDentro (60° vertical / 2,17:1, 0 objetos a < 4 m no quadro,
            // forte e mesa do mapa visíveis) removendo enfeites bloqueantes ANTES de aquecer tochas e combinar malhas.
            ConferirELimparPontoFotoDentro(raizObj, pontoFotoDentro.transform, loteForte, lotePuzzleMapa);

            // Bloco A2: aquece os vértices das pedras vizinhas às tochas acesas ANTES de combinar as malhas estáticas.
            MontarTochas.AquecerVizinhos(raiz);

            // M5-01: combina malhas estáticas não-interativas por setor 60×60 m e material (detalhes na camada 8 sem sombra;
            // tochas, puzzles, diário, baú submerso, colecionáveis e recursos permanecem separados).
            CombinadorIlha.CombinarIlha(raizObj, PastaModelosCombinados, "Pirata", tamanhoSetor: 60f, usarLodNosDetalhes: true, distanciaLodDetalhes: 60f);
            CombinadorIlha.DesligarSombraEmPropsPequenosFora(raizObj, limiteTamanho: 1.6f);

            // Validação: zero Static, exatamente 1 MeshCollider (só Terreno_Pirata) e ≤ 60.000 triângulos.
            ValidarELimparCena(raizObj, out int triangulosTotais, out int meshColliders);

            // Salva os lotes filhos desligados para o RaizIlha ligar em lotes sem travar (GDD 0.2).
            for (int i = 0; i < raiz.childCount; i++)
                raiz.GetChild(i).gameObject.SetActive(false);
            raizObj.SetActive(true);

            EditorSceneManager.SaveScene(cena, CaminhoCena);
            Debug.Log($"{Marca} Cena salva em {CaminhoCena}: {triangulosTotais} triângulos (limite {LimiteTriangulos}), " +
                      $"{raiz.childCount} lotes, {meshColliders} MeshCollider (só terreno), 0 Static.");
        }

        private static void MontarTerrenoEPontoEstresse(Transform pai, Mesh malhaTerreno, Material matTerreno)
        {
            var terreno = new GameObject("Terreno_Pirata");
            terreno.transform.SetParent(pai, false);
            terreno.AddComponent<MeshFilter>().sharedMesh = malhaTerreno;
            var renderer = terreno.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = matTerreno;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            // Único MeshCollider da cena (GDD 0.2 e 24).
            terreno.AddComponent<MeshCollider>().sharedMesh = malhaTerreno;

            // PontoEstresse (Requisito 8): dentro da baía rasa olhando para o naufrágio e as ruínas no morro.
            // EstresseIlha soma +1.5 m em Y ao posicionar o jogador, ficando na lâmina d'água com visão total da ilha.
            var pontoEstresse = new GameObject("PontoEstresse");
            pontoEstresse.transform.SetParent(pai, false);
            pontoEstresse.transform.localPosition = new Vector3(-4.5f, -0.8f, -15.5f);
            Vector3 direcaoOlhar = (new Vector3(0.5f, 2.5f, 8.0f) - pontoEstresse.transform.localPosition).normalized;
            pontoEstresse.transform.localRotation = Quaternion.LookRotation(direcaoOlhar, Vector3.up);
        }

        private static void MontarNavioNaufragadoEDiario(Transform pai, Material matBrilho)
        {
            // Galeão partido em dois e tombado na praia clara oeste (ambos os cascos abertos em z=0 e acessíveis!).
            // Afundados ~0.52 m na areia para eliminar degrau alto na entrada do porão.
            Vector2 posPopa = new Vector2(-10.2f, -1.0f);
            GameObject popa = ColocarNoChao(pai, "NavioNaufragado_Popa", "NavioNaufragado_Popa",
                posPopa, giroY: 42f, escala: 1.0f, afundar: 0.52f);

            Vector2 posProa = new Vector2(-5.4f, 5.4f);
            ColocarNoChao(pai, "NavioNaufragado_Proa", "NavioNaufragado_Proa",
                posProa, giroY: 16f, escala: 1.0f, afundar: 0.52f);

            // Barril de apoio + Diário do Capitão dentro da cabine da popa (acessível caminhando pela seção aberta!).
            GameObject barrilApoio = InstanciarPrefab(popa.transform, "BarrilQuebrado", "Barril_ApoioDiario",
                new Vector3(0.35f, 0.92f, -5.20f), new Vector3(4f, 25f, -14f), 0.85f);
            foreach (Collider c in barrilApoio.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            var diarioObj = new GameObject("Diario_Do_Capitao");
            diarioObj.transform.SetParent(popa.transform, false);
            diarioObj.transform.localPosition = new Vector3(0.35f, 1.52f, -5.15f);
            diarioObj.transform.localRotation = Quaternion.Euler(4f, 18f, -14f);

            GameObject visualDiario = InstanciarPrefab(diarioObj.transform, "DiarioCapitao", "Visual",
                Vector3.zero, Vector3.zero, 1.25f);
            foreach (Collider c in visualDiario.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            GameObject brilhoDiario = InstanciarBrilho(diarioObj.transform, "BrilhoDiario", new Vector3(0f, 0.24f, 0f), 0.24f, matBrilho);

            var compDiario = diarioObj.AddComponent<InteragivelDiarioCapitao>();
            var soDiario = new SerializedObject(compDiario);
            soDiario.FindProperty("idIlha").stringValue = "pirata";
            soDiario.FindProperty("idColetaItem").stringValue = "pirata/diario_capitao";
            soDiario.FindProperty("idItemEntregue").stringValue = "diario_capitao";
            soDiario.FindProperty("chaveRotulo").stringValue = "pirata.ler_diario";
            soDiario.FindProperty("chaveMensagem").stringValue = "pirata.diario_combinacao";
            soDiario.FindProperty("rendererBrilho").objectReferenceValue = brilhoDiario.GetComponent<Renderer>();
            soDiario.FindProperty("distanciaBrilho").floatValue = 6f;
            soDiario.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void MontarRuinasDoForte(Transform pai)
        {
            // Pátio do forte nivelado em y = AlturaPatioForte (4.45 m), x in [-2.8, +12.8], z in [+10.5, +19.6].
            // Muros de 4.0 m exatos encaixados em perímetro de forte costeiro, com RuinaArco no alto da rampa!
            float yForte = GerarTerrenoPirata.AlturaPatioForte - 0.08f;

            // 1. Portal de entrada (RuinaArco) exatamente no topo da rampa em (3.6, 10.6)
            InstanciarPrefab(pai, "RuinaArco", "Forte_ArcoEntrada",
                new Vector3(3.6f, yForte, 10.6f), new Vector3(0f, 0f, 0f), 1.0f);

            // 2. Muralha Sul (frente para a praia e baía, flanqueando o arco a cada 4.0 m exatos!)
            InstanciarPrefab(pai, "RuinaMuro_A", "Forte_MuroSul_Oeste",
                new Vector3(-0.4f, yForte, 10.6f), new Vector3(0f, 0f, 0f), 1.0f);
            InstanciarPrefab(pai, "RuinaMuro_B", "Forte_MuroSul_Leste1",
                new Vector3(7.6f, yForte, 10.6f), new Vector3(0f, 0f, 0f), 1.0f);
            InstanciarPrefab(pai, "RuinaMuro_A", "Forte_MuroSul_Leste2",
                new Vector3(11.6f, yForte, 10.6f), new Vector3(0f, 0f, 0f), 1.0f);

            // 3. Muralha Oeste (bastião dos canhões virado para o naufrágio e a baía)
            InstanciarPrefab(pai, "RuinaMuro_B", "Forte_MuroOeste_1",
                new Vector3(-2.4f, yForte, 12.6f), new Vector3(0f, 90f, 0f), 1.0f);
            InstanciarPrefab(pai, "RuinaMuro_A", "Forte_MuroOeste_2",
                new Vector3(-2.4f, yForte, 16.6f), new Vector3(0f, 90f, 0f), 1.0f);

            // 4. Muralha Norte (fundo do pátio, ligando até a TorreForte)
            InstanciarPrefab(pai, "RuinaMuro_A", "Forte_MuroNorte_1",
                new Vector3(-0.4f, yForte, 18.6f), new Vector3(0f, 0f, 0f), 1.0f);
            InstanciarPrefab(pai, "RuinaMuro_B", "Forte_MuroNorte_2",
                new Vector3(3.6f, yForte, 18.6f), new Vector3(0f, 0f, 0f), 1.0f);

            // 5. Muralha Leste (entre a muralha sul e a torre)
            InstanciarPrefab(pai, "RuinaMuro_B", "Forte_MuroLeste_1",
                new Vector3(13.2f, yForte, 13.0f), new Vector3(0f, 90f, 0f), 1.0f);

            // 6. Torre do Forte (oco, porta em +Z girada -135° para olhar diagonalmente para o centro do pátio!)
            InstanciarPrefab(pai, "TorreForte", "Forte_TorrePrincipal",
                new Vector3(9.4f, yForte, 17.0f), new Vector3(0f, -135f, 0f), 1.0f);

            // 6b. Bloco A7: Quinas (wall_corner_*), torre de vigia noroeste (building_tower_*), corpos destruídos
            //     (building_destroyed) e grades de ferro/pedra (HalloweenBits fence*) enriquecendo a silhueta do forte.
            InstanciarPrefab(pai, "ForteCantoPirata", "Forte_CantoSudoeste",
                new Vector3(-2.5f, yForte, 10.6f), new Vector3(0f, 0f, 0f), 0.96f);
            InstanciarPrefab(pai, "ForteCantoPirata", "Forte_CantoSudeste",
                new Vector3(13.2f, yForte, 10.6f), new Vector3(0f, -90f, 0f), 0.96f);
            InstanciarPrefab(pai, "ForteTorreVigia", "Forte_TorreVigiaNoroeste",
                new Vector3(-2.6f, yForte, 18.8f), new Vector3(0f, 25f, 0f), 1.02f);
            InstanciarPrefab(pai, "ForteRuinaDestruida", "Forte_RuinaNorte",
                new Vector3(2.2f, yForte - 0.10f, 19.6f), new Vector3(0f, 12f, 0f), 0.95f);
            InstanciarPrefab(pai, "ForteRuinaDestruida", "Forte_RuinaLeste",
                new Vector3(13.8f, yForte - 0.14f, 15.8f), new Vector3(0f, -82f, 0f), 0.90f);

            ColocarNoChao(pai, "ForteGrade_Inteira",  "Forte_GradeRampaOeste", new Vector2(0.8f, 7.6f),  82f, 1.00f, afundar: 0.10f);
            ColocarNoChao(pai, "ForteGrade_Inteira",  "Forte_GradeRampaLeste", new Vector2(5.9f, 7.2f), 102f, 1.00f, afundar: 0.10f);
            MarcarCamadaDetalhe(InstanciarPrefab(pai, "ForteGrade_Quebrada", "Forte_GradePatioNorte",
                new Vector3(6.2f, yForte, 18.5f), new Vector3(0f, 6f, 0f), 1.00f));

            // 7. 3 Canhões velhos nas brechas/ameias apontando para a baía e o horizonte
            InstanciarPrefab(pai, "CanhaoVelho", "Canhao_Sul",
                new Vector3(7.4f, yForte + 0.05f, 12.2f), new Vector3(0f, 182f, 0f), 1.0f);
            InstanciarPrefab(pai, "CanhaoVelho", "Canhao_Oeste",
                new Vector3(-0.9f, yForte + 0.05f, 15.2f), new Vector3(0f, -108f, 0f), 1.0f);
            ColocarNoChao(pai, "CanhaoVelho", "Canhao_PraiaLeste",
                new Vector2(14.5f, -3.5f), giroY: 145f, escala: 1.0f, afundar: 0.08f);

            // 8. Bloco A1: Rochas calcárias claras (Rocha_Pirata.mat) com bases enterradas 38–44% na encosta sob o forte.
            (int rockIdx, Vector2 pos, float giro, float escala, float fracao)[] baseForte =
            {
                (1, new Vector2(12.8f,  9.2f),  28f, 1.06f, 0.42f), // quina sudeste sob a muralha sul-leste
                (3, new Vector2( 9.2f,  8.6f), 145f, 0.90f, 0.42f), // encosta sul-leste
                (2, new Vector2( 6.6f,  8.8f), 210f, 0.76f, 0.40f), // margem direita da rampa
                (4, new Vector2( 0.0f,  9.0f),  65f, 0.86f, 0.40f), // margem esquerda da rampa
                (5, new Vector2(-3.2f, 10.6f), 120f, 1.00f, 0.42f), // bastião sudoeste
                (2, new Vector2(-4.4f, 15.2f), 255f, 0.96f, 0.40f), // encosta oeste do forte
                (1, new Vector2(14.6f, 13.8f), 320f, 1.08f, 0.42f), // falésia leste sob a torre
                (4, new Vector2(11.4f, 20.4f), 185f, 1.04f, 0.38f), // costão norte atrás da torre
                (3, new Vector2( 2.8f, 20.6f),  90f, 0.94f, 0.38f), // costão norte atrás do pátio
            };
            for (int i = 0; i < baseForte.Length; i++)
            {
                var r = baseForte[i];
                ColocarRochaEnterrada(pai, $"RochedoPirata_{r.rockIdx}", $"BaseForte_Rocha_{i + 1:00}", r.pos, r.giro, r.escala, r.fracao);
            }

            // Pilares quebrados, muretas e entulho emoldurando o acesso da rampa ao Arco de Entrada
            ColocarNoChao(pai, "PilarFortePirata", "Rampa_PilarOeste", new Vector2(0.8f, 5.4f),  14f, 0.90f, afundar: 0.14f);
            ColocarNoChao(pai, "PilarFortePirata", "Rampa_PilarLeste", new Vector2(5.4f, 5.8f), -22f, 0.85f, afundar: 0.14f);
            ColocarNoChao(pai, "MuretaFortePirata", "Rampa_MuretaLeste", new Vector2(5.6f, 8.2f), 78f, 0.88f, afundar: 0.14f);
            ColocarNoChao(pai, "EntulhoForte_G", "Forte_EntulhoEntrada", new Vector2(6.2f, 9.6f), 42f, 0.92f, afundar: 0.10f);
            MarcarCamadaDetalhe(ColocarNoChao(pai, "EntulhoForte_M", "Forte_EntulhoPatio1", new Vector2(1.4f, 13.8f), 118f, 0.95f, afundar: 0.06f));
            MarcarCamadaDetalhe(ColocarNoChao(pai, "EntulhoForte_M", "Forte_EntulhoPatio2", new Vector2(8.8f, 13.2f), 260f, 0.90f, afundar: 0.06f));
        }

        /// <summary>
        /// Bloco A2 + A7: tochas de parede nas ruínas do forte via <see cref="MontarTochas.InstanciarTochaParede"/>
        /// (chama em partículas + halo discreto, sem Point Light, fora da combinação; 1 tocha apagada acendível com a tocha da mão).
        /// </summary>
        private static void MontarTochasForte(Transform pai)
        {
            float yForte = GerarTerrenoPirata.AlturaPatioForte - 0.08f;

            // 2 tochas acesas flanqueando o arco de entrada do forte (voltadas para quem sobe a rampa)
            MontarTochas.InstanciarTochaParede(pai,
                new Vector3(1.85f, yForte + 2.15f, 10.02f), Quaternion.Euler(0f, 180f, 0f), acesa: true, "TochaForte_ArcoEsq");
            MontarTochas.InstanciarTochaParede(pai,
                new Vector3(5.35f, yForte + 2.15f, 10.02f), Quaternion.Euler(0f, 180f, 0f), acesa: true, "TochaForte_ArcoDir");

            // 2 tochas acesas na fachada da Torre do Forte (ladeando o portal do Cofre do Capitão)
            MontarTochas.InstanciarTochaParede(pai,
                new Vector3(8.70f, yForte + 2.15f, 14.10f), Quaternion.Euler(0f, -135f, 0f), acesa: true, "TochaForte_TorreEsq");
            MontarTochas.InstanciarTochaParede(pai,
                new Vector3(6.50f, yForte + 2.15f, 16.30f), Quaternion.Euler(0f, -135f, 0f), acesa: true, "TochaForte_TorreDir");

            // 1 tocha acesa na muralha oeste do pátio (perto do canhão e alavanca)
            MontarTochas.InstanciarTochaParede(pai,
                new Vector3(-1.82f, yForte + 2.05f, 14.60f), Quaternion.Euler(0f, 90f, 0f), acesa: true, "TochaForte_MuroOeste");

            // 1 tocha apagada na muralha norte (o jogador pode acender com a tocha da mão)
            MontarTochas.InstanciarTochaParede(pai,
                new Vector3(1.60f, yForte + 2.05f, 18.02f), Quaternion.Euler(0f, 180f, 0f), acesa: false, "TochaForte_MuroNorte_Apagada");
        }

        /// <summary>
        /// Bloco A7: marco da Ilha Pirata — árvore seca com lanterna e caveira (<c>tree_dead_large_decorated</c>, única na cena)
        /// e pequeno cemitério de náufragos ao pé (túmulos, lápides, marcos e grades na camada 8).
        /// </summary>
        private static void MontarMarcoArvoreETumulos(Transform pai)
        {
            var setor = new GameObject("Marco_ArvoreSeca_Tumulos");
            setor.transform.SetParent(pai, false);

            // Árvore seca decorada como marco visível entre o naufrágio e o forte
            ColocarNoChao(setor.transform, "ArvoreSecaPirata", "Marco_ArvoreSecaDecorada",
                new Vector2(-7.4f, 11.4f), giroY: 145f, escala: 1.04f, afundar: 0.24f);

            // Arco de pedra e trechos de grade quebrada marcando a entrada do cemitério de náufragos
            ColocarNoChao(setor.transform, "ForteArcoCemiterio", "Cemiterio_Arco",
                new Vector2(-5.2f, 9.4f), giroY: 132f, escala: 0.96f, afundar: 0.14f);
            MarcarCamadaDetalhe(ColocarNoChao(setor.transform, "ForteGrade_Quebrada", "Cemiterio_Grade1",
                new Vector2(-3.7f, 10.6f), giroY: 130f, escala: 0.95f, afundar: 0.10f));
            MarcarCamadaDetalhe(ColocarNoChao(setor.transform, "ForteGrade_Quebrada", "Cemiterio_Grade2",
                new Vector2(-9.6f, 10.2f), giroY: 42f, escala: 0.95f, afundar: 0.10f));
            MarcarCamadaDetalhe(ColocarNoChao(setor.transform, "PosteCaveiraPirata", "Cemiterio_PosteCaveira",
                new Vector2(-4.4f, 8.2f), giroY: 155f, escala: 1.00f, afundar: 0.10f));

            // Túmulos de náufragos (grave_A/B, gravestone, gravemarker_A/B) na camada 8 "Detalhe"
            (string prefab, string nome, Vector2 pos, float giro, float escala)[] tumulos =
            {
                ("TumuloPirata_A", "Tumulo_Naufrago_1", new Vector2(-6.4f, 12.6f), 140f, 1.02f),
                ("TumuloPirata_B", "Tumulo_Naufrago_2", new Vector2(-8.6f, 12.4f), 158f, 0.98f),
                ("TumuloPirata_A", "Tumulo_Naufrago_3", new Vector2(-9.2f, 10.8f), 118f, 0.94f),
                ("LapidePirata",   "Lapide_Naufrago_1", new Vector2(-6.0f, 13.4f), 145f, 1.05f),
                ("LapidePirata",   "Lapide_Naufrago_2", new Vector2(-8.9f, 13.2f), 160f, 0.96f),
                ("MarcoTumulo_A",  "Marco_Tumulo_1",    new Vector2(-9.6f, 11.4f), 120f, 1.00f),
                ("MarcoTumulo_B",  "Marco_Tumulo_2",    new Vector2(-5.4f, 11.6f), 170f, 1.00f),
            };
            for (int i = 0; i < tumulos.Length; i++)
            {
                var t = tumulos[i];
                MarcarCamadaDetalhe(ColocarNoChao(setor.transform, t.prefab, t.nome, t.pos, t.giro, t.escala, afundar: 0.08f));
            }
        }

        /// <summary>
        /// M1-06: referência de escala humana legível do mar a 80-120 m — cais quebrado de madeira entrando
        /// na baía rasa com cobertura, barco a remo encalhado, barris, caixotes e bandeira.
        /// </summary>
        private static void MontarCaisQuebrado(Transform pai)
        {
            var setor = new GameObject("CaisQuebrado_Pirata");
            setor.transform.SetParent(pai, false);

            // 3 módulos de píer descendo da praia sudeste (8.6, -4.4) rumo à baía rasa (5.4, -12.2)
            InstanciarPrefab(setor.transform, "CaisGrandePirata", "Cais_Trecho1_Praia",
                new Vector3(8.5f, 0.25f, -4.8f), new Vector3(0f, 202f, 0f), 1.05f);
            InstanciarPrefab(setor.transform, "CaisGrandePirata", "Cais_Trecho2_Agua",
                new Vector3(7.1f, 0.18f, -8.3f), new Vector3(0f, 204f, -2f), 1.02f);
            // Ponta quebrada e tombada mergulhando na baía rasa
            InstanciarPrefab(setor.transform, "CaisPequenoPirata", "Cais_Trecho3_Quebrado",
                new Vector3(5.6f, -0.35f, -11.5f), new Vector3(10f, 194f, -13f), 1.00f);

            // Cobertura rústica de madeira no pé do cais (silhueta humana claríssima a 100 m!)
            ColocarNoChao(setor.transform, "AbrigoCaisPirata", "Cais_Abrigo",
                new Vector2(9.2f, -3.4f), giroY: 22f, escala: 1.05f, afundar: 0.12f);

            // Barco a remo encalhado na areia molhada ao lado do cais + carga pirata
            ColocarNoChao(setor.transform, "BarcoRemoPirata", "Cais_BarcoEncalhado",
                new Vector2(11.0f, -7.4f), giroY: 132f, escala: 1.08f, afundar: 0.08f);
            ColocarNoChao(setor.transform, "BarrilPirataCC0", "Cais_Barril1",
                new Vector2(9.8f, -4.6f), giroY: 35f, escala: 1.05f, afundar: 0.06f);
            ColocarNoChao(setor.transform, "CaixotesPirataCC0", "Cais_Caixotes",
                new Vector2(10.4f, -2.6f), giroY: 165f, escala: 1.00f, afundar: 0.06f);
            InstanciarPrefab(setor.transform, "BandeiraRasgada", "Cais_Bandeira",
                new Vector3(6.4f, 1.35f, -9.2f), new Vector3(0f, 145f, 6f), 0.92f);
        }

        /// <summary>
        /// M1-06: falésias e rochedos costeiros nos promontórios da meia-lua em grupos (1 principal + 1-2 médios + arbustos).
        /// </summary>
        private static void MontarFalesiasERochasCosta(Transform paiForte, Transform paiDecor, List<Vector2> arbustosGrandes)
        {
            // M1-01: tamanhos variados (0,74..1,18) para enquadrar as pontas da meia-lua sem competir com o Forte no topo.
            (int rockIdx, Vector2 pos, float giro, float escala, bool comGrupo)[] falesias =
            {
                // Promontório Oeste / Noroeste (falésias atrás do naufrágio e ponta oeste da baía)
                (5, new Vector2(-17.8f,  -7.8f),  35f, 0.92f, true),
                (2, new Vector2(-19.5f,  -1.5f), 110f, 1.14f, true),
                (1, new Vector2(-18.2f,   9.6f), 195f, 1.06f, true),
                (4, new Vector2(-13.8f,  15.6f), 260f, 0.88f, true),
                (3, new Vector2( -8.5f,  19.2f),  15f, 0.82f, true),

                // Promontório Leste / Sudeste (falésias protegendo o cabo leste e o cais)
                (1, new Vector2( 16.8f,  -8.4f),  78f, 0.86f, true),
                (5, new Vector2( 19.6f,  -1.2f), 148f, 1.16f, true),
                (2, new Vector2( 18.8f,   6.5f), 225f, 0.96f, true),
                (3, new Vector2( 17.5f,  15.2f), 305f, 0.84f, true),

                // Costão Norte atrás do forte
                (4, new Vector2( -2.2f,  23.4f),  48f, 1.05f, false),
                (5, new Vector2(  7.6f,  24.2f), 175f, 1.12f, false),
                (2, new Vector2( 14.2f,  21.4f), 240f, 0.78f, false),
            };

            for (int i = 0; i < falesias.Length; i++)
            {
                var f = falesias[i];
                Transform pai = i < 6 ? paiDecor : paiForte;
                float fracao = 0.38f + (i % 3) * 0.03f; // 38% a 44% da altura enterrada no terreno
                ColocarRochaEnterrada(pai, $"RochedoPirata_{f.rockIdx}", $"Falesia_{i + 1:00}", f.pos, f.giro, f.escala, fracao);

                if (f.comGrupo)
                {
                    float rad = f.giro * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                    Vector2 perp = new Vector2(-dir.y, dir.x);
                    int sub = (f.rockIdx % 5) + 1;
                    ColocarRochaEnterrada(pai, $"RochedoPirata_{sub}", $"FalesiaPedra_{i + 1:00}",
                        f.pos + dir * (2.15f * f.escala), f.giro + 85f, f.escala * 0.46f, fracaoEnterrada: 0.40f);
                    Vector2 posArb = f.pos + perp * (1.85f * f.escala);
                    string prefArb = (i & 1) == 0 ? "ArbustoPirata_G" : "ArbustoPirata_M";
                    if (PodeColocarArbustoGrande(posArb, arbustosGrandes)) arbustosGrandes.Add(posArb);
                    else prefArb = "ArbustoPirata_P";
                    ColocarVegetacaoEnterrada(pai, prefArb, $"FalesiaArbusto_{i + 1:00}", posArb,
                        f.giro + 160f, EscalaVegetacaoDeterministica(200 + i * 11), FracaoEnterradaDeterministica(200 + i * 7));
                }
            }
        }

        private static void MontarDestrocosEBauSubmerso(Transform pai, Material matBrilho)
        {
            // Destroços submersos formando cenário rico no fundo da BAÍA RASA (y entre -2.8 e -6.6 m).
            ColocarNoChao(pai, "DestrocoSubmerso_A", "DestrocoSub_1",
                new Vector2(-9.2f, -12.5f), giroY: 28f, escala: 1.05f, afundar: 0.14f);
            ColocarNoChao(pai, "DestrocoSubmerso_B", "DestrocoSub_2",
                new Vector2(-1.2f, -14.8f), giroY: -52f, escala: 1.00f, afundar: 0.14f);
            ColocarNoChao(pai, "DestrocoSubmerso_A", "DestrocoSub_3",
                new Vector2(-7.8f, -20.6f), giroY: 158f, escala: 0.96f, afundar: 0.14f);
            ColocarNoChao(pai, "DestrocoSubmerso_B", "DestrocoSub_4",
                new Vector2(2.8f, -18.5f), giroY: 112f, escala: 0.92f, afundar: 0.14f);

            // 2 Âncoras velhas no fundo da baía (uma delas guarda o colecionável submerso da âncora)
            ColocarNoChao(pai, "Ancora", "Ancora_BaiaOeste",
                new Vector2(-12.2f, -15.8f), giroY: 44f, escala: 1.15f, afundar: 0.06f);
            ColocarNoChao(pai, "Ancora", "Ancora_BaiaLeste",
                new Vector2(5.4f, -13.2f), giroY: -68f, escala: 1.00f, afundar: 0.06f);

            // Baú Submerso interativo no coração da baía (-5.5, -17.5 -> y ≈ -5.7 m):
            // Base + Tampa na dobradiça exata (0.0, 0.42, -0.28) + brilho dourado.
            Vector2 posBau = new Vector2(-5.2f, -17.4f);
            GameObject bau = ColocarNoChao(pai, "BauSubmerso_Base", "BauSubmerso",
                posBau, giroY: 22f, escala: 1.05f, afundar: 0.05f);

            GameObject tampa = InstanciarPrefab(bau.transform, "BauSubmerso_Tampa", "BauSubmerso_Tampa",
                EncaixeBauSubTampa, Vector3.zero, 1.0f);
            GameObject brilhoBau = InstanciarBrilho(bau.transform, "BrilhoBauSubmerso",
                new Vector3(0f, 0.56f, 0f), 0.28f, matBrilho);

            var compBau = bau.AddComponent<BauSubmersoInteragivel>();
            var soBau = new SerializedObject(compBau);
            soBau.FindProperty("idIlha").stringValue = "pirata";
            soBau.FindProperty("idColeta").stringValue = "pirata/bau_submerso";
            soBau.FindProperty("tampa").objectReferenceValue = tampa.transform;
            soBau.FindProperty("rotacaoAbertaExtra").vector3Value = new Vector3(-75f, 0f, 0f);
            soBau.FindProperty("duracao").floatValue = 0.65f;
            soBau.FindProperty("visualBrilho").objectReferenceValue = brilhoBau;
            soBau.FindProperty("chaveRotulo").stringValue = "pirata.abrir_bau_submerso";

            SerializedProperty propItens = soBau.FindProperty("itens");
            (string id, int qtd)[] saqueBau = { ("sucata_rara", 2), ("polvora", 2), ("cartucho", 1) };
            propItens.arraySize = saqueBau.Length;
            for (int i = 0; i < saqueBau.Length; i++)
            {
                SerializedProperty el = propItens.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("id").stringValue = saqueBau[i].id;
                el.FindPropertyRelative("quantidade").intValue = saqueBau[i].qtd;
            }
            soBau.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void MontarCorais(Transform pai)
        {
            // 15 corais coloridos (salmão, lilás, amarelo) formando recifes naturais na baía rasa (-1.8 a -6.8 m).
            (string modelo, Vector2 pos, float giro, float escala)[] corais =
            {
                ("Coral_A", new Vector2(-11.4f, -10.8f), 15f, 1.15f),
                ("Coral_B", new Vector2(-10.2f, -11.6f), 140f, 1.05f),
                ("Coral_C", new Vector2(-8.2f,  -10.2f), 220f, 1.10f),
                ("Coral_A", new Vector2(-12.6f, -14.2f), 65f, 1.25f),
                ("Coral_C", new Vector2(-7.0f,  -16.0f), 310f, 1.20f),
                ("Coral_B", new Vector2(-3.4f,  -16.6f), 90f, 1.18f),
                ("Coral_A", new Vector2(-6.4f,  -19.2f), 195f, 1.30f),
                ("Coral_C", new Vector2(-2.6f,  -20.4f), 40f, 1.22f),
                ("Coral_B", new Vector2(0.8f,   -17.2f), 255f, 1.15f),
                ("Coral_A", new Vector2(1.6f,   -13.4f), 120f, 1.10f),
                ("Coral_C", new Vector2(4.2f,   -15.6f), 280f, 1.18f),
                ("Coral_B", new Vector2(6.2f,   -11.4f), 35f, 1.05f),
                ("Coral_A", new Vector2(-4.8f,  -11.8f), 175f, 0.95f),
                ("Coral_C", new Vector2(-10.0f, -18.8f), 330f, 1.28f),
                ("Coral_B", new Vector2(3.6f,   -21.0f), 80f, 1.20f),
            };

            for (int i = 0; i < corais.Length; i++)
            {
                var c = corais[i];
                ColocarNoChao(pai, c.modelo, $"Coral_{i + 1:00}", c.pos, c.giro, c.escala, afundar: 0.08f);
            }
        }

        private static void MontarAlgas(Transform pai)
        {
            // 20 tufos de algas (Alga_A/B com material AlgaPirata.mat + _ONDULAR) balançando na baía rasa.
            (string modelo, Vector2 pos, float giro, float escala)[] algas =
            {
                ("Alga_A", new Vector2(-10.8f, -13.2f), 22f, 1.15f),
                ("Alga_B", new Vector2(-9.6f,  -14.4f), 110f, 1.05f),
                ("Alga_A", new Vector2(-8.6f,  -16.8f), 205f, 1.25f),
                ("Alga_B", new Vector2(-7.2f,  -13.8f), 310f, 1.10f),
                ("Alga_A", new Vector2(-5.8f,  -15.2f), 45f, 1.20f),
                ("Alga_B", new Vector2(-4.0f,  -18.8f), 165f, 1.15f),
                ("Alga_A", new Vector2(-6.8f,  -21.8f), 260f, 1.30f),
                ("Alga_B", new Vector2(-3.2f,  -13.2f), 80f, 1.00f),
                ("Alga_A", new Vector2(-1.6f,  -16.8f), 190f, 1.22f),
                ("Alga_B", new Vector2(0.2f,   -19.6f), 295f, 1.18f),
                ("Alga_A", new Vector2(1.8f,   -16.0f), 35f, 1.15f),
                ("Alga_B", new Vector2(3.4f,   -13.8f), 145f, 1.05f),
                ("Alga_A", new Vector2(4.8f,   -17.4f), 235f, 1.24f),
                ("Alga_B", new Vector2(6.8f,   -14.2f), 340f, 1.10f),
                ("Alga_A", new Vector2(-13.4f, -16.6f), 70f, 1.28f),
                ("Alga_B", new Vector2(-11.8f, -18.2f), 185f, 1.12f),
                ("Alga_A", new Vector2(-8.8f,  -19.4f), 285f, 1.25f),
                ("Alga_B", new Vector2(-0.6f,  -12.4f), 15f, 0.95f),
                ("Alga_A", new Vector2(2.6f,   -20.2f), 125f, 1.20f),
                ("Alga_B", new Vector2(-5.0f,  -20.6f), 245f, 1.14f),
            };

            for (int i = 0; i < algas.Length; i++)
            {
                var a = algas[i];
                ColocarNoChao(pai, a.modelo, $"Alga_{i + 1:00}", a.pos, a.giro, a.escala, afundar: 0.06f);
            }
        }

        private static void MontarPalmeirasEBandeiras(Transform pai, List<Vector2> arbustosGrandes)
        {
            // M1-06: 13 palmeiras CC0 detalhadas em grupos naturais de 2-3 árvores (alturas variadas),
            // deixando o corredor da câmera PontoFotoDentro rumo ao forte desobstruído!
            (string prefab, Vector2 pos, float giro, float escala, bool comGrupoBase)[] palmeiras =
            {
                // Grupo ponta oeste da baía
                ("PalmeiraTorta",      new Vector2(-14.2f, -5.2f),  35f, 1.08f, true),
                ("PalmeiraRetaPirata", new Vector2(-12.6f, -6.4f), 140f, 0.86f, false),
                // Grupo atrás do naufrágio
                ("PalmeiraTorta",      new Vector2(-14.6f,  6.8f), 115f, 1.14f, true),
                ("PalmeiraRetaPirata", new Vector2(-13.2f,  9.2f), 235f, 0.92f, false),
                // Palmeira junto à MesaMapa (sem bloquear a câmera)
                ("PalmeiraTorta",      new Vector2( -2.2f, -2.6f), 225f, 0.96f, true),
                // Grupo praia leste + cabo leste (emoldura o cais quebrado)
                ("PalmeiraTorta",      new Vector2( 11.4f, -4.2f), 315f, 1.10f, true),
                ("PalmeiraRetaPirata", new Vector2( 13.4f, -5.4f),  75f, 0.90f, false),
                ("PalmeiraTorta",      new Vector2( 15.8f,  2.2f), 250f, 1.06f, true),
                ("PalmeiraRetaPirata", new Vector2( 16.8f,  0.4f),  18f, 0.88f, false),
                // Grupo encosta leste e oeste do forte
                ("PalmeiraTorta",      new Vector2( 14.8f,  8.8f), 165f, 0.98f, true),
                ("PalmeiraTorta",      new Vector2( -6.5f, 15.6f),  48f, 1.05f, true),
                ("PalmeiraRetaPirata", new Vector2( -8.6f, 13.8f), 185f, 0.88f, false),
                ("PalmeiraRetaPirata", new Vector2(  8.6f,  6.8f), 295f, 0.94f, true),
            };
            for (int i = 0; i < palmeiras.Length; i++)
            {
                var p = palmeiras[i];
                ColocarNoChao(pai, p.prefab, $"Palmeira_{i + 1:00}", p.pos, p.giro, p.escala, afundar: 0.16f);

                if (p.comGrupoBase)
                {
                    float a = i * 1.1f + 0.4f;
                    Vector2 offA = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.65f;
                    Vector2 offB = new Vector2(Mathf.Cos(a + 2.2f), Mathf.Sin(a + 2.2f)) * 1.85f;
                    Vector2 posArbA = p.pos + offA;
                    Vector2 posArbB = p.pos + offB;
                    string prefA = PodeColocarArbustoGrande(posArbA, arbustosGrandes) ? "ArbustoPirata_G" : "ArbustoPirata_P";
                    if (EhArbustoGrande(prefA)) arbustosGrandes.Add(posArbA);
                    ColocarVegetacaoEnterrada(pai, prefA, $"ArbustoPalmeira_{i + 1:00}_A", posArbA,
                        p.giro + 50f, EscalaVegetacaoDeterministica(400 + i * 13), FracaoEnterradaDeterministica(400 + i * 5));
                    ColocarVegetacaoEnterrada(pai, "ArbustoPirata_P", $"ArbustoPalmeira_{i + 1:00}_B", posArbB,
                        p.giro + 185f, EscalaVegetacaoDeterministica(450 + i * 17), FracaoEnterradaDeterministica(450 + i * 7));
                    ColocarRochaEnterrada(pai, $"PedrinhaPirata_{(i % 2) + 1}", $"PedraPalmeira_{i + 1:00}",
                        p.pos - offA * 0.95f, p.giro + 120f, 0.95f, fracaoEnterrada: 0.40f, camadaDetalhe: true);
                }
            }

            // 3 Bandeiras piratas rasgadas (praia junto ao naufrágio, entrada do forte e pátio da torre)
            ColocarNoChao(pai, "BandeiraRasgada", "Bandeira_Praia",
                new Vector2(-2.8f, 1.6f), giroY: 20f, escala: 1.05f, afundar: 0.10f);
            InstanciarPrefab(pai, "BandeiraRasgada", "Bandeira_ForteEntrada",
                new Vector3(1.1f, GerarTerrenoPirata.AlturaPatioForte - 0.08f, 11.4f), new Vector3(0f, 165f, 0f), 1.05f);
            InstanciarPrefab(pai, "BandeiraRasgada", "Bandeira_ForteTorre",
                new Vector3(6.4f, GerarTerrenoPirata.AlturaPatioForte - 0.08f, 16.8f), new Vector3(0f, 215f, 0f), 1.10f);
        }

        private static void MontarDecoracaoPraiaEForte(Transform pai, Vector2 posFotoXZ, List<Vector2> arbustosGrandes)
        {
            // Bloco A7: barris, caixotes e sacos (MedievalHexagon barrel, crate_*, sack), cordas, caveiras e conchas.
            (Vector2 pos, float giro, float escala)[] barris =
            {
                (new Vector2(-4.4f, -1.6f), 25f, 1.00f),
                (new Vector2(2.6f,  0.5f),  140f, 0.95f),
                (new Vector2(12.2f, -2.0f), 235f, 1.05f),
                (new Vector2(-8.0f, 9.2f),  70f, 0.98f),
                (new Vector2(5.4f,  12.4f), 310f, 1.00f),
                (new Vector2(1.2f,  17.2f), 185f, 0.96f),
            };
            for (int i = 0; i < barris.Length; i++)
                ColocarNoChao(pai, "BarrilQuebrado", $"Barril_{i + 1}", barris[i].pos, barris[i].giro, barris[i].escala, afundar: 0.06f);

            // Grupos de suprimentos piratas (barris, caixotes e sacos MedievalHexagon) na praia, cais e pátio do forte
            ColocarNoChao(pai, "CaixotesPirataCC0", "Suprimentos_PraiaCentro", new Vector2(5.2f, 2.4f), 18f, 0.96f, afundar: 0.05f);
            MarcarCamadaDetalhe(ColocarNoChao(pai, "CaixotePequenoPirata", "Suprimentos_PraiaCentroPeq", new Vector2(5.9f, 1.9f), 64f, 0.92f, afundar: 0.04f));
            MarcarCamadaDetalhe(ColocarNoChao(pai, "SacoPirataCC0", "Suprimentos_SacoPraia1", new Vector2(4.5f, 2.8f), 120f, 1.05f, afundar: 0.04f));

            ColocarNoChao(pai, "BarrilPirataCC0",   "Suprimentos_BarrilMesa",  new Vector2(0.0f, 1.8f), 125f, 0.95f, afundar: 0.05f);
            MarcarCamadaDetalhe(ColocarNoChao(pai, "SacoPirataCC0", "Suprimentos_SacoMesa", new Vector2(0.5f, 2.3f), 42f, 1.00f, afundar: 0.04f));

            ColocarNoChao(pai, "CaixotesPirataCC0", "Suprimentos_ForteOeste",  new Vector2(-0.6f, 13.4f), 85f, 1.00f, afundar: 0.05f);
            MarcarCamadaDetalhe(ColocarNoChao(pai, "SacoPirataCC0", "Suprimentos_SacoForteOeste", new Vector2(0.2f, 13.1f), 205f, 1.05f, afundar: 0.04f));

            ColocarNoChao(pai, "BarrilPirataCC0",   "Suprimentos_ForteLeste",  new Vector2(11.4f, 14.8f), 210f, 1.00f, afundar: 0.05f);
            MarcarCamadaDetalhe(ColocarNoChao(pai, "CaixotePequenoPirata", "Suprimentos_ForteLestePeq", new Vector2(10.7f, 14.2f), 15f, 0.95f, afundar: 0.04f));
            MarcarCamadaDetalhe(ColocarNoChao(pai, "SacoPirataCC0", "Suprimentos_SacoCais", new Vector2(9.6f, -3.9f), 88f, 1.00f, afundar: 0.04f));

            (Vector2 pos, float giro, float escala)[] cordas =
            {
                (new Vector2(-3.4f, 0.2f),  40f, 1.10f),
                (new Vector2(0.4f,  2.2f),  155f, 1.00f),
                (new Vector2(13.2f, -4.6f), 275f, 1.05f),
                (new Vector2(4.8f,  16.2f), 90f, 1.00f),
            };
            for (int i = 0; i < cordas.Length; i++)
                MarcarCamadaDetalhe(ColocarNoChao(pai, "CordaEnrolada", $"CordaDecor_{i + 1}", cordas[i].pos, cordas[i].giro, cordas[i].escala, afundar: 0.03f));

            (Vector2 pos, float giro, float escala)[] caveiras =
            {
                (new Vector2(-6.2f, -4.6f), 160f, 1.20f),
                (new Vector2(1.9f,  10.0f), 195f, 1.25f),
                (new Vector2(7.6f,  14.8f), 230f, 1.20f),
                (new Vector2(-3.8f, -17.2f), 45f, 1.35f), // submersa perto do baú!
            };
            for (int i = 0; i < caveiras.Length; i++)
                MarcarCamadaDetalhe(ColocarNoChao(pai, "Caveira", $"Caveira_{i + 1}", caveiras[i].pos, caveiras[i].giro, caveiras[i].escala, afundar: 0.02f));

            (Vector2 pos, float giro, float escala)[] conchas =
            {
                (new Vector2(-1.4f, -6.2f), 20f, 1.30f),
                (new Vector2(5.2f,  -4.8f), 135f, 1.25f),
                (new Vector2(8.8f,  -6.0f), 240f, 1.35f),
                (new Vector2(-12.6f, -7.4f), 65f, 1.20f),
                (new Vector2(15.2f, -1.8f), 310f, 1.25f),
                (new Vector2(-2.2f, -10.8f), 190f, 1.40f),
                (new Vector2(-7.6f, -14.2f), 85f, 1.35f),
                (new Vector2(2.0f,  -15.4f), 270f, 1.30f),
            };
            for (int i = 0; i < conchas.Length; i++)
                MarcarCamadaDetalhe(ColocarNoChao(pai, "Concha", $"Concha_{i + 1}", conchas[i].pos, conchas[i].giro, conchas[i].escala, afundar: 0.01f));

            // Bloco A1 + A7 + A8-04: folhagem tingida (verde tropical fundo, camada 8, enterrada 20-30%, tamanho 0,75-1,25, sem amontoar).
            Vector2[] pontosRestinga =
            {
                new Vector2(-1.8f, -5.2f), // afastado do corredor frontal do PontoFotoDentro
                new Vector2( 6.6f, -1.0f),
                new Vector2( 7.6f,  2.4f),
                new Vector2( 9.4f,  4.8f),
                new Vector2(12.2f,  5.2f),
                new Vector2( 0.8f,  6.8f),
                new Vector2(-1.4f,  8.0f),
                new Vector2(-4.2f,  9.2f),
                new Vector2(-9.6f, 11.4f),
                new Vector2(-12.4f, 4.2f),
                new Vector2(-13.8f, -2.2f),
                new Vector2( 11.2f, -0.4f),
                new Vector2( 5.4f,  7.4f),
                new Vector2( 8.2f,  8.0f),
            };
            for (int i = 0; i < pontosRestinga.Length; i++)
            {
                Vector2 p = pontosRestinga[i];
                if ((p - posFotoXZ).sqrMagnitude < 20.25f) continue; // mantém 4,5 m livres em torno do PontoFotoDentro

                float g = i * 53f + 18f;
                string modeloArb = (i % 3) == 0 ? "ArbustoPirata_G" : ((i % 3) == 1 ? "ArbustoPirata_M" : "ArbustoPirata_P");
                if (EhArbustoGrande(modeloArb))
                {
                    if (PodeColocarArbustoGrande(p, arbustosGrandes)) arbustosGrandes.Add(p);
                    else modeloArb = "ArbustoPirata_P";
                }
                ColocarVegetacaoEnterrada(pai, modeloArb, $"RestingaArbusto_{i + 1:00}", p,
                    g, EscalaVegetacaoDeterministica(600 + i * 19), FracaoEnterradaDeterministica(600 + i * 7));

                Vector2 posCapA = p + new Vector2(0.85f, 0.55f);
                if ((posCapA - posFotoXZ).sqrMagnitude >= 20.25f)
                {
                    ColocarVegetacaoEnterrada(pai, "CapimPirata_CC0", $"RestingaCapim_{i + 1:00}_A", posCapA,
                        g + 70f, EscalaVegetacaoDeterministica(650 + i * 11), FracaoEnterradaDeterministica(650 + i * 3));
                }

                Vector2 posCapB = p + new Vector2(-0.75f, 0.45f);
                if ((posCapB - posFotoXZ).sqrMagnitude >= 20.25f)
                {
                    ColocarVegetacaoEnterrada(pai, "CapimPirata_B", $"RestingaCapim_{i + 1:00}_B", posCapB,
                        g + 190f, EscalaVegetacaoDeterministica(700 + i * 13), FracaoEnterradaDeterministica(700 + i * 5));
                }

                if ((i & 1) == 0)
                {
                    Vector2 posPedra = p + new Vector2(-0.6f, -0.7f);
                    if ((posPedra - posFotoXZ).sqrMagnitude >= 20.25f)
                    {
                        ColocarRochaEnterrada(pai, $"PedrinhaPirata_{(i % 2) + 1}", $"RestingaPedra_{i + 1:00}",
                            posPedra, g + 120f, 0.88f, fracaoEnterrada: 0.40f, camadaDetalhe: true);
                    }
                }
            }
        }

        // ---------- Puzzle 1: "O mapa rasgado" (3 PedacoMapa na MesaMapa -> revela as 3 alavancas nas ruínas) ----------

        private static void MontarPuzzleMapaRasgado(Transform pai, GameObject[] marcasAlavancas)
        {
            var setor = new GameObject("Puzzle_MapaRasgado");
            setor.transform.SetParent(pai, false);

            // MesaMapa na praia central clara (fácil de ver na chegada e na vista 20_ilha_de_dentro.png!)
            GameObject mesa = ColocarNoChao(setor.transform, "MesaMapa", "MesaMapa",
                new Vector2(1.4f, 0.8f), giroY: 168f, escala: 1.0f, afundar: 0.04f);

            GatilhoEncaixe encA = CriarEncaixeMapa(mesa.transform, "Encaixe_Mapa_A", "pirata/mapa/pedaco_a",
                "pedaco_mapa_a", "PedacoMapa_A", EncaixeMapaA);
            GatilhoEncaixe encB = CriarEncaixeMapa(mesa.transform, "Encaixe_Mapa_B", "pirata/mapa/pedaco_b",
                "pedaco_mapa_b", "PedacoMapa_B", EncaixeMapaB);
            GatilhoEncaixe encC = CriarEncaixeMapa(mesa.transform, "Encaixe_Mapa_C", "pirata/mapa/pedaco_c",
                "pedaco_mapa_c", "PedacoMapa_C", EncaixeMapaC);

            // Recompensa: acende as 3 marcas sobre as alavancas nas ruínas + texto curto + 120 XP.
            var recRevelar = setor.AddComponent<RecompensaRevelarMapa>();
            var soRev = new SerializedObject(recRevelar);
            SerializedProperty propMarcas = soRev.FindProperty("marcasAlavancas");
            propMarcas.arraySize = marcasAlavancas.Length;
            for (int i = 0; i < marcasAlavancas.Length; i++)
                propMarcas.GetArrayElementAtIndex(i).objectReferenceValue = marcasAlavancas[i];
            soRev.FindProperty("chaveAviso").stringValue = "pirata.mapa_revelado";
            soRev.ApplyModifiedPropertiesWithoutUndo();

            var recXP = setor.AddComponent<RecompensaDarXP>();
            ConfigurarDarXP(recXP, 120, FontesXP.Puzzle);

            var controlador = setor.AddComponent<ControladorPuzzle>();
            ConfigurarControlador(
                controlador,
                "pirata/mapa_rasgado",
                "pirata",
                TipoCondicaoPuzzle.Todas,
                new (Gatilho, int)[] { (encA, 1), (encB, 1), (encC, 1) },
                new RecompensaPuzzle[] { recRevelar, recXP },
                reiniciarAoErrar: false);
        }

        private static GatilhoEncaixe CriarEncaixeMapa(Transform paiMesa, string nome, string idGatilho,
            string idItem, string prefabPedaco, Vector3 posLocal)
        {
            var encObj = new GameObject(nome);
            encObj.transform.SetParent(paiMesa, false);
            encObj.transform.localPosition = posLocal;
            encObj.transform.localRotation = Quaternion.identity;

            var col = encObj.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.34f, 0.36f, 0.68f);

            GameObject visual = InstanciarPrefab(encObj.transform, prefabPedaco, "VisualEncaixado",
                Vector3.zero, Vector3.zero, 1.0f);
            visual.SetActive(false);

            var encaixe = encObj.AddComponent<GatilhoEncaixe>();
            ConfigurarGatilhoEncaixe(encaixe, idGatilho, idItem, valorAlvo: 1, consumirItem: true, visualEncaixado: visual);
            // Remove do cone de mira assim que preenchido, facilitando encaixar o pedaço vizinho no celular.
            encObj.AddComponent<DesativarInteracaoAoPreencher>();
            return encaixe;
        }

        // ---------- Puzzle 2: "O cofre do capitão" (Combinação 1, 0, 1 nas 3 alavancas -> abre Cofre + blueprints + ouro + XP) ----------

        private static GameObject[] MontarPuzzleCofreCapitao(Transform pai, Material matBrilho)
        {
            var setor = new GameObject("Puzzle_CofreCapitao");
            setor.transform.SetParent(pai, false);

            float yForte = GerarTerrenoPirata.AlturaPatioForte - 0.05f;

            // 1. As 3 Alavancas nas ruínas do forte (Arco, Canhão, Torre).
            // Estado inicial: Arco = 0, Canhão = 1 (já puxada!), Torre = 0.
            // Combinação no Diário do Capitão: Arco = 1, Canhão = 0, Torre = 1 (exige ler o diário e ajustar todas as 3!).
            (string nome, string idGatilho, Vector3 pos, float giroY, int valorInicial, int valorAlvo)[] alavancasSpec =
            {
                ("Alavanca_1_Arco",   "pirata/cofre/alavanca_1", new Vector3(-0.2f, yForte, 11.7f), 175f, 0, 1),
                ("Alavanca_2_Canhao", "pirata/cofre/alavanca_2", new Vector3(-1.1f, yForte, 16.9f),  92f, 1, 0),
                ("Alavanca_3_Torre",  "pirata/cofre/alavanca_3", new Vector3(11.9f, yForte, 12.8f), -82f, 0, 1),
            };

            var gatilhos = new GatilhoAlavanca[alavancasSpec.Length];
            var marcas = new GameObject[alavancasSpec.Length];

            for (int i = 0; i < alavancasSpec.Length; i++)
            {
                var a = alavancasSpec[i];
                GameObject baseObj = InstanciarPrefab(setor.transform, "Alavanca_Base", a.nome,
                    a.pos, new Vector3(0f, a.giroY, 0f), 1.05f);

                GameObject hasteObj = InstanciarPrefab(baseObj.transform, "Alavanca_Haste", "Alavanca_Haste",
                    EncaixeAlavancaHaste, new Vector3(a.valorInicial != 0 ? 35f : -35f, 0f, 0f), 1.0f);

                // Marca luminosa emissiva acima da alavanca (nasce desligada; acende quando "O mapa rasgado" é resolvido!).
                GameObject marcaObj = InstanciarPrefab(baseObj.transform, "MarcaAlavanca", $"MarcaAlavanca_{i + 1}",
                    new Vector3(0f, 1.55f, 0f), Vector3.zero, 1.0f);
                marcaObj.SetActive(false);
                marcas[i] = marcaObj;

                var alavanca = baseObj.AddComponent<GatilhoAlavanca>();
                ConfigurarGatilhoAlavanca(alavanca, a.idGatilho, a.valorInicial, hasteObj.transform);
                gatilhos[i] = alavanca;
            }

            // 2. Cofre do Capitão dentro da TorreForte (visível e acessível pela porta aberta da torre voltada para o pátio!).
            GameObject cofre = InstanciarPrefab(setor.transform, "Cofre_Corpo", "Cofre_Do_Capitao",
                new Vector3(9.4f, yForte + 0.14f, 17.0f), new Vector3(0f, -135f, 0f), 1.10f);

            GameObject porta = InstanciarPrefab(cofre.transform, "Cofre_Porta", "Cofre_Porta",
                EncaixeCofrePorta, Vector3.zero, 1.0f);

            GameObject disco1 = InstanciarPrefab(porta.transform, "Cofre_Disco_1", "Cofre_Disco_1",
                EncaixeCofreDisco1, Vector3.zero, 1.0f);
            GameObject disco2 = InstanciarPrefab(porta.transform, "Cofre_Disco_2", "Cofre_Disco_2",
                EncaixeCofreDisco2, Vector3.zero, 1.0f);
            GameObject disco3 = InstanciarPrefab(porta.transform, "Cofre_Disco_3", "Cofre_Disco_3",
                EncaixeCofreDisco3, Vector3.zero, 1.0f);

            // Sincroniza os 3 discos na porta do cofre conforme o jogador mexe nas alavancas.
            var syncDiscos = cofre.AddComponent<SincronizarDiscosCofre>();
            var soSync = new SerializedObject(syncDiscos);
            SerializedProperty propAlav = soSync.FindProperty("alavancas");
            SerializedProperty propDisc = soSync.FindProperty("discos");
            propAlav.arraySize = 3;
            propDisc.arraySize = 3;
            propAlav.GetArrayElementAtIndex(0).objectReferenceValue = gatilhos[0];
            propAlav.GetArrayElementAtIndex(1).objectReferenceValue = gatilhos[1];
            propAlav.GetArrayElementAtIndex(2).objectReferenceValue = gatilhos[2];
            propDisc.GetArrayElementAtIndex(0).objectReferenceValue = disco1.transform;
            propDisc.GetArrayElementAtIndex(1).objectReferenceValue = disco2.transform;
            propDisc.GetArrayElementAtIndex(2).objectReferenceValue = disco3.transform;
            soSync.ApplyModifiedPropertiesWithoutUndo();

            // Tesouro visível dentro do cofre (pilha de ouro + brilho dourado que acende ao abrir).
            GameObject ouroDentro = InstanciarPrefab(cofre.transform, "OuroPirata", "Ouro_InteriorCofre",
                new Vector3(0f, 0.54f, 0.02f), new Vector3(0f, 18f, 0f), 1.15f);
            GameObject brilhoCofre = InstanciarBrilho(cofre.transform, "BrilhoTesouroCofre",
                new Vector3(0f, 0.72f, 0.08f), 0.28f, matBrilho);
            brilhoCofre.SetActive(false);

            // 3. Recompensas do Cofre do Capitão:
            //    - Porta do cofre gira -105° em Y local;
            //    - Acende brilho interno do ouro;
            //    - Blueprint da Roupa Térmica + Blueprint da Besta;
            //    - Ouro (x3) + Sucata rara (x2);
            //    - 200 XP (FontesXP.Puzzle).
            var recPorta = porta.AddComponent<RecompensaAbrirPorta>();
            ConfigurarAbrirPorta(recPorta, porta.transform,
                deslocamento: Vector3.zero, rotacaoExtra: new Vector3(0f, -105f, 0f),
                duracao: 1.0f, colisorBloqueio: null);

            var recBrilho = setor.AddComponent<RecompensaAtivarObjeto>();
            ConfigurarAtivarObjetos(recBrilho, new[] { brilhoCofre, ouroDentro }, estadoAtivo: true);

            var recBpRoupa = setor.AddComponent<RecompensaDarBlueprint>();
            ConfigurarRecompensaBlueprint(recBpRoupa, "roupa_termica", "blueprint_roupa_termica",
                aprenderNaHora: true, Array.Empty<string>());

            var recBpBesta = setor.AddComponent<RecompensaDarBlueprint>();
            ConfigurarRecompensaBlueprint(recBpBesta, "besta", "blueprint_besta",
                aprenderNaHora: true, Array.Empty<string>());

            var recOuro = setor.AddComponent<RecompensaDarItem>();
            ConfigurarDarItens(recOuro, new (string, int)[]
            {
                ("ouro", 3),
                ("sucata_rara", 2),
            });

            var recXP = setor.AddComponent<RecompensaDarXP>();
            ConfigurarDarXP(recXP, 200, FontesXP.Puzzle);

            var controlador = setor.AddComponent<ControladorPuzzle>();
            ConfigurarControlador(
                controlador,
                "pirata/cofre_capitao",
                "pirata",
                TipoCondicaoPuzzle.Combinacao,
                new (Gatilho, int)[]
                {
                    (gatilhos[0], alavancasSpec[0].valorAlvo),
                    (gatilhos[1], alavancasSpec[1].valorAlvo),
                    (gatilhos[2], alavancasSpec[2].valorAlvo),
                },
                new RecompensaPuzzle[] { recPorta, recBrilho, recBpRoupa, recBpBesta, recOuro, recXP },
                reiniciarAoErrar: false);

            return marcas;
        }

        // ---------- 7 Colecionáveis (3 Pedaços de Mapa chave + 4 pistas/artefatos; 3 submersos na baía!) ----------

        private static void MontarColecionaveis(Transform pai, Material matBrilho)
        {
            (string nome, string id, TipoColecionavel tipo, string idItem, string prefab, Vector3 pos, Vector3 rot, float escala, bool relativoChao)[] lista =
            {
                // 3 Pedaços do Mapa (TipoColecionavel.Chave -> entregam pedaco_mapa_a/b/c na mochila!)
                // 1) PedacoMapa_A: dentro do casco aberto da proa do navio naufragado
                ("Colecionavel_MapaA", "pirata/mapa_a", TipoColecionavel.Chave, "pedaco_mapa_a", "PedacoMapa_A",
                    new Vector3(-5.0f, 0.55f, 8.2f), new Vector3(12f, 35f, 0f), 1.35f, true),

                // 2) PedacoMapa_B: junto ao canhão caído na praia leste
                ("Colecionavel_MapaB", "pirata/mapa_b", TipoColecionavel.Chave, "pedaco_mapa_b", "PedacoMapa_B",
                    new Vector3(13.8f, 0.16f, -2.6f), new Vector3(14f, 210f, 0f), 1.35f, true),

                // 3) PedacoMapa_C (SUBMERSO, ~-5.5 m): ao lado do Baú Submerso no fundo da baía (exige mergulhar!)
                ("Colecionavel_MapaC_Submerso", "pirata/mapa_c", TipoColecionavel.Chave, "pedaco_mapa_c", "PedacoMapa_C",
                    new Vector3(-4.2f, 0.22f, -16.9f), new Vector3(18f, 120f, 0f), 1.45f, true),

                // 4) Pista do Casco (perto da entrada da popa do navio naufragado)
                ("Colecionavel_PistaCasco", "pirata/pista_casco", TipoColecionavel.Pista, "", "Concha",
                    new Vector3(-7.6f, 0.14f, 1.4f), new Vector3(0f, 55f, 0f), 1.45f, true),

                // 5) Pista da Baía (SUBMERSO, ~-4.0 m): entre os destroços e corais submersos
                ("Colecionavel_PistaBaia_Submerso", "pirata/pista_baia", TipoColecionavel.Pista, "", "Concha",
                    new Vector3(-1.4f, 0.22f, -14.2f), new Vector3(0f, 145f, 0f), 1.55f, true),

                // 6) Artefato da Âncora (SUBMERSO, ~-4.8 m): relíquia dourada presa junto à âncora oeste da baía
                ("Colecionavel_ArtefatoAncora_Submerso", "pirata/artefato_ancora", TipoColecionavel.Artefato, "", "OuroPirata",
                    new Vector3(-11.4f, 0.20f, -15.4f), new Vector3(0f, 25f, 0f), 1.15f, true),

                // 7) Pista do Vulcão (no alto do forte, apontando o preparo de roupa térmica para a próxima ilha)
                ("Colecionavel_PistaVulcao", "pirata/pista_vulcao", TipoColecionavel.Pista, "", "Caveira",
                    new Vector3(3.4f, GerarTerrenoPirata.AlturaPatioForte + 0.08f, 17.6f), new Vector3(0f, 180f, 0f), 1.35f, false),
            };

            for (int i = 0; i < lista.Length; i++)
            {
                var c = lista[i];
                var obj = new GameObject(c.nome);
                obj.transform.SetParent(pai, false);
                float y = c.relativoChao ? GerarTerrenoPirata.Altura(c.pos.x, c.pos.z) + c.pos.y : c.pos.y;
                obj.transform.localPosition = new Vector3(c.pos.x, y, c.pos.z);

                var colisor = obj.AddComponent<SphereCollider>();
                colisor.isTrigger = true;
                colisor.center = new Vector3(0f, 0.36f, 0f);
                colisor.radius = 1.25f;

                GameObject visual = InstanciarPrefab(obj.transform, c.prefab, "Visual",
                    new Vector3(0f, 0.10f, 0f), c.rot, c.escala);
                foreach (Collider colFilho in visual.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(colFilho);

                GameObject brilho = InstanciarBrilho(obj.transform, "Brilho", new Vector3(0f, 0.52f, 0f), 0.26f, matBrilho);
                var comp = obj.AddComponent<Colecionavel>();
                ConfigurarColecionavel(comp, c.id, "pirata", c.tipo, "colecionavel." + c.id,
                    idItemOuReceita: c.idItem, quantidade: 1, xp: 30, distanciaBrilho: 6.5f,
                    rendererBrilho: brilho.GetComponent<Renderer>(), coletarPorProximidade: true);
            }
        }

        // ---------- Recursos coletáveis (sucata_rara, tecido, polvora, cartucho, corda) ----------

        private static void MontarRecursos(Transform pai)
        {
            // 4 Sucatas raras (naufrágio, baía submersa e ruínas do forte)
            Vector2[] posSucata =
            {
                new Vector2(-7.8f,  3.4f),
                new Vector2(-8.4f, -13.2f), // submersa junto ao destroço A
                new Vector2(6.2f,  13.2f),
                new Vector2(0.8f,  15.6f),
            };
            for (int i = 0; i < posSucata.Length; i++)
                CriarColetavelIlha(pai, $"SucataRara_{i + 1}", $"pirata/sucata_rara_{i + 1}", "sucata_rara", 1,
                    "SucataRaraPirata", posSucata[i], 0.06f, new Vector3(0f, i * 74f, 0f), 1.05f);

            // 4 Tecidos (praia do naufrágio, praia leste e forte)
            Vector2[] posTecido =
            {
                new Vector2(-4.8f, -0.4f),
                new Vector2(6.4f,  -1.8f),
                new Vector2(12.6f,  2.4f),
                new Vector2(4.2f,  14.0f),
            };
            for (int i = 0; i < posTecido.Length; i++)
                CriarColetavelIlha(pai, $"Tecido_{i + 1}", $"pirata/tecido_{i + 1}", "tecido", 1,
                    "TecidoPirata", posTecido[i], 0.05f, new Vector3(0f, i * 62f + 15f, 0f), 1.05f);

            // 4 Pólvoras (perto dos canhões e barris)
            Vector2[] posPolvora =
            {
                new Vector2(8.4f,  11.8f),
                new Vector2(-0.6f, 14.0f),
                new Vector2(14.8f, -4.4f),
                new Vector2(-3.8f, -2.4f),
            };
            for (int i = 0; i < posPolvora.Length; i++)
                CriarColetavelIlha(pai, $"Polvora_{i + 1}", $"pirata/polvora_{i + 1}", "polvora", 2,
                    "BarrilQuebrado", posPolvora[i], 0.02f, new Vector3(0f, i * 85f, 0f), 0.42f);

            // 3 Cartuchos sinalizadores (forte e praia do naufrágio)
            Vector2[] posCartucho =
            {
                new Vector2(2.6f,  12.6f),
                new Vector2(10.8f, 13.8f),
                new Vector2(-11.2f, 3.8f),
            };
            for (int i = 0; i < posCartucho.Length; i++)
                CriarColetavelIlha(pai, $"Cartucho_{i + 1}", $"pirata/cartucho_{i + 1}", "cartucho", 1,
                    "SucataRaraPirata", posCartucho[i], 0.05f, new Vector3(0f, i * 95f, 0f), 0.72f);

            // 4 Cordas (praia e forte)
            Vector2[] posCorda =
            {
                new Vector2(-1.6f, -3.4f),
                new Vector2(9.2f,  -3.2f),
                new Vector2(2.2f,   6.4f),
                new Vector2(10.6f, 11.8f),
            };
            for (int i = 0; i < posCorda.Length; i++)
                CriarColetavelIlha(pai, $"Corda_{i + 1}", $"pirata/corda_{i + 1}", "corda", 1,
                    "CordaEnrolada", posCorda[i], 0.04f, new Vector3(0f, i * 58f, 0f), 1.00f);
        }

        private static void CriarColetavelIlha(Transform pai, string nome, string idColeta, string idItem, int qtd,
            string nomePrefab, Vector2 pos, float alturaExtra, Vector3 rotacao, float escala)
        {
            var obj = new GameObject(nome);
            obj.transform.SetParent(pai, false);
            float y = GerarTerrenoPirata.Altura(pos.x, pos.y);
            obj.transform.localPosition = new Vector3(pos.x, y + alturaExtra, pos.y);

            GameObject visual = InstanciarPrefab(obj.transform, nomePrefab, "Visual", Vector3.zero, rotacao, escala);
            foreach (Collider c in visual.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            var comp = obj.AddComponent<ColetavelIlha>();
            var so = new SerializedObject(comp);
            so.FindProperty("idColeta").stringValue = idColeta;
            so.FindProperty("idIlha").stringValue = "pirata";
            so.FindProperty("idItem").stringValue = idItem;
            so.FindProperty("quantidade").intValue = qtd;
            so.FindProperty("rendererBrilho").objectReferenceValue = null;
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
            float y = GerarTerrenoPirata.Altura(pos.x, pos.y) - afundar;
            return InstanciarPrefab(pai, nomePrefab, nomeObjeto, new Vector3(pos.x, y, pos.y), new Vector3(0f, giroY, 0f), escala);
        }

        /// <summary>
        /// Bloco A1: posiciona uma pedra calcária enterrando exatamente <paramref name="fracaoEnterrada"/> (35–45%)
        /// da sua altura real no terreno para que nenhuma pedra fique equilibrada na ponta sobre a areia.
        /// </summary>
        private static GameObject ColocarRochaEnterrada(Transform pai, string nomePrefab, string nomeObjeto,
            Vector2 pos, float giroY, float escala, float fracaoEnterrada = 0.40f, bool camadaDetalhe = false)
        {
            GameObject prefab = CarregarPrefabPirata(nomePrefab);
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
            GameObject prefab = CarregarPrefabPirata(nomePrefab);
            Bounds b = LimitesLocais(prefab);
            float alturaReal = Mathf.Max(0.25f, b.size.y * escalaSegura);
            float afundar = alturaReal * Mathf.Clamp(fracaoEnterrada, 0.20f, 0.30f);
            GameObject obj = ColocarNoChao(pai, nomePrefab, nomeObjeto, pos, giroY, escalaSegura, afundar);
            MarcarCamadaDetalhe(obj);
            return obj;
        }

        private static bool EhArbustoGrande(string nomePrefab) =>
            nomePrefab == "ArbustoPirata_G" || nomePrefab == "ArbustoPirata_M";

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

        /// <summary>
        /// A8-04: valida geometricamente o enquadramento do PontoFotoDentro (FOV 60° vertical / 2,17:1),
        /// garantindo que nenhum renderizador fique a menos de 4 m dentro do quadro e que o Forte e a MesaMapa
        /// estejam visíveis sem obstrução. Remove enfeites bloqueantes automaticamente (nunca puzzles/colecionáveis/saques).
        /// </summary>
        private static void ConferirELimparPontoFotoDentro(GameObject raizObj, Transform pontoFotoDentro,
            Transform loteForte, Transform lotePuzzleMapa)
        {
            const float FovVertical = 60f;
            const float Aspecto = 2340f / 1080f;
            const float DistanciaMinima = 4.0f;

            Transform raiz = raizObj.transform;
            Transform arcoForte = loteForte.Find("Forte_ArcoEntrada");
            Transform torreForte = loteForte.Find("Forte_TorrePrincipal");
            Transform mesaMapa = lotePuzzleMapa.Find("Puzzle_MapaRasgado/MesaMapa");

            if (arcoForte == null || torreForte == null || mesaMapa == null)
                throw new InvalidOperationException($"{Marca} Alvos obrigatórios do PontoFotoDentro ausentes na cena.");

            Bounds bArco = BoundsHierarquiaMundo(arcoForte);
            Bounds bTorre = BoundsHierarquiaMundo(torreForte);
            Bounds bMesa = BoundsHierarquiaMundo(mesaMapa);

            var alvos = new[]
            {
                new AlvoCamera("Forte_ArcoEntrada", bArco.center, arcoForte),
                new AlvoCamera("Forte_TorrePrincipal", new Vector3(bTorre.center.x, Mathf.Lerp(bTorre.min.y, bTorre.max.y, 0.85f), bTorre.center.z), torreForte),
                new AlvoCamera("MesaMapa", bMesa.center, mesaMapa),
            };

            var alvosProtegidos = new HashSet<Transform> { arcoForte, torreForte, mesaMapa };

            EscolherPontoFotoDentro(raizObj, pontoFotoDentro, alvos, alvosProtegidos, FovVertical, Aspecto, DistanciaMinima);

            Vector3 olho = pontoFotoDentro.position;
            Vector3 frente = pontoFotoDentro.forward;
            Vector3 direita = pontoFotoDentro.right;
            Vector3 cima = pontoFotoDentro.up;
            float tanMeioV = Mathf.Tan(FovVertical * 0.5f * Mathf.Deg2Rad);
            float tanMeioH = tanMeioV * Aspecto;

            Plane[] planosProximos = CriarPlanosFrustum(olho, frente, direita, cima, tanMeioH * 1.02f, tanMeioV * 1.02f, 0.05f, DistanciaMinima);

            // Passe 1: remove enfeites (nunca puzzles, colecionáveis, saques ou peças do forte) que estejam a < 4 m no quadro ou bloqueando alvos.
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

        /// <summary>
        /// A8-04: escolhe por conta onde fica a câmera de dentro, numa grade de 0,5 m em volta do ponto de partida.
        /// Vale a posição que enquadra os 3 alvos SEM peça fixa (cais, puzzle, forte, saque...) a menos de 4 m no
        /// quadro nem na linha de visão; entre elas, a que obriga a tirar menos enfeites e, no empate, a mais perto
        /// do ponto de partida. O cenário não sai do lugar por causa da foto: quem anda é a câmera.
        /// </summary>
        private static void EscolherPontoFotoDentro(GameObject raizObj, Transform pontoFotoDentro, AlvoCamera[] alvos,
            HashSet<Transform> alvosProtegidos, float fovVertical, float aspecto, float distanciaMinima)
        {
            Transform raiz = raizObj.transform;
            float tanV = Mathf.Tan(fovVertical * 0.5f * Mathf.Deg2Rad), tanH = tanV * aspecto;
            Vector3 inicial = pontoFotoDentro.localPosition;
            Vector3 miraForte = raiz.TransformPoint(new Vector3(3.6f, GerarTerrenoPirata.AlturaPatioForte + 1.45f, 12.6f));

            var caixas = new List<Bounds>();
            var fixas = new List<bool>();
            var donos = new List<Transform>();
            foreach (MeshRenderer r in raizObj.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!EhRendererVerificavel(r, out MeshFilter mf)) continue;
                caixas.Add(BoundsMundo(mf));
                fixas.Add(EhProtegidoDeRemocao(r.transform, raiz, alvosProtegidos));
                donos.Add(r.transform);
            }

            float melhorNota = float.PositiveInfinity;
            Vector3 melhorPosicao = default;
            Quaternion melhorGiro = default;
            int melhorEnfeites = 0, aprovadas = 0;
            for (float x = -5f; x <= 5.01f; x += 0.5f)
                for (float z = -8f; z <= 0.01f; z += 0.5f)
                {
                    float chao = GerarTerrenoPirata.Altura(x, z);
                    if (chao < 0.35f) continue; // só em terra firme
                    Vector3 olho = raiz.TransformPoint(new Vector3(x, chao + 1.65f, z));
                    // Mira no forte ou no meio do caminho entre o forte e a mesa do mapa (que fica mais perto da câmera).
                    foreach (float peso in new[] { 0f, 0.25f, 0.5f })
                    {
                        Vector3 mira = Vector3.Lerp(miraForte, alvos[alvos.Length - 1].Ponto, peso);
                        Quaternion giro = Quaternion.LookRotation((mira - olho).normalized, Vector3.up);
                        Vector3 frente = giro * Vector3.forward, direita = giro * Vector3.right, cima = giro * Vector3.up;
                        bool enquadra = true;
                        foreach (AlvoCamera alvo in alvos)
                            if (!PontoNoQuadro(olho, direita, cima, frente, tanH, tanV, alvo.Ponto, margem: 0.94f)) { enquadra = false; break; }
                        if (!enquadra) continue;

                        Plane[] perto = CriarPlanosFrustum(olho, frente, direita, cima, tanH * 1.02f, tanV * 1.02f, 0.05f, distanciaMinima);
                        bool tampado = false;
                        var enfeites = new HashSet<GameObject>();
                        for (int i = 0; i < caixas.Count && !tampado; i++)
                        {
                            bool atrapalha = Mathf.Sqrt(caixas[i].SqrDistance(olho)) < distanciaMinima && BoundsCruzaPlanos(caixas[i], perto);
                            for (int a = 0; a < alvos.Length && !atrapalha; a++)
                            {
                                if (alvos[a].RaizAlvo != null && donos[i].IsChildOf(alvos[a].RaizAlvo)) continue;
                                atrapalha = SegmentoCruzaBounds(olho, alvos[a].Ponto, caixas[i]);
                            }
                            if (!atrapalha) continue;
                            if (fixas[i]) tampado = true;
                            else enfeites.Add(ObterInstanciaEnfeite(donos[i], raiz));
                        }
                        if (tampado) continue;

                        aprovadas++;
                        float afastamento = Vector2.Distance(new Vector2(x, z), new Vector2(inicial.x, inicial.z));
                        float nota = enfeites.Count * 10f + afastamento + peso;
                        if (nota >= melhorNota) continue;
                        melhorNota = nota;
                        melhorPosicao = olho;
                        melhorGiro = giro;
                        melhorEnfeites = enfeites.Count;
                    }
                }

            if (aprovadas == 0)
                throw new InvalidOperationException($"{Marca} PontoFotoDentro: nenhuma posição vê os {alvos.Length} alvos sem peça fixa na frente.");
            pontoFotoDentro.SetPositionAndRotation(melhorPosicao, melhorGiro);
            Debug.Log($"{Marca} PontoFotoDentro: escolhido {pontoFotoDentro.localPosition:0.0} entre {aprovadas} posições que servem " +
                      $"({melhorEnfeites} enfeite(s) a tirar).");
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
                    || nome.IndexOf("Colecionave", StringComparison.OrdinalIgnoreCase) >= 0
                    || nome.IndexOf("Recursos", StringComparison.OrdinalIgnoreCase) >= 0
                    || nome.IndexOf("Forte_", StringComparison.OrdinalIgnoreCase) >= 0
                    || nome.IndexOf("Cais", StringComparison.OrdinalIgnoreCase) >= 0 // píer, abrigo, barco e carga
                    || nome.IndexOf("Tocha", StringComparison.OrdinalIgnoreCase) >= 0
                    || nome.IndexOf("NavioNaufragado", StringComparison.OrdinalIgnoreCase) >= 0
                    || nome.IndexOf("Diario", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
                if (go.TryGetComponent<ControladorPuzzle>(out _)
                    || go.TryGetComponent<Gatilho>(out _)
                    || go.TryGetComponent<RecompensaPuzzle>(out _)
                    || go.TryGetComponent<IInteragivel>(out _)
                    || go.TryGetComponent<Colecionavel>(out _)
                    || go.TryGetComponent<ColetavelIlha>(out _)
                    || go.TryGetComponent<BauSubmersoInteragivel>(out _)
                    || go.TryGetComponent<InteragivelDiarioCapitao>(out _)
                    || go.TryGetComponent<SincronizarDiscosCofre>(out _))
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
                if (nomePai.StartsWith("Lote_", StringComparison.Ordinal)
                    || nomePai == "CaisQuebrado_Pirata"
                    || nomePai == "Marco_ArvoreSeca_Tumulos")
                {
                    return cur.gameObject;
                }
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

        private static GameObject InstanciarPrefab(Transform pai, string nomePrefab, string nomeObjeto,
            Vector3 posLocal, Vector3 rotEuler, float escala)
        {
            GameObject prefab = CarregarPrefabPirata(nomePrefab);
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pai);
            obj.name = nomeObjeto;
            obj.transform.localPosition = posLocal;
            obj.transform.localRotation = Quaternion.Euler(rotEuler);
            obj.transform.localScale = Vector3.one * escala;
            return obj;
        }

        private static GameObject InstanciarBrilho(Transform pai, string nome, Vector3 posLocal, float diametro, Material matBrilho)
        {
            GameObject brilho = InstanciarPrefab(pai, "BrilhoEsferaPirata", nome, posLocal, Vector3.zero, diametro);
            var r = brilho.GetComponent<MeshRenderer>();
            if (r != null && matBrilho != null)
            {
                r.sharedMaterial = matBrilho;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return brilho;
        }

        private static GameObject CarregarPrefabPirata(string nome)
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
                    if (go.name == "Terreno_Pirata")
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
                cenas[indice].enabled = true;
            else
                cenas.Add(new EditorBuildSettingsScene(caminhoCena, true));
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

        private static void ConfigurarGatilhoAlavanca(GatilhoAlavanca alavanca, string id, int valorInicial, Transform haste)
        {
            var so = new SerializedObject(alavanca);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("valorInicial").intValue = valorInicial;
            so.FindProperty("haste").objectReferenceValue = haste;
            so.FindProperty("anguloDesligado").floatValue = -35f;
            so.FindProperty("anguloLigado").floatValue = 35f;
            so.FindProperty("duracaoTransicao").floatValue = 0.20f;
            so.FindProperty("travarAposAtivar").boolValue = false;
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

        private static void ConfigurarDarItens(RecompensaDarItem rec, (string id, int qtd)[] itens)
        {
            var so = new SerializedObject(rec);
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
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material ObterMaterialTerreno(Shader shaderToon)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatTerreno);
            if (mat == null)
            {
                mat = new Material(shaderToon) { name = "TerrenoPirata" };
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

        private static Material ObterMaterialAlga(Shader shaderToon)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatAlga);
            if (mat == null)
            {
                mat = new Material(shaderToon) { name = "AlgaPirata" };
                AssetDatabase.CreateAsset(mat, CaminhoMatAlga);
            }
            mat.shader = shaderToon;
            mat.SetTexture("_BaseMap", null);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Suavidade", 0.14f);
            // Liga _ONDULAR do Jogo/Toon para as algas submersas balançarem com a correnteza.
            mat.SetFloat("_UsarOndulacao", 1f);
            mat.EnableKeyword("_ONDULAR");
            mat.SetFloat("_OndulacaoForca", 0.26f);
            mat.SetFloat("_OndulacaoFrequencia", 2.4f);
            mat.SetFloat("_OndulacaoIntensidade", 1.15f);
            mat.SetFloat("_OndulacaoFase", 0f);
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
            Color cinza = CorLinear(0x98, 0x9C, 0xA2);
            c.AdicionarCaixa(new Vector3(0f, 0.45f, 0f), new Vector3(0.90f, 0.90f, 0.90f), cinza, Vector3.zero);
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaTecido()
        {
            var c = new ConstrutorMalhaCor("TecidoPirata");
            Color pano = CorLinear(0xE2, 0xD4, 0xB4);
            Color dobra = CorLinear(0xC2, 0xB0, 0x8C);
            Color fita = CorLinear(0x8C, 0x3A, 0x2B);
            c.AdicionarCaixa(new Vector3(0f, 0.08f, 0f), new Vector3(0.42f, 0.14f, 0.28f), pano, new Vector3(0f, 6f, 0f));
            c.AdicionarCaixa(new Vector3(0.02f, 0.16f, 0f), new Vector3(0.36f, 0.08f, 0.24f), dobra, new Vector3(0f, -4f, 0f));
            c.AdicionarCaixa(new Vector3(0f, 0.12f, 0f), new Vector3(0.08f, 0.19f, 0.30f), fita, Vector3.zero);
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaSucataRara()
        {
            var c = new ConstrutorMalhaCor("SucataRaraPirata");
            Color ferro = CorLinear(0x52, 0x58, 0x60);
            Color latao = CorLinear(0xC9, 0xA3, 0x54);
            Color cobre = CorLinear(0x5C, 0x86, 0x78);
            c.AdicionarCaixa(new Vector3(0f, 0.06f, 0f), new Vector3(0.42f, 0.09f, 0.32f), ferro, new Vector3(0f, 12f, 0f));
            c.AdicionarCaixa(new Vector3(0.06f, 0.14f, 0.02f), new Vector3(0.24f, 0.08f, 0.24f), latao, new Vector3(6f, 45f, -4f));
            c.AdicionarCaixa(new Vector3(-0.10f, 0.13f, -0.04f), new Vector3(0.14f, 0.12f, 0.14f), cobre, new Vector3(-5f, 18f, 8f));
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaOuro()
        {
            var c = new ConstrutorMalhaCor("OuroPirata");
            Color ouroClaro = CorLinear(0xF5, 0xCE, 0x48);
            Color ouroBase = CorLinear(0xD8, 0xA4, 0x26);
            Color ouroEscuro = CorLinear(0xA6, 0x78, 0x18);
            // 3 barras/lingotes empilhados + moedas ao redor
            c.AdicionarCaixa(new Vector3(-0.08f, 0.05f, 0f), new Vector3(0.12f, 0.08f, 0.24f), ouroBase, new Vector3(0f, 10f, 0f));
            c.AdicionarCaixa(new Vector3(0.08f, 0.05f, 0.02f), new Vector3(0.12f, 0.08f, 0.24f), ouroEscuro, new Vector3(0f, -8f, 0f));
            c.AdicionarCaixa(new Vector3(0.00f, 0.13f, 0.00f), new Vector3(0.12f, 0.08f, 0.24f), ouroClaro, new Vector3(0f, 4f, 0f));
            c.AdicionarCaixa(new Vector3(-0.16f, 0.03f, 0.12f), new Vector3(0.08f, 0.04f, 0.08f), ouroClaro, new Vector3(0f, 30f, 0f));
            c.AdicionarCaixa(new Vector3(0.16f, 0.03f, -0.10f), new Vector3(0.08f, 0.04f, 0.08f), ouroBase, new Vector3(0f, 52f, 0f));
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaDiarioCapitao()
        {
            var c = new ConstrutorMalhaCor("DiarioCapitao");
            Color couro = CorLinear(0x5A, 0x32, 0x1E);
            Color pagina = CorLinear(0xE8, 0xD8, 0xB4);
            Color latao = CorLinear(0xC9, 0xA3, 0x54);
            c.AdicionarCaixa(new Vector3(0f, 0.04f, 0f), new Vector3(0.32f, 0.07f, 0.42f), couro, Vector3.zero);
            c.AdicionarCaixa(new Vector3(0.01f, 0.045f, 0f), new Vector3(0.28f, 0.052f, 0.38f), pagina, Vector3.zero);
            c.AdicionarCaixa(new Vector3(0.16f, 0.045f, 0f), new Vector3(0.03f, 0.06f, 0.09f), latao, Vector3.zero);
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaRoupaTermica()
        {
            var c = new ConstrutorMalhaCor("RoupaTermica");
            Color laranja = CorLinear(0xD8, 0x58, 0x24);
            Color prata = CorLinear(0xCC, 0xD4, 0xDC);
            Color escuro = CorLinear(0x36, 0x3C, 0x44);
            c.AdicionarCaixa(new Vector3(0f, 0.12f, 0f), new Vector3(0.46f, 0.22f, 0.34f), laranja, Vector3.zero);
            c.AdicionarCaixa(new Vector3(0f, 0.14f, 0f), new Vector3(0.48f, 0.06f, 0.36f), prata, Vector3.zero);
            c.AdicionarCaixa(new Vector3(0f, 0.23f, -0.04f), new Vector3(0.22f, 0.07f, 0.16f), escuro, Vector3.zero);
            return c.Finalizar();
        }

        private static Mesh ConstruirMalhaMarcaAlavanca()
        {
            // Losango/farol vertical emissivo que acende acima de cada alavanca ao resolver "O mapa rasgado".
            var c = new ConstrutorMalhaCor("MarcaAlavancaPirata");
            Color ouro = CorLinear(0xFF, 0xD4, 0x5A);
            c.AdicionarCaixa(new Vector3(0f, 0.38f, 0f), new Vector3(0.18f, 0.42f, 0.18f), ouro, new Vector3(0f, 45f, 0f));
            c.AdicionarCaixa(new Vector3(0f, 0.05f, 0f), new Vector3(0.10f, 0.22f, 0.10f), ouro, new Vector3(0f, 45f, 0f));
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
            var verts = new Vector3[f.Length];
            var norms = new Vector3[f.Length];
            var cols = new Color[f.Length];
            var tris = new int[f.Length];
            for (int i = 0; i < f.Length; i += 3)
            {
                Vector3 a = p[f[i]], b = p[f[i + 1]], d = p[f[i + 2]];
                Vector3 n = Vector3.Cross(b - a, d - a).normalized;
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
