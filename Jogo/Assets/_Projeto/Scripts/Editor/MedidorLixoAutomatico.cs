using Jogo.Qualidade;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Mede o lixo de memória por quadro (C0-12) rodando o <see cref="MedidorLixo"/> na cena de estresse.
    /// - No editor: menu Jogo > Medir lixo de memória por quadro.
    /// - Pelo terminal: ferramentas\medir-lixo.ps1.
    /// </summary>
    public static class MedidorLixoAutomatico
    {
        [MenuItem("Jogo/Medir lixo de memória por quadro", priority = 24)]
        public static void MedirMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Iniciar(sairNoFim: false);
        }

        public static void MedirPeloTerminal() => Iniciar(sairNoFim: true);

        private static void Iniciar(bool sairNoFim)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MontarCenaEstresse.CaminhoCena) == null) MontarCenaEstresse.Montar();
            ExecutorNoPlay.Iniciar(MontarCenaEstresse.CaminhoCena, typeof(MedidorLixo), sairNoFim, 600f);
        }
    }
}
