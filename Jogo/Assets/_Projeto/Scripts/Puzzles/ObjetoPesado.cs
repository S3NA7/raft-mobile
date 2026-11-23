using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>
    /// Marca um objeto de cena (caixa de pedra, estátua, barril pesado) como capaz de acionar
    /// uma <see cref="GatilhoPlaca"/> ao ser colocado sobre ela.
    /// </summary>
    public class ObjetoPesado : MonoBehaviour
    {
        [Tooltip("Peso simbólico usado pela placa de pressão.")]
        [Min(0.1f)]
        [SerializeField] private float peso = 10f;

        public float Peso => peso;
    }
}
