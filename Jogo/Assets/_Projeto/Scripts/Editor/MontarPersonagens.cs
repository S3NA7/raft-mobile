using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// P4-02/03/04/05: transforma os FBX modelados no Blender (ferramentas/blender/modelar_personagens.py,
    /// Modelos/Personagens/*.fbx, cores por vértice) em prefabs de Resources/Modelos/:
    /// Personagens/Mao, Personagens/Tubarao (corpo ondulando pelo Jogo/Toon), Ferramentas/gancho|vara|lanca
    /// e Itens/batata|batata_assada|corda.
    /// </summary>
    public static class MontarPersonagens
    {
        private const string PastaModelos = "Assets/_Projeto/Modelos/Personagens";
        private const string Resources = "Assets/_Projeto/Resources/Modelos";

        /// <summary>Entrada isolada da A6: não altera ferramentas, itens, tubarão nem seus materiais.</summary>
        [MenuItem("Jogo/Montar somente braços articulados", priority = 47)]
        public static void MontarBracos()
        {
            const string caminho = PastaModelos + "/Bracos.fbx";
            AssetDatabase.ImportAsset(caminho, ImportAssetOptions.ForceSynchronousImport);
            var importador = AssetImporter.GetAtPath(caminho) as ModelImporter;
            if (importador == null)
                throw new System.InvalidOperationException("[Braços] Falta Bracos.fbx. Rode ferramentas/blender/modelar_bracos.py.");
            importador.globalScale = 1f;
            importador.useFileScale = true;
            importador.importCameras = false;
            importador.importLights = false;
            importador.importAnimation = false;
            importador.animationType = ModelImporterAnimationType.Generic;
            importador.optimizeGameObjects = false; // Os 26 ossos são animados diretamente pelo código.
            importador.importNormals = ModelImporterNormals.Import;
            importador.importTangents = ModelImporterTangents.None;
            importador.materialImportMode = ModelImporterMaterialImportMode.None;
            importador.SaveAndReimport();

            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Projeto/Materiais/CorDeVertice.mat");
            if (material == null || material.shader == null || material.shader.name != "Jogo/Toon")
                throw new System.InvalidOperationException("[Braços] É necessário o material existente CorDeVertice.mat com Jogo/Toon.");
            MontarEstacoes.GarantirPasta(Resources + "/Personagens");
            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
            var raiz = new GameObject("Bracos");
            try
            {
                var corpo = (GameObject)PrefabUtility.InstantiatePrefab(modelo, raiz.transform);
                foreach (Animator animador in corpo.GetComponentsInChildren<Animator>(true))
                    Object.DestroyImmediate(animador);
                var desenhos = corpo.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (desenhos.Length != 2)
                    throw new System.InvalidOperationException("[Braços] O FBX deve conter exatamente duas malhas com ossos.");
                int triangulos = 0;
                foreach (SkinnedMeshRenderer desenho in desenhos)
                {
                    if (desenho.bones.Length != 13)
                        throw new System.InvalidOperationException("[Braços] Cada braço deve conter 13 ossos.");
                    triangulos += (int)desenho.sharedMesh.GetIndexCount(0) / 3;
                    desenho.sharedMaterial = material;
                    desenho.quality = SkinQuality.Bone2;
                    desenho.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    // Sem clips, o importador não conhece os limites das braçadas.
                    desenho.localBounds = new Bounds(Vector3.zero, Vector3.one * 4f);
                    desenho.updateWhenOffscreen = true;
                    desenho.enabled = desenho.name == "D_Malha";
                }
                if (triangulos > 3000)
                    throw new System.InvalidOperationException("[Braços] Limite de 3 mil triângulos ultrapassado.");
                raiz.AddComponent<Jogo.Jogador.BracosPrimeiraPessoa>();
                PrefabUtility.SaveAsPrefabAsset(raiz, Resources + "/Personagens/Bracos.prefab");
                Debug.Log("[Braços] " + triangulos + " triângulos, 2 malhas, 26 ossos, 1 material, sem Animator.");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        [MenuItem("Jogo/Montar mão, ferramentas e tubarão (Blender)", priority = 48)]
        public static void Montar()
        {
            MontarRastroTubarao();
            foreach (string pasta in new[] { "Personagens", "Ferramentas", "Itens" }) MontarEstacoes.GarantirPasta(Resources + "/" + pasta);

            Material comum = Obter("Assets/_Projeto/Materiais/CorDeVertice.mat", m => { });
            Material assada = Obter("Assets/_Projeto/Materiais/CorDeVerticeAssada.mat", m => m.SetColor("_BaseColor", new Color(0.72f, 0.5f, 0.32f)));
            Material tubarao = Obter("Assets/_Projeto/Materiais/Tubarao.mat", m =>
            {
                m.SetFloat("_UsarOndulacao", 1f);
                m.EnableKeyword("_ONDULAR");
                if (m.HasProperty("_OndulacaoForca")) m.SetFloat("_OndulacaoForca", 0.14f);
                if (m.HasProperty("_OndulacaoFrequencia")) m.SetFloat("_OndulacaoFrequencia", 2.2f);
                if (m.HasProperty("_OndulacaoVelocidade")) m.SetFloat("_OndulacaoVelocidade", 5f);
            });

            int feitos = 0;
            feitos += Salvar("Mao", "Personagens/Mao", comum, false);
            feitos += Salvar("Tubarao", "Personagens/Tubarao", tubarao, true);
            feitos += Salvar("Gancho", "Ferramentas/gancho", comum, false);
            feitos += Salvar("Vara", "Ferramentas/vara", comum, false);
            feitos += Salvar("Lanca", "Ferramentas/lanca", comum, false);
            feitos += Salvar("Batata", "Itens/batata", comum, false);
            feitos += Salvar("Batata", "Itens/batata_assada", assada, false);
            feitos += Salvar("RoloCorda", "Itens/corda", comum, false);
            AssetDatabase.SaveAssets();
            Debug.Log("[MontarPersonagens] " + feitos + " prefabs");
        }

        // Entrada separada para esta frente: cria só o material, sem remontar itens de outra IA.
        [MenuItem("Jogo/Montar somente rastro do tubarão", priority = 49)]
        public static void MontarRastroTubarao()
        {
            const string pasta = "Assets/_Projeto/Resources/Efeitos";
            const string caminho = pasta + "/RastroTubarao.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                Debug.LogError("[MontarPersonagens] Shader URP Particles/Unlit não encontrado para o rastro.");
                return;
            }
            MontarEstacoes.GarantirPasta(pasta);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, caminho);
            }
            material.shader = shader;
            material.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.28f));
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            material.SetFloat("_SoftParticlesEnabled", 0f);
            material.SetFloat("_CameraFadingEnabled", 0f);
            material.SetFloat("_DistortionEnabled", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.DisableKeyword("_ALPHAMODULATE_ON");
            material.DisableKeyword("_SOFTPARTICLES_ON");
            material.DisableKeyword("_FADING_ON");
            material.DisableKeyword("_DISTORTION_ON");
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.SetShaderPassEnabled("DepthOnly", false);
            material.SetShaderPassEnabled("DepthNormals", false);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            Debug.Log("[MontarPersonagens] Material do rastro salvo em Resources/Efeitos/RastroTubarao.");
        }

        private static int Salvar(string fbx, string destino, Material material, bool sombra)
        {
            string caminho = PastaModelos + "/" + fbx + ".fbx";
            var importador = AssetImporter.GetAtPath(caminho) as ModelImporter;
            if (importador == null)
            {
                Debug.LogWarning("[MontarPersonagens] Falta " + caminho + " (rode o script do Blender).");
                return 0;
            }
            if (importador.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importador.materialImportMode = ModelImporterMaterialImportMode.None;
                importador.importCameras = false;
                importador.importLights = false;
                importador.animationType = ModelImporterAnimationType.None;
                importador.SaveAndReimport();
            }
            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
            string nome = destino.Substring(destino.LastIndexOf('/') + 1);
            var raiz = new GameObject(nome);
            var corpo = (GameObject)PrefabUtility.InstantiatePrefab(modelo, raiz.transform);
            foreach (MeshRenderer desenho in corpo.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = new Material[desenho.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = material;
                desenho.sharedMaterials = mats;
                desenho.shadowCastingMode = sombra ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            PrefabUtility.SaveAsPrefabAsset(raiz, Resources + "/" + destino + ".prefab");
            Object.DestroyImmediate(raiz);
            return 1;
        }

        private static Material Obter(string caminho, System.Action<Material> ajustar)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (m == null)
            {
                m = new Material(Shader.Find("Jogo/Toon"));
                AssetDatabase.CreateAsset(m, caminho);
            }
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Suavidade", 0.15f);
            ajustar(m);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
