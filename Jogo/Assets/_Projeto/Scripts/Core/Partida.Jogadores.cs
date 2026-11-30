using Jogo.Jogador;
using UnityEngine;

namespace Jogo.Core
{
    public partial class Partida : IAlvoRevivivel
    {
        private MonoBehaviour jogadorVinculado;
        private IJogadorLocal jogadorLocal;

        // Converte só quando a referência serializada muda. O teste do MonoBehaviour
        // também reconhece objetos destruídos, mesmo com a interface em cache.
        public IJogadorLocal Jogador
        {
            get
            {
                if (jogador == null) return null;
                if (!ReferenceEquals(jogadorVinculado, jogador))
                {
                    jogadorVinculado = jogador;
                    jogadorLocal = jogador as IJogadorLocal;
                }
                return jogadorLocal;
            }
        }

        public bool PodeReviver => Caido;
        // Reviver(float) continua em Partida.Itens; a segunda chance permanece intacta.
    }
}
