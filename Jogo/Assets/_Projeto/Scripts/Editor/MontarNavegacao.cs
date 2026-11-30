using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// V2-02: prefabs do leme, do motor (modelos próprios: ferramentas/blender/modelar_navegacao.py) e do tanque de
    /// combustível (barril do KayKit Resource Bits). Só materiais que já existem. A roda e a hélice são filhos com o
    /// pivô no centro e giram em torno do próprio Z.
    /// </summary>
    public static class MontarNavegacao
    {
        private const string Marca = "[MontarNavegacao]";
        private const string PastaModelos = "Assets/_Projeto/Modelos/Navegacao/";
        private const string PastaPrefabs = "Assets/_Projeto/Resources/Modelos/Estacoes";
        private const string CaminhoMadeira = "Assets/_Projeto/Materiais/MadeiraJangada.mat";
        private const string CaminhoCorda = "Assets/_Projeto/Materiais/CordaJangada.mat";
        private const string CaminhoMetal = "Assets/_Projeto/Materiais/CorDeVertice.mat";

        public const int LimiteLeme = 1800, LimiteMotor = 2500;

        // Iguais aos POS_*_UNITY e ANG_RODA_X_GRAUS de modelar_navegacao.py.
        private static readonly Vector3 PosicaoRoda = new Vector3(0f, 1f, -0.06f);
        private static readonly Vector3 PosicaoHelice = new Vector3(0f, -0.54f, 0.98f);
        private static readonly Vector3 PosicaoEscape = new Vector3(0.24f, 0.94f, 0.20f);
        private const float InclinacaoRoda = 14f;

        [MenuItem("Jogo/Montar navegação", priority = 49)]
        public static void Montar()
        {
            AssetDatabase.Refresh();
            ImportarPacotesKayKit.GarantirImportados();
            MontarEstacoes.GarantirPasta(PastaPrefabs);
            // Madeira e corda são as da jangada, já aprovadas e sem instancing: a jangada tem um leme e um motor só.
            Material madeira = Carregar(CaminhoMadeira, false), corda = Carregar(CaminhoCorda, false), metal = Carregar(CaminhoMetal);

            Salvar("leme", raiz =>
            {
                Parte("LemeBase", "Base", raiz, Vector3.zero, Quaternion.identity, madeira, corda);
                Parte("LemeRoda", "Roda", raiz, PosicaoRoda, Quaternion.Euler(InclinacaoRoda, 0f, 0f), madeira);
            }, new Vector3(0f, 0.6f, 0.08f), new Vector3(0.6f, 1.2f, 0.6f), LimiteLeme);

            Salvar("motor", raiz =>
            {
                Parte("MotorBase", "Base", raiz, Vector3.zero, Quaternion.identity, madeira, metal);
                Parte("MotorHelice", "Helice", raiz, PosicaoHelice, Quaternion.identity, metal);
                var escape = new GameObject("Escape").transform;
                escape.SetParent(raiz, false);
                escape.localPosition = PosicaoEscape;
            }, new Vector3(0f, 0.45f, 0.45f), new Vector3(0.7f, 0.9f, 0.7f), LimiteMotor);

            Salvar("tanque_combustivel", raiz => Barril(raiz, 0.62f),
                new Vector3(0f, 0.4f, 0f), new Vector3(0.6f, 0.8f, 0.6f), int.MaxValue);

            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} 3 prefabs montados e conferidos em {PastaPrefabs}");
        }

        private static Material Carregar(string caminho, bool comInstancing = true)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (material == null || material.shader.name != "Jogo/Toon" || (comInstancing && !material.enableInstancing))
                throw new InvalidOperationException($"{Marca} {caminho} precisa existir e ser Jogo/Toon" +
                    (comInstancing ? ", com GPU Instancing." : "."));
            return material;
        }

        /// <summary>Um FBX do script, com um material por parte da malha, na mesma ordem em que o Blender exporta.</summary>
        private static void Parte(string fbx, string nome, Transform pai, Vector3 posicao, Quaternion giro, params Material[] materiais)
        {
            GameObject modelo = Importar(PastaModelos + fbx + ".fbx");
            // A peça que gira fica dentro de um objeto com a pose certa: o giro em Z não mexe nos eixos do FBX.
            var suporte = new GameObject(nome).transform;
            suporte.SetParent(pai, false);
            suporte.localPosition = posicao;
            suporte.localRotation = giro;
            GameObject objeto = Object.Instantiate(modelo, suporte, false);
            objeto.name = "Malha";
            foreach (Collider c in objeto.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            MeshRenderer[] desenhos = objeto.GetComponentsInChildren<MeshRenderer>(true);
            if (desenhos.Length != 1) throw new InvalidOperationException($"{Marca} {fbx}: esperava 1 malha, achei {desenhos.Length}");
            int partes = desenhos[0].GetComponent<MeshFilter>().sharedMesh.subMeshCount;
            if (partes != materiais.Length)
                throw new InvalidOperationException($"{Marca} {fbx}: {partes} partes na malha para {materiais.Length} materiais");
            desenhos[0].sharedMaterials = materiais;
            desenhos[0].shadowCastingMode = ShadowCastingMode.On;
        }

        private static GameObject Importar(string caminho)
        {
            var importador = AssetImporter.GetAtPath(caminho) as ModelImporter;
            if (importador == null)
                throw new InvalidOperationException($"{Marca} Falta {caminho}: rode ferramentas/blender/modelar_navegacao.py no Blender.");
            if (importador.materialImportMode != ModelImporterMaterialImportMode.None || importador.importCameras ||
                importador.importLights || importador.animationType != ModelImporterAnimationType.None || importador.addCollider ||
                importador.importTangents != ModelImporterTangents.CalculateMikk)
            {
                importador.materialImportMode = ModelImporterMaterialImportMode.None;
                importador.importTangents = ModelImporterTangents.CalculateMikk;
                importador.importCameras = importador.importLights = importador.addCollider = false;
                importador.animationType = ModelImporterAnimationType.None;
                importador.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
        }

        private static void Barril(Transform raiz, float lado)
        {
            GameObject objeto = Object.Instantiate(ImportarPacotesKayKit.CarregarFbx(PacoteKayKit.ResourceBits, "Fuel_A_Barrel"), raiz, false);
            objeto.name = "Barril";
            ImportarPacotesKayKit.AplicarMaterial(objeto, Carregar(ImportarPacotesKayKit.CaminhoMatItens));
            foreach (Collider c in objeto.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            Bounds b = Limites(objeto);
            objeto.transform.localScale *= lado / Mathf.Max(b.size.x, b.size.z);
            b = Limites(objeto);
            objeto.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
        }

        private static void Salvar(string nome, Action<Transform> montar, Vector3 centro, Vector3 tamanho, int limite)
        {
            var raiz = new GameObject("Estacao " + nome);
            try
            {
                montar(raiz.transform);
                var caixa = raiz.AddComponent<BoxCollider>();
                caixa.center = centro;
                caixa.size = tamanho;

                int triangulos = 0;
                var materiais = new List<string>();
                foreach (MeshFilter filtro in raiz.GetComponentsInChildren<MeshFilter>(true))
                {
                    Mesh malha = filtro.sharedMesh;
                    for (int s = 0; s < malha.subMeshCount; s++) triangulos += (int)malha.GetIndexCount(s) / 3;
                    foreach (Material m in filtro.GetComponent<MeshRenderer>().sharedMaterials)
                    {
                        if (m == null || m.shader.name != "Jogo/Toon")
                            throw new InvalidOperationException($"{Marca} {nome}: material errado em {filtro.name}");
                        if (!materiais.Contains(m.name)) materiais.Add(m.name);
                    }
                }
                if (triangulos == 0 || triangulos > limite)
                    throw new InvalidOperationException($"{Marca} {nome}: {triangulos} triângulos (limite {limite})");
                if (materiais.Count > 2) throw new InvalidOperationException($"{Marca} {nome}: {materiais.Count} materiais (máximo 2)");

                Bounds b = Limites(raiz);
                if (PrefabUtility.SaveAsPrefabAsset(raiz, PastaPrefabs + "/" + nome + ".prefab") == null)
                    throw new InvalidOperationException($"{Marca} não gravou {nome}.prefab");
                Debug.Log($"{Marca} {nome}: X {b.min.x:0.00} a {b.max.x:0.00}, Y {b.min.y:0.00} a {b.max.y:0.00}, " +
                          $"Z {b.min.z:0.00} a {b.max.z:0.00} m; {triangulos} triângulos; {string.Join(", ", materiais)}");
            }
            finally
            {
                Object.DestroyImmediate(raiz);
            }
        }

        private static Bounds Limites(GameObject objeto)
        {
            Renderer[] desenhos = objeto.GetComponentsInChildren<Renderer>(true);
            Bounds b = desenhos[0].bounds;
            foreach (Renderer d in desenhos) b.Encapsulate(d.bounds);
            return b;
        }
    }
}
