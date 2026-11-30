using System;
using UnityEngine.Profiling;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Conta quantas alocações de lixo (GC) uma ação faz na thread atual, do mesmo jeito que o
    /// "AllocatingGCMemory" dos testes do Unity. Só funciona no editor (a marca GC.Alloc não existe no APK final).
    ///
    /// NÃO use GC.GetAllocatedBytesForCurrentThread: no Mono do Unity ele devolve sempre 0. Em 30/11/2026, com
    /// 100 KB alocados de propósito, ele viu 0 B, e os testes de "0 de lixo" que o usavam não mediam nada.
    /// </summary>
    public static class ContadorLixo
    {
        /// <summary>
        /// Mede a mesma ação várias vezes seguidas. Na primeira, o Mono do editor pode alocar ao compilar o código (no
        /// celular o código já vem compilado); lixo de verdade continua aparecendo em todas.
        /// </summary>
        public static int[] Repetir(Action acao, int vezes = 5)
        {
            var medidas = new int[vezes];
            for (int i = 0; i < vezes; i++) medidas[i] = Alocacoes(acao);
            return medidas;
        }

        public static int Alocacoes(Action acao)
        {
            Recorder gravador = Recorder.Get("GC.Alloc");
            if (!gravador.isValid) throw new InvalidOperationException("a marca GC.Alloc não existe aqui: não dá para medir");
            gravador.enabled = false; // descarta o que foi contado antes (a criação do próprio gravador, por exemplo)
            gravador.FilterToCurrentThread();
            gravador.enabled = true;
            try
            {
                acao();
            }
            finally
            {
                gravador.enabled = false;
                gravador.CollectFromAllThreads();
            }
            return gravador.sampleBlockCount;
        }
    }
}
