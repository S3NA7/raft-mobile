using System;
using System.IO;
using UnityEngine;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Uma tarefa automática que roda com o jogo no Play, dentro do editor (fotógrafo, medidor de
    /// lixo...). Quem cria e espera o fim é o Editor/ExecutorNoPlay.cs, pelo menu ou pelo terminal.
    /// A tarefa faz o trabalho e chama <see cref="Terminar"/> uma vez.
    /// </summary>
    public abstract class TarefaDePlay : MonoBehaviour
    {
        /// <summary>Chamado no fim: (deu certo, mensagem para o log).</summary>
        public Action<bool, string> AoTerminar { get; set; }

        private bool terminou;

        /// <summary>Pasta Logs do projeto (relatórios das tarefas).</summary>
        protected static string PastaLogs => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));

        /// <summary>Pasta Capturas na raiz do repositório (fora do Git).</summary>
        protected static string PastaCapturas => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Capturas"));

        protected void Terminar(bool deuCerto, string mensagem)
        {
            if (terminou) return;
            terminou = true;
            AoTerminar?.Invoke(deuCerto, mensagem);
        }
    }
}
