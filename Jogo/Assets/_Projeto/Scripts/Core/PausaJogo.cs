using System;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>
    /// Pausa real do jogo (E1a, GDD 0.1): para o tempo do jogo (Time.timeScale = 0), então fome, sede,
    /// tubarão, ondas, flutuação e save automático param juntos. A interface anima com o tempo real
    /// (unscaled), então menus continuam respondendo.
    /// </summary>
    public static class PausaJogo
    {
        public static bool Pausado { get; private set; }

        /// <summary>Avisa quem precisar (áudio, depois) quando a pausa liga ou desliga.</summary>
        public static event Action<bool> Mudou;

        public static void Definir(bool pausar)
        {
            if (pausar == Pausado) return;
            Pausado = pausar;
            Time.timeScale = pausar ? 0f : 1f;
            Mudou?.Invoke(pausar);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            Pausado = false;
            Mudou = null;
            Time.timeScale = 1f;
        }
    }
}
