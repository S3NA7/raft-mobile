using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Monta os assets do protótipo técnico da fase E1c (GDD v1.1):
    ///   1) Prefab Resources/Prototipo/PirataTeste.prefab (Kenney animated-characters, 1 material Toon,
    ///      máx. 2 ossos/vértice, Animator com idle/run em CullUpdateTransforms);
    ///   2) Cena aditiva Assets/_Projeto/Cenas/IlhaTeste.unity (~40 mil triângulos de modelos já
    ///      existentes + cristais com Jogo/Emissivo, sem câmera/luz/Volume/EventSystem/Static/MeshCollider,
    ///      com uma única raiz "Raiz IlhaTeste" desativada para ativação em lotes por quadro).
    ///
    /// Uso pelo terminal (batchmode):
    ///   ferramentas\rodar-no-unity.ps1 -Metodo Jogo.Ferramentas.MontarPrototipoE1c.Montar
    /// </summary>
    public static class MontarPrototipoE1c
    {
        private const string Marca = "[MontarPrototipoE1c]";
        private const string RaizProjeto = "Assets/_Projeto";

        // Pirata (Kenney Animated Characters CC0)
        private const string PastaPirataFbx = RaizProjeto + "/Modelos/Kenney/animated-characters";
        private const string CaminhoModeloPirata = PastaPirataFbx + "/characterMedium.fbx";
        private const string CaminhoIdleFbx = PastaPirataFbx + "/Animations/idle.fbx";
        private const string CaminhoRunFbx = PastaPirataFbx + "/Animations/run.fbx";
        private const string CaminhoSkinPirata = PastaPirataFbx + "/Skins/criminalMaleA.png";

        private const string PastaMateriaisPrototipo = RaizProjeto + "/Materiais/Prototipo";
        private const string PastaAnimacoesPrototipo = RaizProjeto + "/Animacoes/Prototipo";
        private const string PastaResourcesPrototipo = RaizProjeto + "/Resources/Prototipo";

        private const string CaminhoMaterialPirata = PastaMateriaisPrototipo + "/PirataTeste.mat";
        private const string CaminhoControladorPirata = PastaAnimacoesPrototipo + "/PirataTeste.controller";
        private const string CaminhoPrefabPirata = PastaResourcesPrototipo + "/PirataTeste.prefab";
        private const float AlturaAlvoPirata = 1.75f;

        // Ilha aditiva de teste
        public const string CaminhoCenaIlhaTeste = RaizProjeto + "/Cenas/IlhaTeste.unity";
        private const string CaminhoTerrenoMalha = RaizProjeto + "/Modelos/Ilha/TerrenoIlha.asset";
        private const string CaminhoTerrenoMaterial = RaizProjeto + "/Materiais/TerrenoIlha.mat";
        private const string CaminhoMaterialCristalTurquesa = PastaMateriaisPrototipo + "/CristalTurquesa.mat";
        private const string CaminhoMaterialCristalLava = PastaMateriaisPrototipo + "/CristalLava.mat";
        private const int TriangulosAlvoIlha = 40000;

        [MenuItem("Jogo/Montar protótipo E1c", priority = 48)]
        public static void MontarMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Montar();
        }

        /// <summary>Monta o prefab PirataTeste e a cena aditiva IlhaTeste (compatível com batchmode).</summary>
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

            GarantirPasta(PastaMateriaisPrototipo);
            GarantirPasta(PastaAnimacoesPrototipo);
            GarantirPasta(PastaResourcesPrototipo);

            MontarPirataTeste(shaderToon);
            MontarIlhaTeste(shaderToon, shaderEmissivo);

            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} Concluído: {CaminhoPrefabPirata} e {CaminhoCenaIlhaTeste}");
        }

        // ---------- 1) PirataTeste.prefab ----------

        private static void MontarPirataTeste(Shader shaderToon)
        {
            // Garante que os arquivos recém-copiados estejam importados antes de configurar.
            AssetDatabase.ImportAsset(CaminhoModeloPirata, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(CaminhoIdleFbx, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(CaminhoRunFbx, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(CaminhoSkinPirata, ImportAssetOptions.ForceSynchronousImport);

            ModelImporter importadorModelo = AssetImporter.GetAtPath(CaminhoModeloPirata) as ModelImporter;
            if (importadorModelo == null)
                throw new InvalidOperationException($"{Marca} FBX do pirata não encontrado em {CaminhoModeloPirata}.");

            importadorModelo.globalScale = 1f;
            importadorModelo.useFileScale = true;
            importadorModelo.importCameras = false;
            importadorModelo.importLights = false;
            importadorModelo.importAnimation = false;
            importadorModelo.animationType = ModelImporterAnimationType.Generic;
            importadorModelo.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importadorModelo.materialImportMode = ModelImporterMaterialImportMode.None;
            importadorModelo.isReadable = false;
            importadorModelo.meshCompression = ModelImporterMeshCompression.Medium;
            importadorModelo.skinWeights = ModelImporterSkinWeights.Custom;
            importadorModelo.maxBonesPerVertex = 2;
            importadorModelo.addCollider = false;
            importadorModelo.SaveAndReimport();

            Avatar avatarModelo = CarregarSubAsset<Avatar>(CaminhoModeloPirata);
            AnimationClip clipeIdle = ImportarClipeAnimacao(CaminhoIdleFbx, avatarModelo, "Idle");
            AnimationClip clipeRun = ImportarClipeAnimacao(CaminhoRunFbx, avatarModelo, "Run");
            if (clipeIdle == null || clipeRun == null)
                throw new InvalidOperationException($"{Marca} Faltou clipe de animação (idle={clipeIdle != null}, run={clipeRun != null}).");

            ConfigurarTexturaSkin(CaminhoSkinPirata);
            Texture2D texturaSkin = AssetDatabase.LoadAssetAtPath<Texture2D>(CaminhoSkinPirata);
            if (texturaSkin == null)
                throw new InvalidOperationException($"{Marca} Textura não encontrada em {CaminhoSkinPirata}.");

            Material materialPirata = ObterMaterial(CaminhoMaterialPirata, shaderToon);
            materialPirata.SetTexture("_BaseMap", texturaSkin);
            materialPirata.SetColor("_BaseColor", Color.white);
            materialPirata.SetFloat("_Suavidade", 0.08f);
            materialPirata.SetFloat("_BordaForca", 0.10f);
            EditorUtility.SetDirty(materialPirata);

            AnimatorController controlador = CriarControladorPirata(clipeIdle, clipeRun);

            GameObject modeloFbx = AssetDatabase.LoadAssetAtPath<GameObject>(CaminhoModeloPirata);
            if (modeloFbx == null)
                throw new InvalidOperationException($"{Marca} Não foi possível carregar o modelo em {CaminhoModeloPirata}.");

            var raiz = new GameObject("PirataTeste");
            try
            {
                // Mantém o Animator no nó do FBX para os caminhos dos ossos baterem exatamente com o Avatar.
                GameObject corpo = Object.Instantiate(modeloFbx, raiz.transform, false);
                corpo.name = "Modelo";
                corpo.transform.localPosition = Vector3.zero;
                corpo.transform.localRotation = Quaternion.identity;
                corpo.transform.localScale = Vector3.one;

                int triangulos = 0;
                int skinnedCount = 0;
                foreach (Renderer renderer in corpo.GetComponentsInChildren<Renderer>(true))
                {
                    Mesh malha = renderer is SkinnedMeshRenderer smr
                        ? smr.sharedMesh
                        : renderer.GetComponent<MeshFilter>()?.sharedMesh;
                    int subMalhas = malha != null && malha.subMeshCount > 0 ? malha.subMeshCount : 1;
                    var materiais = new Material[subMalhas];
                    for (int i = 0; i < subMalhas; i++) materiais[i] = materialPirata;
                    renderer.sharedMaterials = materiais;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = true;

                    if (renderer is SkinnedMeshRenderer skinned)
                    {
                        skinned.quality = SkinQuality.Bone2;
                        skinned.updateWhenOffscreen = false;
                        skinnedCount++;
                    }
                    if (malha != null) triangulos += malha.triangles.Length / 3;
                }

                // Normaliza altura para ~1,75 m com os pés apoiados em y = 0 (calculado sem depender de atualização tardia de Renderer.bounds).
                Bounds limites = MedirLimites(corpo);
                if (limites.size.y > 0.01f)
                {
                    float escala = AlturaAlvoPirata / limites.size.y;
                    corpo.transform.localScale = Vector3.one * escala;
                    corpo.transform.localPosition = new Vector3(
                        -limites.center.x * escala,
                        -limites.min.y * escala,
                        -limites.center.z * escala);
                }

                Animator animador = corpo.GetComponent<Animator>();
                if (animador == null) animador = corpo.AddComponent<Animator>();
                animador.runtimeAnimatorController = controlador;
                animador.avatar = avatarModelo;
                animador.applyRootMotion = false;
                animador.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                animador.updateMode = AnimatorUpdateMode.Normal;

                LimparFlagsEColisoresPesados(raiz);

                PrefabUtility.SaveAsPrefabAsset(raiz, CaminhoPrefabPirata, out bool sucesso);
                if (!sucesso)
                    throw new InvalidOperationException($"{Marca} Falha ao salvar prefab {CaminhoPrefabPirata}.");

                Debug.Log($"{Marca} PirataTeste pronto: {triangulos} tri, {skinnedCount} SkinnedMeshRenderer (2 ossos/vértice, 1 material Toon, CullUpdateTransforms).");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static AnimationClip ImportarClipeAnimacao(string caminhoFbx, Avatar avatarModelo, string nomeClipe)
        {
            ModelImporter importador = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter;
            if (importador == null)
                throw new InvalidOperationException($"{Marca} FBX de animação não encontrado em {caminhoFbx}.");

            importador.importCameras = false;
            importador.importLights = false;
            importador.importAnimation = true;
            importador.materialImportMode = ModelImporterMaterialImportMode.None;
            importador.animationType = ModelImporterAnimationType.Generic;
            if (avatarModelo != null)
            {
                importador.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importador.sourceAvatar = avatarModelo;
            }
            else
            {
                importador.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            }
            importador.animationCompression = ModelImporterAnimationCompression.Optimal;
            // Primeiro reimporta para garantir que defaultClipAnimations esteja populado em batchmode.
            importador.SaveAndReimport();

            importador = AssetImporter.GetAtPath(caminhoFbx) as ModelImporter;
            ModelImporterClipAnimation[] clipes = importador.clipAnimations;
            if (clipes == null || clipes.Length == 0) clipes = importador.defaultClipAnimations;
            if (clipes != null && clipes.Length > 0)
            {
                for (int i = 0; i < clipes.Length; i++)
                {
                    clipes[i].loopTime = true;
                    clipes[i].loopPose = true;
                    if (clipes.Length == 1) clipes[i].name = nomeClipe;
                }
                importador.clipAnimations = clipes;
                importador.SaveAndReimport();
            }

            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(caminhoFbx))
            {
                if (asset is AnimationClip clipe && !clipe.name.StartsWith("__preview__", StringComparison.Ordinal))
                    return clipe;
            }
            return null;
        }

        private static AnimatorController CriarControladorPirata(AnimationClip clipeIdle, AnimationClip clipeRun)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(CaminhoControladorPirata) != null)
                AssetDatabase.DeleteAsset(CaminhoControladorPirata);

            AnimatorController controlador = AnimatorController.CreateAnimatorControllerAtPath(CaminhoControladorPirata);
            controlador.AddParameter("Correndo", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine maquina = controlador.layers[0].stateMachine;
            AnimatorState estadoParado = maquina.AddState("Parado", new Vector3(240f, 40f, 0f));
            estadoParado.motion = clipeIdle;
            maquina.defaultState = estadoParado;

            AnimatorState estadoCorrendo = maquina.AddState("Correndo", new Vector3(240f, 140f, 0f));
            estadoCorrendo.motion = clipeRun;

            AnimatorStateTransition paraCorrer = estadoParado.AddTransition(estadoCorrendo);
            paraCorrer.hasExitTime = false;
            paraCorrer.duration = 0.15f;
            paraCorrer.AddCondition(AnimatorConditionMode.If, 0f, "Correndo");

            AnimatorStateTransition paraParar = estadoCorrendo.AddTransition(estadoParado);
            paraParar.hasExitTime = false;
            paraParar.duration = 0.15f;
            paraParar.AddCondition(AnimatorConditionMode.IfNot, 0f, "Correndo");

            EditorUtility.SetDirty(controlador);
            return controlador;
        }

        private static void ConfigurarTexturaSkin(string caminho)
        {
            TextureImporter importador = AssetImporter.GetAtPath(caminho) as TextureImporter;
            if (importador == null) return;
            importador.textureType = TextureImporterType.Default;
            importador.sRGBTexture = true;
            importador.mipmapEnabled = true;
            importador.filterMode = FilterMode.Bilinear;
            importador.textureCompression = TextureImporterCompression.Compressed;

            TextureImporterPlatformSettings android = importador.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 512;
            android.format = TextureImporterFormat.ASTC_6x6;
            android.textureCompression = TextureImporterCompression.Compressed;
            importador.SetPlatformTextureSettings(android);
            importador.SaveAndReimport();
        }

        // ---------- 2) IlhaTeste.unity (~40 mil triângulos, cena aditiva "muda") ----------

        private static void MontarIlhaTeste(Shader shaderToon, Shader shaderEmissivo)
        {
            Mesh malhaTerreno = AssetDatabase.LoadAssetAtPath<Mesh>(CaminhoTerrenoMalha);
            if (malhaTerreno == null) malhaTerreno = GerarTerrenoIlha.Gerar();

            Material matTerreno = AssetDatabase.LoadAssetAtPath<Material>(CaminhoTerrenoMaterial);
            if (matTerreno == null)
            {
                matTerreno = ObterMaterial(CaminhoTerrenoMaterial, shaderToon);
                matTerreno.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(matTerreno);
            }

            Material matCristalTurquesa = CriarMaterialEmissivo(
                CaminhoMaterialCristalTurquesa, shaderEmissivo,
                new Color(0.08f, 0.65f, 0.88f, 1f),
                new Color(0.58f, 0.98f, 1.00f, 1f),
                1.80f, new Vector4(0.06f, 0.14f, 2.2f, 2.2f));

            Material matCristalLava = CriarMaterialEmissivo(
                CaminhoMaterialCristalLava, shaderEmissivo,
                new Color(0.85f, 0.24f, 0.05f, 1f),
                new Color(1.00f, 0.78f, 0.25f, 1f),
                1.85f, new Vector4(0.09f, 0.16f, 2.5f, 2.5f));

            AssetDatabase.SaveAssets();

            // Recarrega os assets do disco após abrir a cena nova vazia.
            Scene cena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.fog = false;

            malhaTerreno = AssetDatabase.LoadAssetAtPath<Mesh>(CaminhoTerrenoMalha);
            matTerreno = AssetDatabase.LoadAssetAtPath<Material>(CaminhoTerrenoMaterial);
            matCristalTurquesa = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMaterialCristalTurquesa);
            matCristalLava = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMaterialCristalLava);

            var raiz = new GameObject("Raiz IlhaTeste");
            int triangulosTotais = 0;
            int objetosFilhos = 0;
            int quantidadeCristais = 0;

            // Terreno principal + 2 ilhotas laterais (colisores simples; nenhum MeshCollider).
            triangulosTotais += CriarTerrenoSimples(raiz.transform, "Terreno_Principal", malhaTerreno, matTerreno,
                Vector3.zero, 0f, Vector3.one);
            objetosFilhos++;

            triangulosTotais += CriarTerrenoSimples(raiz.transform, "Terreno_Ilhota_Leste", malhaTerreno, matTerreno,
                new Vector3(24f, -0.35f, 8f), 115f, new Vector3(0.72f, 0.85f, 0.72f));
            objetosFilhos++;

            triangulosTotais += CriarTerrenoSimples(raiz.transform, "Terreno_Ilhota_Oeste", malhaTerreno, matTerreno,
                new Vector3(-23f, -0.45f, -7f), 230f, new Vector3(0.68f, 0.78f, 0.68f));
            objetosFilhos++;

            // Carrega prefabs existentes da ilha (Kenney pirate-kit e nature-kit).
            var prefabsPalmeira = CarregarPrefabs("Modelos/Ilha/", "palmeira_curva_detalhe", "palmeira_reta_detalhe", "palmeira_curva", "palmeira_reta");
            var prefabsPedra = CarregarPrefabs("Modelos/Ilha/", "pedra_grande_a", "pedra_grande_b", "pedra_grande_c", "pedra_areia_a", "pedra_areia_b", "pedra_areia_c");
            var prefabsVegetacao = CarregarPrefabs("Modelos/Ilha/", "arbusto_grande", "arbusto", "capim", "flor_amarela", "flor_vermelha");
            var prefabsPecas = CarregarPrefabs("Modelos/Pecas/", "mastro_cordas", "fogueira_suporte", "caixa_aberta", "cerca");

            if (prefabsPalmeira.Count == 0 && prefabsPedra.Count == 0 && prefabsVegetacao.Count == 0)
                throw new InvalidOperationException($"{Marca} Faltam os prefabs em Resources/Modelos/Ilha. Rode antes Jogo > Importar modelos dos pacotes.");

            var sorteio = new System.Random(1337);

            // Cristais emissivos (30 formações usando malhas de pedra da Kenney alongadas + Jogo/Emissivo).
            if (prefabsPedra.Count > 0)
            {
                for (int i = 0; i < 30; i++)
                {
                    float angulo = (i / 30f) * Mathf.PI * 2f + (float)(sorteio.NextDouble() * 0.25);
                    float raioPos = 2.2f + (float)(sorteio.NextDouble() * 10.5);
                    float x = Mathf.Cos(angulo) * raioPos;
                    float z = Mathf.Sin(angulo) * raioPos;
                    float y = GerarTerrenoIlha.Altura(x, z) - 0.15f;

                    GameObject prefabBase = prefabsPedra[i % Mathf.Min(3, prefabsPedra.Count)];
                    GameObject cristal = (GameObject)PrefabUtility.InstantiatePrefab(prefabBase, raiz.transform);
                    cristal.name = "Cristal_" + (i + 1);
                    cristal.transform.localPosition = new Vector3(x, y, z);
                    cristal.transform.localRotation = Quaternion.Euler(
                        (float)(sorteio.NextDouble() * 24.0 - 12.0),
                        (float)(sorteio.NextDouble() * 360.0),
                        (float)(sorteio.NextDouble() * 24.0 - 12.0));
                    float largura = 0.30f + (float)(sorteio.NextDouble() * 0.28);
                    float altura = 1.15f + (float)(sorteio.NextDouble() * 0.95);
                    cristal.transform.localScale = new Vector3(largura, altura, largura);

                    Material mat = (i % 3 == 0) ? matCristalLava : matCristalTurquesa;
                    foreach (Renderer r in cristal.GetComponentsInChildren<Renderer>(true))
                    {
                        Material[] mats = r.sharedMaterials;
                        for (int m = 0; m < mats.Length; m++) mats[m] = mat;
                        r.sharedMaterials = mats;
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        r.receiveShadows = false;
                    }

                    if (i < 12)
                    {
                        var esfera = cristal.AddComponent<SphereCollider>();
                        esfera.radius = 0.65f;
                        esfera.center = new Vector3(0f, 0.8f, 0f);
                    }

                    triangulosTotais += ContarTriangulos(cristal);
                    objetosFilhos++;
                    quantidadeCristais++;
                }
            }

            // Lista combinada para atingir ~40 mil triângulos de forma natural e variada.
            var catalogoProps = new List<(GameObject prefab, bool colisorCaixa, bool colisorCapsula, float escMin, float escMax)>();
            foreach (GameObject p in prefabsPalmeira) catalogoProps.Add((p, false, true, 0.85f, 1.25f));
            foreach (GameObject p in prefabsPedra) catalogoProps.Add((p, true, false, 0.75f, 1.35f));
            foreach (GameObject p in prefabsVegetacao) catalogoProps.Add((p, false, false, 0.80f, 1.35f));
            foreach (GameObject p in prefabsPecas) catalogoProps.Add((p, true, false, 0.90f, 1.15f));

            int colisoresExtras = 0;
            const int MaxColisoresExtras = 32;
            const int LimiteObjetos = 600;

            // Distribui props na ilha principal e nas duas ilhotas até atingir ~40.000 triângulos.
            for (int tentativa = 0; tentativa < LimiteObjetos && triangulosTotais < TriangulosAlvoIlha; tentativa++)
            {
                var entrada = catalogoProps[sorteio.Next(catalogoProps.Count)];
                Vector3 pos;
                int setor = tentativa % 5;
                if (setor < 3)
                {
                    // Ilha principal
                    float ang = (float)(sorteio.NextDouble() * Mathf.PI * 2.0);
                    float r = Mathf.Sqrt((float)sorteio.NextDouble()) * 11.5f;
                    float x = Mathf.Cos(ang) * r;
                    float z = Mathf.Sin(ang) * r;
                    pos = new Vector3(x, GerarTerrenoIlha.Altura(x, z) - 0.08f, z);
                }
                else if (setor == 3)
                {
                    // Ilhota leste
                    float ang = (float)(sorteio.NextDouble() * Mathf.PI * 2.0);
                    float r = Mathf.Sqrt((float)sorteio.NextDouble()) * 7.5f;
                    float lx = Mathf.Cos(ang) * r;
                    float lz = Mathf.Sin(ang) * r;
                    pos = new Vector3(24f + lx, GerarTerrenoIlha.Altura(lx / 0.72f, lz / 0.72f) * 0.85f - 0.42f, 8f + lz);
                }
                else
                {
                    // Ilhota oeste
                    float ang = (float)(sorteio.NextDouble() * Mathf.PI * 2.0);
                    float r = Mathf.Sqrt((float)sorteio.NextDouble()) * 7.0f;
                    float lx = Mathf.Cos(ang) * r;
                    float lz = Mathf.Sin(ang) * r;
                    pos = new Vector3(-23f + lx, GerarTerrenoIlha.Altura(lx / 0.68f, lz / 0.68f) * 0.78f - 0.52f, -7f + lz);
                }

                GameObject prop = (GameObject)PrefabUtility.InstantiatePrefab(entrada.prefab, raiz.transform);
                prop.name = entrada.prefab.name + "_" + (tentativa + 1);
                prop.transform.localPosition = pos;
                prop.transform.localRotation = Quaternion.Euler(0f, (float)(sorteio.NextDouble() * 360.0), 0f);
                float escala = entrada.escMin + (float)sorteio.NextDouble() * (entrada.escMax - entrada.escMin);
                prop.transform.localScale = Vector3.one * escala;

                if (colisoresExtras < MaxColisoresExtras)
                {
                    if (entrada.colisorCapsula)
                    {
                        var capsula = prop.AddComponent<CapsuleCollider>();
                        capsula.radius = 0.25f;
                        capsula.height = 4f;
                        capsula.center = new Vector3(0f, 2f, 0f);
                        colisoresExtras++;
                    }
                    else if (entrada.colisorCaixa)
                    {
                        var caixa = prop.AddComponent<BoxCollider>();
                        caixa.center = new Vector3(0f, 0.7f, 0f);
                        caixa.size = new Vector3(1.4f, 1.4f, 1.4f);
                        colisoresExtras++;
                    }
                }

                triangulosTotais += ContarTriangulos(prop);
                objetosFilhos++;
            }

            // Garante zero objetos Static e zero MeshCollider em toda a cena.
            LimparFlagsEColisoresPesados(raiz);

            // Salva a raiz desativada: ao carregar aditivamente, o PrototipoE1c posiciona,
            // registra na OrigemFlutuante e ativa os filhos em lotes por quadro sem travar.
            raiz.SetActive(false);

            EditorSceneManager.SaveScene(cena, CaminhoCenaIlhaTeste);
            Debug.Log($"{Marca} IlhaTeste salva em {CaminhoCenaIlhaTeste}: {triangulosTotais} triângulos, {objetosFilhos} objetos filhos, {quantidadeCristais} cristais emissivos, 0 Static, 0 MeshCollider.");
        }

        private static int CriarTerrenoSimples(Transform pai, string nome, Mesh malha, Material material,
            Vector3 posicao, float rotacaoY, Vector3 escala)
        {
            var objeto = new GameObject(nome);
            objeto.transform.SetParent(pai, false);
            objeto.transform.localPosition = posicao;
            objeto.transform.localRotation = Quaternion.Euler(0f, rotacaoY, 0f);
            objeto.transform.localScale = escala;

            objeto.AddComponent<MeshFilter>().sharedMesh = malha;
            var renderer = objeto.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;

            // Colisores simples no lugar de MeshCollider pesado (GDD 0.2 / E1c).
            var baseIlha = objeto.AddComponent<BoxCollider>();
            baseIlha.center = new Vector3(0f, 0.4f, 0f);
            baseIlha.size = new Vector3(20f, 1.4f, 18f);

            var morro = objeto.AddComponent<SphereCollider>();
            morro.center = new Vector3(2.8f, 1.6f, 2.5f);
            morro.radius = 4.2f;

            return malha != null ? malha.triangles.Length / 3 : 0;
        }

        private static Material CriarMaterialEmissivo(string caminho, Shader shader,
            Color corBase, Color corBrilho, float intensidade, Vector4 rolagemUv)
        {
            Material mat = ObterMaterial(caminho, shader);
            mat.SetColor("_CorBase", corBase);
            mat.SetColor("_CorBrilho", corBrilho);
            mat.SetFloat("_Intensidade", intensidade);
            mat.SetVector("_RolagemUV", rolagemUv);
            mat.SetFloat("_RuidoForca", 0.55f);
            mat.SetFloat("_RuidoEscala", 3.5f);
            mat.SetFloat("_PulsoVelocidade", 1.5f);
            mat.SetFloat("_PulsoAmplitude", 0.10f);
            mat.SetFloat("_BordaForca", 0.35f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------- Auxiliares ----------

        private static List<GameObject> CarregarPrefabs(string prefixoResources, params string[] nomes)
        {
            var lista = new List<GameObject>(nomes.Length);
            for (int i = 0; i < nomes.Length; i++)
            {
                GameObject prefab = Resources.Load<GameObject>(prefixoResources + nomes[i]);
                if (prefab != null) lista.Add(prefab);
            }
            return lista;
        }

        private static int ContarTriangulos(GameObject objeto)
        {
            int total = 0;
            foreach (MeshFilter filtro in objeto.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filtro.sharedMesh != null) total += filtro.sharedMesh.triangles.Length / 3;
            }
            return total;
        }

        private static Bounds MedirLimites(GameObject objeto)
        {
            var limites = new Bounds(Vector3.zero, Vector3.zero);
            bool primeiro = true;
            foreach (Renderer r in objeto.GetComponentsInChildren<Renderer>(true))
            {
                if (primeiro) { limites = r.bounds; primeiro = false; }
                else limites.Encapsulate(r.bounds);
            }
            return limites;
        }

        private static void LimparFlagsEColisoresPesados(GameObject raiz)
        {
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = t.gameObject;
                go.isStatic = false;
                GameObjectUtility.SetStaticEditorFlags(go, 0);
                MeshCollider colisorMalha = go.GetComponent<MeshCollider>();
                if (colisorMalha != null)
                {
                    if (PrefabUtility.IsPartOfPrefabInstance(colisorMalha)) colisorMalha.enabled = false;
                    else Object.DestroyImmediate(colisorMalha);
                }
            }
        }

        private static Material ObterMaterial(string caminho, Shader shader)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, caminho);
            }
            mat.shader = shader;
            return mat;
        }

        private static T CarregarSubAsset<T>(string caminho) where T : Object
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(caminho))
            {
                if (asset is T encontrado) return encontrado;
            }
            return null;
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
