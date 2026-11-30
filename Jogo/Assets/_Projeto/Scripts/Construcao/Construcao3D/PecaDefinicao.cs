using Jogo.Core;
using Jogo.Itens;
using UnityEngine;

namespace Jogo.Construcao
{
    /// <summary>Custo e ordem de uma peça da construção 3D. Fica em Resources/Pecas.</summary>
    [CreateAssetMenu(fileName = "Peca", menuName = "Jogo/Peça de construção")]
    public class PecaDefinicao : ScriptableObject
    {
        [Tooltip("Id de TiposPeca. Não mude depois de lançar.")]
        public string tipo;
        public Ingrediente[] custo = new Ingrediente[0];
        [Tooltip("Posição no painel Construir (menor aparece primeiro).")]
        public int ordem;

        public string Nome => Textos.T("peca." + tipo);
    }
}
