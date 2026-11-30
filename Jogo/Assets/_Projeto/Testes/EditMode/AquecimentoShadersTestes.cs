using System.Collections.Generic;
using Jogo.Ferramentas;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>A8-09: a lista de aquecimento existe, cobre os shaders principais e não leva nada do editor.</summary>
    public class AquecimentoShadersTestes
    {
        private static Dictionary<string, int> Ler()
        {
            var lista = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(RegistradorVariantes.Caminho);
            Assert.IsNotNull(lista, "grave com JOGO_GRAVAR_VARIANTES=1 nas provas (fotografar, fotografar-ilha, provar-navio)");
            var porShader = new Dictionary<string, int>();
            SerializedProperty shaders = new SerializedObject(lista).FindProperty("m_Shaders");
            for (int i = 0; i < shaders.arraySize; i++)
            {
                SerializedProperty par = shaders.GetArrayElementAtIndex(i);
                var shader = par.FindPropertyRelative("first").objectReferenceValue as Shader;
                Assert.IsTrue(RegistradorVariantes.ShaderDoJogo(shader), "shader estranho na lista: " + (shader != null ? shader.name : "nulo"));
                porShader[shader.name] = par.FindPropertyRelative("second.variants").arraySize;
            }
            return porShader;
        }

        [TestCase("Jogo/Toon")]
        [TestCase("Jogo/Oceano")]
        [TestCase("Jogo/Lava")]
        [TestCase("Jogo/FundoSubmerso")]
        [TestCase("Jogo/LinhaDagua")]
        public void ListaCobreOShader(string nome)
        {
            Dictionary<string, int> lista = Ler();
            Assert.IsTrue(lista.TryGetValue(nome, out int quantas) && quantas > 0, nome + " fora da lista de aquecimento");
        }

        [Test]
        public void ListaCabeNoCarregamento()
        {
            int total = 0;
            foreach (int quantas in Ler().Values) total += quantas;
            Debug.Log($"[AquecimentoShadersTestes] {total} variantes na lista");
            Assert.That(total, Is.InRange(10, 600), "lista vazia ou grande demais para o carregamento no celular");
        }
    }
}
