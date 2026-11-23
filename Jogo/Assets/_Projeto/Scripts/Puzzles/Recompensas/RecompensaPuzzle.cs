using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>
    /// Base para recompensas disparadas pelo <see cref="ControladorPuzzle"/> ao resolver um puzzle (GDD seção 8.2).
    /// </summary>
    public abstract class RecompensaPuzzle : MonoBehaviour
    {
        /// <summary>Executa a recompensa quando o puzzle é resolvido pela primeira vez.</summary>
        public abstract void Executar(string idPuzzle, Vector3 origem);

        /// <summary>
        /// Aplica o estado final quando o jogo carrega um puzzle já resolvido do save
        /// (ex.: porta já nasce aberta, sem dar item, XP ou tocar som de novo).
        /// </summary>
        public virtual void AplicarEstadoResolvido() { }
    }
}
