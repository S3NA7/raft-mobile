using Jogo.Qualidade;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Jogo.Ferramentas
{
    /// <summary>Executa a C0-13 na cena de estresse, que não usa o save do jogador.</summary>
    public static class TesteViagemAutomatico
    {
        [MenuItem("Jogo/Testar viagem de 10 km", priority = 25)]
        public static void RodarMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            PrepararCena();
            ExecutorNoPlay.Iniciar(MontarCenaEstresse.CaminhoCena, typeof(TesteViagem), false, 300f);
        }

        /// <summary>Usar com -executeMethod e sem -quit; o executor fecha com código 0 ou 1.</summary>
        public static void RodarPeloTerminal()
        {
            PrepararCena();
            ExecutorNoPlay.Iniciar(MontarCenaEstresse.CaminhoCena, typeof(TesteViagem), true, 300f);
        }

        private static void PrepararCena()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MontarCenaEstresse.CaminhoCena) == null)
                MontarCenaEstresse.Montar();
        }
    }
}
