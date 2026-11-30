using System;
using System.Collections.Generic;
using System.IO;
using Jogo.Core;
using Jogo.Itens;
using Jogo.Mundo;
using Jogo.Mundo.Caverna;
using Jogo.Mundo.Savana;
using Jogo.Progressao;
using Jogo.Puzzles;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using static Jogo.Ferramentas.ImportarPacotesKayKit;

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
        private const string PastaModelosAssados = PastaModelosFbx + "/Assados";
        private const string PastaModelosTingidos = PastaModelosFbx + "/Tingidas";
        private const string PastaModelosCombinados = PastaModelosFbx + "/Combinados";
        private const string PastaTexturas = Raiz + "/Texturas/Caverna";
        private const string PastaModelosSavanaFbx = Raiz + "/Modelos/Savana";
        private const string PastaPrefabs = Raiz + "/Resources/Modelos/Caverna";
        private const string PastaMateriais = Raiz + "/Materiais/Caverna";
        private const string PastaItens = Raiz + "/Resources/Itens";
        private const string PastaReceitas = Raiz + "/Resources/Receitas";
        private const string PastaBiomas = Raiz + "/Resources/Biomas";

        private const string CaminhoMatTerreno = PastaMateriais + "/TerrenoCaverna.mat";
        private const string CaminhoMatEmissivoCristal = PastaMateriais + "/EmissivoCristal.mat";
        private const string CaminhoMatEmissivoCogumelo = PastaMateriais + "/EmissivoCogumelo.mat";
        private const string CaminhoMatBrilho = PastaMateriais + "/BrilhoCaverna.mat";
        private const string CaminhoMatAguaPoca = PastaMateriais + "/AguaPocaCaverna.mat";
        private const string CaminhoMatParticulaBraseiro = PastaMateriais + "/ParticulaChamaBraseiro.mat";
        private const string CaminhoTexParticulaBraseiro = PastaTexturas + "/ParticulaChamaBraseiro.png";
        private const string CaminhoPrefabTochaEquipada = Raiz + "/Resources/Modelos/Tochas/TochaEquipada.prefab";
        private const string CaminhoPrefabTochaParede = Raiz + "/Resources/Modelos/Tochas/TochaParede.prefab";
        private const string CaminhoBioma = PastaBiomas + "/caverna.asset";

        private const string CaminhoMalhaTerreno = PastaModelosFbx + "/TerrenoCaverna.asset";
        private const string CaminhoMalhaAbobada = PastaModelosFbx + "/AbobadaCaverna.asset";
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
            Cogumelo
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
            new SpecFbx("MinerioFerro", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("MinerioCobre", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("PedraSalitre", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("Braseiro", TipoColisorPrefab.CaixaBraseiro),
            new SpecFbx("Engrenagem_Grande", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("Engrenagem_Pequena", TipoColisorPrefab.Nenhum, sombra: false),
            new SpecFbx("Mecanismo", TipoColisorPrefab.CaixaMecanismo),
            new SpecFbx("Portao", TipoColisorPrefab.FolhaPortao),
            new SpecFbx("Portao_Moldura", TipoColisorPrefab.MolduraPortao),
            new SpecFbx("PonteLevadica", TipoColisorPrefab.PisoPonte),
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
            // Bloco A (A1 + A7 + Tochas): garante pacotes CC0/KayKit e prefabs de tochas com chama de partículas.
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
            GarantirPasta(PastaModelosAssados);
            GarantirPasta(PastaModelosTingidos);
            GarantirPasta(PastaTexturas);
            GarantirPasta(PastaPrefabs);
            GarantirPasta(PastaMateriais);
            GarantirPasta(PastaItens);
            GarantirPasta(PastaReceitas);
            GarantirPasta(PastaBiomas);

            // 1. Materiais compartilhados (exatamente 4 materiais Jogo/Toon na ilha:
            //    TerrenoCaverna, KayKit_Caverna, Rocha_Caverna e AguaPocaCaverna).
            Material matTerreno = ObterMaterialTerreno(shaderToon);
            Material matKayKit = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesCC0.CaminhoMatKayKitCaverna);
            if (matKayKit == null)
                throw new InvalidOperationException($"{Marca} Material KayKit da Caverna não encontrado: {ImportarPacotesCC0.CaminhoMatKayKitCaverna}");
            Material matRocha = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesCC0.CaminhoMatRochaCaverna);
            if (matRocha == null)
                throw new InvalidOperationException($"{Marca} Material Rocha da Caverna não encontrado: {ImportarPacotesCC0.CaminhoMatRochaCaverna}");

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
            Material matBrilho = ObterMaterialEmissivo(
                CaminhoMatBrilho, shaderEmissivo, "BrilhoCaverna",
                new Color(0.28f, 0.86f, 0.98f, 1f), new Color(0.86f, 0.98f, 1.00f, 1f),
                intensidade: 1.75f, rolagem: new Vector4(0.05f, 0.10f, 1.8f, 1.8f),
                ruidoForca: 0.45f, ruidoEscala: 3.0f, pulsoVel: 1.8f, pulsoAmp: 0.14f, borda: 0.48f);
            Material matAguaPoca = ObterMaterialAguaPoca(shaderToon);

            // 2. Prefabs auxiliares (ChamaBraseiro por partículas, sem losango) + prefabs base + prefabs CC0/KayKit A1/A7
            CriarPrefabsAuxiliares(matTerreno, matKayKit, matCristal, matAguaPoca);
            int prefabsFeitos = MontarPrefabsCaverna(matTerreno, matKayKit, matRocha, matCristal, matCogumelo);
            int prefabsCC0 = CriarPrefabsCC0Caverna(matKayKit, matRocha, matTerreno);

            // 3. Itens (ItemDefinicao v2), Blueprints e Receitas da Caverna
            CriarItensEReceitasCaverna();

            // 4. Malha do terreno da Caverna (praia, rocha costeira, musgo/capim, cascalho/terra)
            GerarTerrenoCaverna.GerarTerreno(CaminhoMalhaTerreno);

            // 5. BiomaDefinicao "caverna"
            CriarBiomaCaverna();

            AssetDatabase.SaveAssets();

            // 6. Cena aditiva Ilha_Caverna.unity (usa MontarTochas.AquecerVizinhos antes do CombinadorIlha)
            MontarCenaAditiva(matTerreno, matBrilho);

            // 7. Build Settings (preservando as cenas já existentes)
            AdicionarCenaNaBuild(CaminhoCena);

            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} Concluído: {prefabsFeitos} prefabs base + {prefabsCC0} prefabs CC0/KayKit em {PastaPrefabs}, itens/receitas, bioma {CaminhoBioma} e cena {CaminhoCena}.");
        }

        // ==================== 1. Prefabs dos FBX + CC0 / KayKit (A1 + A7) ====================

        private static int MontarPrefabsCaverna(Material matTerreno, Material matKayKit, Material matRocha,
            Material matCristal, Material matCogumelo)
        {
            int feitos = 0;

            // A8-05: paleta cinza-ardósia média (mesma família de Rocha_Caverna e do morro, sem pedra preta).
            Color ardosiaSombra = CorLinear(0x62, 0x6F, 0x73);
            Color ardosiaBase = CorLinear(0x76, 0x86, 0x88);
            Color ardosiaLuz = CorLinear(0x90, 0x9E, 0xA0);

            for (int i = 0; i < ModelosCaverna.Length; i++)
            {
                SpecFbx spec = ModelosCaverna[i];

                // A1 + A7: modelos CC0/KayKit mantendo nomes, pivôs e colisores dos puzzles e do interior.
                switch (spec.Nome)
                {
                    case "Braseiro":
                        CriarPrefabBraseiroKayKit(matKayKit);
                        feitos++;
                        continue;

                    case "RochaCaverna_A":
                        CriarPrefabKayKitNormalizado(PacoteKayKit.ForestNature, "Rock_1_A_Color1",
                            "RochaCaverna_A", tamanhoAlvo: 3.9f, matRocha, spec.Colisor, sombra: true);
                        feitos++;
                        continue;

                    case "RochaCaverna_B":
                        CriarPrefabKayKitNormalizado(PacoteKayKit.ForestNature, "Rock_2_A_Color1",
                            "RochaCaverna_B", tamanhoAlvo: 3.6f, matRocha, spec.Colisor, sombra: true);
                        feitos++;
                        continue;

                    case "RochaCaverna_C":
                        CriarPrefabKayKitNormalizado(PacoteKayKit.ForestNature, "Rock_3_A_Color1",
                            "RochaCaverna_C", tamanhoAlvo: 3.2f, matRocha, spec.Colisor, sombra: true);
                        feitos++;
                        continue;

                    case "Estalagmite":
                        CriarPrefabMalhaAssadaCaverna(ImportarPacotesCC0.CaminhoFbxKenneyNature("rock_tallA"),
                            "Estalagmite", tamanhoAlvo: 2.15f, ardosiaSombra, ardosiaBase, ardosiaLuz,
                            semente: 839, matTerreno, spec.Colisor, sombra: true);
                        feitos++;
                        continue;

                    case "Estalactite":
                        CriarPrefabEstalactiteCC0(ImportarPacotesCC0.CaminhoFbxKenneyNature("rock_tallB"),
                            "Estalactite", tamanhoAlvo: 2.05f, ardosiaSombra, ardosiaBase, ardosiaLuz,
                            semente: 853, matTerreno);
                        feitos++;
                        continue;

                    case "Cogumelo_A":
                        CriarPrefabCogumeloCC0(ImportarPacotesCC0.CaminhoFbxKenneyNature("mushroom_redGroup"),
                            "Cogumelo_A", tamanhoAlvo: 0.72f,
                            cauleBase: CorLinear(0x74, 0x8A, 0x94), cauleLuz: CorLinear(0xA4, 0xBC, 0xC6),
                            chapeuBase: CorLinear(0x2A, 0xD8, 0xD6), chapeuLuz: CorLinear(0x7C, 0xFF, 0xF6),
                            semente: 857, matTerreno, matCogumelo);
                        feitos++;
                        continue;

                    case "Cogumelo_B":
                        CriarPrefabCogumeloCC0(ImportarPacotesCC0.CaminhoFbxKenneyNature("mushroom_tanGroup"),
                            "Cogumelo_B", tamanhoAlvo: 0.68f,
                            cauleBase: CorLinear(0x6E, 0x88, 0x8C), cauleLuz: CorLinear(0x9C, 0xBA, 0xB8),
                            chapeuBase: CorLinear(0x36, 0xE2, 0xA8), chapeuLuz: CorLinear(0x8A, 0xFF, 0xD6),
                            semente: 863, matTerreno, matCogumelo);
                        feitos++;
                        continue;

                    case "MinerioFerro":
                        CriarPrefabMalhaAssadaCaverna(ImportarPacotesCC0.CaminhoFbxResourceBits("Iron_Nugget_Large"),
                            "MinerioFerro", tamanhoAlvo: 0.92f,
                            CorLinear(0x46, 0x4E, 0x58), CorLinear(0x7A, 0x84, 0x90), CorLinear(0xB4, 0xBE, 0xCA),
                            semente: 877, matTerreno, TipoColisorPrefab.Nenhum, sombra: false);
                        feitos++;
                        continue;

                    case "MinerioCobre":
                        CriarPrefabMalhaAssadaCaverna(ImportarPacotesCC0.CaminhoFbxResourceBits("Copper_Nugget_Large"),
                            "MinerioCobre", tamanhoAlvo: 0.92f,
                            CorLinear(0x6C, 0x3A, 0x20), CorLinear(0xBE, 0x6A, 0x36), CorLinear(0xEC, 0x9C, 0x5C),
                            semente: 881, matTerreno, TipoColisorPrefab.Nenhum, sombra: false);
                        feitos++;
                        continue;

                    case "PedraSalitre":
                        CriarPrefabMalhaAssadaCaverna(ImportarPacotesCC0.CaminhoFbxResourceBits("Stone_Chunks_Small"),
                            "PedraSalitre", tamanhoAlvo: 0.85f,
                            CorLinear(0x9C, 0x95, 0x7A), CorLinear(0xD8, 0xD2, 0xB4), CorLinear(0xF5, 0xF2, 0xDC),
                            semente: 883, matTerreno, TipoColisorPrefab.Nenhum, sombra: false);
                        feitos++;
                        continue;

                    case "Engrenagem_Grande":
                        CriarPrefabEngrenagemCC0("Engrenagem_Grande", diametroAlvo: 0.78f,
                            CorLinear(0x4A, 0x50, 0x5A), CorLinear(0x7C, 0x84, 0x90), CorLinear(0xAE, 0xB6, 0xC2),
                            semente: 887, matTerreno);
                        feitos++;
                        continue;

                    case "Engrenagem_Pequena":
                        CriarPrefabEngrenagemCC0("Engrenagem_Pequena", diametroAlvo: 0.48f,
                            CorLinear(0x64, 0x50, 0x32), CorLinear(0xA8, 0x86, 0x4C), CorLinear(0xDC, 0xBA, 0x74),
                            semente: 907, matTerreno);
                        feitos++;
                        continue;

                    case "Portao_Moldura":
                        CriarPrefabPortaoMolduraKayKit(matKayKit);
                        feitos++;
                        continue;

                    case "Portao":
                        CriarPrefabPortaoKayKit(matKayKit);
                        feitos++;
                        continue;

                    case "PonteLevadica":
                        CriarPrefabPonteLevadicaKayKit(matKayKit);
                        feitos++;
                        continue;
                }

                string caminhoFbx = PastaModelosFbx + "/" + spec.Nome + ".fbx";
                ConfigurarImportadorFbx(caminhoFbx);

                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
                if (fbx == null)
                    throw new InvalidOperationException($"{Marca} FBX ausente: {caminhoFbx}");

                Material matEmissivo = spec.Emissivo switch
                {
                    TipoEmissivoPrefab.Cristal => matCristal,
                    TipoEmissivoPrefab.Cogumelo => matCogumelo,
                    _ => null,
                };

                // M1-07 + A1: remove placas verdes quadradas e neutraliza o tom azulado da EntradaCaverna.
                bool limparPlacasVerdes = spec.Nome == "EntradaCaverna";
                Mesh malhaLimpa = limparPlacasVerdes
                    ? ExtrairMalhaSemPlacasVerdes(caminhoFbx, spec.Nome)
                    : null;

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
                        if (malhaLimpa != null && filtro != null)
                            filtro.sharedMesh = malhaLimpa;

                        int slots = filtro != null && filtro.sharedMesh != null && filtro.sharedMesh.subMeshCount > 0
                            ? filtro.sharedMesh.subMeshCount
                            : Math.Max(1, desenho.sharedMaterials.Length);
                        var mats = new Material[slots];
                        mats[0] = matTerreno;
                        for (int m = 1; m < slots; m++)
                            mats[m] = matEmissivo != null ? matEmissivo : matTerreno;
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
        /// M1-07: monta o prefab Braseiro com pedestal (column.fbx) + taça de ferro (torch.fbx) do KayKit,
        /// usando apenas o material Jogo/Toon compartilhado da Caverna e colisor primitivo em caixa.
        /// </summary>
        private static void CriarPrefabBraseiroKayKit(Material matKayKit)
        {
            GameObject fbxColuna = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("column"));
            GameObject fbxTocha = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("torch"));

            var raiz = new GameObject("Braseiro");
            try
            {
                GameObject pedestal = Object.Instantiate(fbxColuna, raiz.transform, false);
                pedestal.name = "Pedestal_KayKit";
                pedestal.transform.localPosition = Vector3.zero;
                pedestal.transform.localRotation = Quaternion.identity;
                pedestal.transform.localScale = new Vector3(1.00f, 0.50f, 1.00f);
                AplicarMaterialKayKitEmFilhos(pedestal, matKayKit, sombra: true);

                GameObject taca = Object.Instantiate(fbxTocha, raiz.transform, false);
                taca.name = "Taca_KayKit";
                taca.transform.localPosition = new Vector3(0f, 0.56f, 0f);
                taca.transform.localRotation = Quaternion.identity;
                taca.transform.localScale = Vector3.one * 1.45f;
                AplicarMaterialKayKitEmFilhos(taca, matKayKit, sombra: true);

                // Colisor primitivo cobrindo pedestal + taça para o GatilhoBraseiro responder fácil ao toque/mira.
                AdicionarCaixaColisor(raiz, new Vector3(0f, 0.68f, 0f), new Vector3(0.94f, 1.36f, 0.94f));
                LimparFlagsStatic(raiz);

                string destino = PastaPrefabs + "/Braseiro.prefab";
                PrefabUtility.SaveAsPrefabAsset(raiz, destino, out bool ok);
                if (!ok) throw new InvalidOperationException($"{Marca} Falha ao salvar {destino}");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        /// <summary>
        /// Bloco A (A1 + A7): monta todos os prefabs KayKit (Dungeon, ForestNature, MedievalHexagon, HalloweenBits)
        /// e Quaternius usados na Caverna, mantendo <= 4 materiais Jogo/Toon (KayKit_Caverna, Rocha_Caverna, TerrenoCaverna).
        /// </summary>
        private static int CriarPrefabsCC0Caverna(Material matKayKit, Material matRocha, Material matTerreno)
        {
            uvRefAtlasCalculado = false;
            int feitos = 0;

            // 1. Pórtico e estruturas de madeira da mina (KayKit Dungeon + MedievalHexagon, material KayKit_Caverna)
            CriarPrefabPorticoMinaKayKit(matKayKit);
            CriarPrefabSimplesKayKit("CoberturaMina_KayKit", "floor_wood_small", matKayKit, comColisor: false, sombra: true);
            CriarPrefabSimplesKayKit("VigaMina_KayKit", "wall_scaffold", matKayKit, comColisor: false, sombra: true);
            CriarPrefabSimplesKayKit("PassarelaMina_KayKit", "floor_wood_large", matKayKit, comColisor: false, sombra: false);
            CriarPrefabSimplesKayKit("BarrilMina_KayKit", "barrel_small", matKayKit, comColisor: true, sombra: true);
            CriarPrefabSimplesKayKit("CaixoteMina_KayKit", "box_small", matKayKit, comColisor: true, sombra: true);
            CriarPrefabSimplesKayKit("CaixotesEmpilhados_KayKit", "crates_stacked", matKayKit, comColisor: true, sombra: true);
            CriarPrefabSimplesKayKit("BauOuro_KayKit", "chest_gold", matKayKit, comColisor: true, sombra: true);
            feitos += 8;

            // 2. Entulho e rochedos da Caverna (A8-05: material Rocha_Caverna cinza-ardósia; parte das pedras externas com musgo no topo por cor de vértice)
            CriarPrefabSimplesKayKit("EntulhoGrande_KayKit", "rubble_large", matRocha, comColisor: true, sombra: true);
            CriarPrefabSimplesKayKit("EntulhoMedio_KayKit", "rubble_half", matRocha, comColisor: true, sombra: true);
            CriarPrefabRochaKayKitComMusgo(PacoteKayKit.ForestNature, "Rock_1_B_Color1", "RochedoCaverna_1", 4.6f, matRocha, TipoColisorPrefab.CaixaAjustada, sombra: true, semente: 701, forcaMusgo: 0.85f);
            CriarPrefabKayKitNormalizado(PacoteKayKit.ForestNature, "Rock_1_C_Color1", "RochedoCaverna_2", 4.2f, matRocha, TipoColisorPrefab.CaixaAjustada, sombra: true);
            CriarPrefabRochaKayKitComMusgo(PacoteKayKit.ForestNature, "Rock_2_B_Color1", "RochedoCaverna_3", 3.9f, matRocha, TipoColisorPrefab.CaixaAjustada, sombra: true, semente: 719, forcaMusgo: 0.80f);
            CriarPrefabKayKitNormalizado(PacoteKayKit.ForestNature, "Rock_3_B_Color1", "RochedoCaverna_4", 3.5f, matRocha, TipoColisorPrefab.CaixaAjustada, sombra: true);
            CriarPrefabRochaKayKitComMusgo(PacoteKayKit.ForestNature, "Rock_1_D_Color1", "RochedoCaverna_5", 4.9f, matRocha, TipoColisorPrefab.CaixaAjustada, sombra: true, semente: 733, forcaMusgo: 0.88f);
            CriarPrefabRochaKayKitComMusgo(PacoteKayKit.ForestNature, "Rock_3_C_Color1", "PedrinhaCaverna_1", 1.15f, matRocha, TipoColisorPrefab.Nenhum, sombra: false, semente: 751, forcaMusgo: 0.72f);
            CriarPrefabKayKitNormalizado(PacoteKayKit.ForestNature, "Rock_2_C_Color1", "PedrinhaCaverna_2", 0.92f, matRocha, TipoColisorPrefab.Nenhum, sombra: false);
            feitos += 9;

            // 3. A7 — MedievalHexagon: entrada de mina (building_mine), carrinho de mão (wheelbarrow), barril, saco, palete e lenha
            CriarPrefabKayKitNormalizado(PacoteKayKit.MedievalHexagon, "building_mine", "EntradaMina_Hex", 4.5f, matKayKit, TipoColisorPrefab.CaixaAjustada, sombra: true);
            CriarPrefabKayKitNormalizado(PacoteKayKit.MedievalHexagon, "wheelbarrow", "CarrinhoMao_Hex", 1.50f, matKayKit, TipoColisorPrefab.CaixaAjustada, sombra: true);
            CriarPrefabKayKitNormalizado(PacoteKayKit.MedievalHexagon, "barrel", "BarrilHex_KayKit", 0.96f, matKayKit, TipoColisorPrefab.CaixaAjustada, sombra: true);
            CriarPrefabKayKitNormalizado(PacoteKayKit.MedievalHexagon, "sack", "SacoMina_Hex", 0.72f, matKayKit, TipoColisorPrefab.Nenhum, sombra: false);
            CriarPrefabKayKitNormalizado(PacoteKayKit.MedievalHexagon, "pallet", "PaleteMina_Hex", 1.48f, matKayKit, TipoColisorPrefab.Nenhum, sombra: false);
            CriarPrefabKayKitNormalizado(PacoteKayKit.MedievalHexagon, "resource_lumber", "MadeiraMina_Hex", 1.55f, matKayKit, TipoColisorPrefab.CaixaAjustada, sombra: true);
            feitos += 6;

            // 4. A7 — HalloweenBits: velas, lanternas (sem luz real), ossos e caveiras (pequenos -> camada 8 sem sombra)
            CriarPrefabKayKitNormalizado(PacoteKayKit.HalloweenBits, "candle", "Vela_Simples", 0.34f, matKayKit, TipoColisorPrefab.Nenhum, sombra: false);
            CriarPrefabKayKitNormalizado(PacoteKayKit.HalloweenBits, "candle_melted", "Vela_Derretida", 0.28f, matKayKit, TipoColisorPrefab.Nenhum, sombra: false);
            CriarPrefabKayKitNormalizado(PacoteKayKit.HalloweenBits, "candle_triple", "Vela_Tripla", 0.44f, matKayKit, TipoColisorPrefab.Nenhum, sombra: false);
            CriarPrefabKayKitNormalizado(PacoteKayKit.HalloweenBits, "lantern_standing", "Lanterna_Chao", 0.58f, matKayKit, TipoColisorPrefab.Nenhum, sombra: false);
            CriarPrefabKayKitNormalizado(PacoteKayKit.HalloweenBits, "lantern_hanging", "Lanterna_Pendurada", 0.62f, matKayKit, TipoColisorPrefab.Nenhum, sombra: false);
            CriarPrefabKayKitNormalizado(PacoteKayKit.HalloweenBits, "skull", "Caveira_Caverna", 0.34f, matKayKit, TipoColisorPrefab.Nenhum, sombra: false);
            CriarPrefabKayKitNormalizado(PacoteKayKit.HalloweenBits, "bone_A", "Osso_A", 0.48f, matKayKit, TipoColisorPrefab.Nenhum, sombra: false);
            CriarPrefabKayKitNormalizado(PacoteKayKit.HalloweenBits, "bone_B", "Osso_B", 0.42f, matKayKit, TipoColisorPrefab.Nenhum, sombra: false);
            CriarPrefabKayKitNormalizado(PacoteKayKit.HalloweenBits, "bone_C", "Osso_C", 0.38f, matKayKit, TipoColisorPrefab.Nenhum, sombra: false);
            feitos += 9;

            // 5. A8-04 — Vegetação externa tingida com TingidorBioma (Bioma.Caverna: verde-musgo escuro + madeira seca),
            //    toda usando KayKit_Caverna.mat (zero material extra) e sementes distintas.
            CriarPrefabVegetacaoTingidaKayKit("ArvoreCaverna_1", 5.2f, matKayKit, semente: 101, ehMadeiraSeca: false, capsulaTronco: true, sombra: true,
                "Tree_1_A_Color1", "Tree_2_A_Color1", "Tree_Bare_1_A_Color1");
            CriarPrefabVegetacaoTingidaKayKit("ArvoreCaverna_2", 4.5f, matKayKit, semente: 211, ehMadeiraSeca: false, capsulaTronco: true, sombra: true,
                "Tree_2_A_Color1", "Tree_1_A_Color1", "Tree_Bare_1_A_Color1");
            CriarPrefabVegetacaoTingidaKayKit("ArvoreSecaCaverna_1", 4.2f, matKayKit, semente: 307, ehMadeiraSeca: true, capsulaTronco: true, sombra: true,
                "Tree_Bare_1_A_Color1", "Tree_Bare_2_A_Color1");
            CriarPrefabVegetacaoTingidaKayKit("ArvoreSecaCaverna_2", 3.9f, matKayKit, semente: 331, ehMadeiraSeca: true, capsulaTronco: true, sombra: true,
                "Tree_Bare_2_A_Color1", "Tree_Bare_1_A_Color1");

            CriarPrefabVegetacaoTingidaKayKit("ArbustoForest_1", 1.35f, matKayKit, semente: 401, ehMadeiraSeca: false, capsulaTronco: false, sombra: false,
                "Bush_2_C_Color1", "Bush_1_A_Color1", "Bush_3_A_Color1");
            CriarPrefabVegetacaoTingidaKayKit("ArbustoForest_2", 1.12f, matKayKit, semente: 419, ehMadeiraSeca: false, capsulaTronco: false, sombra: false,
                "Bush_1_A_Color1", "Bush_3_A_Color1", "Bush_2_C_Color1");
            CriarPrefabVegetacaoTingidaKayKit("ArbustoForest_3", 1.24f, matKayKit, semente: 439, ehMadeiraSeca: false, capsulaTronco: false, sombra: false,
                "Bush_3_A_Color1", "Bush_1_A_Color1", "Bush_2_C_Color1");

            CriarPrefabVegetacaoTingidaKayKit("GramaForest_1", 0.85f, matKayKit, semente: 503, ehMadeiraSeca: false, capsulaTronco: false, sombra: false,
                "Grass_1_A_SingleSided_Color1", "Grass_1_A_Color1", "Grass_1_B_Color1");
            CriarPrefabVegetacaoTingidaKayKit("GramaForest_2", 0.75f, matKayKit, semente: 521, ehMadeiraSeca: false, capsulaTronco: false, sombra: false,
                "Grass_2_A_SingleSided_Color1", "Grass_2_A_Color1", "Grass_1_A_Color1");
            CriarPrefabVegetacaoTingidaKayKit("GramaForest_3", 0.80f, matKayKit, semente: 547, ehMadeiraSeca: false, capsulaTronco: false, sombra: false,
                "Grass_1_B_SingleSided_Color1", "Grass_1_B_Color1", "Grass_1_A_SingleSided_Color1", "Grass_1_A_Color1");

            // Quaternius: DeadTree_5 e Bush também passam pelo TingidorBioma (Bioma.Caverna) com KayKit_Caverna.mat.
            CriarPrefabVegetacaoTingidaQuaternius("DeadTree_5", "ArvoreSecaQuaternius", 4.5f, matKayKit,
                semente: 607, ehMadeiraSeca: true, capsulaTronco: true, sombra: true);
            CriarPrefabVegetacaoTingidaQuaternius("Bush", "ArbustoQuaternius", 1.38f, matKayKit,
                semente: 619, ehMadeiraSeca: false, capsulaTronco: false, sombra: false);
            CriarPrefabVegetacaoTingidaQuaternius("Bush", "ArbustoQuaternius_2", 1.22f, matKayKit,
                semente: 641, ehMadeiraSeca: false, capsulaTronco: false, sombra: false);
            feitos += 13;

            return feitos;
        }

        private static void CriarPrefabKayKitNormalizado(PacoteKayKit pacote, string nomeFbx, string nomePrefab,
            float tamanhoAlvo, Material mat, TipoColisorPrefab colisor, bool sombra)
        {
            GameObject fbx = ImportarPacotesKayKit.CarregarFbx(pacote, nomeFbx);
            SalvarPrefabDeFbxKayKitNormalizado(fbx, nomePrefab, tamanhoAlvo, mat, colisor, sombra, capsulaTronco: false);
        }

        private static void CriarPrefabRochaKayKitComMusgo(PacoteKayKit pacote, string nomeFbx, string nomePrefab,
            float tamanhoAlvo, Material matRocha, TipoColisorPrefab colisor, bool sombra, int semente, float forcaMusgo)
        {
            GameObject fbx = ImportarPacotesKayKit.CarregarFbx(pacote, nomeFbx);
            var raiz = new GameObject(nomePrefab);
            try
            {
                GameObject corpo = Object.Instantiate(fbx, raiz.transform, false);
                corpo.name = "Malha_KayKit";
                corpo.transform.localPosition = Vector3.zero;
                corpo.transform.localRotation = Quaternion.identity;
                corpo.transform.localScale = Vector3.one;

                MeshFilter[] filtros = corpo.GetComponentsInChildren<MeshFilter>(true);
                for (int i = 0; i < filtros.Length; i++)
                {
                    Mesh orig = filtros[i].sharedMesh;
                    if (orig == null) continue;
                    string sufixo = filtros.Length == 1 ? "" : "_" + i;
                    string caminhoAsset = PastaModelosAssados + "/" + nomePrefab + "_Rocha" + sufixo + ".asset";
                    filtros[i].sharedMesh = AssarRochaComMusgoTopo(orig, caminhoAsset, semente + i * 17, forcaMusgo);
                }

                AplicarMaterialKayKitEmFilhos(corpo, matRocha, sombra);
                NormalizarEFinalizarPrefab(raiz, corpo, nomePrefab, tamanhoAlvo, colisor, capsulaTronco: false);
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static void CriarPrefabVegetacaoTingidaKayKit(string nomePrefab, float tamanhoAlvo, Material matKayKit,
            int semente, bool ehMadeiraSeca, bool capsulaTronco, bool sombra, params string[] candidatos)
        {
            GameObject fbx = CarregarFbxKayKitComFallback(PacoteKayKit.ForestNature, candidatos);
            var raiz = new GameObject(nomePrefab);
            try
            {
                GameObject corpo = Object.Instantiate(fbx, raiz.transform, false);
                corpo.name = "Malha_KayKit";
                corpo.transform.localPosition = Vector3.zero;
                corpo.transform.localRotation = Quaternion.identity;
                corpo.transform.localScale = Vector3.one;

                MeshFilter[] filtros = corpo.GetComponentsInChildren<MeshFilter>(true);
                for (int i = 0; i < filtros.Length; i++)
                {
                    Mesh orig = filtros[i].sharedMesh;
                    if (orig == null) continue;
                    string sufixo = filtros.Length == 1 ? "" : "_" + i;
                    string caminhoAsset = PastaModelosTingidos + "/" + nomePrefab + sufixo + ".asset";
                    Mesh tingida = ehMadeiraSeca
                        ? TingidorBioma.AssarMadeiraSeca(orig, TingidorBioma.Bioma.Caverna, caminhoAsset, semente + i * 13)
                        : TingidorBioma.AssarFolhagem(orig, TingidorBioma.Bioma.Caverna, caminhoAsset, semente + i * 13);
                    filtros[i].sharedMesh = tingida;
                }

                AplicarMaterialKayKitEmFilhos(corpo, matKayKit, sombra);
                NormalizarEFinalizarPrefab(raiz, corpo, nomePrefab, tamanhoAlvo, TipoColisorPrefab.Nenhum, capsulaTronco);
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static void CriarPrefabVegetacaoTingidaQuaternius(string nomeFbxQuaternius, string nomePrefab, float tamanhoAlvo,
            Material matKayKit, int semente, bool ehMadeiraSeca, bool capsulaTronco, bool sombra)
        {
            GameObject fbx = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxQuaternius(nomeFbxQuaternius));
            Vector2 uvReferencia = ObterUvReferenciaAtlas(ehMadeiraSeca);

            var raiz = new GameObject(nomePrefab);
            try
            {
                GameObject corpo = Object.Instantiate(fbx, raiz.transform, false);
                corpo.name = "Malha_Quaternius";
                corpo.transform.localPosition = Vector3.zero;
                corpo.transform.localRotation = Quaternion.identity;
                corpo.transform.localScale = Vector3.one;

                MeshFilter[] filtros = corpo.GetComponentsInChildren<MeshFilter>(true);
                for (int i = 0; i < filtros.Length; i++)
                {
                    Mesh orig = filtros[i].sharedMesh;
                    if (orig == null) continue;
                    string sufixo = filtros.Length == 1 ? "" : "_" + i;
                    string caminhoAsset = PastaModelosTingidos + "/" + nomePrefab + sufixo + ".asset";

                    // Os FBX do Quaternius não usam o atlas KayKit: aponta o UV temporariamente para o pixel de
                    // referência (folha verde ou madeira média) na célula ForestNature antes de chamar TingidorBioma.
                    Mesh preparada = CriarMalhaTemporariaComUvFixo(orig, uvReferencia);
                    try
                    {
                        Mesh tingida = ehMadeiraSeca
                            ? TingidorBioma.AssarMadeiraSeca(preparada, TingidorBioma.Bioma.Caverna, caminhoAsset, semente + i * 13)
                            : TingidorBioma.AssarFolhagem(preparada, TingidorBioma.Bioma.Caverna, caminhoAsset, semente + i * 13);
                        filtros[i].sharedMesh = tingida;
                    }
                    finally
                    {
                        Object.DestroyImmediate(preparada);
                    }
                }

                AplicarMaterialKayKitEmFilhos(corpo, matKayKit, sombra);
                NormalizarEFinalizarPrefab(raiz, corpo, nomePrefab, tamanhoAlvo, TipoColisorPrefab.Nenhum, capsulaTronco);
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static GameObject CarregarFbxKayKitComFallback(PacoteKayKit pacote, params string[] candidatos)
        {
            for (int i = 0; i < candidatos.Length; i++)
            {
                string caminho = ImportarPacotesKayKit.CaminhoFbx(pacote, candidatos[i]);
                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
                if (fbx != null) return fbx;
            }
            return ImportarPacotesKayKit.CarregarFbx(pacote, candidatos[0]);
        }

        private static void SalvarPrefabDeFbxKayKitNormalizado(GameObject fbx, string nomePrefab, float tamanhoAlvo,
            Material mat, TipoColisorPrefab colisor, bool sombra, bool capsulaTronco)
        {
            var raiz = new GameObject(nomePrefab);
            try
            {
                GameObject corpo = Object.Instantiate(fbx, raiz.transform, false);
                corpo.name = "Malha_KayKit";
                corpo.transform.localPosition = Vector3.zero;
                corpo.transform.localRotation = Quaternion.identity;
                corpo.transform.localScale = Vector3.one;
                AplicarMaterialKayKitEmFilhos(corpo, mat, sombra);
                NormalizarEFinalizarPrefab(raiz, corpo, nomePrefab, tamanhoAlvo, colisor, capsulaTronco);
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static void NormalizarEFinalizarPrefab(GameObject raiz, GameObject corpo, string nomePrefab,
            float tamanhoAlvo, TipoColisorPrefab colisor, bool capsulaTronco)
        {
            Bounds b = LimitesLocais(raiz);
            float refDim = capsulaTronco
                ? b.size.y
                : Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            float escala = refDim > 1e-4f ? tamanhoAlvo / refDim : 1f;
            corpo.transform.localScale = Vector3.one * escala;

            Bounds b2 = LimitesLocais(raiz);
            corpo.transform.localPosition = new Vector3(-b2.center.x, -b2.min.y, -b2.center.z);

            if (capsulaTronco)
            {
                var cap = raiz.AddComponent<CapsuleCollider>();
                cap.radius = 0.34f;
                cap.height = Mathf.Clamp(tamanhoAlvo * 0.65f, 1.8f, 3.6f);
                cap.center = new Vector3(0f, cap.height * 0.5f, 0f);
            }
            else
            {
                AplicarColisorSimples(raiz, colisor);
            }

            LimparFlagsStatic(raiz);
            string destino = PastaPrefabs + "/" + nomePrefab + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(raiz, destino, out bool ok);
            if (!ok) throw new InvalidOperationException($"{Marca} Falha ao salvar {destino}");
        }

        private static void CriarPrefabPorticoMinaKayKit(Material matKayKit)
        {
            GameObject fbx = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("wall_doorway_scaffold"));
            var raiz = new GameObject("PorticoMina_KayKit");
            try
            {
                GameObject corpo = Object.Instantiate(fbx, raiz.transform, false);
                corpo.name = "Malha_KayKit";
                corpo.transform.localPosition = Vector3.zero;
                corpo.transform.localRotation = Quaternion.identity;
                corpo.transform.localScale = Vector3.one;

                // Remove a folha de porta ("wall_doorway_scaffold_door") para manter o vão da caverna 100% aberto.
                var remover = new List<GameObject>();
                foreach (Transform filho in corpo.GetComponentsInChildren<Transform>(true))
                {
                    if (filho != corpo.transform
                        && filho.name.IndexOf("door", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        remover.Add(filho.gameObject);
                    }
                }
                for (int i = 0; i < remover.Count; i++)
                {
                    if (remover[i] != null) Object.DestroyImmediate(remover[i]);
                }

                AplicarMaterialKayKitEmFilhos(corpo, matKayKit, sombra: true);

                // Colisores primitivos somente nas ombreiras laterais e na verga superior (vão livre x in [-1.04, +1.04], y in [0, 2.80]).
                AdicionarCaixaColisor(raiz, new Vector3(-1.52f, 2.00f, 0f), new Vector3(0.96f, 4.00f, 1.00f));
                AdicionarCaixaColisor(raiz, new Vector3(1.52f, 2.00f, 0f), new Vector3(0.96f, 4.00f, 1.00f));
                AdicionarCaixaColisor(raiz, new Vector3(0f, 3.40f, 0f), new Vector3(4.00f, 1.20f, 1.00f));

                LimparFlagsStatic(raiz);
                string destino = PastaPrefabs + "/PorticoMina_KayKit.prefab";
                PrefabUtility.SaveAsPrefabAsset(raiz, destino, out bool ok);
                if (!ok) throw new InvalidOperationException($"{Marca} Falha ao salvar {destino}");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static void CriarPrefabSimplesKayKit(string nomePrefab, string nomeFbxDungeon, Material matKayKit,
            bool comColisor, bool sombra)
        {
            GameObject fbx = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon(nomeFbxDungeon));
            var raiz = new GameObject(nomePrefab);
            try
            {
                GameObject corpo = Object.Instantiate(fbx, raiz.transform, false);
                corpo.name = "Malha_KayKit";
                corpo.transform.localPosition = Vector3.zero;
                corpo.transform.localRotation = Quaternion.identity;
                corpo.transform.localScale = Vector3.one;
                AplicarMaterialKayKitEmFilhos(corpo, matKayKit, sombra);

                if (comColisor)
                {
                    Bounds b = LimitesLocais(raiz);
                    if (b.size.sqrMagnitude > 1e-4f)
                        AdicionarCaixaColisor(raiz, b.center, b.size * 0.86f);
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

        // ==================== M1-01: Construtores CC0 do Interior da Caverna ====================

        private static void CriarPrefabMalhaAssadaCaverna(string caminhoFbx, string nomePrefab, float tamanhoAlvo,
            Color corSombra, Color corBase, Color corLuz, int semente, Material matCorVertice,
            TipoColisorPrefab tipoColisor, bool sombra)
        {
            Mesh malha = CriarMalhaAssadaNormalizada(caminhoFbx, nomePrefab, tamanhoAlvo,
                corSombra, corBase, corLuz, semente, inverterEmY: false, centralizarXYZ: false);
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

        private static void CriarPrefabEstalactiteCC0(string caminhoFbx, string nomePrefab, float tamanhoAlvo,
            Color corSombra, Color corBase, Color corLuz, int semente, Material matCorVertice)
        {
            // Inverte Y mantendo o topo ancorado em y = 0 e a ponta descendo em -Y para pendurar exatamente no teto interno.
            Mesh malha = CriarMalhaAssadaNormalizada(caminhoFbx, nomePrefab, tamanhoAlvo,
                corSombra, corBase, corLuz, semente, inverterEmY: true, centralizarXYZ: false);
            Mesh malhaAsset = SalvarMalhaAsset(PastaModelosAssados + "/" + nomePrefab + ".asset", malha);

            var raiz = new GameObject(nomePrefab);
            try
            {
                raiz.AddComponent<MeshFilter>().sharedMesh = malhaAsset;
                var r = raiz.AddComponent<MeshRenderer>();
                r.sharedMaterial = matCorVertice;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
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
        /// M1-01: cogumelo estilizado Kenney Nature (<c>mushroom_redGroup</c>/<c>mushroom_tanGroup</c>) com 2 submeshes:
        /// submesh 0 (caule) -> CorDeVertice.mat; submesh 1 (chapéu) -> EmissivoCogumelo.mat com UV projetada.
        /// </summary>
        private static void CriarPrefabCogumeloCC0(string caminhoFbx, string nomePrefab, float tamanhoAlvo,
            Color cauleBase, Color cauleLuz, Color chapeuBase, Color chapeuLuz,
            int semente, Material matCorVertice, Material matCogumelo)
        {
            var imp = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter;
            bool eraLegivel = imp != null && imp.isReadable;
            if (imp != null && !eraLegivel)
            {
                imp.isReadable = true;
                imp.SaveAndReimport();
            }

            Mesh malhaAsset;
            try
            {
                GameObject fbx = CarregarFbxObrigatorio(caminhoFbx);
                MeshFilter[] filtros = fbx.GetComponentsInChildren<MeshFilter>(true);
                var verts = new List<Vector3>(256);
                var norms = new List<Vector3>(256);
                var ehChapeu = new List<bool>(256);
                var trisCaule = new List<int>(256);
                var trisChapeu = new List<int>(256);

                Matrix4x4 invRaiz = fbx.transform.worldToLocalMatrix;
                bool temMultiSubmesh = false;

                for (int f = 0; f < filtros.Length; f++)
                {
                    Mesh m = filtros[f].sharedMesh;
                    if (m == null) continue;
                    if (m.subMeshCount > 1) temMultiSubmesh = true;
                }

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

                    for (int s = 0; s < subCount; s++)
                    {
                        int[] mt = m.GetTriangles(s);
                        if (mt == null || mt.Length == 0) continue;
                        // No Kenney Nature mushroom_*Group, submesh 0 = caule (_defaultMat) e submesh 1 = chapéu (colorRed/Tan).
                        bool chapeu = temMultiSubmesh && s > 0;
                        var mapa = new Dictionary<int, int>(mt.Length / 2);
                        var destinoTris = chapeu ? trisChapeu : trisCaule;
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
                                ehChapeu.Add(chapeu);
                            }
                            destinoTris.Add(novoIdx);
                        }
                    }
                }

                if (verts.Count == 0)
                    throw new InvalidOperationException($"{Marca} FBX de cogumelo sem vértices: {caminhoFbx}");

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
                float alturaFinal = Mathf.Max(0.20f, dim.y * escala);

                // Fallback caso o FBX venha com 1 submesh só: separa triângulos altos como chapéu emissivo.
                if (trisChapeu.Count == 0 && trisCaule.Count >= 3)
                {
                    var novoCaule = new List<int>(trisCaule.Count);
                    for (int i = 0; i < trisCaule.Count; i += 3)
                    {
                        int a = trisCaule[i], b = trisCaule[i + 1], c = trisCaule[i + 2];
                        float ym = ((verts[a].y + verts[b].y + verts[c].y) / 3f - min.y) * escala / alturaFinal;
                        if (ym >= 0.48f)
                        {
                            trisChapeu.Add(a); trisChapeu.Add(b); trisChapeu.Add(c);
                            ehChapeu[a] = ehChapeu[b] = ehChapeu[c] = true;
                        }
                        else
                        {
                            novoCaule.Add(a); novoCaule.Add(b); novoCaule.Add(c);
                        }
                    }
                    trisCaule = novoCaule;
                }

                var uvs = new Vector2[verts.Count];
                var cores = new Color[verts.Count];
                for (int i = 0; i < verts.Count; i++)
                {
                    Vector3 p = (verts[i] - centroBase) * escala;
                    verts[i] = p;
                    uvs[i] = new Vector2(p.x * 2.2f + p.z * 1.4f, p.y * 2.6f);

                    float hNorm = Mathf.Clamp01(p.y / alturaFinal);
                    float tLuz = Mathf.Clamp01(hNorm * 0.65f + Mathf.Max(0f, norms[i].y) * 0.35f);
                    Color c = ehChapeu[i]
                        ? Color.Lerp(chapeuBase, chapeuLuz, tLuz)
                        : Color.Lerp(cauleBase, cauleLuz, tLuz);

                    float h = Mathf.Sin(p.x * 12.9898f + p.y * 78.233f + p.z * 37.719f + semente) * 43758.5453f;
                    float variacao = 0.94f + (h - Mathf.Floor(h)) * 0.12f;
                    cores[i] = new Color(Mathf.Clamp01(c.r * variacao), Mathf.Clamp01(c.g * variacao), Mathf.Clamp01(c.b * variacao), 1f);
                }

                var malha = new Mesh { name = nomePrefab };
                malha.SetVertices(verts);
                malha.SetNormals(norms);
                malha.SetUVs(0, uvs);
                malha.SetColors(cores);
                if (trisChapeu.Count > 0 && trisCaule.Count > 0)
                {
                    malha.subMeshCount = 2;
                    malha.SetTriangles(trisCaule, 0);
                    malha.SetTriangles(trisChapeu, 1);
                }
                else
                {
                    malha.subMeshCount = 1;
                    malha.SetTriangles(trisChapeu.Count > 0 ? trisChapeu : trisCaule, 0);
                }
                malha.RecalculateBounds();
                malhaAsset = SalvarMalhaAssetMultiSubmesh(PastaModelosAssados + "/" + nomePrefab + ".asset", malha);
            }
            finally
            {
                if (imp != null && !eraLegivel)
                {
                    imp.isReadable = false;
                    imp.SaveAndReimport();
                }
            }

            var raiz = new GameObject(nomePrefab);
            try
            {
                raiz.AddComponent<MeshFilter>().sharedMesh = malhaAsset;
                var r = raiz.AddComponent<MeshRenderer>();
                r.sharedMaterials = malhaAsset.subMeshCount > 1
                    ? new[] { matCorVertice, matCogumelo }
                    : new[] { matCogumelo };
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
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
        /// M1-01: engrenagem estilizada (<c>Parts_Cog.fbx</c> KayKit Resource Bits) orientada no plano XY
        /// com pivô no centro geométrico (0, 0, 0) para girar exatamente no eixo Z de RecompensaGirarEngrenagens.
        /// </summary>
        private static void CriarPrefabEngrenagemCC0(string nomePrefab, float diametroAlvo,
            Color corSombra, Color corBase, Color corLuz, int semente, Material matCorVertice)
        {
            string caminhoFbx = ImportarPacotesCC0.CaminhoFbxResourceBits("Parts_Cog");
            Mesh malha = CriarMalhaAssadaNormalizada(caminhoFbx, nomePrefab, diametroAlvo,
                corSombra, corBase, corLuz, semente, inverterEmY: false, centralizarXYZ: true, alinharDiscoPlanoXY: true);
            Mesh malhaAsset = SalvarMalhaAsset(PastaModelosAssados + "/" + nomePrefab + ".asset", malha);

            var raiz = new GameObject(nomePrefab);
            try
            {
                raiz.AddComponent<MeshFilter>().sharedMesh = malhaAsset;
                var r = raiz.AddComponent<MeshRenderer>();
                r.sharedMaterial = matCorVertice;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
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
        /// M1-01: moldura monumental do Portão do Salão usando <c>wall_arched</c> + <c>pillar_decorated</c> (KayKit Dungeon),
        /// preservando exatamente o vão livre x in [-1.22, +1.22], y in [0, 3.00] e MolduraPortao.
        /// </summary>
        private static void CriarPrefabPortaoMolduraKayKit(Material matKayKit)
        {
            GameObject fbxArco = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("wall_arched"));
            GameObject fbxPilar = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("pillar_decorated"));

            var raiz = new GameObject("Portao_Moldura");
            try
            {
                // Arco principal com vão aberto (remove qualquer sub-objeto de porta se houver)
                InstanciarNormalizadoKayKit(fbxArco, raiz.transform, "ArcoPortao_KayKit", matKayKit,
                    larguraAlvo: 4.10f, alturaAlvo: 3.85f, profundidadeAlvo: 0.78f,
                    posLocal: Vector3.zero, removerPortas: true, sombra: true);

                // Pilares decorados reforçando as ombreiras laterais fora do vão livre (x = ±1.68 m)
                InstanciarNormalizadoKayKit(fbxPilar, raiz.transform, "OmbreiraEsq_KayKit", matKayKit,
                    larguraAlvo: 0.86f, alturaAlvo: 3.65f, profundidadeAlvo: 0.88f,
                    posLocal: new Vector3(-1.68f, 0f, 0f), removerPortas: false, sombra: true);
                InstanciarNormalizadoKayKit(fbxPilar, raiz.transform, "OmbreiraDir_KayKit", matKayKit,
                    larguraAlvo: 0.86f, alturaAlvo: 3.65f, profundidadeAlvo: 0.88f,
                    posLocal: new Vector3(1.68f, 0f, 0f), removerPortas: false, sombra: true);

                AplicarColisorSimples(raiz, TipoColisorPrefab.MolduraPortao);
                LimparFlagsStatic(raiz);

                string destino = PastaPrefabs + "/Portao_Moldura.prefab";
                PrefabUtility.SaveAsPrefabAsset(raiz, destino, out bool ok);
                if (!ok) throw new InvalidOperationException($"{Marca} Falha ao salvar {destino}");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        /// <summary>
        /// M1-01: folha do Portão usando <c>wall_gated</c> do KayKit Dungeon ajustada ao vão exato (2,48 × 2,94 × 0,34 m),
        /// preservando o colisor FolhaPortao desligado por RecompensaAbrirPorta ao subir +2,70 m.
        /// </summary>
        private static void CriarPrefabPortaoKayKit(Material matKayKit)
        {
            GameObject fbxGrade = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("wall_gated"));

            var raiz = new GameObject("Portao");
            try
            {
                InstanciarNormalizadoKayKit(fbxGrade, raiz.transform, "GradePortao_KayKit", matKayKit,
                    larguraAlvo: 2.48f, alturaAlvo: 2.94f, profundidadeAlvo: 0.34f,
                    posLocal: Vector3.zero, removerPortas: false, sombra: true);

                AplicarColisorSimples(raiz, TipoColisorPrefab.FolhaPortao);
                LimparFlagsStatic(raiz);

                string destino = PastaPrefabs + "/Portao.prefab";
                PrefabUtility.SaveAsPrefabAsset(raiz, destino, out bool ok);
                if (!ok) throw new InvalidOperationException($"{Marca} Falha ao salvar {destino}");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        /// <summary>
        /// M1-01: ponte levadiça de tábuas do KayKit (<c>floor_wood_large</c>) com pivô exato na dobradiça (0,0,0),
        /// estendendo-se de z = 0 até z = 4,20 m e topo caminhável em y = 0 (PisoPonte preservado).
        /// </summary>
        private static void CriarPrefabPonteLevadicaKayKit(Material matKayKit)
        {
            GameObject fbxPiso = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("floor_wood_large"));
            GameObject fbxViga = CarregarFbxObrigatorio(ImportarPacotesCC0.CaminhoFbxDungeon("floor_wood_small"));

            var raiz = new GameObject("PonteLevadica");
            try
            {
                // Dois lances de tábuas cobrindo z = 0..2.10 m e z = 2.10..4.20 m com topo em y = 0.
                InstanciarNormalizadoKayKit(fbxPiso, raiz.transform, "TabladoSul_KayKit", matKayKit,
                    larguraAlvo: 2.52f, alturaAlvo: 0.18f, profundidadeAlvo: 2.14f,
                    posLocal: new Vector3(0f, -0.18f, 1.05f), removerPortas: false, sombra: true);
                InstanciarNormalizadoKayKit(fbxPiso, raiz.transform, "TabladoNorte_KayKit", matKayKit,
                    larguraAlvo: 2.52f, alturaAlvo: 0.18f, profundidadeAlvo: 2.14f,
                    posLocal: new Vector3(0f, -0.18f, 3.15f), removerPortas: false, sombra: true);

                // Longarinas laterais dando leitura de ponte reforçada
                InstanciarNormalizadoKayKit(fbxViga, raiz.transform, "BordaEsq_KayKit", matKayKit,
                    larguraAlvo: 0.16f, alturaAlvo: 0.24f, profundidadeAlvo: 4.20f,
                    posLocal: new Vector3(-1.22f, -0.16f, 2.10f), removerPortas: false, sombra: true);
                InstanciarNormalizadoKayKit(fbxViga, raiz.transform, "BordaDir_KayKit", matKayKit,
                    larguraAlvo: 0.16f, alturaAlvo: 0.24f, profundidadeAlvo: 4.20f,
                    posLocal: new Vector3(1.22f, -0.16f, 2.10f), removerPortas: false, sombra: true);

                AplicarColisorSimples(raiz, TipoColisorPrefab.PisoPonte);
                LimparFlagsStatic(raiz);

                string destino = PastaPrefabs + "/PonteLevadica.prefab";
                PrefabUtility.SaveAsPrefabAsset(raiz, destino, out bool ok);
                if (!ok) throw new InvalidOperationException($"{Marca} Falha ao salvar {destino}");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static void InstanciarNormalizadoKayKit(GameObject fbx, Transform pai, string nome, Material matKayKit,
            float larguraAlvo, float alturaAlvo, float profundidadeAlvo, Vector3 posLocal, bool removerPortas, bool sombra)
        {
            var container = new GameObject(nome);
            container.transform.SetParent(pai, false);
            container.transform.localPosition = posLocal;

            GameObject corpo = Object.Instantiate(fbx, container.transform, false);
            corpo.name = "Malha_KayKit";
            corpo.transform.localPosition = Vector3.zero;
            corpo.transform.localRotation = Quaternion.identity;
            corpo.transform.localScale = Vector3.one;

            if (removerPortas)
            {
                var remover = new List<GameObject>();
                foreach (Transform filho in corpo.GetComponentsInChildren<Transform>(true))
                {
                    if (filho != corpo.transform && filho.name.IndexOf("door", StringComparison.OrdinalIgnoreCase) >= 0)
                        remover.Add(filho.gameObject);
                }
                for (int i = 0; i < remover.Count; i++)
                {
                    if (remover[i] != null) Object.DestroyImmediate(remover[i]);
                }
            }

            AplicarMaterialKayKitEmFilhos(corpo, matKayKit, sombra);

            Bounds b = LimitesLocais(container);
            float sx = b.size.x > 1e-4f ? larguraAlvo / b.size.x : 1f;
            float sy = b.size.y > 1e-4f ? alturaAlvo / b.size.y : 1f;
            float sz = b.size.z > 1e-4f ? profundidadeAlvo / b.size.z : 1f;
            corpo.transform.localScale = new Vector3(sx, sy, sz);

            Bounds b2 = LimitesLocais(container);
            corpo.transform.localPosition = new Vector3(-b2.center.x, -b2.min.y, -b2.center.z);
        }

        private static GameObject CarregarFbxObrigatorio(string caminhoFbx)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
            if (fbx == null)
                throw new InvalidOperationException($"{Marca} FBX CC0 ausente: {caminhoFbx}. Rode Jogo > Importar pacotes CC0 (M1).");
            return fbx;
        }

        private static void AplicarMaterialKayKitEmFilhos(GameObject corpo, Material matKayKit, bool sombra)
        {
            foreach (Collider c in corpo.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            foreach (MeshRenderer desenho in corpo.GetComponentsInChildren<MeshRenderer>(true))
            {
                desenho.TryGetComponent(out MeshFilter filtro);
                int slots = filtro != null && filtro.sharedMesh != null && filtro.sharedMesh.subMeshCount > 0
                    ? filtro.sharedMesh.subMeshCount
                    : Math.Max(1, desenho.sharedMaterials.Length);
                Material[] originais = desenho.sharedMaterials;
                var mats = new Material[slots];
                for (int m = 0; m < slots; m++)
                {
                    Material atual = originais != null && m < originais.Length ? originais[m] : null;
                    mats[m] = EhExcecaoUvKayKit(atual) ? atual : matKayKit;
                }
                desenho.sharedMaterials = mats;
                desenho.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                desenho.receiveShadows = true;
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
        /// abóbada fechada da caverna, chama de partículas dos braseiros (sem losango), água da poça e da fenda,
        /// 4 símbolos coloridos emissivos + traço romano, e modelos dos itens novos (carvão, pólvora, oxigênio, nadadeiras).
        /// </summary>
        private static void CriarPrefabsAuxiliares(Material matTerreno, Material matKayKit, Material matCristal, Material matAguaPoca)
        {
            Mesh malhaAbobada = GerarTerrenoCaverna.GerarMorroCaverna(CaminhoMalhaAbobada);
            SalvarPrefabDeMalha("AbobadaCaverna", malhaAbobada, matTerreno,
                sombra: true, recebeSombra: true, adicionarMeshCollider: true);

            // A2: chama dos 4 braseiros do puzzle usa partículas de fogo (zero malha em losango).
            CriarPrefabChamaBraseiroParticulas();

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

            Mesh malhaCarvao = SalvarMalhaAsset(CaminhoMalhaCarvao,
                CriarMalhaAssadaNormalizada(
                    ImportarPacotesCC0.CaminhoFbxResourceBits("Stone_Chunks_Small"),
                    "CarvaoCaverna", tamanhoAlvo: 0.58f,
                    CorLinear(0x28, 0x2A, 0x30), CorLinear(0x40, 0x42, 0x4A), CorLinear(0x66, 0x56, 0x50),
                    semente: 919, inverterEmY: false, centralizarXYZ: false));
            SalvarPrefabDeMalha("Carvao", malhaCarvao, matTerreno, sombra: true, recebeSombra: true);

            // FIX-01: Pólvora trocada por barrilete KayKit Dungeon (keg) com KayKit_Caverna.mat (paleta original + GPU Instancing).
            // Medida antes (ConstruirMalhaPolvora): 0,28 x 0,31 x 0,26 m (maior lado 0,31 m).
            // Medida nova (keg normalizado): maior lado 0,31 m (0% de diferença), pivô na base centrada em XZ.
            CriarPrefabPolvoraCC0(matKayKit, matTerreno);

            // FIX-01: mantidas as malhas próprias de TanqueOxigenio e Nadadeiras (nenhum pacote CC0 do projeto possui
            // tanque de mergulho nem nadadeiras; galão de combustível não representa tanque de oxigênio).
            Mesh malhaOxigenio = SalvarMalhaAsset(CaminhoMalhaOxigenio, ConstruirMalhaTanqueOxigenio());
            SalvarPrefabDeMalha("TanqueOxigenio", malhaOxigenio, matTerreno, sombra: true, recebeSombra: true);

            Mesh malhaNadadeiras = SalvarMalhaAsset(CaminhoMalhaNadadeiras, ConstruirMalhaNadadeiras());
            SalvarPrefabDeMalha("Nadadeiras", malhaNadadeiras, matTerreno, sombra: true, recebeSombra: true);
        }

        private static void CriarPrefabPolvoraCC0(Material matKayKit, Material matTerreno)
        {
            string caminhoFbx = ImportarPacotesKayKit.CaminhoFbx(PacoteKayKit.Dungeon, "keg");
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoFbx);
            if (fbx == null)
            {
                Debug.LogError($"{Marca} FIX-01: modelo Dungeon/keg ausente em {caminhoFbx}; mantendo malha antiga de Polvora como reserva.");
                Mesh malhaPolvora = SalvarMalhaAsset(CaminhoMalhaPolvora, ConstruirMalhaPolvora());
                SalvarPrefabDeMalha("Polvora", malhaPolvora, matTerreno, sombra: true, recebeSombra: true);
                return;
            }

            // Medida antes: 0,28 x 0,31 x 0,26 m (maior lado = 0,31 m) -> nova: maior lado = 0,31 m, pivô na base centrada em XZ.
            const float maiorLadoAlvo = 0.31f;
            SalvarPrefabDeFbxKayKitNormalizado(fbx, "Polvora", maiorLadoAlvo, matKayKit,
                TipoColisorPrefab.Nenhum, sombra: true, capsulaTronco: false);
        }

        /// <summary>
        /// A2: monta ChamaBraseiro.prefab para os 4 braseiros do puzzle usando partículas de fogo (zero malha em losango).
        /// Reaproveita os sistemas de partículas/halo da TochaParede gerada por MontarTochas quando presentes,
        /// com fallback leve em URP/Particles/Unlit aditivo (10 partículas, 0 Point Light).
        /// </summary>
        private static void CriarPrefabChamaBraseiroParticulas()
        {
            var raiz = new GameObject("ChamaBraseiro");
            try
            {
                bool copiouDaTocha = false;
                GameObject prefabTocha = AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoPrefabTochaParede);
                if (prefabTocha != null)
                {
                    GameObject tempTocha = Object.Instantiate(prefabTocha);
                    try
                    {
                        ParticleSystem[] psLista = tempTocha.GetComponentsInChildren<ParticleSystem>(true);
                        if (psLista != null && psLista.Length > 0)
                        {
                            // Copia os sistemas de partículas (chama + faíscas) centralizados em (0, 0, 0) da taça.
                            Vector3 origemPs = psLista[0].transform.position;
                            for (int i = 0; i < psLista.Length; i++)
                            {
                                Transform tPs = psLista[i].transform;
                                if (tPs.parent != null && tPs.parent.GetComponent<ParticleSystem>() != null) continue;
                                GameObject copia = Object.Instantiate(tPs.gameObject, raiz.transform, false);
                                copia.name = tPs.name;
                                copia.transform.localPosition = tPs.position - origemPs;
                                copia.transform.localRotation = tPs.rotation;
                                copia.transform.localScale = tPs.lossyScale * 1.30f;
                                copia.SetActive(true);
                                copiouDaTocha = true;
                            }

                            HaloTochaBillboard[] halos = tempTocha.GetComponentsInChildren<HaloTochaBillboard>(true);
                            for (int i = 0; i < halos.Length; i++)
                            {
                                GameObject copiaHalo = Object.Instantiate(halos[i].gameObject, raiz.transform, false);
                                copiaHalo.name = "HaloBraseiro";
                                copiaHalo.transform.localPosition = new Vector3(0f, 0.14f, 0f);
                                copiaHalo.transform.localRotation = Quaternion.identity;
                                copiaHalo.transform.localScale = halos[i].transform.lossyScale * 1.10f;
                                copiaHalo.SetActive(true);
                            }
                        }
                    }
                    finally
                    {
                        Object.DestroyImmediate(tempTocha);
                    }
                }

                if (!copiouDaTocha)
                {
                    Material matParticula = ObterMaterialParticulaBraseiro();
                    var fogoObj = new GameObject("ParticulasChama");
                    fogoObj.transform.SetParent(raiz.transform, false);
                    fogoObj.transform.localPosition = Vector3.zero;
                    fogoObj.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

                    var ps = fogoObj.AddComponent<ParticleSystem>();
                    var main = ps.main;
                    main.loop = true;
                    main.playOnAwake = true;
                    main.maxParticles = 12;
                    main.simulationSpace = ParticleSystemSimulationSpace.Local;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.72f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.44f);
                    main.startColor = Color.white;

                    var emission = ps.emission;
                    emission.rateOverTime = 14f;

                    var shape = ps.shape;
                    shape.shapeType = ParticleSystemShapeType.Cone;
                    shape.angle = 12f;
                    shape.radius = 0.12f;

                    var colLifetime = ps.colorOverLifetime;
                    colLifetime.enabled = true;
                    var grad = new Gradient();
                    grad.SetKeys(
                        new[]
                        {
                            new GradientColorKey(new Color(1.00f, 0.96f, 0.72f), 0.00f),
                            new GradientColorKey(new Color(1.00f, 0.56f, 0.14f), 0.45f),
                            new GradientColorKey(new Color(0.86f, 0.16f, 0.04f), 1.00f),
                        },
                        new[]
                        {
                            new GradientAlphaKey(0.0f, 0.00f),
                            new GradientAlphaKey(0.95f, 0.15f),
                            new GradientAlphaKey(0.75f, 0.60f),
                            new GradientAlphaKey(0.0f, 1.00f),
                        });
                    colLifetime.color = new ParticleSystem.MinMaxGradient(grad);

                    var sizeLifetime = ps.sizeOverLifetime;
                    sizeLifetime.enabled = true;
                    sizeLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                        new Keyframe(0f, 0.65f),
                        new Keyframe(0.25f, 1.0f),
                        new Keyframe(1f, 0.15f)));

                    var pr = fogoObj.GetComponent<ParticleSystemRenderer>();
                    pr.sharedMaterial = matParticula;
                    pr.shadowCastingMode = ShadowCastingMode.Off;
                    pr.receiveShadows = false;
                }

                LimparFlagsStatic(raiz);
                PrefabUtility.SaveAsPrefabAsset(raiz, PastaPrefabs + "/ChamaBraseiro.prefab", out bool ok);
                if (!ok) throw new InvalidOperationException($"{Marca} Falha ao salvar ChamaBraseiro.prefab");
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
            GameObject pTochaEquipada = AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoPrefabTochaEquipada);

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

            SalvarReceita("tanque_oxigenio", quantidade: 1, ordem: 17, precisaBlueprint: true, // M6-02: custos revisados
                new Ingrediente("minerio_ferro", 4),
                new Ingrediente("minerio_cobre", 2),
                new Ingrediente("plastico", 4),
                new Ingrediente("corda", 3));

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

            // Bloco A: ponto de foto "de dentro" na raiz da ilha (altura de jogador, enquadrando entrada da mina + tochas + props).
            CriarPontoFotoDentro(raiz);

            // Bloco A (contrato seção 2): aquece as pedras vizinhas das tochas acesas ANTES do CombinadorIlha.
            MontarTochas.AquecerVizinhos(raiz);

            // A8-05 + A8-04: prova numérica de albedo final das pedras (0,42–0,60 sRGB) e frente livre do PontoFotoDentro.
            Material matRochaRecarregado = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesCC0.CaminhoMatRochaCaverna);
            ConferirAlbedoPedras(raiz, matRochaRecarregado);
            ConferirFrentePontoFotoDentro(raiz);

            // M5-01: combina malhas estáticas não-interativas por setor 40×40 m e material
            // (detalhes na camada 8 sem sombra com LOD 60 m; tochas, halos, puzzles e coletáveis permanecem separados).
            CombinadorIlha.CombinarIlha(raizObj, PastaModelosCombinados, "Caverna", tamanhoSetor: 40f, usarLodNosDetalhes: true, distanciaLodDetalhes: 60f);
            CombinadorIlha.DesligarSombraEmPropsPequenosFora(raizObj, limiteTamanho: 1.6f);

            // Validação: zero Static, zero Light, 1 MeshCollider de terreno (+ MeshCollider próprio do morro) e orçamento ≤ 60.000 triângulos.
            ValidarELimparCena(raizObj, out int triangulosTotais, out int meshCollidersTerreno, out int meshCollidersMorro,
                out int materiaisToon, out int materiaisTotais);

            // Salva os lotes filhos desligados para o RaizIlha ligar em lotes sem travar (GDD 0.2).
            for (int i = 0; i < raiz.childCount; i++)
                raiz.GetChild(i).gameObject.SetActive(false);
            raizObj.SetActive(true);

            EditorSceneManager.SaveScene(cena, CaminhoCena);
            Debug.Log($"{Marca} Cena salva em {CaminhoCena}: {triangulosTotais} triângulos (limite {LimiteTriangulos}), " +
                      $"{raiz.childCount} lotes, {meshCollidersTerreno} MeshCollider de terreno + {meshCollidersMorro} do morro, " +
                      $"0 Static, 0 Light, {materiaisToon} materiais Jogo/Toon ({materiaisTotais} no total).");
        }

        private static void CriarPontoFotoDentro(Transform raiz)
        {
            var ponto = new GameObject("PontoFotoDentro");
            ponto.transform.SetParent(raiz, false);
            Vector3 pos = new Vector3(2.4f, AlturaPisoSalao + 1.65f, -8.4f);
            Vector3 alvo = new Vector3(-0.3f, AlturaPisoSalao + 1.55f, 1.5f);
            ponto.transform.localPosition = pos;
            ponto.transform.localRotation = Quaternion.LookRotation((alvo - pos).normalized, Vector3.up);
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
            // Boca da caverna virada para o Sul (-Z), encaixada na face Sul do morro rochoso (sem placas verdes e sem excesso de azul).
            InstanciarPrefab(pai, "EntradaCaverna", "EntradaCaverna",
                new Vector3(0f, AlturaPisoSalao - 0.08f, -1.0f), new Vector3(0f, 180f, 0f), 1.0f);

            // Morro rochoso esculpido suavizado (10–14 m) + casca interna estanque, com seu próprio MeshCollider.
            InstanciarPrefab(pai, "AbobadaCaverna", "AbobadaCaverna", Vector3.zero, Vector3.zero, 1.0f);

            // Pórtico de vigas de mina (KayKit Dungeon com paleta original preservada) emoldurando o vão livre.
            InstanciarPrefabEscala(pai, "PorticoMina_KayKit", "PorticoMina_Interno",
                new Vector3(0f, AlturaPisoSalao - 0.06f, -2.10f), Vector3.zero,
                new Vector3(1.32f, 1.26f, 1.05f));
            InstanciarPrefabEscala(pai, "PorticoMina_KayKit", "PorticoMina_Frontal",
                new Vector3(0f, AlturaPisoSalao - 0.08f, -2.95f), new Vector3(0f, 180f, 0f),
                new Vector3(1.36f, 1.20f, 0.85f));
            InstanciarPrefabEscala(pai, "CoberturaMina_KayKit", "CoberturaMina_Topo",
                new Vector3(0f, AlturaPisoSalao + 3.62f, -2.55f), new Vector3(5f, 0f, 0f),
                new Vector3(2.25f, 1.60f, 0.72f));

            // A7: entrada de mina auxiliar (MedievalHexagon building_mine) encostada na encosta direita da boca
            // (dá referência de escala humana do mar e compõe o pátio sem bloquear a passagem principal).
            InstanciarPrefab(pai, "EntradaMina_Hex", "EntradaMina_AuxiliarSul",
                PosBaseMorro(6.15f, -2.15f, 0.24f), new Vector3(0f, 198f, 0f), 0.96f);
            InstanciarPrefab(pai, "EntradaMina_Hex", "EntradaMina_EncostaLeste",
                PosBaseMorro(13.6f, 4.4f, 0.42f), new Vector3(0f, 92f, 0f), 0.82f);

            // A1: fecha 100% a fresta superior esquerda do arco da entrada (vista 20) com rochedos ForestNature
            // em Rocha_Caverna.mat, com bases enterradas 38–42% no terreno.
            InstanciarRochaEnterrada(pai, "RochedoCaverna_5", "RochedoEntrada_Fresta_1",
                -5.35f, -1.55f, new Vector3(4f, 26f, -6f), new Vector3(1.24f, 1.48f, 1.22f), 0.36f);
            InstanciarRochaEnterrada(pai, "RochedoCaverna_1", "RochedoEntrada_Fresta_2",
                -7.75f, -0.45f, new Vector3(-3f, 78f, 4f), new Vector3(1.34f, 1.54f, 1.28f), 0.38f);
            InstanciarRochaEnterrada(pai, "RochedoCaverna_2", "RochedoEntrada_Fresta_3",
                -10.10f, -2.15f, new Vector3(3f, 126f, -4f), new Vector3(1.26f, 1.32f, 1.18f), 0.40f);
            InstanciarRochaEnterrada(pai, "RochedoCaverna_4", "RochedoEntrada_BaseEsq",
                -6.15f, -4.15f, new Vector3(0f, 152f, 0f), new Vector3(0.95f, 0.88f, 0.95f), 0.42f);
            InstanciarPrefab(pai, "EntulhoGrande_KayKit", "EntulhoEntrada_Esq",
                PosBaseMorro(-6.85f, -5.05f, 0.22f), new Vector3(0f, 34f, 0f), 0.62f);

            // Ombro direito ancorando a EntradaMina_AuxiliarSul sem bloquear a vista de dentro.
            InstanciarRochaEnterrada(pai, "RochedoCaverna_3", "RochedoEntrada_OmbroDir",
                9.35f, -1.15f, new Vector3(-3f, -42f, 5f), new Vector3(1.14f, 1.22f, 1.08f), 0.40f);
            InstanciarPrefab(pai, "EntulhoMedio_KayKit", "EntulhoEntrada_Dir",
                PosBaseMorro(4.85f, -3.55f, 0.16f), new Vector3(0f, -142f, 0f), 0.56f);

            // A7: carrinho de mão, caixotes, barris, lenha e sacos no pátio da mina (madeira quente quebrando o cinza).
            InstanciarPrefab(pai, "CarrinhoMao_Hex", "CarrinhoMao_Entrada",
                PosBaseMorro(-3.35f, -4.85f, 0.03f), new Vector3(0f, 38f, 0f), 1.00f);
            InstanciarPrefab(pai, "MadeiraMina_Hex", "MadeiraMina_EntradaDir",
                PosBaseMorro(4.30f, -4.25f, 0.03f), new Vector3(0f, -26f, 0f), 0.92f);
            InstanciarPrefab(pai, "CaixotesEmpilhados_KayKit", "CaixotesEntrada_Esq",
                PosBaseMorro(-4.65f, -3.45f, 0.04f), new Vector3(0f, -16f, 0f), 0.78f);
            InstanciarPrefab(pai, "BarrilHex_KayKit", "BarrilEntrada_Esq_1",
                PosBaseMorro(-4.15f, -4.45f, 0.03f), new Vector3(0f, 24f, 0f), 0.92f);
            InstanciarPrefab(pai, "CaixoteMina_KayKit", "CaixoteEntrada_Dir_1",
                PosBaseMorro(3.65f, -2.85f, 0.03f), new Vector3(0f, 14f, 0f), 0.84f);
            InstanciarPrefab(pai, "BarrilMina_KayKit", "BarrilEntrada_Dir_1",
                PosBaseMorro(4.25f, -3.45f, 0.03f), new Vector3(0f, -32f, 0f), 0.80f);
            InstanciarDetalhe(pai, "PaleteMina_Hex", "PaleteEntrada_Esq",
                PosBaseMorro(-2.90f, -3.70f, 0.02f), new Vector3(0f, 12f, 0f), 0.85f);
            InstanciarDetalhe(pai, "SacoMina_Hex", "SacoEntrada_1",
                PosBaseMorro(-3.95f, -5.25f, 0.02f), new Vector3(0f, 48f, 0f), 0.95f);
            InstanciarDetalhe(pai, "SacoMina_Hex", "SacoEntrada_2",
                PosBaseMorro(3.55f, -3.75f, 0.02f), new Vector3(0f, -40f, 0f), 0.90f);

            // A7: lanternas (penduradas e de chão, sem Point Light) e velas na entrada (camada 8).
            InstanciarDetalhe(pai, "Lanterna_Pendurada", "LanternaEntrada_Pend_Esq",
                new Vector3(-1.58f, AlturaPisoSalao + 2.86f, -2.95f), new Vector3(0f, 15f, 0f), 0.92f);
            InstanciarDetalhe(pai, "Lanterna_Pendurada", "LanternaEntrada_Pend_Dir",
                new Vector3(1.58f, AlturaPisoSalao + 2.86f, -2.95f), new Vector3(0f, -18f, 0f), 0.92f);
            InstanciarDetalhe(pai, "Lanterna_Chao", "LanternaEntrada_Chao_Esq",
                PosBaseMorro(-3.55f, -3.20f, 0.01f), new Vector3(0f, 22f, 0f), 1.00f);
            InstanciarDetalhe(pai, "Lanterna_Chao", "LanternaEntrada_Chao_Dir",
                PosBaseMorro(4.80f, -2.65f, 0.01f), new Vector3(0f, -35f, 0f), 1.00f);
            InstanciarDetalhe(pai, "Vela_Tripla", "VelaEntrada_Esq",
                new Vector3(-2.35f, AlturaPisoSalao - 0.02f, -3.10f), new Vector3(0f, 25f, 0f), 1.05f);
            InstanciarDetalhe(pai, "Vela_Derretida", "VelaEntrada_Dir",
                new Vector3(2.38f, AlturaPisoSalao - 0.02f, -3.05f), new Vector3(0f, -45f, 0f), 1.05f);
            float topoCaixoteDir = LimitesLocais(CarregarPrefabCaverna("CaixoteMina_KayKit")).size.y * 0.84f - 0.04f;
            InstanciarDetalhe(pai, "Vela_Simples", "VelaEntrada_Caixote",
                PosBaseMorro(3.65f, -2.85f, -topoCaixoteDir), new Vector3(0f, 10f, 0f), 1.00f);

            // A7: ossos e caveira perto dos barris ("alguém passou antes", camada 8).
            InstanciarDetalhe(pai, "Caveira_Caverna", "Caveira_Entrada",
                PosBaseMorro(-4.95f, -4.95f, 0.01f), new Vector3(0f, 128f, 0f), 1.00f);
            InstanciarDetalhe(pai, "Osso_A", "Osso_Entrada_1",
                PosBaseMorro(-4.60f, -5.35f, 0.01f), new Vector3(0f, 42f, 0f), 1.00f);
            InstanciarDetalhe(pai, "Osso_B", "Osso_Entrada_2",
                PosBaseMorro(-5.25f, -5.20f, 0.01f), new Vector3(0f, -64f, 0f), 1.00f);

            // Guarda-corpos laterais da fenda da ponte (impede o jogador de cair de lado na fenda).
            var limites = new GameObject("Limites_Caverna");
            limites.transform.SetParent(pai, false);
            AdicionarLimite(limites.transform, "Borda_Fenda_Oeste", new Vector3(-4.2f, 2.8f, 17.1f), new Vector3(5.6f, 4.0f, 4.2f));
            AdicionarLimite(limites.transform, "Borda_Fenda_Leste", new Vector3(4.2f, 2.8f, 17.1f), new Vector3(5.6f, 4.0f, 4.2f));

            // Bloco A (contrato seção 2): Tochas de parede via MontarTochas (acesas + apagadas acendíveis com a tocha da mão).
            (string nome, Vector3 pos, float giroY, bool acesa)[] tochasParede =
            {
                ("TochaParede_Entrada_Esq", new Vector3(-2.02f, AlturaPisoSalao + 2.02f, -3.35f), 188f, true),
                ("TochaParede_Entrada_Dir", new Vector3(2.02f,  AlturaPisoSalao + 2.02f, -3.35f), 172f, true),
                ("TochaParede_Portao_Esq",  new Vector3(-1.85f, AlturaPisoSalao + 2.15f, 10.15f), 180f, true),
                ("TochaParede_Portao_Dir",  new Vector3(1.85f,  AlturaPisoSalao + 2.15f, 10.15f), 180f, false),
                ("TochaParede_Salao_Oeste", new Vector3(-10.45f, AlturaPisoSalao + 2.05f, 5.20f), 92f,  false),
                ("TochaParede_Salao_Leste", new Vector3(10.45f,  AlturaPisoSalao + 2.05f, 5.40f), -92f, false),
                ("TochaParede_Mecanismo",   new Vector3(-5.80f, AlturaPisoSalao + 2.05f, 13.80f), 90f,  true),
                ("TochaParede_Galeria_Dir", new Vector3(5.65f,  AlturaPisoSalao + 2.05f, 13.60f), -90f, false),
                ("TochaParede_Tesouro",     new Vector3(0.00f,  AlturaPisoSalao + 2.20f, 22.85f), 180f, true),
            };
            for (int i = 0; i < tochasParede.Length; i++)
            {
                var t = tochasParede[i];
                MontarTochas.InstanciarTochaParede(pai, t.pos, Quaternion.Euler(0f, t.giroY, 0f), t.acesa, t.nome);
            }

            // Bloco A: tochas queimadas (torch_burnt) largadas no chão ("alguém passou antes"), na camada 8 sem sombra.
            (string nome, float x, float z, float giroY)[] tochasChao =
            {
                ("TochaApagadaChao_Entrada",  -2.25f, -4.60f,  34f),
                ("TochaApagadaChao_Boca",      1.85f,  0.95f, 148f),
                ("TochaApagadaChao_Poca",     -2.85f,  3.85f, -52f),
                ("TochaApagadaChao_Oeste",    -8.80f,  6.20f,  76f),
                ("TochaApagadaChao_Leste",     8.55f,  5.40f, 212f),
                ("TochaApagadaChao_Galeria",   2.65f, 12.60f, -18f),
                ("TochaApagadaChao_Tesouro",  -2.10f, 20.80f, 115f),
            };
            for (int i = 0; i < tochasChao.Length; i++)
            {
                var tc = tochasChao[i];
                Vector3 posChao = PosBaseMorro(tc.x, tc.z, 0.00f);
                GameObject objChao = MontarTochas.InstanciarTochaApagadaChao(
                    pai, posChao, Quaternion.Euler(0f, tc.giroY, 0f), tc.nome);
                if (objChao != null) ConfigurarObjetoComoDetalhe(objChao);
            }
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
            // Rochas ForestNature (Rocha_Caverna.mat) revestindo o interior do Salão Principal e Alcovas, com bases enterradas.
            (string modelo, Vector3 pos, float giro, float escala)[] rochas =
            {
                // Parede sul interna (flanqueando a entrada por dentro)
                ("RochaCaverna_A", new Vector3(-5.2f, 1.15f, 0.2f), 15f, 1.18f),
                ("RochaCaverna_B", new Vector3(-9.6f, 1.10f, 1.4f), 52f, 1.15f),
                ("RochaCaverna_A", new Vector3(5.2f, 1.15f, 0.2f), -18f, 1.18f),
                ("RochaCaverna_B", new Vector3(9.6f, 1.10f, 1.4f), -50f, 1.15f),

                // Alcova Oeste (parede externa da alcova dos cristais lilás)
                ("RochaCaverna_B", new Vector3(-12.6f, 1.10f, 4.6f), 85f, 1.20f),
                ("RochaCaverna_A", new Vector3(-12.8f, 1.10f, 8.2f), 102f, 1.20f),
                ("RochaCaverna_C", new Vector3(-9.6f, 1.15f, 10.4f), 155f, 1.15f),

                // Alcova Leste (parede da alcova dos cogumelos e cobre)
                ("RochaCaverna_B", new Vector3(12.6f, 1.10f, 4.6f), -82f, 1.20f),
                ("RochaCaverna_A", new Vector3(12.8f, 1.10f, 8.2f), -98f, 1.20f),
                ("RochaCaverna_C", new Vector3(9.6f, 1.15f, 10.4f), -155f, 1.15f),

                // Paredes divisórias encostadas na moldura do Portão
                ("RochaCaverna_B", new Vector3(-4.6f, 1.15f, 10.5f), 174f, 1.22f),
                ("RochaCaverna_B", new Vector3(4.6f, 1.15f, 10.5f), 186f, 1.22f),
            };

            for (int i = 0; i < rochas.Length; i++)
            {
                var r = rochas[i];
                InstanciarPrefab(pai, r.modelo, $"ParedeSalao_{i + 1}", r.pos, new Vector3(0f, r.giro, 0f), r.escala);
            }

            // A1 + A7: madeira da mina (escoras, tábuas no chão, carrinho de mão, caixotes e barris) quebrando o azul por dentro.
            InstanciarPrefabEscala(pai, "VigaMina_KayKit", "VigaMina_Salao_Oeste",
                new Vector3(-7.4f, AlturaPisoSalao - 0.04f, 2.4f), new Vector3(0f, 75f, 0f), new Vector3(1.10f, 1.18f, 1.00f));
            InstanciarPrefabEscala(pai, "VigaMina_KayKit", "VigaMina_Salao_Leste",
                new Vector3(7.4f, AlturaPisoSalao - 0.04f, 2.4f), new Vector3(0f, -75f, 0f), new Vector3(1.10f, 1.18f, 1.00f));
            InstanciarPrefabEscala(pai, "PassarelaMina_KayKit", "TabuasPiso_Entrada",
                new Vector3(0.0f, AlturaPisoSalao - 0.05f, 0.95f), new Vector3(0f, 3f, 0f), new Vector3(0.88f, 0.35f, 0.72f));
            InstanciarPrefabEscala(pai, "PassarelaMina_KayKit", "TabuasPiso_Portao",
                new Vector3(0.0f, AlturaPisoSalao - 0.05f, 8.20f), new Vector3(0f, -4f, 0f), new Vector3(0.86f, 0.35f, 0.72f));

            InstanciarPrefab(pai, "CarrinhoMao_Hex", "CarrinhoMao_Salao",
                new Vector3(-5.95f, AlturaPisoSalao - 0.02f, 2.75f), new Vector3(0f, 118f, 0f), 0.95f);
            InstanciarPrefab(pai, "MadeiraMina_Hex", "MadeiraMina_SalaoLeste",
                new Vector3(6.45f, AlturaPisoSalao - 0.02f, 2.85f), new Vector3(0f, -44f, 0f), 0.92f);
            InstanciarPrefab(pai, "BarrilHex_KayKit", "BarrilInterno_Salao1",
                new Vector3(-6.2f, AlturaPisoSalao - 0.02f, 1.8f), new Vector3(0f, 32f, 0f), 0.88f);
            InstanciarPrefab(pai, "CaixotesEmpilhados_KayKit", "CaixoteInterno_Salao1",
                new Vector3(6.1f, AlturaPisoSalao - 0.02f, 1.8f), new Vector3(0f, -24f, 0f), 0.78f);
            InstanciarDetalhe(pai, "PaleteMina_Hex", "PaleteInterno_Salao",
                new Vector3(4.8f, AlturaPisoSalao - 0.01f, 6.2f), new Vector3(0f, 18f, 0f), 0.88f);
            InstanciarDetalhe(pai, "SacoMina_Hex", "SacoInterno_Salao1",
                new Vector3(-5.3f, AlturaPisoSalao - 0.01f, 2.0f), new Vector3(0f, 52f, 0f), 0.92f);
            InstanciarPrefab(pai, "EntulhoMedio_KayKit", "EntulhoInterno_Salao1",
                new Vector3(-3.8f, AlturaPisoSalao - 0.10f, 9.2f), new Vector3(0f, 40f, 0f), 0.62f);
            InstanciarPrefab(pai, "EntulhoMedio_KayKit", "EntulhoInterno_Salao2",
                new Vector3(3.8f, AlturaPisoSalao - 0.10f, 9.2f), new Vector3(0f, -120f, 0f), 0.62f);

            // A7: velas, lanternas (sem luz real) e ossos/caveira dentro do Salão e Alcovas (camada 8).
            InstanciarDetalhe(pai, "Lanterna_Pendurada", "LanternaSalao_Oeste",
                new Vector3(-7.05f, AlturaPisoSalao + 2.55f, 2.45f), new Vector3(0f, 75f, 0f), 0.90f);
            InstanciarDetalhe(pai, "Lanterna_Pendurada", "LanternaSalao_Leste",
                new Vector3(7.05f, AlturaPisoSalao + 2.55f, 2.45f), new Vector3(0f, -75f, 0f), 0.90f);
            InstanciarDetalhe(pai, "Lanterna_Chao", "LanternaAlcova_Oeste",
                new Vector3(-9.4f, AlturaPisoSalao - 0.01f, 5.2f), new Vector3(0f, 40f, 0f), 0.95f);
            InstanciarDetalhe(pai, "Lanterna_Chao", "LanternaAlcova_Leste",
                new Vector3(9.1f, AlturaPisoSalao - 0.01f, 5.0f), new Vector3(0f, -30f, 0f), 0.95f);

            InstanciarDetalhe(pai, "Vela_Tripla", "VelaSalao_PocaEsq",
                new Vector3(-2.15f, AlturaPisoSalao - 0.01f, 2.85f), new Vector3(0f, 18f, 0f), 1.00f);
            InstanciarDetalhe(pai, "Vela_Derretida", "VelaSalao_PocaDir",
                new Vector3(2.15f, AlturaPisoSalao - 0.01f, 2.90f), new Vector3(0f, -42f, 0f), 1.00f);
            InstanciarDetalhe(pai, "Vela_Simples", "VelaSalao_Braseiro1",
                new Vector3(-4.55f, AlturaPisoSalao - 0.01f, 3.85f), new Vector3(0f, 65f, 0f), 1.00f);
            InstanciarDetalhe(pai, "Vela_Derretida", "VelaSalao_Braseiro2",
                new Vector3(4.55f, AlturaPisoSalao - 0.01f, 7.95f), new Vector3(0f, -15f, 0f), 1.00f);
            InstanciarDetalhe(pai, "Vela_Tripla", "VelaSalao_PortaoEsq",
                new Vector3(-2.40f, AlturaPisoSalao - 0.01f, 9.85f), new Vector3(0f, 32f, 0f), 1.00f);
            InstanciarDetalhe(pai, "Vela_Simples", "VelaSalao_PortaoDir",
                new Vector3(2.40f, AlturaPisoSalao - 0.01f, 9.85f), new Vector3(0f, -22f, 0f), 1.00f);

            InstanciarDetalhe(pai, "Caveira_Caverna", "Caveira_AlcovaOeste",
                new Vector3(-9.6f, AlturaPisoSalao - 0.01f, 6.4f), new Vector3(0f, 82f, 0f), 1.00f);
            InstanciarDetalhe(pai, "Osso_A", "Osso_AlcovaOeste_1",
                new Vector3(-9.2f, AlturaPisoSalao - 0.01f, 6.8f), new Vector3(0f, 24f, 0f), 1.00f);
            InstanciarDetalhe(pai, "Osso_C", "Osso_AlcovaOeste_2",
                new Vector3(-9.9f, AlturaPisoSalao - 0.01f, 6.0f), new Vector3(0f, -58f, 0f), 1.00f);
        }

        private static void MontarParedesGaleriaEPenhascos(Transform pai)
        {
            // 1. Rochas internas da Galeria Norte, margens da fenda e fundo da Câmara do Tesouro (Rocha_Caverna.mat).
            (string modelo, Vector3 pos, Vector3 rot, float escala)[] rochasInternas =
            {
                ("RochaCaverna_A", new Vector3(-6.4f, 1.10f, 13.4f), new Vector3(0f, 86f, 0f), 1.15f),
                ("RochaCaverna_A", new Vector3(6.4f, 1.10f, 13.4f), new Vector3(0f, -86f, 0f), 1.15f),
                ("RochaCaverna_B", new Vector3(-3.8f, -0.10f, 17.1f), new Vector3(0f, 92f, 0f), 1.25f),
                ("RochaCaverna_B", new Vector3(3.8f, -0.10f, 17.1f), new Vector3(0f, -92f, 0f), 1.25f),
                ("RochaCaverna_A", new Vector3(-5.8f, 1.10f, 21.2f), new Vector3(0f, 115f, 0f), 1.15f),
                ("RochaCaverna_A", new Vector3(5.8f, 1.10f, 21.2f), new Vector3(0f, -115f, 0f), 1.15f),
                ("RochaCaverna_B", new Vector3(0.0f, 1.05f, 23.4f), new Vector3(0f, 180f, 0f), 1.32f),
            };
            for (int i = 0; i < rochasInternas.Length; i++)
            {
                var r = rochasInternas[i];
                InstanciarPrefab(pai, r.modelo, $"RochaInterna_{i + 1}", r.pos, r.rot, r.escala);
            }

            // 2. A1: QUEBRA DO ANEL SIMÉTRICO — paredões atrás (Norte) e nos lados (assimétricos),
            //    frente Sul 100% aberta em enseada e algumas pedras para dentro da ilha, todas com Rocha_Caverna.mat
            //    e bases enterradas 38–44% no terreno (nada equilibrado na ponta sobre a areia!).
            (string modelo, float x, float z, Vector3 rot, Vector3 escala, float afundarFrac)[] paredoesExternos =
            {
                // Paredão Norte-Oeste (maciço alto e dramático atrás do morro)
                ("RochedoCaverna_5", -11.2f, 19.6f, new Vector3(3f, 148f, -4f), new Vector3(1.55f, 1.62f, 1.40f), 0.40f),
                ("RochedoCaverna_1", -6.4f,  23.6f, new Vector3(-3f, 174f, 4f), new Vector3(1.42f, 1.48f, 1.32f), 0.40f),
                ("RochedoCaverna_2", -14.8f, 14.8f, new Vector3(4f, 124f, -3f), new Vector3(1.38f, 1.42f, 1.28f), 0.42f),
                ("RochedoCaverna_3", -1.4f,  25.2f, new Vector3(2f, 190f, 3f),  new Vector3(1.32f, 1.26f, 1.24f), 0.42f),

                // Paredão Norte-Leste (mais baixo e escalonado, quebrando simetria)
                ("RochedoCaverna_2", 6.2f,  23.2f, new Vector3(-3f, -162f, 3f), new Vector3(1.34f, 1.30f, 1.25f), 0.42f),
                ("RochedoCaverna_4", 11.4f, 19.4f, new Vector3(3f, -138f, -4f), new Vector3(1.24f, 1.18f, 1.18f), 0.42f),
                ("RochedoCaverna_3", 14.4f, 14.2f, new Vector3(-2f, -118f, 4f), new Vector3(1.28f, 1.22f, 1.20f), 0.42f),

                // Paredão Flanco Oeste (mais forte, descendo para os contrafortes do morro)
                ("RochedoCaverna_5", -17.4f, 7.6f,  new Vector3(4f, 96f, -4f),  new Vector3(1.48f, 1.54f, 1.36f), 0.40f),
                ("RochedoCaverna_1", -16.8f, 2.2f,  new Vector3(-3f, 76f, 4f),  new Vector3(1.36f, 1.32f, 1.26f), 0.42f),
                ("RochedoCaverna_4", -14.2f, -3.4f, new Vector3(2f, 52f, -3f),  new Vector3(1.16f, 1.05f, 1.12f), 0.44f),

                // Flanco Leste (aberto no sul para o platô verde; maciço concentrado no centro-leste)
                ("RochedoCaverna_1", 16.8f, 8.8f,  new Vector3(-4f, -96f, 4f), new Vector3(1.44f, 1.46f, 1.34f), 0.40f),
                ("RochedoCaverna_3", 15.8f, 3.6f,  new Vector3(3f, -72f, -3f), new Vector3(1.18f, 1.08f, 1.14f), 0.44f),

                // Pedras para dentro da ilha (ancoradas nos contrafortes do morro, não em anel na praia)
                ("RochaCaverna_C",   -11.8f, -6.2f, new Vector3(0f, 36f, 0f),  new Vector3(1.02f, 0.92f, 1.02f), 0.42f),
                ("RochaCaverna_B",   -13.2f, 4.4f,  new Vector3(2f, 88f, -2f), new Vector3(1.12f, 1.08f, 1.08f), 0.42f),
                ("RochaCaverna_C",    11.6f, 1.2f,  new Vector3(0f, -58f, 0f), new Vector3(1.06f, 0.96f, 1.04f), 0.42f),
                ("RochaCaverna_A",    10.4f, -5.0f, new Vector3(0f, -34f, 0f), new Vector3(0.94f, 0.86f, 0.94f), 0.44f),
            };
            for (int i = 0; i < paredoesExternos.Length; i++)
            {
                var p = paredoesExternos[i];
                InstanciarRochaEnterrada(pai, p.modelo, $"RochaCaverna_{i + 1}", p.x, p.z, p.rot, p.escala, p.afundarFrac);
            }

            // 3. A1: Pedrinhas pequenas de detalhe (ForestNature Rock_* em Rocha_Caverna.mat, camada 8, enterradas 42%)
            (string modelo, float x, float z, float giro, float escala)[] pedrinhas =
            {
                ("PedrinhaCaverna_1", -7.8f,  -8.4f,  25f, 1.05f),
                ("PedrinhaCaverna_2", -10.4f, -9.2f, 118f, 1.15f),
                ("PedrinhaCaverna_1",  8.6f,  -7.8f, -40f, 0.98f),
                ("PedrinhaCaverna_2",  12.2f, -6.8f,  72f, 1.12f),
                ("PedrinhaCaverna_1", -15.4f, -6.4f, 165f, 1.20f),
                ("PedrinhaCaverna_2",  14.8f, -1.6f, -88f, 1.10f),
                ("PedrinhaCaverna_1",  17.4f,  6.2f,  44f, 1.25f),
                ("PedrinhaCaverna_2", -18.2f, 11.2f, 210f, 1.20f),
                ("PedrinhaCaverna_1", -9.2f,  22.6f, 140f, 1.18f),
                ("PedrinhaCaverna_2",  3.4f,  25.4f, -25f, 1.15f),
                ("PedrinhaCaverna_1",  12.8f, 17.6f,  95f, 1.12f),
                ("PedrinhaCaverna_2", -5.2f,  -7.6f,  15f, 0.85f),
                ("PedrinhaCaverna_2",  6.8f,  -6.8f, -55f, 0.85f),
                ("PedrinhaCaverna_1", -13.6f, 17.8f, 185f, 1.15f),
            };
            for (int i = 0; i < pedrinhas.Length; i++)
            {
                var pd = pedrinhas[i];
                GameObject obj = InstanciarRochaEnterrada(pai, pd.modelo, $"PedrinhaDetalhe_{i + 1:00}",
                    pd.x, pd.z, new Vector3(0f, pd.giro, 0f), Vector3.one * pd.escala, 0.42f);
                ConfigurarObjetoComoDetalhe(obj);
            }

            // 4. A1: Vegetação externa dando escala humana à ilha (árvores visíveis do mar + arbustos/grama na camada 8 com LOD).
            MontarVegetacaoExterna(pai);

            // 5. A7: Composição interna na Galeria do Mecanismo e Câmara do Tesouro (vigas, caixotes, barris, velas, lanternas, ossos).
            InstanciarPrefabEscala(pai, "VigaMina_KayKit", "VigaMina_Galeria_Oeste",
                new Vector3(-5.45f, AlturaPisoSalao - 0.04f, 12.6f), new Vector3(0f, 88f, 0f), new Vector3(1.02f, 1.12f, 0.95f));
            InstanciarPrefabEscala(pai, "VigaMina_KayKit", "VigaMina_Galeria_Leste",
                new Vector3(5.45f, AlturaPisoSalao - 0.04f, 12.6f), new Vector3(0f, -88f, 0f), new Vector3(1.02f, 1.12f, 0.95f));
            InstanciarPrefab(pai, "CaixotesEmpilhados_KayKit", "CaixoteGaleria_1",
                new Vector3(-4.6f, AlturaPisoSalao - 0.02f, 13.8f), new Vector3(0f, 18f, 0f), 0.82f);
            InstanciarPrefab(pai, "BarrilHex_KayKit", "BarrilGaleria_1",
                new Vector3(4.2f, AlturaPisoSalao - 0.02f, 14.0f), new Vector3(0f, -40f, 0f), 0.88f);
            InstanciarDetalhe(pai, "SacoMina_Hex", "SacoGaleria_1",
                new Vector3(-3.8f, AlturaPisoSalao - 0.01f, 14.3f), new Vector3(0f, 64f, 0f), 0.90f);
            InstanciarDetalhe(pai, "Lanterna_Chao", "LanternaGaleria_Mecanismo",
                new Vector3(-1.35f, AlturaPisoSalao - 0.01f, 13.55f), new Vector3(0f, 22f, 0f), 0.95f);
            InstanciarDetalhe(pai, "Vela_Tripla", "VelaGaleria_1",
                new Vector3(3.45f, AlturaPisoSalao - 0.01f, 14.55f), new Vector3(0f, -20f, 0f), 1.00f);
            InstanciarDetalhe(pai, "Vela_Derretida", "VelaGaleria_2",
                new Vector3(-3.20f, AlturaPisoSalao - 0.01f, 14.70f), new Vector3(0f, 50f, 0f), 1.00f);

            // Câmara do Tesouro (além da ponte levadiça)
            InstanciarPrefab(pai, "BauOuro_KayKit", "BauTesouro_Decor",
                new Vector3(0.0f, AlturaPisoSalao - 0.02f, 22.35f), new Vector3(0f, 180f, 0f), 0.92f);
            InstanciarPrefab(pai, "BarrilMina_KayKit", "BarrilTesouro_1",
                new Vector3(-2.6f, AlturaPisoSalao - 0.02f, 21.8f), new Vector3(0f, 35f, 0f), 0.82f);
            InstanciarPrefab(pai, "CaixoteMina_KayKit", "CaixoteTesouro_1",
                new Vector3(2.6f, AlturaPisoSalao - 0.02f, 21.8f), new Vector3(0f, -25f, 0f), 0.82f);
            InstanciarDetalhe(pai, "Lanterna_Chao", "LanternaTesouro_1",
                new Vector3(1.45f, AlturaPisoSalao - 0.01f, 22.10f), new Vector3(0f, -15f, 0f), 0.98f);
            InstanciarDetalhe(pai, "Vela_Tripla", "VelaTesouro_1",
                new Vector3(-1.45f, AlturaPisoSalao - 0.01f, 22.15f), new Vector3(0f, 28f, 0f), 1.05f);
            InstanciarDetalhe(pai, "Vela_Simples", "VelaTesouro_2",
                new Vector3(2.20f, AlturaPisoSalao - 0.01f, 20.60f), new Vector3(0f, -45f, 0f), 1.00f);
            InstanciarDetalhe(pai, "Caveira_Caverna", "Caveira_Tesouro",
                new Vector3(-3.45f, AlturaPisoSalao - 0.01f, 20.75f), new Vector3(0f, 140f, 0f), 1.00f);
            InstanciarDetalhe(pai, "Osso_A", "Osso_Tesouro_1",
                new Vector3(-3.10f, AlturaPisoSalao - 0.01f, 20.35f), new Vector3(0f, 18f, 0f), 1.00f);
            InstanciarDetalhe(pai, "Osso_B", "Osso_Tesouro_2",
                new Vector3(-3.75f, AlturaPisoSalao - 0.01f, 21.10f), new Vector3(0f, -72f, 0f), 1.00f);
        }

        private static void MontarVegetacaoExterna(Transform pai)
        {
            // A8-04: 6 árvores nos platôs externos (camada 0 para escala humana vista do mar),
            // tingidas pelo TingidorBioma (Bioma.Caverna), base enterrada 20–24%, escala variada 0,78–1,22,
            // todas bem longe dos 4 m na frente do PontoFotoDentro (2.4, -8.4).
            (string prefab, float x, float z, float giro, float escala, float afundarFrac)[] arvores =
            {
                ("ArvoreCaverna_1",       11.8f, -8.6f,   24f, 1.20f, 0.21f),
                ("ArvoreCaverna_2",      -12.8f, -5.8f,  132f, 0.86f, 0.22f),
                ("ArvoreCaverna_2",       16.4f,  0.8f,  -48f, 1.06f, 0.22f),
                ("ArvoreSecaCaverna_1",  -16.2f, -2.8f,   86f, 1.14f, 0.21f),
                ("ArvoreSecaQuaternius",  14.8f, -5.2f,  210f, 0.80f, 0.23f),
                ("ArvoreSecaCaverna_2",   13.2f, 17.8f, -125f, 0.96f, 0.22f),
            };
            for (int i = 0; i < arvores.Length; i++)
            {
                var a = arvores[i];
                InstanciarVegetacaoEnterrada(pai, a.prefab, $"ArvoreExterna_{i + 1:00}",
                    a.x, a.z, a.giro, a.escala, a.afundarFrac, ehDetalhe: false);
            }

            // A8-04: 18 arbustos (Quaternius + ForestNature, verde-musgo escuro via TingidorBioma) em grupos espaçados
            // na camada 8 com LOD 60 m (zero sombra), base enterrada 23–29%, escala variada 0,75–1,25,
            // sem amontoar e todos a >= 5,5 m do PontoFotoDentro (entrada da mina 100% livre).
            (string prefab, float x, float z, float giro, float escala, float afundarFrac)[] arbustos =
            {
                ("ArbustoForest_1",     -7.4f,  -6.8f,   15f, 1.16f, 0.25f),
                ("ArbustoQuaternius",   -9.4f,  -8.2f,   95f, 0.82f, 0.26f),
                ("ArbustoForest_3",    -12.0f,  -8.8f,  175f, 1.22f, 0.24f),
                ("ArbustoForest_2",      8.0f,  -6.6f,  -35f, 0.92f, 0.26f),
                ("ArbustoQuaternius_2", 10.2f,  -8.2f,   60f, 1.12f, 0.25f),
                ("ArbustoForest_3",     13.2f,  -9.6f,  210f, 0.78f, 0.28f),
                ("ArbustoForest_1",     14.2f,  -3.6f,  -80f, 1.24f, 0.24f),
                ("ArbustoQuaternius",   16.2f,  -1.0f,   42f, 0.86f, 0.27f),
                ("ArbustoForest_2",     17.2f,   3.4f,  148f, 1.04f, 0.25f),
                ("ArbustoForest_1",    -14.6f,  -5.4f,  118f, 1.18f, 0.24f),
                ("ArbustoQuaternius_2",-16.8f,  -0.6f,  -22f, 0.76f, 0.29f),
                ("ArbustoForest_3",    -18.0f,   5.2f,   74f, 1.08f, 0.25f),
                ("ArbustoForest_2",    -16.4f,  12.6f,  192f, 0.94f, 0.26f),
                ("ArbustoQuaternius",   -9.8f,  21.4f,  -64f, 1.20f, 0.24f),
                ("ArbustoForest_1",      4.8f,  24.2f,   28f, 0.84f, 0.27f),
                ("ArbustoForest_3",     12.6f,  16.4f,  134f, 1.14f, 0.25f),
                ("ArbustoQuaternius_2", 15.6f,  11.6f, -110f, 0.90f, 0.27f),
                ("ArbustoForest_2",    -13.6f, -10.4f,   52f, 0.78f, 0.28f),
            };
            for (int i = 0; i < arbustos.Length; i++)
            {
                var ab = arbustos[i];
                InstanciarVegetacaoEnterrada(pai, ab.prefab, $"ArbustoExterno_{i + 1:00}",
                    ab.x, ab.z, ab.giro, ab.escala, ab.afundarFrac, ehDetalhe: true);
            }

            // A8-04: 26 tufos de grama (ForestNature Grass_*, verde-musgo escuro via TingidorBioma) nos trechos verdes
            // (camada 8 com LOD 60 m), base enterrada 22–28%, escala variada 0,75–1,25, fora da zona imediata da câmera.
            (string prefab, float x, float z, float giro, float escala, float afundarFrac)[] gramas =
            {
                ("GramaForest_1",  -5.8f,  -8.2f,   12f, 0.92f, 0.24f),
                ("GramaForest_2",  -7.2f,  -9.8f,   84f, 1.18f, 0.25f),
                ("GramaForest_3",  -9.6f, -11.0f,  156f, 0.82f, 0.26f),
                ("GramaForest_2", -12.0f,  -7.4f,  224f, 1.24f, 0.23f),
                ("GramaForest_1", -14.4f,  -7.8f,   42f, 0.78f, 0.27f),
                ("GramaForest_3",   7.2f,  -8.2f,  -28f, 0.96f, 0.25f),
                ("GramaForest_1",   8.4f,  -9.8f,   68f, 1.14f, 0.24f),
                ("GramaForest_2",  10.4f, -10.8f,  138f, 0.84f, 0.26f),
                ("GramaForest_3",  11.6f,  -6.8f,  -72f, 1.08f, 0.24f),
                ("GramaForest_2",  13.4f,  -7.4f,   18f, 1.22f, 0.23f),
                ("GramaForest_1",  15.4f,  -6.8f,  192f, 0.80f, 0.27f),
                ("GramaForest_3",  16.8f,  -2.8f,   54f, 1.12f, 0.24f),
                ("GramaForest_1",  17.4f,   1.8f,  -45f, 0.90f, 0.25f),
                ("GramaForest_2",  18.0f,   6.4f,  112f, 1.04f, 0.25f),
                ("GramaForest_3",  16.2f,  12.4f,  240f, 1.16f, 0.24f),
                ("GramaForest_2",  13.8f,  16.8f,   32f, 0.76f, 0.28f),
                ("GramaForest_1",   8.6f,  21.4f,  -88f, 1.20f, 0.23f),
                ("GramaForest_3",   1.8f,  25.8f,   76f, 0.88f, 0.26f),
                ("GramaForest_1",  -4.8f,  24.6f,  162f, 1.10f, 0.24f),
                ("GramaForest_2", -12.6f,  18.2f,  -34f, 1.24f, 0.23f),
                ("GramaForest_3", -16.8f,  10.2f,   94f, 0.94f, 0.25f),
                ("GramaForest_2", -17.6f,   3.8f,  206f, 0.82f, 0.27f),
                ("GramaForest_1", -15.8f,  -1.4f,  -18f, 1.15f, 0.24f),
                ("GramaForest_2",  -4.8f,  -6.4f,   62f, 0.78f, 0.26f),
                ("GramaForest_3",   6.6f,  -5.4f,  -52f, 0.86f, 0.26f),
                ("GramaForest_1",   9.0f,  -4.2f,  128f, 1.06f, 0.25f),
            };
            for (int i = 0; i < gramas.Length; i++)
            {
                var g = gramas[i];
                InstanciarVegetacaoEnterrada(pai, g.prefab, $"GramaExterna_{i + 1:00}",
                    g.x, g.z, g.giro, g.escala, g.afundarFrac, ehDetalhe: true);
            }
        }

        private static GameObject InstanciarVegetacaoEnterrada(Transform pai, string nomePrefab, string nomeObjeto,
            float x, float z, float giroY, float escala, float fracaoEnterrada, bool ehDetalhe)
        {
            GameObject prefab = CarregarPrefabCaverna(nomePrefab);
            float alturaBase = Mathf.Max(0.35f, LimitesLocais(prefab).size.y);
            float afundar = alturaBase * escala * Mathf.Clamp(fracaoEnterrada, 0.20f, 0.30f);
            Vector3 pos = new Vector3(x, GerarTerrenoCaverna.Altura(x, z) - afundar, z);
            GameObject obj = InstanciarPrefab(pai, nomePrefab, nomeObjeto, pos, new Vector3(0f, giroY, 0f), escala);
            if (ehDetalhe) ConfigurarObjetoComoDetalhe(obj);
            return obj;
        }

        private static GameObject InstanciarRochaEnterrada(Transform pai, string nomePrefab, string nomeObjeto,
            float x, float z, Vector3 rotEuler, Vector3 escala, float fracaoEnterrada)
        {
            GameObject prefab = CarregarPrefabCaverna(nomePrefab);
            float alturaBase = Mathf.Max(0.8f, LimitesLocais(prefab).size.y);
            float afundar = alturaBase * escala.y * Mathf.Clamp(fracaoEnterrada, 0.35f, 0.45f);
            Vector3 pos = new Vector3(x, GerarTerrenoCaverna.Altura(x, z) - afundar, z);
            return InstanciarPrefabEscala(pai, nomePrefab, nomeObjeto, pos, rotEuler, escala);
        }

        private static GameObject InstanciarDetalhe(Transform pai, string nomePrefab, string nomeObjeto,
            Vector3 posLocal, Vector3 rotEuler, float escala)
        {
            GameObject obj = InstanciarPrefab(pai, nomePrefab, nomeObjeto, posLocal, rotEuler, escala);
            ConfigurarObjetoComoDetalhe(obj);
            return obj;
        }

        private static void ConfigurarObjetoComoDetalhe(GameObject raiz)
        {
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = RaizIlha.CamadaDetalhe;
            foreach (MeshRenderer mr in raiz.GetComponentsInChildren<MeshRenderer>(true))
                mr.shadowCastingMode = ShadowCastingMode.Off;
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

            // 10 Estalagmites no chão interno da caverna (M1-07: removidos os 2 cones escuros da frente da entrada).
            (Vector2 pos, float giro, float escala)[] estalagmites =
            {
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
                // Boca da caverna (4) — visíveis já do lado de fora e na vista 20_ilha_de_dentro.png (livres do pórtico de mina)
                ("Cristal_A", new Vector3(-3.05f, AlturaPisoSalao - 0.06f, -3.55f), new Vector3(0f, 25f, 0f), 1.15f),
                ("Cristal_B", new Vector3(3.05f,  AlturaPisoSalao - 0.06f, -3.45f), new Vector3(0f, -30f, 0f), 1.05f),
                ("Cristal_A", new Vector3(-2.3f,  AlturaPisoSalao - 0.04f, 0.6f),   new Vector3(0f, 65f, 0f), 0.95f),
                ("Cristal_A", new Vector3(2.4f,   AlturaPisoSalao - 0.04f, 0.8f),   new Vector3(0f, 140f, 0f), 0.95f),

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

            // 2. Os 4 Braseiros nos cantos do Salão Principal (visual KayKit, mantendo GatilhoBraseiro 100% funcional).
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

                // Encaixe exato na taça do Braseiro KayKit (pedestal column + taça torch): y = 1.14 m.
                // A chama de partículas (+ halo) é filha de Chama para acender/apagar junto com o GatilhoBraseiro.
                GameObject chama = (GameObject)PrefabUtility.InstantiatePrefab(prefabChama, obj.transform);
                chama.name = "Chama";
                chama.transform.localPosition = new Vector3(0f, 1.14f, 0f);
                chama.transform.localRotation = Quaternion.identity;
                chama.transform.localScale = Vector3.one;
                chama.SetActive(false);

                // Pedra-cor emissiva no pedestal do braseiro identificando qual cor ele representa (mesmo no escuro!).
                InstanciarPrefab(obj.transform, b.prefabCor, "MarcaCor",
                    new Vector3(0f, 0.34f, 0.38f), new Vector3(68f, 0f, 0f), 0.72f);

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
                new Vector2(4.6f,  -5.6f),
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
            return InstanciarPrefabEscala(pai, nomePrefab, nomeObjeto, posLocal, rotEuler, Vector3.one * escala);
        }

        private static GameObject InstanciarPrefabEscala(Transform pai, string nomePrefab, string nomeObjeto,
            Vector3 posLocal, Vector3 rotEuler, Vector3 escala)
        {
            GameObject prefab = CarregarPrefabCaverna(nomePrefab);
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pai);
            obj.name = nomeObjeto;
            obj.transform.localPosition = posLocal;
            obj.transform.localRotation = Quaternion.Euler(rotEuler);
            obj.transform.localScale = escala;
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

        private static void ValidarELimparCena(GameObject raiz, out int triangulos, out int meshCollidersTerreno,
            out int meshCollidersMorro, out int materiaisToon, out int materiaisTotais)
        {
            triangulos = 0;
            meshCollidersTerreno = 0;
            meshCollidersMorro = 0;
            var materiaisUnicos = new HashSet<Material>();
            var materiaisToonSet = new HashSet<Material>();
            int luzesRemovidas = 0;

            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = t.gameObject;
                go.isStatic = false;
                GameObjectUtility.SetStaticEditorFlags(go, 0);

                // Garante 0 Point Light / Light na cena aditiva (M1-07).
                var luz = go.GetComponent<Light>();
                if (luz != null)
                {
                    Object.DestroyImmediate(luz);
                    luzesRemovidas++;
                }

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

                    Material[] mats = renderer.sharedMaterials;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        Material mat = mats[m];
                        if (mat == null) continue;
                        materiaisUnicos.Add(mat);
                        if (mat.shader != null && mat.shader.name == "Jogo/Toon")
                            materiaisToonSet.Add(mat);
                    }
                }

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

            materiaisToon = materiaisToonSet.Count;
            materiaisTotais = materiaisUnicos.Count;

            if (luzesRemovidas > 0)
                Debug.LogWarning($"{Marca} Atenção: removidas {luzesRemovidas} luzes indevidas na cena aditiva.");
            if (materiaisToon > 4)
                Debug.LogWarning($"{Marca} Atenção: cena usa {materiaisToon} materiais Jogo/Toon (meta <= 4).");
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
            // A8-05: mesma rampa de sombra/borda de Rocha_Caverna e KayKit_Caverna (elimina sombra azul-roxa no morro).
            mat.SetColor("_CorSombra", new Color(0.66f, 0.65f, 0.63f, 1f));
            mat.SetColor("_BordaCor", new Color(0.83f, 0.81f, 0.76f, 1f));
            mat.SetFloat("_Suavidade", 0.08f);
            mat.SetFloat("_BordaForca", 0.10f);
            mat.SetFloat("_RimForca", 0.22f);
            mat.SetFloat("_RimPotencia", 3.2f);
            mat.enableInstancing = true;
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

        /// <summary>
        /// Fallback leve de partícula aditiva suave para ChamaBraseiro caso TochaParede não exponha ParticleSystem.
        /// </summary>
        private static Material ObterMaterialParticulaBraseiro()
        {
            Texture2D tex = GerarTexturaParticulaBraseiro();
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
                throw new InvalidOperationException($"{Marca} Shader 'Universal Render Pipeline/Particles/Unlit' não encontrado.");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMatParticulaBraseiro);
            if (mat == null)
            {
                mat = new Material(shader) { name = "ParticulaChamaBraseiro" };
                AssetDatabase.CreateAsset(mat, CaminhoMatParticulaBraseiro);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetFloat("_ColorMode", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D GerarTexturaParticulaBraseiro()
        {
            const int tam = 64;
            var pixels = new Color32[tam * tam];
            float invMeia = 2f / tam;

            for (int y = 0; y < tam; y++)
            {
                float ny = (y + 0.5f) * invMeia - 1f;
                int linha = y * tam;
                for (int x = 0; x < tam; x++)
                {
                    float nx = (x + 0.5f) * invMeia - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float borda = Mathf.Clamp01(1f - r);
                    float alfa = Mathf.Pow(borda, 1.85f);
                    pixels[linha + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alfa * 255f));
                }
            }

            string rel = CaminhoTexParticulaBraseiro.Substring("Assets/".Length);
            string disco = Path.Combine(Application.dataPath, rel);
            string dir = Path.GetDirectoryName(disco);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var tex = new Texture2D(tam, tam, TextureFormat.RGBA32, mipChain: false, linear: false);
            try
            {
                tex.SetPixels32(pixels);
                tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                File.WriteAllBytes(disco, tex.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }

            AssetDatabase.ImportAsset(CaminhoTexParticulaBraseiro,
                ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);

            var imp = AssetImporter.GetAtPath(CaminhoTexParticulaBraseiro) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = true;
                imp.filterMode = FilterMode.Bilinear;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.maxTextureSize = tam;
                imp.textureCompression = TextureImporterCompression.Compressed;

                TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
                android.overridden = true;
                android.maxTextureSize = tam;
                android.format = TextureImporterFormat.ASTC_6x6;
                imp.SetPlatformTextureSettings(android);
                imp.SaveAndReimport();
            }

            Texture2D carregada = AssetDatabase.LoadAssetAtPath<Texture2D>(CaminhoTexParticulaBraseiro);
            if (carregada == null)
                throw new InvalidOperationException($"{Marca} Falha ao carregar {CaminhoTexParticulaBraseiro}");
            return carregada;
        }

        // ==================== A8-05 / A8-04: Assadores, Atlas e Provas Numéricas ====================

        private static bool uvRefAtlasCalculado;
        private static Vector2 uvRefFolhaAtlas;
        private static Vector2 uvRefMadeiraAtlas;

        /// <summary>
        /// A8-05: assa variação leve de cinza-ardósia e musgo opcional no topo (normal para cima) por cor de vértice
        /// em uma rocha texturizada do KayKit, mantendo os UVs originais e garantindo escurecimento <= 12% (< 15%).
        /// </summary>
        private static Mesh AssarRochaComMusgoTopo(Mesh original, string caminhoAsset, int semente, float forcaMusgo)
        {
            var vertices = new List<Vector3>();
            var normais = new List<Vector3>();
            var uvs = new List<Vector2>();
            var indices = new List<int>();
            LerMalhaSomenteLeitura(original, vertices, normais, uvs, null, indices);

            float minY = float.MaxValue;
            float maxY = float.MinValue;
            for (int i = 0; i < vertices.Count; i++)
            {
                if (vertices[i].y < minY) minY = vertices[i].y;
                if (vertices[i].y > maxY) maxY = vertices[i].y;
            }
            float altura = Mathf.Max(0.25f, maxY - minY);

            // Variação suave por pedra em sRGB (0,95..1,00), com matiz mínimo (+/- 0,02) para nunca escurecer > 12%.
            float hashPedra = (Mathf.Abs((semente * 73856093) % 1000) / 1000f);
            float varPedra = Mathf.Lerp(0.95f, 1.00f, hashPedra);
            float dR = (hashPedra - 0.5f) * 0.03f;
            float dG = (0.5f - hashPedra) * 0.02f;
            float dB = (0.5f - hashPedra) * 0.03f;

            // Cor multiplicativa de musgo no topo em sRGB (luminância sRGB = 0,924 -> escurece só ~7,6%).
            Color corMusgoMultSrgb = new Color(0.76f, 1.00f, 0.66f, 1f);
            bool linear = PlayerSettings.colorSpace == ColorSpace.Linear;
            var cores = new Color[vertices.Count];
            bool temNormais = normais.Count == vertices.Count;

            for (int i = 0; i < vertices.Count; i++)
            {
                Vector3 v = vertices[i];
                Vector3 n = temNormais ? normais[i] : Vector3.up;
                float hNorm = Mathf.Clamp01((v.y - minY) / altura);

                float baseSrgb = Mathf.Lerp(0.92f, 1.00f, hNorm) * varPedra;
                Color corSrgb = new Color(
                    Mathf.Clamp(baseSrgb + dR, 0.88f, 1.00f),
                    Mathf.Clamp(baseSrgb + dG, 0.88f, 1.00f),
                    Mathf.Clamp(baseSrgb + dB, 0.88f, 1.00f),
                    1f);

                if (forcaMusgo > 0f && n.y > 0.62f && hNorm > 0.42f)
                {
                    float pesoTopo = SuavizarFaixa(0.62f, 0.86f, n.y) * SuavizarFaixa(0.42f, 0.72f, hNorm);
                    float mancha = Mathf.Sin(v.x * 3.7f + v.z * 4.3f + v.y * 2.1f + semente * 0.37f) * 0.5f + 0.5f;
                    float pesoMusgo = pesoTopo * SuavizarFaixa(0.25f, 0.75f, mancha) * forcaMusgo;
                    corSrgb = Color.Lerp(corSrgb, corMusgoMultSrgb, pesoMusgo);
                }

                cores[i] = linear ? corSrgb.linear : corSrgb;
                cores[i].a = 1f;
            }

            var copia = new Mesh
            {
                name = Path.GetFileNameWithoutExtension(caminhoAsset),
                indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
            };
            copia.SetVertices(vertices);
            if (temNormais) copia.SetNormals(normais);
            if (uvs.Count == vertices.Count) copia.SetUVs(0, uvs);
            copia.SetColors(cores);
            copia.SetTriangles(indices, 0);
            if (!temNormais) copia.RecalculateNormals();
            copia.RecalculateBounds();
            return SalvarMalhaAsset(caminhoAsset, copia);
        }

        private static Mesh CriarMalhaTemporariaComUvFixo(Mesh original, Vector2 uvFixo)
        {
            var vertices = new List<Vector3>();
            var normais = new List<Vector3>();
            var indices = new List<int>();
            LerMalhaSomenteLeitura(original, vertices, normais, null, null, indices);

            var uvs = new Vector2[vertices.Count];
            for (int i = 0; i < uvs.Length; i++) uvs[i] = uvFixo;

            var malha = new Mesh
            {
                name = original.name + "_PrepUV",
                indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
            };
            malha.SetVertices(vertices);
            if (normais.Count == vertices.Count) malha.SetNormals(normais);
            malha.uv = uvs;
            malha.SetTriangles(indices, 0);
            if (normais.Count != vertices.Count) malha.RecalculateNormals();
            malha.RecalculateBounds();
            return malha;
        }

        private static Vector2 ObterUvReferenciaAtlas(bool ehMadeiraSeca)
        {
            if (uvRefAtlasCalculado)
                return ehMadeiraSeca ? uvRefMadeiraAtlas : uvRefFolhaAtlas;

            // Procura na célula 2 (ForestNature) do atlas KayKit um pixel verde com luminância linear próxima de 0,235
            // (folha padrão do TingidorBioma) e um pixel com luminância linear próxima de 0,14 (madeira seca padrão).
            Rect celulaForest = ImportarPacotesKayKit.RetanguloCelula(2);
            uvRefFolhaAtlas = celulaForest.center;
            uvRefMadeiraAtlas = celulaForest.center;

            Texture2D tex = CarregarTexturaPorCaminhoAsset(ImportarPacotesKayKit.CaminhoAtlas);
            if (tex != null)
            {
                try
                {
                    float melhorErroFolha = float.MaxValue;
                    float melhorErroMadeira = float.MaxValue;
                    const int passos = 64;
                    for (int iy = 0; iy < passos; iy++)
                    {
                        float v = Mathf.Lerp(celulaForest.yMin, celulaForest.yMax, (iy + 0.5f) / passos);
                        for (int ix = 0; ix < passos; ix++)
                        {
                            float u = Mathf.Lerp(celulaForest.xMin, celulaForest.xMax, (ix + 0.5f) / passos);
                            Color srgb = tex.GetPixelBilinear(u, v);
                            Color lin = srgb.linear;
                            float lum = 0.2126f * lin.r + 0.7152f * lin.g + 0.0722f * lin.b;

                            if (TingidorBioma.EhFolha(srgb))
                            {
                                float erroF = Mathf.Abs(lum - 0.235f);
                                if (erroF < melhorErroFolha)
                                {
                                    melhorErroFolha = erroF;
                                    uvRefFolhaAtlas = new Vector2(u, v);
                                }
                            }

                            float erroM = Mathf.Abs(lum - 0.14f);
                            if (erroM < melhorErroMadeira)
                            {
                                melhorErroMadeira = erroM;
                                uvRefMadeiraAtlas = new Vector2(u, v);
                            }
                        }
                    }
                }
                finally
                {
                    Object.DestroyImmediate(tex);
                }
            }

            uvRefAtlasCalculado = true;
            return ehMadeiraSeca ? uvRefMadeiraAtlas : uvRefFolhaAtlas;
        }

        private static void LerMalhaSomenteLeitura(Mesh malha, List<Vector3> vertices, List<Vector3> normais,
            List<Vector2> uvs, List<Color> cores, List<int> indices)
        {
            using (Mesh.MeshDataArray dados = MeshUtility.AcquireReadOnlyMeshData(malha))
            {
                Mesh.MeshData d = dados[0];
                using (var v = new NativeArray<Vector3>(d.vertexCount, Allocator.Temp))
                {
                    d.GetVertices(v);
                    for (int i = 0; i < v.Length; i++) vertices.Add(v[i]);
                }
                if (normais != null && d.HasVertexAttribute(VertexAttribute.Normal))
                {
                    using (var n = new NativeArray<Vector3>(d.vertexCount, Allocator.Temp))
                    {
                        d.GetNormals(n);
                        for (int i = 0; i < n.Length; i++) normais.Add(n[i]);
                    }
                }
                if (uvs != null && d.HasVertexAttribute(VertexAttribute.TexCoord0))
                {
                    using (var u = new NativeArray<Vector2>(d.vertexCount, Allocator.Temp))
                    {
                        d.GetUVs(0, u);
                        for (int i = 0; i < u.Length; i++) uvs.Add(u[i]);
                    }
                }
                if (cores != null && d.HasVertexAttribute(VertexAttribute.Color))
                {
                    using (var c = new NativeArray<Color>(d.vertexCount, Allocator.Temp))
                    {
                        d.GetColors(c);
                        for (int i = 0; i < c.Length; i++) cores.Add(c[i]);
                    }
                }
                if (indices != null)
                {
                    for (int sub = 0; sub < d.subMeshCount; sub++)
                    {
                        SubMeshDescriptor desc = d.GetSubMesh(sub);
                        if (desc.topology != MeshTopology.Triangles) continue;
                        using (var t = new NativeArray<int>(desc.indexCount, Allocator.Temp))
                        {
                            d.GetIndices(t, sub);
                            for (int i = 0; i < t.Length; i++) indices.Add(t[i]);
                        }
                    }
                }
            }
        }

        private static Texture2D CarregarTexturaPorCaminhoAsset(string caminhoAsset)
        {
            if (string.IsNullOrEmpty(caminhoAsset)) return null;
            string absoluto = Path.GetFullPath(Path.Combine(Application.dataPath, "..", caminhoAsset));
            if (!File.Exists(absoluto)) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            if (!tex.LoadImage(File.ReadAllBytes(absoluto)))
            {
                Object.DestroyImmediate(tex);
                return null;
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        /// <summary>
        /// A8-05: mede o albedo final (cor de vértice × material × textura amostrada) em sRGB (luminância)
        /// de TODAS as pedras que usam Rocha_Caverna.mat e lança exceção se a média sair de 0,42–0,60.
        /// Também valida que pedras texturizadas não escurecem mais de 15% via cor de vértice e loga o morro/entrada.
        /// </summary>
        private static void ConferirAlbedoPedras(Transform raiz, Material matRocha)
        {
            if (matRocha == null)
                throw new InvalidOperationException($"{Marca} Material Rocha_Caverna ausente na conferência de albedo.");

            bool linear = PlayerSettings.colorSpace == ColorSpace.Linear;
            Color corMat = matRocha.HasProperty("_BaseColor") ? matRocha.GetColor("_BaseColor") : Color.white;
            Color corMatLin = linear ? corMat.linear : corMat;

            Texture texBase = matRocha.HasProperty("_BaseMap") ? matRocha.GetTexture("_BaseMap") : null;
            string caminhoTex = texBase != null ? AssetDatabase.GetAssetPath(texBase) : null;
            Texture2D texAmostra = CarregarTexturaPorCaminhoAsset(caminhoTex);

            try
            {
                float minPedra = float.MaxValue;
                float maxPedra = float.MinValue;
                double somaLumGlobal = 0.0;
                long totalVertsGlobal = 0;
                int qtdPedras = 0;
                float minVcTexturizada = 1f;

                MeshRenderer[] renderers = raiz.GetComponentsInChildren<MeshRenderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    MeshRenderer mr = renderers[r];
                    if (mr == null || !mr.enabled) continue;
                    if (!mr.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null) continue;

                    Material[] mats = mr.sharedMaterials;
                    if (mats == null || mats.Length == 0) continue;

                    bool usaRocha = false;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] == matRocha) { usaRocha = true; break; }
                    }
                    if (!usaRocha) continue;

                    using (Mesh.MeshDataArray dados = MeshUtility.AcquireReadOnlyMeshData(mf.sharedMesh))
                    {
                        Mesh.MeshData d = dados[0];
                        int vCount = d.vertexCount;
                        if (vCount == 0) continue;

                        var usados = new bool[vCount];
                        bool algumUsado = false;
                        for (int sub = 0; sub < d.subMeshCount; sub++)
                        {
                            Material matSub = mats[Mathf.Min(sub, mats.Length - 1)];
                            if (matSub != matRocha) continue;
                            SubMeshDescriptor desc = d.GetSubMesh(sub);
                            if (desc.topology != MeshTopology.Triangles) continue;
                            using (var idx = new NativeArray<int>(desc.indexCount, Allocator.Temp))
                            {
                                d.GetIndices(idx, sub);
                                for (int k = 0; k < idx.Length; k++)
                                {
                                    int vi = idx[k];
                                    if (vi >= 0 && vi < vCount)
                                    {
                                        usados[vi] = true;
                                        algumUsado = true;
                                    }
                                }
                            }
                        }
                        if (!algumUsado) continue;

                        bool temUv = d.HasVertexAttribute(VertexAttribute.TexCoord0);
                        bool temCor = d.HasVertexAttribute(VertexAttribute.Color);

                        var uvs = temUv ? new NativeArray<Vector2>(vCount, Allocator.Temp) : default;
                        var cores = temCor ? new NativeArray<Color>(vCount, Allocator.Temp) : default;
                        try
                        {
                            if (temUv) d.GetUVs(0, uvs);
                            if (temCor) d.GetColors(cores);

                            double somaPedra = 0.0;
                            int vertsPedra = 0;
                            double somaVcTex = 0.0;
                            int vertsVcTex = 0;

                            for (int v = 0; v < vCount; v++)
                            {
                                if (!usados[v]) continue;

                                Color texSrgb = (texAmostra != null && temUv)
                                    ? texAmostra.GetPixelBilinear(uvs[v].x, uvs[v].y)
                                    : Color.white;
                                Color texLin = linear ? texSrgb.linear : texSrgb;
                                Color vcLin = temCor ? cores[v] : Color.white;

                                float fr = Mathf.Clamp01(texLin.r * corMatLin.r * vcLin.r);
                                float fg = Mathf.Clamp01(texLin.g * corMatLin.g * vcLin.g);
                                float fb = Mathf.Clamp01(texLin.b * corMatLin.b * vcLin.b);

                                float rs = linear ? Mathf.LinearToGammaSpace(fr) : fr;
                                float gs = linear ? Mathf.LinearToGammaSpace(fg) : fg;
                                float bs = linear ? Mathf.LinearToGammaSpace(fb) : fb;

                                float lum = 0.2126f * rs + 0.7152f * gs + 0.0722f * bs;
                                somaPedra += lum;
                                vertsPedra++;

                                bool ehPixelBranco = texSrgb.r > 0.99f && texSrgb.g > 0.99f && texSrgb.b > 0.99f;
                                if (!ehPixelBranco && temCor)
                                {
                                    float vrs = linear ? Mathf.LinearToGammaSpace(Mathf.Clamp01(vcLin.r)) : Mathf.Clamp01(vcLin.r);
                                    float vgs = linear ? Mathf.LinearToGammaSpace(Mathf.Clamp01(vcLin.g)) : Mathf.Clamp01(vcLin.g);
                                    float vbs = linear ? Mathf.LinearToGammaSpace(Mathf.Clamp01(vcLin.b)) : Mathf.Clamp01(vcLin.b);
                                    somaVcTex += 0.2126f * vrs + 0.7152f * vgs + 0.0722f * vbs;
                                    vertsVcTex++;
                                }
                            }

                            if (vertsPedra > 0)
                            {
                                float mediaPedra = (float)(somaPedra / vertsPedra);
                                if (mediaPedra < minPedra) minPedra = mediaPedra;
                                if (mediaPedra > maxPedra) maxPedra = mediaPedra;
                                somaLumGlobal += somaPedra;
                                totalVertsGlobal += vertsPedra;
                                qtdPedras++;
                            }

                            if (vertsVcTex > 0)
                            {
                                float mediaVc = (float)(somaVcTex / vertsVcTex);
                                if (mediaVc < minVcTexturizada) minVcTexturizada = mediaVc;
                            }
                        }
                        finally
                        {
                            if (temUv) uvs.Dispose();
                            if (temCor) cores.Dispose();
                        }
                    }
                }

                float mediaGlobal = totalVertsGlobal > 0 ? (float)(somaLumGlobal / totalVertsGlobal) : 0f;
                if (qtdPedras == 0) { minPedra = 0f; maxPedra = 0f; }

                Debug.Log($"{Marca} albedo final das pedras (sRGB, luminância): mín/média/máx = " +
                          $"{minPedra:0.000}/{mediaGlobal:0.000}/{maxPedra:0.000} " +
                          $"({qtdPedras} pedras, {totalVertsGlobal} vértices, menor corVértice texturizada={minVcTexturizada:0.000}).");

                if (qtdPedras == 0 || mediaGlobal < 0.42f || mediaGlobal > 0.60f)
                {
                    throw new InvalidOperationException(
                        $"{Marca} Albedo médio final das pedras fora de 0,42–0,60: {mediaGlobal:0.000} " +
                        $"(mín={minPedra:0.000}, máx={maxPedra:0.000}, pedras={qtdPedras}).");
                }

                if (minVcTexturizada < 0.85f)
                {
                    throw new InvalidOperationException(
                        $"{Marca} Cor de vértice em pedra texturizada escureceu mais de 15%: média={minVcTexturizada:0.000} (< 0,850).");
                }

                // Log informativo extra da entrada e da casca externa do morro para auditoria da mesma família de ardósia.
                LogarAlbedoMalhaCorVertice(raiz, "EntradaCaverna", linear);
                LogarAlbedoMalhaCorVertice(raiz, "AbobadaCaverna", linear);
            }
            finally
            {
                if (texAmostra != null) Object.DestroyImmediate(texAmostra);
            }
        }

        private static void LogarAlbedoMalhaCorVertice(Transform raiz, string nomeObjeto, bool linear)
        {
            MeshFilter[] filtros = raiz.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filtros.Length; i++)
            {
                Transform t = filtros[i].transform;
                bool bate = t.name == nomeObjeto || (t.parent != null && t.parent.name == nomeObjeto);
                if (!bate || filtros[i].sharedMesh == null) continue;

                var verts = new List<Vector3>();
                var cores = new List<Color>();
                LerMalhaSomenteLeitura(filtros[i].sharedMesh, verts, null, null, cores, null);
                if (cores.Count == 0) return;

                double soma = 0.0;
                int n = 0;
                for (int v = 0; v < cores.Count; v++)
                {
                    if (nomeObjeto == "AbobadaCaverna" && verts[v].y < 0.5f) continue;
                    Color c = cores[v];
                    float rs = linear ? Mathf.LinearToGammaSpace(Mathf.Clamp01(c.r)) : Mathf.Clamp01(c.r);
                    float gs = linear ? Mathf.LinearToGammaSpace(Mathf.Clamp01(c.g)) : Mathf.Clamp01(c.g);
                    float bs = linear ? Mathf.LinearToGammaSpace(Mathf.Clamp01(c.b)) : Mathf.Clamp01(c.b);
                    soma += 0.2126f * rs + 0.7152f * gs + 0.0722f * bs;
                    n++;
                }
                if (n > 0)
                    Debug.Log($"{Marca} albedo {nomeObjeto} (sRGB, luminância média): {(soma / n):0.000} ({n} vértices).");
                return;
            }
        }

        private static void ConferirFrentePontoFotoDentro(Transform raiz)
        {
            Transform ponto = raiz.Find("PontoFotoDentro");
            if (ponto == null) return;

            Vector3 posCam = ponto.localPosition;
            Vector3 frente = ponto.localRotation * Vector3.forward;
            frente.y = 0f;
            if (frente.sqrMagnitude < 1e-4f) return;
            frente.Normalize();

            Transform[] todos = raiz.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < todos.Length; i++)
            {
                Transform t = todos[i];
                string nome = t.name;
                bool ehVegetacaoOuRocha = nome.StartsWith("ArvoreExterna_", StringComparison.Ordinal)
                    || nome.StartsWith("ArbustoExterno_", StringComparison.Ordinal)
                    || nome.StartsWith("RochaCaverna_", StringComparison.Ordinal)
                    || nome.StartsWith("RochedoEntrada_", StringComparison.Ordinal);
                if (!ehVegetacaoOuRocha) continue;

                Bounds lim = LimitesLocais(t.gameObject);
                float altura = lim.size.y * Mathf.Abs(t.lossyScale.y);
                if (altura <= 0.90f) continue;

                Vector3 posLocal = raiz.InverseTransformPoint(t.position);
                Vector3 delta = posLocal - posCam;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist < 4.0f && Vector3.Dot(delta, frente) > 0f)
                {
                    throw new InvalidOperationException(
                        $"{Marca} Objeto grande '{nome}' (altura={altura:0.00} m) a {dist:0.00} m na frente do PontoFotoDentro (mínimo 4,0 m).");
                }
            }
        }

        // ==================== Limpeza de placas verdes e Malhas Assadas ====================

        /// <summary>
        /// Remove da malha do FBX as sub-peças de musgo verde quadrado (cor verde g > r*1.15 && g > b*1.15)
        /// e recolori a rocha da EntradaCaverna na família cinza-ardósia média (A8-05, sem preto/azul-roxo assado).
        /// Restaura isReadable = false no FBX ao terminar.
        /// </summary>
        private static Mesh ExtrairMalhaSemPlacasVerdes(string caminhoFbx, string nomeModelo)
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
                int[] tris = orig.triangles;

                if (cores == null || cores.Length != verts.Length)
                    return null;

                bool linear = PlayerSettings.colorSpace == ColorSpace.Linear;
                bool temNorms = norms != null && norms.Length == verts.Length;
                bool temUvs = uvs != null && uvs.Length == verts.Length;

                // Primeira passagem: identifica triângulos de rocha (descartando placas verdes) e mede bounds/luminância média.
                float minY = float.MaxValue;
                float maxY = float.MinValue;
                double somaLumSrgb = 0.0;
                int qtdLum = 0;
                var contado = new bool[verts.Length];

                for (int i = 0; i < tris.Length; i += 3)
                {
                    int i0 = tris[i];
                    int i1 = tris[i + 1];
                    int i2 = tris[i + 2];

                    Color media = (cores[i0] + cores[i1] + cores[i2]) * (1f / 3f);
                    if (media.g > media.r * 1.15f && media.g > media.b * 1.15f)
                        continue;

                    int[] triIdx = { i0, i1, i2 };
                    for (int k = 0; k < 3; k++)
                    {
                        int vi = triIdx[k];
                        if (contado[vi]) continue;
                        contado[vi] = true;
                        float y = verts[vi].y;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                        Color cs = linear ? cores[vi].gamma : cores[vi];
                        somaLumSrgb += 0.2126f * cs.r + 0.7152f * cs.g + 0.0722f * cs.b;
                        qtdLum++;
                    }
                }

                float altura = Mathf.Max(0.5f, maxY - minY);
                float mediaLumOrig = qtdLum > 0 ? Mathf.Max(0.05f, (float)(somaLumSrgb / qtdLum)) : 0.25f;

                var novosVerts = new List<Vector3>(verts.Length);
                var novosNorms = new List<Vector3>(verts.Length);
                var novosUvs = new List<Vector2>(verts.Length);
                var novasCores = new List<Color>(verts.Length);
                var novosTris = new List<int>(tris.Length);
                var mapa = new int[verts.Length];
                for (int i = 0; i < mapa.Length; i++) mapa[i] = -1;

                for (int i = 0; i < tris.Length; i += 3)
                {
                    int i0 = tris[i];
                    int i1 = tris[i + 1];
                    int i2 = tris[i + 2];

                    Color media = (cores[i0] + cores[i1] + cores[i2]) * (1f / 3f);
                    if (media.g > media.r * 1.15f && media.g > media.b * 1.15f)
                        continue;

                    novosTris.Add(ObterIndiceCompactado(i0, mapa, verts, norms, uvs, cores, temNorms, temUvs,
                        minY, altura, mediaLumOrig, linear, novosVerts, novosNorms, novosUvs, novasCores));
                    novosTris.Add(ObterIndiceCompactado(i1, mapa, verts, norms, uvs, cores, temNorms, temUvs,
                        minY, altura, mediaLumOrig, linear, novosVerts, novosNorms, novosUvs, novasCores));
                    novosTris.Add(ObterIndiceCompactado(i2, mapa, verts, norms, uvs, cores, temNorms, temUvs,
                        minY, altura, mediaLumOrig, linear, novosVerts, novosNorms, novosUvs, novasCores));
                }

                var limpa = new Mesh { name = nomeModelo + "_Limpa" };
                limpa.SetVertices(novosVerts);
                limpa.SetNormals(novosNorms);
                limpa.SetUVs(0, novosUvs);
                limpa.SetColors(novasCores);
                limpa.SetTriangles(novosTris, 0);
                limpa.RecalculateBounds();

                string caminhoDestino = PastaModelosAssados + "/" + nomeModelo + "_Limpa.asset";
                return SalvarMalhaAsset(caminhoDestino, limpa);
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

        private static int ObterIndiceCompactado(int idx, int[] mapa, Vector3[] verts, Vector3[] norms,
            Vector2[] uvs, Color[] cores, bool temNorms, bool temUvs,
            float minY, float altura, float mediaLumOrig, bool linear,
            List<Vector3> novosVerts, List<Vector3> novosNorms, List<Vector2> novosUvs, List<Color> novasCores)
        {
            if (mapa[idx] >= 0) return mapa[idx];
            int novo = novosVerts.Count;
            mapa[idx] = novo;
            Vector3 v = verts[idx];
            Vector3 n = temNorms ? norms[idx] : Vector3.up;
            novosVerts.Add(v);
            novosNorms.Add(n);
            novosUvs.Add(temUvs ? uvs[idx] : Vector2.zero);

            // A8-05: recolori a rocha da EntradaCaverna na família cinza-ardósia média (sem o preto/azul assado do Blender).
            Color cOrigSrgb = linear ? cores[idx].gamma : cores[idx];
            float lumOrig = 0.2126f * cOrigSrgb.r + 0.7152f * cOrigSrgb.g + 0.0722f * cOrigSrgb.b;
            float variacaoOrig = Mathf.Clamp(lumOrig / mediaLumOrig, 0.90f, 1.10f);

            float hNorm = Mathf.Clamp01((v.y - minY) / altura);
            float tAltura = Mathf.Clamp01(hNorm * 0.70f + Mathf.Clamp01(n.y) * 0.30f);

            Color ardosiaBase = new Color(0.42f, 0.48f, 0.49f, 1f);
            Color ardosiaMeio = new Color(0.47f, 0.53f, 0.54f, 1f);
            Color ardosiaTopo = new Color(0.55f, 0.61f, 0.62f, 1f);
            Color corSrgb = tAltura < 0.5f
                ? Color.Lerp(ardosiaBase, ardosiaMeio, tAltura * 2f)
                : Color.Lerp(ardosiaMeio, ardosiaTopo, (tAltura - 0.5f) * 2f);

            corSrgb = new Color(
                Mathf.Clamp01(corSrgb.r * variacaoOrig),
                Mathf.Clamp01(corSrgb.g * variacaoOrig),
                Mathf.Clamp01(corSrgb.b * variacaoOrig),
                1f);

            // Musgo discreto no topo horizontal da entrada integrando com o morro.
            if (n.y > 0.74f && hNorm > 0.68f)
            {
                float pesoMusgo = SuavizarFaixa(0.74f, 0.92f, n.y) * SuavizarFaixa(0.68f, 0.90f, hNorm) * 0.45f;
                corSrgb = Color.Lerp(corSrgb, new Color(0.26f, 0.36f, 0.23f, 1f), pesoMusgo);
            }

            Color corFinal = linear ? corSrgb.linear : corSrgb;
            corFinal.a = 1f;
            novasCores.Add(corFinal);
            return novo;
        }

        private static float SuavizarFaixa(float min, float max, float x)
        {
            float t = Mathf.Clamp01((x - min) / Mathf.Max(1e-5f, max - min));
            return t * t * (3f - 2f * t);
        }

        private static Mesh CriarMalhaAssadaNormalizada(string caminhoFbx, string nomeDestino, float tamanhoAlvo,
            Color corSombra, Color corBase, Color corLuz, int semente,
            bool inverterEmY, bool centralizarXYZ, bool alinharDiscoPlanoXY = false)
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
                var verts = new List<Vector3>(512);
                var norms = new List<Vector3>(512);
                var uvs = new List<Vector2>(512);
                var tris = new List<int>(1024);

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

                // Se for disco/engrenagem deitado no plano XZ (eixo mais fino é Y), gira +90° em X para o plano XY (eixo Z).
                if (alinharDiscoPlanoXY)
                {
                    Vector3 bMin = verts[0], bMax = verts[0];
                    for (int i = 1; i < verts.Count; i++) { bMin = Vector3.Min(bMin, verts[i]); bMax = Vector3.Max(bMax, verts[i]); }
                    Vector3 bDim = bMax - bMin;
                    if (bDim.y < bDim.z && bDim.y < bDim.x)
                    {
                        Quaternion q = Quaternion.Euler(90f, 0f, 0f);
                        for (int i = 0; i < verts.Count; i++)
                        {
                            verts[i] = q * verts[i];
                            norms[i] = (q * norms[i]).normalized;
                        }
                    }
                    else if (bDim.x < bDim.z && bDim.x < bDim.y)
                    {
                        Quaternion q = Quaternion.Euler(0f, 90f, 0f);
                        for (int i = 0; i < verts.Count; i++)
                        {
                            verts[i] = q * verts[i];
                            norms[i] = (q * norms[i]).normalized;
                        }
                    }
                }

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
                Vector3 piv = centralizarXYZ
                    ? (min + max) * 0.5f
                    : new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);
                float alturaFinal = Mathf.Max(0.25f, dim.y * escala);

                var cores = new Color[verts.Count];
                for (int i = 0; i < verts.Count; i++)
                {
                    Vector3 p = (verts[i] - piv) * escala;
                    float hNorm = centralizarXYZ
                        ? Mathf.Clamp01((p.y + alturaFinal * 0.5f) / alturaFinal)
                        : Mathf.Clamp01(p.y / alturaFinal);

                    if (inverterEmY)
                    {
                        p.y = -p.y;
                        norms[i] = new Vector3(norms[i].x, -norms[i].y, norms[i].z).normalized;
                    }
                    verts[i] = p;

                    float tAo = Mathf.Clamp01(1f - hNorm / 0.35f) * 0.25f;
                    float tLuz = Mathf.Clamp01(hNorm * 0.68f + Mathf.Max(0f, norms[i].y) * 0.32f) * 0.52f;

                    Color c = Color.Lerp(corBase, corLuz, tLuz);
                    c = Color.Lerp(c, corSombra, tAo);

                    float h = Mathf.Sin(p.x * 12.9898f + p.y * 78.233f + p.z * 37.719f + semente) * 43758.5453f;
                    float variacao = 0.94f + (h - Mathf.Floor(h)) * 0.12f;
                    cores[i] = new Color(Mathf.Clamp01(c.r * variacao), Mathf.Clamp01(c.g * variacao), Mathf.Clamp01(c.b * variacao), 1f);
                }

                if (inverterEmY)
                {
                    // Preserva a orientação correta das faces após espelhar Y.
                    for (int i = 0; i < tris.Count; i += 3)
                    {
                        int tmp = tris[i + 1];
                        tris[i + 1] = tris[i + 2];
                        tris[i + 2] = tmp;
                    }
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
