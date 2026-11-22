using System;
using Jogo.Qualidade;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Roda uma <see cref="TarefaDePlay"/> (fotógrafo, medidor de lixo...): abre a cena, entra no Play,
    /// cria a tarefa, espera ela terminar e sai do Play. Pelo terminal (sairNoFim) fecha o Unity com
    /// 0 (deu certo) ou 1 (falhou), e nunca fica preso: passou do limite, fecha com erro.
    /// Entrar no Play recarrega os scripts; por isso o pedido fica guardado no SessionState.
    /// </summary>
    [InitializeOnLoad]
    public static class ExecutorNoPlay
    {
        private const string ChaveTarefa = "Jogo.ExecutorNoPlay.Tarefa";
        private const string ChaveSair = "Jogo.ExecutorNoPlay.Sair";
        private const string ChaveInicio = "Jogo.ExecutorNoPlay.Inicio";
        private const string ChaveLimite = "Jogo.ExecutorNoPlay.Limite";
        private const string Marca = "[ExecutorNoPlay]";

        /// <summary>
        /// Chamado quando a tarefa termina, ainda no Play (ex.: ler o Profiler). Quem usa precisa se
        /// inscrever de novo a cada recarga dos scripts ([InitializeOnLoad]).
        /// </summary>
        public static event Action<bool> AntesDeFinalizar;

        static ExecutorNoPlay()
        {
            EditorApplication.playModeStateChanged += AoMudarModo;
            EditorApplication.update += VigiarTempo;
        }

        /// <param name="cena">Caminho da cena (ex.: Assets/_Projeto/Cenas/Estresse.unity).</param>
        /// <param name="tarefa">Tipo da tarefa (classe que herda de TarefaDePlay).</param>
        /// <param name="sairNoFim">true pelo terminal: fecha o Unity no fim.</param>
        /// <param name="limiteSegundos">Tempo máximo antes de desistir (só pelo terminal).</param>
        public static void Iniciar(string cena, Type tarefa, bool sairNoFim, float limiteSegundos)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(cena) == null)
            {
                Finalizar(false, $"a cena {cena} não existe", sairNoFim);
                return;
            }
            EditorSceneManager.OpenScene(cena, OpenSceneMode.Single);
            SessionState.SetString(ChaveTarefa, tarefa.AssemblyQualifiedName);
            SessionState.SetBool(ChaveSair, sairNoFim);
            SessionState.SetFloat(ChaveInicio, (float)EditorApplication.timeSinceStartup);
            SessionState.SetFloat(ChaveLimite, limiteSegundos);
            Debug.Log($"{Marca} Entrando no Play para: {tarefa.Name}");
            EditorApplication.EnterPlaymode();
        }

        private static void AoMudarModo(PlayModeStateChange estado)
        {
            if (estado != PlayModeStateChange.EnteredPlayMode) return;
            string nomeTipo = SessionState.GetString(ChaveTarefa, "");
            if (string.IsNullOrEmpty(nomeTipo)) return;
            SessionState.EraseString(ChaveTarefa);

            Type tipo = Type.GetType(nomeTipo);
            if (tipo == null || !typeof(TarefaDePlay).IsAssignableFrom(tipo))
            {
                Finalizar(false, $"tarefa desconhecida: {nomeTipo}", SessionState.GetBool(ChaveSair, false));
                return;
            }
            var tarefa = (TarefaDePlay)new GameObject(tipo.Name).AddComponent(tipo);
            tarefa.AoTerminar = (deuCerto, mensagem) => Finalizar(deuCerto, mensagem, SessionState.GetBool(ChaveSair, false));
        }

        private static void Finalizar(bool deuCerto, string mensagem, bool sairNoFim)
        {
            try { AntesDeFinalizar?.Invoke(deuCerto); }
            catch (Exception erro) { Debug.LogError($"{Marca} ERRO no passo final: {erro}"); }

            if (deuCerto) Debug.Log($"{Marca} Terminou: {mensagem}");
            else Debug.LogError($"{Marca} ERRO: {mensagem}");
            SessionState.SetBool(ChaveSair, false);
            SessionState.SetFloat(ChaveInicio, 0f);

            if (sairNoFim) EditorApplication.Exit(deuCerto ? 0 : 1);
            else if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        }

        private static void VigiarTempo()
        {
            if (!SessionState.GetBool(ChaveSair, false)) return;
            float inicio = SessionState.GetFloat(ChaveInicio, 0f);
            float limite = SessionState.GetFloat(ChaveLimite, 300f);
            if (inicio <= 0f || EditorApplication.timeSinceStartup - inicio < limite) return;
            Debug.LogError($"{Marca} ERRO: passou de {limite:0} s sem terminar.");
            EditorApplication.Exit(1);
        }
    }
}
