using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// P9-02: habilita Read/Write (isReadable = true) apenas nos modelos FBX usados pelas peças
    /// estáticas da jangada (fundações, paredes, pilares e flutuadores), requisito do Unity para
    /// <see cref="Mesh.CombineMeshes"/> funcionar nos builds Android (IL2CPP).
    ///
    /// Funciona pelo menu do editor e em batchmode, sem diálogos.
    /// </summary>
    public static class PrepararMalhasJangada
    {
        private const string Marca = "[PrepararMalhasJangada]";
        private static readonly string[] PastasPrefabs =
        {
            "Assets/_Projeto/Resources/Modelos/Jangada",
            "Assets/_Projeto/Resources/Modelos/Flutuadores",
        };
        private const string PrefabFundacaoReserva = "Assets/_Projeto/Prefabs/Fundacao.prefab";

        [MenuItem("Jogo/Preparar malhas da jangada (leitura para combinação)", priority = 53)]
        public static void Preparar()
        {
            var caminhosModelos = new HashSet<string>();

            foreach (string pasta in PastasPrefabs)
            {
                if (!AssetDatabase.IsValidFolder(pasta)) continue;
                foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { pasta }))
                {
                    ColetarModelosDoPrefab(AssetDatabase.GUIDToAssetPath(guid), caminhosModelos);
                }
            }
            ColetarModelosDoPrefab(PrefabFundacaoReserva, caminhosModelos);

            int atualizados = 0;
            int jaProntos = 0;
            var listaAtualizados = new List<string>();

            foreach (string caminho in caminhosModelos)
            {
                var importador = AssetImporter.GetAtPath(caminho) as ModelImporter;
                if (importador == null) continue;

                if (!importador.isReadable)
                {
                    importador.isReadable = true;
                    importador.SaveAndReimport();
                    atualizados++;
                    listaAtualizados.Add(caminho);
                }
                else
                {
                    jaProntos++;
                }
            }

            if (atualizados > 0) AssetDatabase.SaveAssets();

            string detalhe = listaAtualizados.Count > 0 ? " (" + string.Join(", ", listaAtualizados) + ")" : "";
            Debug.Log($"{Marca} Modelos conferidos: {caminhosModelos.Count} | atualizados para isReadable=true: {atualizados} | já prontos: {jaProntos}{detalhe}");
        }

        private static void ColetarModelosDoPrefab(string caminhoPrefab, HashSet<string> destino)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoPrefab);
            if (prefab == null) return;

            foreach (MeshFilter filtro in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filtro == null || filtro.sharedMesh == null) continue;
                string caminhoMalha = AssetDatabase.GetAssetPath(filtro.sharedMesh);
                if (string.IsNullOrEmpty(caminhoMalha)) continue;
                if (AssetImporter.GetAtPath(caminhoMalha) is ModelImporter)
                {
                    destino.Add(caminhoMalha);
                }
            }
        }
    }
}
