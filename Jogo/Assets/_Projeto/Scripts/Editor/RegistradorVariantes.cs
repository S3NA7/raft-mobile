using System;
using System.IO;
using System.Reflection;
using Jogo.Qualidade;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// A8-09: no fim de uma prova no Play, junta na lista de aquecimento (Resources/Aquecimento/VariantesJogo) as
    /// variantes de shader que o jogo acabou de usar. Só grava quando a variável JOGO_GRAVAR_VARIANTES vale 1
    /// (fotografar.ps1, fotografar-ilha.ps1 e provar-navio.ps1, um perfil de cada vez). Nunca apaga o que já tinha.
    /// </summary>
    [InitializeOnLoad]
    public static class RegistradorVariantes
    {
        public const string Caminho = "Assets/_Projeto/Resources/" + AquecimentoShaders.CaminhoResources + ".shadervariants";
        private const string Temporario = "Assets/_Projeto/Resources/Aquecimento/_sessao.shadervariants";
        private const string Marca = "[RegistradorVariantes]";

        // Palavras-chave que só existem no editor ou em recursos que o jogo não usa.
        private static readonly string[] Recusadas =
        {
            "EDITOR_VISUALIZATION", "DEBUG_DISPLAY", "STEREO_INSTANCING_ON", "STEREO_MULTIVIEW_ON",
            "UNITY_SINGLE_PASS_STEREO", "SCENESELECTIONPASS", "SCENEPICKINGPASS",
        };

        static RegistradorVariantes()
        {
            ExecutorNoPlay.AntesDeFinalizar -= AoTerminar;
            ExecutorNoPlay.AntesDeFinalizar += AoTerminar;
        }

        private static void AoTerminar(bool deuCerto)
        {
            if (Environment.GetEnvironmentVariable("JOGO_GRAVAR_VARIANTES") != "1") return;
            if (!deuCerto) { Debug.LogWarning($"{Marca} a prova falhou: variantes desta sessão não foram gravadas."); return; }
            JuntarSessao();
        }

        /// <summary>Junta as variantes desta sessão do editor na lista de aquecimento.</summary>
        public static void JuntarSessao()
        {
            MethodInfo salvar = typeof(ShaderUtil).GetMethod("SaveCurrentShaderVariantCollection",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (salvar == null) { Debug.LogWarning($"{Marca} esta versão do Unity não tem SaveCurrentShaderVariantCollection."); return; }

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(Path.Combine(Application.dataPath, "..", Caminho))));
            AssetDatabase.Refresh();
            salvar.Invoke(null, new object[] { Temporario });
            AssetDatabase.ImportAsset(Temporario, ImportAssetOptions.ForceSynchronousImport);
            var sessao = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(Temporario);
            if (sessao == null) { Debug.LogWarning($"{Marca} o Unity não gravou as variantes da sessão."); return; }

            var lista = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(Caminho);
            if (lista == null)
            {
                lista = new ShaderVariantCollection();
                AssetDatabase.CreateAsset(lista, Caminho);
            }
            int antes = lista.variantCount, recusadas = 0;
            // A API não deixa percorrer a coleção: lê pelo asset serializado.
            SerializedProperty shaders = new SerializedObject(sessao).FindProperty("m_Shaders");
            for (int i = 0; i < shaders.arraySize; i++)
            {
                SerializedProperty par = shaders.GetArrayElementAtIndex(i);
                var shader = par.FindPropertyRelative("first").objectReferenceValue as Shader;
                if (!ShaderDoJogo(shader)) continue;
                SerializedProperty variantes = par.FindPropertyRelative("second.variants");
                for (int v = 0; v < variantes.arraySize; v++)
                {
                    SerializedProperty variante = variantes.GetArrayElementAtIndex(v);
                    string[] palavras = variante.FindPropertyRelative("keywords").stringValue
                        .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (Array.Exists(palavras, p => Array.IndexOf(Recusadas, p) >= 0)) { recusadas++; continue; }
                    try
                    {
                        lista.Add(new ShaderVariantCollection.ShaderVariant(shader,
                            (PassType)variante.FindPropertyRelative("passType").intValue, palavras));
                    }
                    catch (ArgumentException) { recusadas++; } // passe ou palavra-chave que não existe neste shader
                }
            }
            EditorUtility.SetDirty(lista);
            AssetDatabase.DeleteAsset(Temporario);
            AssetDatabase.SaveAssets();
            Debug.Log($"{Marca} lista de aquecimento: {antes} → {lista.variantCount} variantes de {lista.shaderCount} shaders ({recusadas} recusadas).");
        }

        /// <summary>Shaders nossos e os do URP usados por partículas e interface; nada interno do editor.</summary>
        public static bool ShaderDoJogo(Shader shader)
        {
            if (shader == null || shader.name.StartsWith("Hidden/", StringComparison.Ordinal)) return false;
            string caminho = AssetDatabase.GetAssetPath(shader);
            return caminho.StartsWith("Assets/", StringComparison.Ordinal)
                || caminho.StartsWith("Packages/com.unity.render-pipelines.universal/Shaders/", StringComparison.Ordinal);
        }
    }
}
