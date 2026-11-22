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

        [MenuItem("Jogo/Montar mão, ferramentas e tubarão (Blender)", priority = 48)]
        public static void Montar()
        {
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
