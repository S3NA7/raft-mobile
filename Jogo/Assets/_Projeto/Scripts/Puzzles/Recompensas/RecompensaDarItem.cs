using Jogo.Core;
using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>Entrega um ou mais itens na mochila do jogador via <see cref="Partida.Dar"/>.</summary>
    public class RecompensaDarItem : RecompensaPuzzle
    {
        [SerializeField] private PilhaItem[] itens = new PilhaItem[0];

        public override void Executar(string idPuzzle, Vector3 origem)
        {
            Partida partida = Partida.Instancia;
            if (partida == null || itens == null) return;

            for (int i = 0; i < itens.Length; i++)
            {
                if (!string.IsNullOrEmpty(itens[i].id) && itens[i].quantidade > 0)
                    partida.Dar(itens[i].id, itens[i].quantidade);
            }
        }
    }
}
