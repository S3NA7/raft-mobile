using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>
    /// Concede XP ao resolver o puzzle usando a API da progressão (E2),
    /// com <c>idUnico = idPuzzle</c> para garantir premiação única (GDD seção 5).
    /// </summary>
    public class RecompensaDarXP : RecompensaPuzzle
    {
        [Min(1)]
        [SerializeField] private int xp = 100;

        [SerializeField] private string fonte = "puzzle";

        public override void Executar(string idPuzzle, Vector3 origem)
        {
            if (xp <= 0) return;
            Jogo.Progressao.SistemaProgressao.Instancia?.GanharXP(fonte, xp, idPuzzle);
        }
    }
}
