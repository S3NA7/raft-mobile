using UnityEngine;

namespace Jogo.Combate
{
    [RequireComponent(typeof(Vida))]
    public sealed class AlvoTreino : MonoBehaviour
    {
        private void Awake()
        {
            var config = ConfiguracaoCombate.Atual;
            if (config != null) GetComponent<Vida>().Configurar(new EstadoVida(config.vidaAlvoTeste, config.vidaAlvoTeste, Faccao.Piratas));
        }
    }
}
