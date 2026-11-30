using System.IO;
using Jogo.Qualidade;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Mede o lixo de memória por quadro (C0-12): roda o <see cref="MedidorLixo"/> na cena de estresse
    /// com o Profiler do Unity gravando e, no fim, o <see cref="AnalisadorProfiler"/> diz qual função
    /// criou o lixo (relatório em Jogo\Logs\lixo-por-quadro.txt).
    /// - No editor: menu Jogo > Medir lixo de memória por quadro.
    /// - Pelo terminal: ferramentas\medir-lixo.ps1.
    /// </summary>
    [InitializeOnLoad]
    public static class MedidorLixoAutomatico
    {
        private const string ChaveAtivo = "Jogo.MedirLixo.Ativo";
        private const long LimitePico = 8 * 1024;

        // Entrar no Play recarrega os scripts: a inscrição é refeita a cada recarga.
        static MedidorLixoAutomatico()
        {
            ExecutorNoPlay.AntesDeFinalizar += AoTerminar;
            EditorApplication.playModeStateChanged += AoMudarModo;
            MedidorLixo.VaiMedir += AnalisadorProfiler.Limpar;
        }

        /// <summary>
        /// O Profiler só liga com o jogo já no Play. Ligado antes, ele ficava ativo durante a recarga dos scripts, e o
        /// Unity 6000.3.29f1 chegou a cair ali, em scripting_invoke_profiler_begin, antes de o jogo começar (30/11/2026).
        /// </summary>
        private static void AoMudarModo(PlayModeStateChange estado)
        {
            if (estado == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ChaveAtivo, false)) AnalisadorProfiler.Ligar();
        }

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
            SessionState.SetBool(ChaveAtivo, true);
            ExecutorNoPlay.Iniciar(MontarCenaEstresse.CaminhoCena, typeof(MedidorLixo), sairNoFim, 300f);
        }

        private static void AoTerminar(bool deuCerto)
        {
            if (!SessionState.GetBool(ChaveAtivo, false)) return;
            SessionState.SetBool(ChaveAtivo, false);
            AnalisadorProfiler.Desligar();
            if (!deuCerto) return;

            string atribuicao = AnalisadorProfiler.Relatorio(LimitePico);
            if (AnalisadorProfiler.ComPilhas) atribuicao += AnalisadorProfiler.RelatorioPilhas();
            File.AppendAllText(MedidorLixo.CaminhoRelatorio, atribuicao);
            foreach (string linha in atribuicao.Split('\n'))
            {
                if (linha.Trim().Length > 0) Debug.Log("[MedidorLixo] " + linha.TrimEnd());
            }
        }
    }
}
