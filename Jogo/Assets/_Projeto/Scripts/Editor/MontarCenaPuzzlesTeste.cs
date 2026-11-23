using System;
using System.IO;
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
    /// Monta os placeholders de puzzles salvos como prefab (cinza com etiqueta "PH", GDD seção 24)
    /// e a cena aditiva "muda" <c>Assets/_Projeto/Cenas/PuzzlesTeste.unity</c> (GDD seção 0.2 e E3):
    ///   (a) Puzzle de placas na ordem certa (Sequência) -> abre porta + XP + áudio;
    ///   (b) Puzzle de 3 alavancas na combinação (Combinação) -> abre baú + itens + XP;
    ///   (c) Puzzle de área (Todas) com 2 colecionáveis por perto -> ativa marco + item + XP.
    ///
    /// Uso pelo terminal (batchmode):
    ///   ferramentas\rodar-no-unity.ps1 -Metodo Jogo.Ferramentas.MontarCenaPuzzlesTeste.Montar
    /// </summary>
    public static class MontarCenaPuzzlesTeste
    {
        private const string Marca = "[MontarCenaPuzzlesTeste]";
        private const string RaizProjeto = "Assets/_Projeto";

        public const string CaminhoCena = RaizProjeto + "/Cenas/PuzzlesTeste.unity";
        private const string PastaTexturas = RaizProjeto + "/Texturas";
        private const string PastaMateriais = RaizProjeto + "/Materiais/Puzzles";
        private const string PastaPrefabs = RaizProjeto + "/Prefabs/Puzzles";

        private const string CaminhoTexturaPH = PastaTexturas + "/Placeholder_PH.png";
        private const string CaminhoMatPH = PastaMateriais + "/PlaceholderPH.mat";
        private const string CaminhoMatPHDestaque = PastaMateriais + "/PlaceholderDestaquePH.mat";
        private const string CaminhoMatBrilho = PastaMateriais + "/BrilhoColecionavel.mat";
        private const string CaminhoMatAtivo = PastaMateriais + "/BrilhoAtivoPH.mat";

        private const string PrefabPlataforma = PastaPrefabs + "/PH_PlataformaTeste.prefab";
        private const string PrefabPlaca = PastaPrefabs + "/PH_PlacaPressao.prefab";
        private const string PrefabAlavanca = PastaPrefabs + "/PH_Alavanca.prefab";
        private const string PrefabArea = PastaPrefabs + "/PH_AreaGatilho.prefab";
        private const string PrefabPorta = PastaPrefabs + "/PH_Porta.prefab";
        private const string PrefabBau = PastaPrefabs + "/PH_Bau.prefab";
        private const string PrefabColecionavel = PastaPrefabs + "/PH_Colecionavel.prefab";
        private const string PrefabMarco = PastaPrefabs + "/PH_MarcoAtivavel.prefab";
        private const string PrefabSimbolo = PastaPrefabs + "/PH_Simbolo.prefab";
        private const string PrefabBraseiro = PastaPrefabs + "/PH_Braseiro.prefab";
        private const string PrefabFechadura = PastaPrefabs + "/PH_Fechadura.prefab";
        private const string PrefabEncaixe = PastaPrefabs + "/PH_Encaixe.prefab";

        [MenuItem("Jogo/Montar cena de teste de puzzles (E3)", priority = 49)]
        public static void MontarMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Montar();
        }

        /// <summary>Cria textura/materiais/prefabs placeholder e monta PuzzlesTeste.unity (compatível com batchmode).</summary>
        public static void Montar()
        {
            Shader shaderToon = Shader.Find("Jogo/Toon")
                ?? AssetDatabase.LoadAssetAtPath<Shader>(RaizProjeto + "/Shaders/Toon.shader");
            if (shaderToon == null)
                throw new InvalidOperationException($"{Marca} Shader 'Jogo/Toon' não encontrado.");

            Shader shaderEmissivo = Shader.Find("Jogo/Emissivo")
                ?? AssetDatabase.LoadAssetAtPath<Shader>(RaizProjeto + "/Shaders/Emissivo.shader");
            if (shaderEmissivo == null)
                throw new InvalidOperationException($"{Marca} Shader 'Jogo/Emissivo' não encontrado.");

            GarantirPasta(RaizProjeto + "/Cenas");
            GarantirPasta(PastaTexturas);
            GarantirPasta(PastaMateriais);
            GarantirPasta(PastaPrefabs);

            // 1. Textura determinística cinza com etiqueta "PH"
            GerarTexturaPH(CaminhoTexturaPH);
            AssetDatabase.ImportAsset(CaminhoTexturaPH, ImportAssetOptions.ForceSynchronousImport);
            ConfigurarTexturaPH(CaminhoTexturaPH);
            Texture2D texPH = AssetDatabase.LoadAssetAtPath<Texture2D>(CaminhoTexturaPH);

            // 2. Materiais compartilhados
            Material matPH = ObterMaterialToon(CaminhoMatPH, shaderToon, texPH, Color.white);
            Material matDestaque = ObterMaterialToon(CaminhoMatPHDestaque, shaderToon, texPH, new Color(0.76f, 0.79f, 0.84f, 1f));
            Material matBrilho = ObterMaterialEmissivo(
                CaminhoMatBrilho, shaderEmissivo,
                new Color(0.88f, 0.68f, 0.18f, 1f),
                new Color(1.00f, 0.95f, 0.64f, 1f),
                1.65f, 1.8f, 0.14f, 0.45f);
            Material matAtivo = ObterMaterialEmissivo(
                CaminhoMatAtivo, shaderEmissivo,
                new Color(0.14f, 0.72f, 0.88f, 1f),
                new Color(0.62f, 0.98f, 1.00f, 1f),
                1.75f, 1.5f, 0.12f, 0.38f);

            // 3. Prefabs placeholder salvos no disco (GDD seção 24: nada montado em tempo de execução)
            CriarPrefabPlataforma(matDestaque);
            CriarPrefabPlaca(matPH, matDestaque);
            CriarPrefabAlavanca(matPH, matDestaque);
            CriarPrefabArea(matDestaque);
            CriarPrefabPorta(matPH, matDestaque);
            CriarPrefabBau(matPH, matDestaque, matBrilho);
            CriarPrefabColecionavel(matPH, matBrilho);
            CriarPrefabMarco(matPH, matAtivo);
            CriarPrefabSimbolo(matPH, matDestaque);
            CriarPrefabBraseiro(matPH, matAtivo);
            CriarPrefabFechadura(matPH, matDestaque, matAtivo);
            CriarPrefabEncaixe(matPH, matDestaque);

            AssetDatabase.SaveAssets();

            // 4. Monta a cena aditiva "muda" (sem câmera, luz, Volume, EventSystem ou RenderSettings próprios)
            MontarCenaAditiva();

            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} Prefabs placeholder e cena aditiva salvos em {CaminhoCena}");
        }

        // ---------- Cena aditiva PuzzlesTeste.unity ----------

        private static void MontarCenaAditiva()
        {
            Scene cena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.fog = false;

            GameObject pPlataforma = CarregarPrefab(PrefabPlataforma);
            GameObject pPlaca = CarregarPrefab(PrefabPlaca);
            GameObject pAlavanca = CarregarPrefab(PrefabAlavanca);
            GameObject pArea = CarregarPrefab(PrefabArea);
            GameObject pPorta = CarregarPrefab(PrefabPorta);
            GameObject pBau = CarregarPrefab(PrefabBau);
            GameObject pColecionavel = CarregarPrefab(PrefabColecionavel);
            GameObject pMarco = CarregarPrefab(PrefabMarco);

            var raiz = new GameObject("Raiz PuzzlesTeste");
            raiz.AddComponent<RaizCenaAditivaPuzzle>();

            // Chão plano de testes (16 x 16 m, topo em y = 0)
            Instanciar(pPlataforma, raiz.transform, "PlataformaTeste", Vector3.zero);

            // (a) Puzzle 1 — Placas na ordem certa (Sequência)
            MontarSetorPlacas(raiz.transform, pPlaca, pPorta);

            // (b) Puzzle 2 — 3 alavancas na combinação (Combinação: 1, 0, 1)
            MontarSetorAlavancas(raiz.transform, pAlavanca, pBau);

            // (c) Puzzle 3 — Entrar numa área + 2 colecionáveis por perto (Todas)
            MontarSetorAreaEColecionaveis(raiz.transform, pArea, pMarco, pColecionavel);

            LimparFlagsEColisoresPesados(raiz);
            EditorSceneManager.SaveScene(cena, CaminhoCena);
        }

        private static void MontarSetorPlacas(Transform raiz, GameObject pPlaca, GameObject pPorta)
        {
            var setor = new GameObject("Puzzle_Placas_Sequencia");
            setor.transform.SetParent(raiz, false);
            setor.transform.localPosition = new Vector3(-5f, 0f, 0f);

            var placa1 = Instanciar(pPlaca, setor.transform, "Placa_1", new Vector3(0f, 0f, -2.5f)).GetComponent<GatilhoPlaca>();
            var placa2 = Instanciar(pPlaca, setor.transform, "Placa_2", new Vector3(0f, 0f, 0f)).GetComponent<GatilhoPlaca>();
            var placa3 = Instanciar(pPlaca, setor.transform, "Placa_3", new Vector3(0f, 0f, 2.5f)).GetComponent<GatilhoPlaca>();
            ConfigurarGatilho(placa1, "teste/placas/placa_1", 0);
            ConfigurarGatilho(placa2, "teste/placas/placa_2", 0);
            ConfigurarGatilho(placa3, "teste/placas/placa_3", 0);

            GameObject portaObj = Instanciar(pPorta, setor.transform, "Porta_Placas", new Vector3(0f, 0f, 5.2f));
            var recPorta = portaObj.GetComponent<RecompensaAbrirPorta>();
            var recXP = setor.AddComponent<RecompensaDarXP>();
            ConfigurarDarXP(recXP, 100, "puzzle");
            var recAudio = setor.AddComponent<RecompensaTocarAudio>();
            DefinirString(recAudio, "idEventoAudio", "puzzle_resolvido");

            var controlador = setor.AddComponent<ControladorPuzzle>();
            DefinirString(controlador, "eventoAudioResolvido", "");
            ConfigurarControlador(
                controlador,
                "teste/placas",
                "teste",
                TipoCondicaoPuzzle.Sequencia,
                new (Gatilho, int)[] { (placa1, 1), (placa2, 1), (placa3, 1) },
                new RecompensaPuzzle[] { recPorta, recXP, recAudio });
        }

        private static void MontarSetorAlavancas(Transform raiz, GameObject pAlavanca, GameObject pBau)
        {
            var setor = new GameObject("Puzzle_Alavancas_Combinacao");
            setor.transform.SetParent(raiz, false);
            setor.transform.localPosition = Vector3.zero;

            var alav1 = Instanciar(pAlavanca, setor.transform, "Alavanca_1", new Vector3(-1.6f, 0f, 0f)).GetComponent<GatilhoAlavanca>();
            var alav2 = Instanciar(pAlavanca, setor.transform, "Alavanca_2", new Vector3(0f, 0f, 0f)).GetComponent<GatilhoAlavanca>();
            var alav3 = Instanciar(pAlavanca, setor.transform, "Alavanca_3", new Vector3(1.6f, 0f, 0f)).GetComponent<GatilhoAlavanca>();
            ConfigurarGatilho(alav1, "teste/alavancas/alavanca_1", 0);
            ConfigurarGatilho(alav2, "teste/alavancas/alavanca_2", 0);
            ConfigurarGatilho(alav3, "teste/alavancas/alavanca_3", 0);

            GameObject bauObj = Instanciar(pBau, setor.transform, "Bau_Alavancas", new Vector3(0f, 0f, 4.5f));
            var recBau = bauObj.GetComponent<RecompensaAbrirBau>();
            ConfigurarItensBau(recBau, new (string, int)[] { ("tabua", 2), ("corda", 1) });

            var recXP = setor.AddComponent<RecompensaDarXP>();
            ConfigurarDarXP(recXP, 120, "puzzle");

            var controlador = setor.AddComponent<ControladorPuzzle>();
            ConfigurarControlador(
                controlador,
                "teste/alavancas",
                "teste",
                TipoCondicaoPuzzle.Combinacao,
                new (Gatilho, int)[] { (alav1, 1), (alav2, 0), (alav3, 1) },
                new RecompensaPuzzle[] { recBau, recXP });
        }

        private static void MontarSetorAreaEColecionaveis(Transform raiz, GameObject pArea, GameObject pMarco, GameObject pColecionavel)
        {
            var setor = new GameObject("Puzzle_Area_Todas");
            setor.transform.SetParent(raiz, false);
            setor.transform.localPosition = new Vector3(5f, 0f, 0f);

            var area = Instanciar(pArea, setor.transform, "Area_Entrada", new Vector3(0f, 0f, 0f)).GetComponent<GatilhoArea>();
            ConfigurarGatilho(area, "teste/area/entrada", 0);
            DefinirBool(area, "manterAtivoAposEntrar", true);

            GameObject marco = Instanciar(pMarco, setor.transform, "Marco_Recompensa", new Vector3(0f, 0f, 4.5f));
            marco.SetActive(false);

            var recAtivar = setor.AddComponent<RecompensaAtivarObjeto>();
            ConfigurarAtivarObjetos(recAtivar, new[] { marco }, true);

            var recItem = setor.AddComponent<RecompensaDarItem>();
            ConfigurarDarItens(recItem, new (string, int)[] { ("peca_motor", 1) });

            var recXP = setor.AddComponent<RecompensaDarXP>();
            ConfigurarDarXP(recXP, 75, "puzzle");

            var controlador = setor.AddComponent<ControladorPuzzle>();
            ConfigurarControlador(
                controlador,
                "teste/area",
                "teste",
                TipoCondicaoPuzzle.Todas,
                new (Gatilho, int)[] { (area, 1) },
                new RecompensaPuzzle[] { recAtivar, recItem, recXP });

            // 2 colecionáveis por perto da área (brilho sutil visível a até 6 m)
            GameObject col1Obj = Instanciar(pColecionavel, setor.transform, "Colecionavel_Pista_1", new Vector3(-1.8f, 0f, 2.4f));
            ConfigurarColecionavel(col1Obj.GetComponent<Colecionavel>(),
                "teste/colecionavel_pista_1", "teste", TipoColecionavel.Pista,
                "puzzle.colecionavel_pista_teste", "", 1, 30, 6f);

            GameObject col2Obj = Instanciar(pColecionavel, setor.transform, "Colecionavel_Artefato_1", new Vector3(1.8f, 0f, 2.4f));
            ConfigurarColecionavel(col2Obj.GetComponent<Colecionavel>(),
                "teste/colecionavel_artefato_1", "teste", TipoColecionavel.Artefato,
                "puzzle.colecionavel_artefato_teste", "", 1, 30, 6f);
        }

        // ---------- Criação dos prefabs placeholder (GDD seção 24) ----------

        private static void CriarPrefabPlataforma(Material mat)
        {
            var pai = new GameObject("PH_PlataformaTeste");
            var col = pai.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, -0.2f, 0f);
            col.size = new Vector3(16f, 0.4f, 16f);

            Transform visual = CriarFilhoVisual(pai.transform);
            CriarBlocoVisual(visual, "Piso", PrimitiveType.Cube, new Vector3(0f, -0.2f, 0f), new Vector3(16f, 0.4f, 16f), mat);
            SalvarPrefabLimpo(pai, PrefabPlataforma);
        }

        private static void CriarPrefabPlaca(Material matPH, Material matBase)
        {
            var pai = new GameObject("PH_PlacaPressao");
            var col = pai.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 0.35f, 0f);
            col.size = new Vector3(1.3f, 0.7f, 1.3f);

            var gatilho = pai.AddComponent<GatilhoPlaca>();
            Transform visual = CriarFilhoVisual(pai.transform);
            CriarBlocoVisual(visual, "Moldura", PrimitiveType.Cube, new Vector3(0f, 0.03f, 0f), new Vector3(1.4f, 0.06f, 1.4f), matBase);
            Transform movel = CriarBlocoVisual(visual, "ParteMovel", PrimitiveType.Cube, new Vector3(0f, 0.09f, 0f), new Vector3(1.15f, 0.08f, 1.15f), matPH).transform;
            DefinirRef(gatilho, "parteMovel", movel);

            SalvarPrefabLimpo(pai, PrefabPlaca);
        }

        private static void CriarPrefabAlavanca(Material matPH, Material matBase)
        {
            var pai = new GameObject("PH_Alavanca");
            var col = pai.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.65f, 0f);
            col.size = new Vector3(0.75f, 1.3f, 0.75f);

            var gatilho = pai.AddComponent<GatilhoAlavanca>();
            Transform visual = CriarFilhoVisual(pai.transform);
            CriarBlocoVisual(visual, "Base", PrimitiveType.Cube, new Vector3(0f, 0.35f, 0f), new Vector3(0.55f, 0.7f, 0.55f), matBase);

            var pivoHaste = new GameObject("Haste");
            pivoHaste.transform.SetParent(visual, false);
            pivoHaste.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            CriarBlocoVisual(pivoHaste.transform, "Cabo", PrimitiveType.Cube, new Vector3(0f, 0.35f, 0f), new Vector3(0.12f, 0.7f, 0.12f), matPH);
            CriarBlocoVisual(pivoHaste.transform, "Ponta", PrimitiveType.Sphere, new Vector3(0f, 0.72f, 0f), new Vector3(0.24f, 0.24f, 0.24f), matPH);

            DefinirRef(gatilho, "haste", pivoHaste.transform);
            SalvarPrefabLimpo(pai, PrefabAlavanca);
        }

        private static void CriarPrefabArea(Material matBase)
        {
            var pai = new GameObject("PH_AreaGatilho");
            var col = pai.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 1f, 0f);
            col.size = new Vector3(3f, 2f, 3f);

            pai.AddComponent<GatilhoArea>();
            Transform visual = CriarFilhoVisual(pai.transform);
            CriarBlocoVisual(visual, "MarcadorChao", PrimitiveType.Cube, new Vector3(0f, 0.02f, 0f), new Vector3(3f, 0.04f, 3f), matBase);

            SalvarPrefabLimpo(pai, PrefabArea);
        }

        private static void CriarPrefabPorta(Material matPH, Material matBase)
        {
            var pai = new GameObject("PH_Porta");
            var col = pai.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.35f, 0f);
            col.size = new Vector3(2.2f, 2.7f, 0.4f);

            var rec = pai.AddComponent<RecompensaAbrirPorta>();
            Transform visual = CriarFilhoVisual(pai.transform);
            CriarBlocoVisual(visual, "PilarEsq", PrimitiveType.Cube, new Vector3(-1.25f, 1.45f, 0f), new Vector3(0.35f, 2.9f, 0.55f), matBase);
            CriarBlocoVisual(visual, "PilarDir", PrimitiveType.Cube, new Vector3(1.25f, 1.45f, 0f), new Vector3(0.35f, 2.9f, 0.55f), matBase);
            GameObject folha = CriarBlocoVisual(visual, "Folha", PrimitiveType.Cube, new Vector3(0f, 1.35f, 0f), new Vector3(2.15f, 2.7f, 0.32f), matPH);

            DefinirRef(rec, "alvo", folha.transform);
            DefinirRef(rec, "colisorBloqueio", col);
            SalvarPrefabLimpo(pai, PrefabPorta);
        }

        private static void CriarPrefabBau(Material matPH, Material matBase, Material matBrilho)
        {
            var pai = new GameObject("PH_Bau");
            var col = pai.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.42f, 0f);
            col.size = new Vector3(1.1f, 0.84f, 0.72f);

            var rec = pai.AddComponent<RecompensaAbrirBau>();
            Transform visual = CriarFilhoVisual(pai.transform);
            CriarBlocoVisual(visual, "Corpo", PrimitiveType.Cube, new Vector3(0f, 0.28f, 0f), new Vector3(1.05f, 0.56f, 0.68f), matBase);

            var pivoTampa = new GameObject("Tampa");
            pivoTampa.transform.SetParent(visual, false);
            pivoTampa.transform.localPosition = new Vector3(0f, 0.56f, 0.34f);
            CriarBlocoVisual(pivoTampa.transform, "FolhaTampa", PrimitiveType.Cube, new Vector3(0f, 0.12f, -0.34f), new Vector3(1.08f, 0.24f, 0.70f), matPH);

            GameObject conteudo = CriarBlocoVisual(visual, "Conteudo", PrimitiveType.Sphere, new Vector3(0f, 0.52f, 0f), new Vector3(0.36f, 0.36f, 0.36f), matBrilho, semSombra: true);
            conteudo.SetActive(false);

            DefinirRef(rec, "tampa", pivoTampa.transform);
            DefinirRef(rec, "conteudoVisual", conteudo);
            SalvarPrefabLimpo(pai, PrefabBau);
        }

        private static void CriarPrefabColecionavel(Material matPH, Material matBrilho)
        {
            var pai = new GameObject("PH_Colecionavel");
            var col = pai.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 0.45f, 0f);
            col.radius = 1.15f;

            var comp = pai.AddComponent<Colecionavel>();
            Transform visual = CriarFilhoVisual(pai.transform);
            CriarBlocoVisual(visual, "Objeto", PrimitiveType.Cube, new Vector3(0f, 0.28f, 0f), new Vector3(0.42f, 0.56f, 0.42f), matPH);

            Renderer rendererBrilho = null;
            if (matBrilho != null)
            {
                GameObject brilho = CriarBlocoVisual(visual, "Brilho", PrimitiveType.Sphere, new Vector3(0f, 0.72f, 0f), new Vector3(0.24f, 0.24f, 0.24f), matBrilho, semSombra: true);
                if (brilho != null) rendererBrilho = brilho.GetComponent<Renderer>();
            }
            DefinirRef(comp, "rendererBrilho", rendererBrilho);

            SalvarPrefabLimpo(pai, PrefabColecionavel);
        }

        private static void CriarPrefabMarco(Material matPH, Material matAtivo)
        {
            var pai = new GameObject("PH_MarcoAtivavel");
            var col = pai.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.size = new Vector3(0.8f, 1.8f, 0.8f);

            Transform visual = CriarFilhoVisual(pai.transform);
            CriarBlocoVisual(visual, "Coluna", PrimitiveType.Cube, new Vector3(0f, 0.7f, 0f), new Vector3(0.75f, 1.4f, 0.75f), matPH);
            CriarBlocoVisual(visual, "CristalTopo", PrimitiveType.Sphere, new Vector3(0f, 1.65f, 0f), new Vector3(0.45f, 0.45f, 0.45f), matAtivo, semSombra: true);

            SalvarPrefabLimpo(pai, PrefabMarco);
        }

        private static void CriarPrefabSimbolo(Material matPH, Material matBase)
        {
            var pai = new GameObject("PH_Simbolo");
            var col = pai.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.75f, 0f);
            col.size = new Vector3(0.85f, 1.5f, 0.85f);

            var gatilho = pai.AddComponent<GatilhoSimbolo>();
            Transform visual = CriarFilhoVisual(pai.transform);
            CriarBlocoVisual(visual, "Base", PrimitiveType.Cube, new Vector3(0f, 0.35f, 0f), new Vector3(0.8f, 0.7f, 0.8f), matBase);

            var anel = new GameObject("Anel");
            anel.transform.SetParent(visual, false);
            anel.transform.localPosition = new Vector3(0f, 1.0f, 0f);
            CriarBlocoVisual(anel.transform, "Bloco", PrimitiveType.Cube, Vector3.zero, new Vector3(0.65f, 0.6f, 0.65f), matPH);
            CriarBlocoVisual(anel.transform, "IndicadorFrente", PrimitiveType.Cube, new Vector3(0f, 0f, 0.36f), new Vector3(0.18f, 0.18f, 0.12f), matBase);

            DefinirRef(gatilho, "anelGiratorio", anel.transform);
            SalvarPrefabLimpo(pai, PrefabSimbolo);
        }

        private static void CriarPrefabBraseiro(Material matPH, Material matAtivo)
        {
            var pai = new GameObject("PH_Braseiro");
            var col = pai.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.6f, 0f);
            col.size = new Vector3(0.8f, 1.2f, 0.8f);

            var gatilho = pai.AddComponent<GatilhoBraseiro>();
            Transform visual = CriarFilhoVisual(pai.transform);
            CriarBlocoVisual(visual, "Pedestal", PrimitiveType.Cylinder, new Vector3(0f, 0.45f, 0f), new Vector3(0.65f, 0.45f, 0.65f), matPH);
            GameObject chama = CriarBlocoVisual(visual, "Chama", PrimitiveType.Sphere, new Vector3(0f, 1.05f, 0f), new Vector3(0.36f, 0.48f, 0.36f), matAtivo, semSombra: true);
            chama.SetActive(false);

            DefinirRef(gatilho, "visualChama", chama);
            SalvarPrefabLimpo(pai, PrefabBraseiro);
        }

        private static void CriarPrefabFechadura(Material matPH, Material matBase, Material matAtivo)
        {
            var pai = new GameObject("PH_Fechadura");
            var col = pai.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.65f, 0f);
            col.size = new Vector3(0.75f, 1.3f, 0.75f);

            var gatilho = pai.AddComponent<GatilhoFechadura>();
            Transform visual = CriarFilhoVisual(pai.transform);
            CriarBlocoVisual(visual, "Corpo", PrimitiveType.Cube, new Vector3(0f, 0.55f, 0f), new Vector3(0.65f, 1.1f, 0.65f), matBase);
            GameObject trancado = CriarBlocoVisual(visual, "Trancado", PrimitiveType.Cube, new Vector3(0f, 0.72f, 0.35f), new Vector3(0.28f, 0.32f, 0.12f), matPH);
            GameObject aberto = CriarBlocoVisual(visual, "Aberto", PrimitiveType.Sphere, new Vector3(0f, 0.72f, 0.35f), new Vector3(0.24f, 0.24f, 0.24f), matAtivo, semSombra: true);
            aberto.SetActive(false);

            DefinirRef(gatilho, "visualTrancado", trancado);
            DefinirRef(gatilho, "visualAberto", aberto);
            SalvarPrefabLimpo(pai, PrefabFechadura);
        }

        private static void CriarPrefabEncaixe(Material matPH, Material matBase)
        {
            var pai = new GameObject("PH_Encaixe");
            var col = pai.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.6f, 0f);
            col.size = new Vector3(0.8f, 1.2f, 0.8f);

            var gatilho = pai.AddComponent<GatilhoEncaixe>();
            Transform visual = CriarFilhoVisual(pai.transform);
            CriarBlocoVisual(visual, "Pedestal", PrimitiveType.Cube, new Vector3(0f, 0.45f, 0f), new Vector3(0.72f, 0.9f, 0.72f), matBase);
            GameObject peca = CriarBlocoVisual(visual, "ItemEncaixado", PrimitiveType.Cube, new Vector3(0f, 1.08f, 0f), new Vector3(0.38f, 0.36f, 0.38f), matPH);
            peca.SetActive(false);

            DefinirRef(gatilho, "visualEncaixado", peca);
            SalvarPrefabLimpo(pai, PrefabEncaixe);
        }

        // ---------- Auxiliares de prefab e cena ----------

        private static Transform CriarFilhoVisual(Transform pai)
        {
            var visual = new GameObject("Visual");
            visual.transform.SetParent(pai, false);
            return visual.transform;
        }

        private static GameObject CriarBlocoVisual(Transform pai, string nome, PrimitiveType tipo,
            Vector3 posLocal, Vector3 escalaLocal, Material material, bool semSombra = false)
        {
            GameObject go = GameObject.CreatePrimitive(tipo);
            go.name = nome;
            go.transform.SetParent(pai, false);
            go.transform.localPosition = posLocal;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = escalaLocal;

            // Colisores ficam no pai do prefab, nunca nas malhas do Visual (GDD seção 24).
            Collider colisor = go.GetComponent<Collider>();
            if (colisor != null) Object.DestroyImmediate(colisor);

            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = semSombra ? ShadowCastingMode.Off : ShadowCastingMode.On;
                renderer.receiveShadows = !semSombra;
            }
            return go;
        }

        private static void SalvarPrefabLimpo(GameObject raiz, string caminho)
        {
            try
            {
                LimparFlagsEColisoresPesados(raiz);
                PrefabUtility.SaveAsPrefabAsset(raiz, caminho, out bool ok);
                if (!ok) throw new InvalidOperationException($"{Marca} Falha ao salvar prefab em {caminho}.");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static GameObject CarregarPrefab(string caminho)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
            if (prefab == null)
                throw new InvalidOperationException($"{Marca} Prefab não encontrado: {caminho}");
            return prefab;
        }

        private static GameObject Instanciar(GameObject prefab, Transform pai, string nome, Vector3 posLocal)
        {
            var instancia = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pai);
            instancia.name = nome;
            instancia.transform.localPosition = posLocal;
            instancia.transform.localRotation = Quaternion.identity;
            return instancia;
        }

        // ---------- Configuração serializada ----------

        private static void ConfigurarGatilho(Gatilho gatilho, string id, int valorInicial)
        {
            var so = new SerializedObject(gatilho);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("valorInicial").intValue = valorInicial;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigurarControlador(ControladorPuzzle controlador, string idPuzzle, string idIlha,
            TipoCondicaoPuzzle condicao, (Gatilho gatilho, int valorAlvo)[] entradas, RecompensaPuzzle[] recompensas)
        {
            var so = new SerializedObject(controlador);
            so.FindProperty("idPuzzle").stringValue = idPuzzle;
            so.FindProperty("idIlha").stringValue = idIlha;
            so.FindProperty("tipoCondicao").enumValueIndex = (int)condicao;

            SerializedProperty propEntradas = so.FindProperty("entradas");
            propEntradas.arraySize = entradas.Length;
            for (int i = 0; i < entradas.Length; i++)
            {
                SerializedProperty item = propEntradas.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("gatilho").objectReferenceValue = entradas[i].gatilho;
                item.FindPropertyRelative("valorAlvo").intValue = entradas[i].valorAlvo;
            }

            SerializedProperty propRecs = so.FindProperty("recompensas");
            propRecs.arraySize = recompensas.Length;
            for (int i = 0; i < recompensas.Length; i++)
                propRecs.GetArrayElementAtIndex(i).objectReferenceValue = recompensas[i];

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigurarItensBau(RecompensaAbrirBau bau, (string id, int qtd)[] itens)
        {
            var so = new SerializedObject(bau);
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
            string chaveNome, string idItemOuReceita, int quantidade, int xp, float distanciaBrilho)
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
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void DefinirRef(Object alvo, string campo, Object referencia)
        {
            var so = new SerializedObject(alvo);
            so.FindProperty(campo).objectReferenceValue = referencia;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void DefinirBool(Object alvo, string campo, bool valor)
        {
            var so = new SerializedObject(alvo);
            so.FindProperty(campo).boolValue = valor;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void DefinirString(Object alvo, string campo, string valor)
        {
            var so = new SerializedObject(alvo);
            so.FindProperty(campo).stringValue = valor;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- Textura "PH" cinza e materiais ----------

        private static void GerarTexturaPH(string caminhoAsset)
        {
            const int tamanho = 128;
            var pixels = new Color32[tamanho * tamanho];
            var fundo = new Color32(146, 151, 158, 255);
            var borda = new Color32(96, 101, 108, 255);
            var texto = new Color32(242, 244, 247, 255);
            var contorno = new Color32(58, 62, 68, 255);

            for (int y = 0; y < tamanho; y++)
            {
                for (int x = 0; x < tamanho; x++)
                {
                    bool ehBorda = x < 6 || x >= tamanho - 6 || y < 6 || y >= tamanho - 6;
                    pixels[y * tamanho + x] = ehBorda ? borda : fundo;
                }
            }

            // Bitmap 5x7 simples para "P" e "H" (centralizado na textura)
            string[] letraP =
            {
                "11110",
                "10001",
                "10001",
                "11110",
                "10000",
                "10000",
                "10000",
            };
            string[] letraH =
            {
                "10001",
                "10001",
                "10001",
                "11111",
                "10001",
                "10001",
                "10001",
            };

            const int escala = 8;
            int origemX = (tamanho - (5 + 1 + 5) * escala) / 2;
            int origemY = (tamanho - 7 * escala) / 2;

            DesenharGlifo(pixels, tamanho, letraP, origemX, origemY, escala, contorno, expandir: 2);
            DesenharGlifo(pixels, tamanho, letraH, origemX + 6 * escala, origemY, escala, contorno, expandir: 2);
            DesenharGlifo(pixels, tamanho, letraP, origemX, origemY, escala, texto, expandir: 0);
            DesenharGlifo(pixels, tamanho, letraH, origemX + 6 * escala, origemY, escala, texto, expandir: 0);

            var tex = new Texture2D(tamanho, tamanho, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);

            string caminhoDisco = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", caminhoAsset);
            File.WriteAllBytes(caminhoDisco, png);
        }

        private static void DesenharGlifo(Color32[] pixels, int tamanho, string[] linhas,
            int xBase, int yBase, int escala, Color32 cor, int expandir)
        {
            int altura = linhas.Length;
            for (int lin = 0; lin < altura; lin++)
            {
                string row = linhas[lin];
                int yInvertido = altura - 1 - lin;
                for (int col = 0; col < row.Length; col++)
                {
                    if (row[col] != '1') continue;
                    int px0 = xBase + col * escala - expandir;
                    int px1 = xBase + (col + 1) * escala + expandir;
                    int py0 = yBase + yInvertido * escala - expandir;
                    int py1 = yBase + (yInvertido + 1) * escala + expandir;

                    for (int y = Mathf.Max(0, py0); y < Mathf.Min(tamanho, py1); y++)
                    {
                        for (int x = Mathf.Max(0, px0); x < Mathf.Min(tamanho, px1); x++)
                            pixels[y * tamanho + x] = cor;
                    }
                }
            }
        }

        private static void ConfigurarTexturaPH(string caminho)
        {
            var imp = AssetImporter.GetAtPath(caminho) as TextureImporter;
            if (imp == null) return;
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = true;
            imp.mipmapEnabled = true;
            imp.filterMode = FilterMode.Bilinear;
            imp.textureCompression = TextureImporterCompression.Compressed;

            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 256;
            android.format = TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
        }

        private static Material ObterMaterialToon(string caminho, Shader shader, Texture2D textura, Color corBase)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, caminho);
            }
            mat.shader = shader;
            mat.SetTexture("_BaseMap", textura);
            mat.SetColor("_BaseColor", corBase);
            mat.SetFloat("_Suavidade", 0.08f);
            mat.SetFloat("_BordaForca", 0.10f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material ObterMaterialEmissivo(string caminho, Shader shader,
            Color corBase, Color corBrilho, float intensidade, float pulsoVel, float pulsoAmp, float borda)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, caminho);
            }
            mat.shader = shader;
            mat.SetColor("_CorBase", corBase);
            mat.SetColor("_CorBrilho", corBrilho);
            mat.SetFloat("_Intensidade", intensidade);
            mat.SetVector("_RolagemUV", new Vector4(0.05f, 0.10f, 1.8f, 1.8f));
            mat.SetFloat("_RuidoForca", 0.45f);
            mat.SetFloat("_RuidoEscala", 3.0f);
            mat.SetFloat("_PulsoVelocidade", pulsoVel);
            mat.SetFloat("_PulsoAmplitude", pulsoAmp);
            mat.SetFloat("_BordaForca", borda);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void LimparFlagsEColisoresPesados(GameObject raiz)
        {
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = t.gameObject;
                go.isStatic = false;
                GameObjectUtility.SetStaticEditorFlags(go, 0);
                MeshCollider mc = go.GetComponent<MeshCollider>();
                if (mc != null)
                {
                    if (PrefabUtility.IsPartOfPrefabInstance(mc)) mc.enabled = false;
                    else Object.DestroyImmediate(mc);
                }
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
    }
}
