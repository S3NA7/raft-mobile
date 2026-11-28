using Jogo.Interacao;
using Jogo.Mundo;
using Jogo.Puzzles;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jogo.Testes
{
    /// <summary>
    /// M1-04: nas 4 cenas de ilha, nada que o jogador precise achar (interagíveis, gatilhos, puzzles,
    /// colecionáveis) vai para a camada "Detalhe", que a câmera corta de longe.
    /// </summary>
    public class CamadaDetalheTestes
    {
        private static readonly string[] Cenas =
        {
            "Assets/_Projeto/Cenas/Ilha_Savana.unity",
            "Assets/_Projeto/Cenas/Ilha_Caverna.unity",
            "Assets/_Projeto/Cenas/Ilha_Pirata.unity",
            "Assets/_Projeto/Cenas/Ilha_Vulcao.unity",
        };

        [Test]
        public void NadaQueOJogadorPrecisaAcharSomeDeLonge([ValueSource(nameof(Cenas))] string caminho)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(caminho) == null) Assert.Ignore("cena ainda não montada: " + caminho);
            Scene cena = EditorSceneManager.OpenScene(caminho, OpenSceneMode.Additive);
            try
            {
                int importantes = 0, detalhes = 0, erradas = 0;
                string exemplo = null;
                foreach (GameObject raiz in cena.GetRootGameObjects())
                {
                    foreach (MeshFilter mf in raiz.GetComponentsInChildren<MeshFilter>(true))
                    {
                        bool importante = mf.GetComponentInParent<IInteragivel>(true) != null
                            || mf.GetComponentInParent<Gatilho>(true) != null
                            || mf.GetComponentInParent<ControladorPuzzle>(true) != null
                            || mf.GetComponentInParent<Colecionavel>(true) != null;
                        bool detalhe = RaizIlha.EhDetalhe(mf);
                        if (detalhe) detalhes++;
                        if (!importante) continue;
                        importantes++;
                        if (detalhe) { erradas++; exemplo ??= mf.name; }
                    }
                }
                Assert.Greater(importantes, 0, "a cena deveria ter peças interativas");
                Assert.AreEqual(0, erradas, $"peça interativa na camada Detalhe (ex.: {exemplo})");
                TestContext.WriteLine($"{caminho}: {importantes} malhas interativas protegidas, {detalhes} peças pequenas cortadas de longe");
            }
            finally
            {
                EditorSceneManager.CloseScene(cena, true);
            }
        }
    }
}
