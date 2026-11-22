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
        private const string PastaPrefabs = "Assets/_Projeto/Resources/Modelos/Jangada";
        private const string Texturas = "Assets/_Projeto/Texturas";

        [MenuItem("Jogo/Montar peças da jangada (Blender)", priority = 47)]
        public static void Montar()
        {
            if (!AssetDatabase.IsValidFolder(PastaPrefabs)) AssetDatabase.CreateFolder("Assets/_Projeto/Resources/Modelos", "Jangada");
            Material madeira = MaterialMadeira();
            Material corda = MaterialCorda();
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
            AssetDatabase.SaveAssets();
            Debug.Log("[MontarPecasJangada] " + feitos + " peças em " + PastaPrefabs);
        }

        private static Material MaterialMadeira()
        {
            Material m = Obter("Assets/_Projeto/Materiais/MadeiraJangada.mat");
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Texturas + "/MadeiraCor.png"));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Texturas + "/MadeiraNormal.png"));
            m.SetFloat("_UsarNormal", 1f);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_BumpScale", 0.8f);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Suavidade", 0.12f);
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
