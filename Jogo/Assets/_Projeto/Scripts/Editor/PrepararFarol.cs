using System;
using Jogo.Itens;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// E12 (GDD 14): o lado "jangada" do final, que não depende da cena do vulcão.
    /// - itens nucleo_farol, titanio, obsidiana (coletados no vulcão) e farol (a estação);
    /// - receita do farol (1 núcleo + 4 titânio + 4 obsidiana + 6 tábuas), aprendida com o núcleo (precisaBlueprint);
    /// - prefab da estação Resources/Modelos/Estacoes/farol (FarolResgate + "Lampada" que gira e acende ligada,
    ///   ver EstacaoVisual) e o bote do resgate Resources/Modelos/Vulcao/BoteResgate (o DiretorFinal o move).
    /// </summary>
    public static class PrepararFarol
    {
        private const string Marca = "[PrepararFarol]";
        private const string Raiz = "Assets/_Projeto";
        private const string Itens = Raiz + "/Resources/Itens/";
        private const string Receitas = Raiz + "/Resources/Receitas/";
        private const string Modelos = Raiz + "/Modelos/Vulcao/";

        [MenuItem("Jogo/Final (E12)/Preparar farol de resgate e bote", priority = 60)]
        public static void Preparar()
        {
            Material corVertice = AssetDatabase.LoadAssetAtPath<Material>(Raiz + "/Materiais/CorDeVertice.mat");
            Material luz = MaterialLuz();

            Item("nucleo_farol", new Color(1f, 0.82f, 0.35f), CategoriaItem.Material, FormaItem.Lanca, 1);
            Item("titanio", new Color(0.72f, 0.76f, 0.82f), CategoriaItem.Material, FormaItem.Lanca, 20);
            Item("obsidiana", new Color(0.16f, 0.14f, 0.20f), CategoriaItem.Material, FormaItem.Lanca, 20);
            Item("farol", new Color(0.86f, 0.22f, 0.20f), CategoriaItem.Estacao, FormaItem.Estacao, 1);

            var receita = Asset<ReceitaDefinicao>(Receitas + "receita_farol.asset");
            receita.resultado = "farol";
            receita.quantidade = 1;
            receita.ordem = 90;
            receita.precisaBlueprint = true;
            receita.ingredientes = new[]
            {
                // M6-02: custos revisados com o saque novo (antes 4 titânio, 4 obsidiana, 6 tábuas).
                new Ingrediente("nucleo_farol", 1), new Ingrediente("titanio", 5),
                new Ingrediente("obsidiana", 5), new Ingrediente("tabua", 10),
            };
            EditorUtility.SetDirty(receita);

            MontarEstacao(corVertice, luz);
            MontarBote(corVertice);
            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} itens, receita do farol, estação Modelos/Estacoes/farol e bote Modelos/Vulcao/BoteResgate prontos.");
        }

        private static void Item(string id, Color cor, CategoriaItem categoria, FormaItem forma, int pilha)
        {
            var item = Asset<ItemDefinicao>(Itens + id + ".asset");
            item.id = id;
            item.nome = Jogo.Core.Textos.T(Chave(id));
            item.cor = cor;
            item.categoria = categoria;
            item.forma = forma;
            item.pilhaMaxima = pilha;
            item.equipavel = false;
            item.acaoPrincipal = AcaoPrincipal.Nenhuma;
            item.versaoDados = 2;
            EditorUtility.SetDirty(item);
        }

        private static string Chave(string id) => "item." + id;

        private static T Asset<T>(string caminho) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(caminho);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, caminho);
            return a;
        }

        private static void MontarEstacao(Material corVertice, Material luz)
        {
            var raiz = new GameObject("farol");
            try
            {
                GameObject torre = Instanciar("FarolResgate", corVertice, null, new Vector3(1.4f, 3.9f, 1.4f));
                torre.name = "Torre";
                torre.transform.SetParent(raiz.transform, false);

                var lampada = new GameObject("Lampada").transform; // EstacaoVisual gira este
                lampada.SetParent(raiz.transform, false);
                lampada.localPosition = new Vector3(0f, 3.04f, 0f);
                GameObject malha = Instanciar("FarolLampada", corVertice, luz, new Vector3(0.6f, 0.6f, 0.6f));
                malha.name = "Malha";
                malha.transform.SetParent(lampada, false);

                var colisor = raiz.AddComponent<BoxCollider>();
                colisor.center = new Vector3(0f, 1.9f, 0f);
                colisor.size = new Vector3(1.3f, 3.8f, 1.3f);
                Salvar(raiz, Raiz + "/Resources/Modelos/Estacoes/farol.prefab");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        private static void MontarBote(Material corVertice)
        {
            System.IO.Directory.CreateDirectory(Raiz + "/Resources/Modelos/Vulcao");
            var raiz = new GameObject("BoteResgate");
            try
            {
                GameObject bote = Instanciar("BoteResgate", corVertice, null, new Vector3(1.6f, 0.6f, 3.6f));
                bote.name = "Visual";
                bote.transform.SetParent(raiz.transform, false);
                Salvar(raiz, Raiz + "/Resources/Modelos/Vulcao/BoteResgate.prefab");
            }
            finally { Object.DestroyImmediate(raiz); }
        }

        /// <summary>FBX com cor de vértice no slot 0 e, se houver, a luz no slot 1. Sem o FBX, um cubo provisório.</summary>
        private static GameObject Instanciar(string nome, Material slot0, Material slot1, Vector3 tamanhoProvisorio)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Modelos + nome + ".fbx");
            GameObject obj;
            if (fbx != null) obj = (GameObject)Object.Instantiate(fbx);
            else
            {
                Debug.LogWarning($"{Marca} falta {Modelos}{nome}.fbx: cubo provisório.");
                obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(obj.GetComponent<Collider>());
                obj.transform.localScale = tamanhoProvisorio;
            }
            foreach (Renderer r in obj.GetComponentsInChildren<Renderer>(true))
            {
                int n = Math.Max(1, r.sharedMaterials.Length);
                var mats = new Material[n];
                for (int i = 0; i < n; i++) mats[i] = i == 1 && slot1 != null ? slot1 : slot0;
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.On;
            }
            return obj;
        }

        private static Material MaterialLuz()
        {
            string caminho = Raiz + "/Materiais/FarolLuz.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            Shader emissivo = Shader.Find("Jogo/Emissivo") ?? AssetDatabase.LoadAssetAtPath<Shader>(Raiz + "/Shaders/Emissivo.shader");
            if (mat == null)
            {
                mat = new Material(emissivo ?? Shader.Find("Jogo/Toon")) { name = "FarolLuz" };
                AssetDatabase.CreateAsset(mat, caminho);
            }
            mat.SetColor("_CorBase", new Color(1f, 0.85f, 0.45f));
            mat.SetColor("_CorBrilho", new Color(1f, 0.98f, 0.88f));
            mat.SetFloat("_Intensidade", 2.2f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void Salvar(GameObject objeto, string caminho)
        {
            if (PrefabUtility.SaveAsPrefabAsset(objeto, caminho) == null)
                throw new InvalidOperationException($"{Marca} falha ao salvar {caminho}");
        }
    }
}
