using UnityEngine;

namespace Jogo.Jogador
{
    /// <summary>
    /// Os comandos do quadro atual, já juntando toque (celular) e teclado/mouse (PC).
    /// Quem preenche é o <see cref="EntradaJogador"/>; o resto do jogo só lê daqui.
    /// </summary>
    public static class Entrada
    {
        public static Vector2 Mover;
        /// <summary>Quanto girar a visão neste quadro, em graus (x = lados, y = cima/baixo).</summary>
        public static Vector2 Olhar;
        public static bool Pular;
        public static bool GanchoSegurando;
        public static bool GanchoApertou;
        public static bool GanchoSoltou;
        public static bool Interagir;
        public static bool Atacar;

        /// <summary>true enquanto um menu está aberto: o jogador fica parado.</summary>
        public static bool Bloqueado;

        /// <summary>Menu de depuração aberto (separado do Bloqueado da HUD, para um não apagar o outro).</summary>
        public static bool BloqueadoDepuracao;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            Mover = Vector2.zero;
            Olhar = Vector2.zero;
            Pular = GanchoSegurando = GanchoApertou = GanchoSoltou = Interagir = Atacar = Bloqueado = BloqueadoDepuracao = false;
        }
    }
}
