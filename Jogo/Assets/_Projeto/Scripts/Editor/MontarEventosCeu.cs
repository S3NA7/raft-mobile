using System.IO;
using Jogo.Eventos;
using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// E7: monta os prefabs dos aviões, da caixa de suprimentos e do sinal luminoso a partir dos FBX do
    /// Blender (ferramentas/blender/modelar_ceu.py) em Resources/Modelos/Ceu. Nada é montado no celular.
    /// </summary>
    public static class MontarEventosCeu
    {
        private const string Modelos = "Assets/_Projeto/Modelos/Ceu/";
        private const string Destino = "Assets/_Projeto/Resources/Modelos/Ceu/";

        [MenuItem("Jogo/Montar aviões, drop e sinalizador (E7)", priority = 52)]
        public static void Montar()
        {
            Directory.CreateDirectory(Destino);
            Material comum = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Projeto/Materiais/CorDeVertice.mat");
            int feitos = 0;
            feitos += Aviao("AviaoMonomotor", 1, 42f, comum) ? 1 : 0;
            feitos += Aviao("AviaoBimotor", 2, 46f, comum) ? 1 : 0;
            feitos += Aviao("AviaoCargueiro", 3, 50f, comum) ? 1 : 0;
            feitos += Drop(comum) ? 1 : 0;
            feitos += Sinal() ? 1 : 0;
            AssetDatabase.SaveAssets();
            Debug.Log($"[MontarEventosCeu] {feitos} prefabs em {Destino}");
        }

        private static GameObject Instanciar(string fbx, Material material)
        {
            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(Modelos + fbx + ".fbx");
            if (modelo == null) { Debug.LogError("[MontarEventosCeu] Falta " + fbx + ".fbx"); return null; }
            var objeto = (GameObject)Object.Instantiate(modelo);
            objeto.name = fbx;
            if (material != null)
                foreach (Renderer r in objeto.GetComponentsInChildren<Renderer>(true))
                {
                    var lista = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < lista.Length; i++) lista[i] = material;
                    r.sharedMaterials = lista;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // longe/no alto: sem sombra
                }
            foreach (Collider c in objeto.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            return objeto;
        }

        private static bool Aviao(string fbx, int tier, float velocidade, Material material)
        {
            GameObject objeto = Instanciar(fbx, material);
            if (objeto == null) return false;
            var aviao = objeto.AddComponent<Aviao>();
            aviao.tier = tier;
            aviao.velocidade = velocidade;
            PrefabUtility.SaveAsPrefabAsset(objeto, Destino + "Aviao_T" + tier + ".prefab");
            Object.DestroyImmediate(objeto);
            return true;
        }

        private static bool Drop(Material material)
        {
            var raiz = new GameObject("SupplyDrop");
            GameObject caixa = Instanciar("CaixaSuprimentos", material);
            GameObject aberto = Instanciar("Paraquedas", material);
            GameObject murcho = Instanciar("ParaquedasMurcho", material);
            if (caixa == null || aberto == null || murcho == null) { Object.DestroyImmediate(raiz); return false; }
            caixa.transform.SetParent(raiz.transform, false);
            aberto.transform.SetParent(raiz.transform, false);
            aberto.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            murcho.transform.SetParent(raiz.transform, false);
            murcho.transform.localPosition = new Vector3(0.9f, 0f, 0f);
            murcho.SetActive(false);
            var drop = raiz.AddComponent<SupplyDrop>();
            var so = new SerializedObject(drop);
            so.FindProperty("paraquedas").objectReferenceValue = aberto.transform;
            so.FindProperty("paraquedasMurcho").objectReferenceValue = murcho.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(raiz, Destino + "SupplyDrop.prefab");
            Object.DestroyImmediate(raiz);
            return true;
        }

        private static bool Sinal()
        {
            var raiz = new GameObject("SinalLuminoso");
            var bola = GameObject.CreatePrimitive(PrimitiveType.Sphere); // forma mínima: só um ponto de luz
            Object.DestroyImmediate(bola.GetComponent<Collider>());
            bola.transform.SetParent(raiz.transform, false);
            bola.transform.localScale = Vector3.one * 0.35f;
            Shader emissivo = Shader.Find("Jogo/Emissivo");
            string caminhoMat = "Assets/_Projeto/Materiais/SinalLuminoso.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(caminhoMat);
            if (mat == null && emissivo != null)
            {
                mat = new Material(emissivo) { name = "SinalLuminoso" };
                AssetDatabase.CreateAsset(mat, caminhoMat);
            }
            if (mat != null)
            {
                mat.SetColor("_CorBase", new Color(1f, 0.38f, 0.10f));
                mat.SetColor("_CorBrilho", new Color(1f, 0.85f, 0.45f));
                bola.GetComponent<Renderer>().sharedMaterial = mat;
            }
            bola.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var rastro = raiz.AddComponent<TrailRenderer>();
            rastro.time = 1.2f;
            rastro.startWidth = 0.35f;
            rastro.endWidth = 0f;
            rastro.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Projeto/Resources/Efeitos/RastroTubarao.mat");
            rastro.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            raiz.AddComponent<SinalLuminoso>();
            PrefabUtility.SaveAsPrefabAsset(raiz, Destino + "SinalLuminoso.prefab");
            Object.DestroyImmediate(raiz);
            return true;
        }
    }
}
