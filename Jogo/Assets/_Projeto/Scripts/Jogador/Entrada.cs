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
        /// <summary>Botão Pular mantido apertado (mergulho: subir enquanto segura). Pular = só o quadro do toque.</summary>
        public static bool PularSegurando;
        // Nomes antigos continuam como ponte para a HUD e a animação da mão.
        public static bool AcaoPrincipalSegurando;
        public static bool AcaoPrincipalApertou;
        public static bool AcaoPrincipalSoltou;
        public static bool GanchoSegurando { get => AcaoPrincipalSegurando; set => AcaoPrincipalSegurando = value; }
        public static bool GanchoApertou { get => AcaoPrincipalApertou; set => AcaoPrincipalApertou = value; }
        public static bool GanchoSoltou { get => AcaoPrincipalSoltou; set => AcaoPrincipalSoltou = value; }
        public static bool AcaoBloqueada => Bloqueado || BloqueadoDepuracao || Jogo.Core.PausaJogo.Pausado;
        private static EstadoAcaoPrincipal ciclo = new EstadoAcaoPrincipal();
        public static void CancelarAcaoPrincipal()
        {
            ciclo.Cancelar(); AcaoPrincipalSegurando = AcaoPrincipalApertou = AcaoPrincipalSoltou = false;
        }
        public static void AtualizarAcaoPrincipal(bool pressionado)
        {
            ciclo.Atualizar(pressionado, AcaoBloqueada);
            AcaoPrincipalSegurando = ciclo.Segurando; AcaoPrincipalApertou = ciclo.Apertou; AcaoPrincipalSoltou = ciclo.Soltou;
        }
        public static bool Interagir;
        public static bool Atacar;

        /// <summary>Modo construção: o botão principal confirma a peça em vez de usar a ferramenta (V1-02).</summary>
        public static bool ModoConstrucao;
        /// <summary>O botão principal foi tocado neste quadro, no modo construção.</summary>
        public static bool ConfirmarConstrucao;

        /// <summary>true enquanto um menu está aberto: o jogador fica parado.</summary>
        public static bool Bloqueado;

        /// <summary>Menu de depuração aberto (separado do Bloqueado da HUD, para um não apagar o outro).</summary>
        public static bool BloqueadoDepuracao;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            ciclo = new EstadoAcaoPrincipal();
            Mover = Vector2.zero;
            Olhar = Vector2.zero;
            Pular = PularSegurando = GanchoSegurando = GanchoApertou = GanchoSoltou = Interagir = Atacar = Bloqueado = BloqueadoDepuracao = ModoConstrucao = ConfirmarConstrucao = false;
        }
    }
}
