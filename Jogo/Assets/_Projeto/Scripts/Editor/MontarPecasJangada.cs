using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Peças de madeira da jangada (P3-03/P3-04): transforma os FBX modelados no Blender por script
    /// (ferramentas/blender/modelar_jangada.py, Modelos/Jangada/*.fbx) em prefabs de
    /// Resources/Modelos/Jangada/, com o material de madeira pintada (atlas + normal map, shader
    /// Jogo/Toon) no slot 0 e a corda no slot 1. A Jangada sorteia uma das 4 fundações por célula.
    /// </summary>
    public static class MontarPecasJangada
    {
        private const string PastaModelos = "Assets/_Projeto/Modelos/Jangada";
        private const string PastaModelosItens = "Assets/_Projeto/Modelos/Itens";
        private const string PastaPrefabs = "Assets/_Projeto/Resources/Modelos/Jangada";
        private const string PastaPrefabsItens = "Assets/_Projeto/Resources/Modelos/Itens";
        private const string Texturas = "Assets/_Projeto/Texturas";

        [MenuItem("Jogo/Montar peças da jangada (Blender)", priority = 47)]
        public static void Montar()
        {
            MontarEstacoes.GarantirPasta(PastaPrefabs);
            MontarEstacoes.GarantirPasta(PastaPrefabsItens);
            Material madeira = MaterialMadeira();
            Material corda = MaterialCorda();
            Material corVertice = MaterialCorDeVertice();
            int feitos = 0;
            foreach (string nome in new[] { "Fundacao_A", "Fundacao_B", "Fundacao_C", "Fundacao_D", "Parede", "Pilar" })
            {
                string caminho = PastaModelos + "/" + nome + ".fbx";
                var importador = AssetImporter.GetAtPath(caminho) as ModelImporter;
                if (importador == null)
                {
                    Debug.LogError("[MontarPecasJangada] Falta " + caminho + " (rode o script do Blender).");
                    continue;
                }
                if (importador.materialImportMode != ModelImporterMaterialImportMode.None || importador.importTangents != ModelImporterTangents.CalculateMikk)
                {
                    importador.materialImportMode = ModelImporterMaterialImportMode.None;
                    importador.importTangents = ModelImporterTangents.CalculateMikk; // o normal map da madeira precisa
                    importador.importCameras = false;
                    importador.importLights = false;
                    importador.animationType = ModelImporterAnimationType.None;
                    importador.SaveAndReimport();
                }

                var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
                var raiz = new GameObject(nome);
                var corpo = (GameObject)PrefabUtility.InstantiatePrefab(modelo, raiz.transform);
                foreach (MeshRenderer desenho in corpo.GetComponentsInChildren<MeshRenderer>())
                {
                    int slots = desenho.sharedMaterials.Length;
                    var materiais = new Material[slots];
                    for (int i = 0; i < slots; i++) materiais[i] = i == 1 ? corda : madeira;
                    desenho.sharedMaterials = materiais;
                    desenho.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }

                if (nome.StartsWith("Fundacao"))
                {
                    // Mesmo colisor da fundação antiga (o jogador anda em cima e o tubarão mira nela).
                    var caixa = raiz.AddComponent<BoxCollider>();
                    caixa.size = new Vector3(1.5f, 0.25f, 1.5f);
                    caixa.center = new Vector3(0f, -0.125f, 0f);
                }
                PrefabUtility.SaveAsPrefabAsset(raiz, PastaPrefabs + "/" + nome + ".prefab");
                Object.DestroyImmediate(raiz);
                feitos++;
            }

            // B4: folha de palmeira achatada e caixote de madeira com ripas claras (gerados pelo modelar_jangada.py).
            int itensFeitos = 0;
            itensFeitos += MontarItemBlender("FolhaPalmeira", "folha", corVertice);
            itensFeitos += MontarItemBlender("CaixoteEntulho", "caixote_entulho", corVertice);

            AssetDatabase.SaveAssets();
            Debug.Log("[MontarPecasJangada] " + feitos + " peças em " + PastaPrefabs + " e " + itensFeitos + " itens em " + PastaPrefabsItens);
        }

        private static int MontarItemBlender(string nomeFbx, string idItem, Material material)
        {
            string caminho = PastaModelosItens + "/" + nomeFbx + ".fbx";
            var importador = AssetImporter.GetAtPath(caminho) as ModelImporter;
            if (importador == null)
            {
                Debug.LogWarning("[MontarPecasJangada] Falta " + caminho + " (rode ferramentas/blender/modelar_jangada.py).");
                return 0;
            }
            if (importador.materialImportMode != ModelImporterMaterialImportMode.None
                || importador.meshCompression != ModelImporterMeshCompression.Medium)
            {
                importador.materialImportMode = ModelImporterMaterialImportMode.None;
                importador.importCameras = false;
                importador.importLights = false;
                importador.animationType = ModelImporterAnimationType.None;
                importador.meshCompression = ModelImporterMeshCompression.Medium;
                importador.addCollider = false;
                importador.SaveAndReimport();
            }

            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
            if (modelo == null) return 0;

            var raiz = new GameObject(idItem);
            try
            {
                var corpo = (GameObject)PrefabUtility.InstantiatePrefab(modelo, raiz.transform);
                foreach (MeshRenderer desenho in corpo.GetComponentsInChildren<MeshRenderer>(true))
                {
                    int slots = desenho.sharedMaterials.Length;
                    var materiais = new Material[slots];
                    for (int i = 0; i < slots; i++) materiais[i] = material;
                    desenho.sharedMaterials = materiais;
                    desenho.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    desenho.receiveShadows = true;
                }
                PrefabUtility.SaveAsPrefabAsset(raiz, PastaPrefabsItens + "/" + idItem + ".prefab");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
            return 1;
        }

        private static Material MaterialMadeira()
        {
            Material m = Obter("Assets/_Projeto/Materiais/MadeiraJangada.mat");
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Texturas + "/MadeiraCor.png"));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Texturas + "/MadeiraNormal.png"));
            m.SetFloat("_UsarNormal", 1f);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_BumpScale", 0.6f);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Suavidade", 0.10f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material MaterialCorda()
        {
            Material m = Obter("Assets/_Projeto/Materiais/CordaJangada.mat");
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Texturas + "/Corda.png"));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Suavidade", 0.05f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material MaterialCorDeVertice()
        {
            Material m = Obter("Assets/_Projeto/Materiais/CorDeVertice.mat");
            m.SetTexture("_BaseMap", null);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Suavidade", 0.12f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Obter(string caminho)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (m != null) return m;
            m = new Material(Shader.Find("Jogo/Toon"));
            AssetDatabase.CreateAsset(m, caminho);
            return m;
        }
    }
}
