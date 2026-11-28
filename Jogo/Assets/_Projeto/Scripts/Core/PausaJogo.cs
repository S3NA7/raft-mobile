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
        private static bool pausaMenu;
        private static bool semFoco;
        private static bool suspenso;
        private static bool aguardaMenuRetomada;

        public static bool EmSegundoPlano => semFoco || suspenso;

        /// <summary>
        /// A HUD deve abrir o menu de pausa ao retornar e só então chamar ConfirmarMenuRetomada.
        /// Consultar a propriedade também atende uma HUD criada depois da perda de foco.
        /// </summary>
        public static bool MenuRetomadaPendente => aguardaMenuRetomada && !EmSegundoPlano;

        /// <summary>Avisa quem precisar (áudio, depois) quando a pausa liga ou desliga.</summary>
        public static event Action<bool> Mudou;

        public static void Definir(bool pausar)
        {
            pausaMenu = pausar;
            Atualizar();
        }

        /// <summary>Devolve true somente na entrada em segundo plano, para salvar uma vez.</summary>
        public static bool DefinirFoco(bool temFoco)
        {
            bool estavaEmSegundoPlano = EmSegundoPlano;
            semFoco = !temFoco;
            return AtualizarAplicacao(estavaEmSegundoPlano);
        }

        /// <summary>Foco e suspensão são independentes: ambos precisam voltar antes da retomada.</summary>
        public static bool DefinirSuspensao(bool pausado)
        {
            bool estavaEmSegundoPlano = EmSegundoPlano;
            suspenso = pausado;
            return AtualizarAplicacao(estavaEmSegundoPlano);
        }

        private static bool AtualizarAplicacao(bool estavaEmSegundoPlano)
        {
            bool entrou = !estavaEmSegundoPlano && EmSegundoPlano;
            if (entrou) aguardaMenuRetomada = true;
            Atualizar();
            return entrou;
        }

        /// <summary>
        /// Chamar apenas depois de a HUD mostrar o menu. Mantém a pausa do menu até o jogador
        /// escolher continuar; Definir(false), sozinho, não pode liberar a pausa de segundo plano.
        /// </summary>
        public static void ConfirmarMenuRetomada()
        {
            if (!MenuRetomadaPendente) return;
            pausaMenu = true;
            aguardaMenuRetomada = false;
            Atualizar();
        }

        /// <summary>Limpa os motivos de pausa ao encerrar ou substituir a partida.</summary>
        public static void EncerrarPartida()
        {
            pausaMenu = semFoco = suspenso = aguardaMenuRetomada = false;
            Atualizar();
        }

        private static void Atualizar()
        {
            bool pausar = pausaMenu || EmSegundoPlano || aguardaMenuRetomada;
            Time.timeScale = pausar ? 0f : 1f;
            if (pausar == Pausado) return;
            Pausado = pausar;
            Mudou?.Invoke(pausar);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            Pausado = false;
            pausaMenu = semFoco = suspenso = aguardaMenuRetomada = false;
            Mudou = null;
            Time.timeScale = 1f;
        }
    }
}
