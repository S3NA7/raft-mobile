using Jogo.Core;
using Jogo.Puzzles;
using UnityEngine;

namespace Jogo.Mundo.Vulcao
{
    /// <summary>
    /// Recompensa de puzzle que exibe um aviso localizado curto na primeira resolução
    /// (ex.: todas as válvulas fechadas ou portal dos selos aberto), sem repetir ao recarregar o save.
    /// </summary>
    public class RecompensaAvisoVulcao : RecompensaPuzzle
    {
        [SerializeField] private string chaveAviso = "";

        public override void Executar(string idPuzzle, Vector3 origem)
        {
            if (!string.IsNullOrEmpty(chaveAviso))
                Partida.Instancia?.Avisar(Textos.T(chaveAviso));
        }

        public override void AplicarEstadoResolvido()
        {
            // Aviso é apenas momentâneo ao resolver pela primeira vez.
        }
    }
}
