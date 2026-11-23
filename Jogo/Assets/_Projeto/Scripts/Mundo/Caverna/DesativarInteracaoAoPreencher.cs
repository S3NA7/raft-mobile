using Jogo.Puzzles;
using UnityEngine;

namespace Jogo.Mundo.Caverna
{
    /// <summary>
    /// Desliga o <see cref="InteragivelPuzzle"/> assim que um <see cref="Gatilho"/> permanente
    /// (como os encaixes do mecanismo de engrenagens) atinge valor != 0, removendo-o do cone de mira
    /// para que o jogador consiga mirar imediatamente no encaixe vizinho sem disputa de alvo.
    /// </summary>
    [DefaultExecutionOrder(20)] // após ControladorPuzzle.Start() restaurar o estado salvo
    [RequireComponent(typeof(Gatilho))]
    [RequireComponent(typeof(InteragivelPuzzle))]
    public class DesativarInteracaoAoPreencher : MonoBehaviour
    {
        private Gatilho gatilho;
        private InteragivelPuzzle interagivel;

        private void Awake()
        {
            gatilho = GetComponent<Gatilho>();
            interagivel = GetComponent<InteragivelPuzzle>();
        }

        private void OnEnable()
        {
            if (gatilho != null) gatilho.Mudou += AoMudar;
        }

        private void Start()
        {
            Sincronizar();
        }

        private void OnDisable()
        {
            if (gatilho != null) gatilho.Mudou -= AoMudar;
        }

        private void AoMudar(Gatilho _, int novoValor)
        {
            if (interagivel != null) interagivel.enabled = novoValor == 0;
        }

        private void Sincronizar()
        {
            if (gatilho != null && interagivel != null)
                interagivel.enabled = gatilho.Valor == 0;
        }
    }
}
