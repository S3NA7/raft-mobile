using Jogo.Audio;
using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>Toca um gancho de áudio via <see cref="SistemaAudio.Tocar"/> ao resolver o puzzle.</summary>
    public class RecompensaTocarAudio : RecompensaPuzzle
    {
        [Tooltip("ID do gancho em Resources/Audio (usado se o asset abaixo estiver vazio).")]
        [SerializeField] private string idEventoAudio = "puzzle_resolvido";

        [Tooltip("Asset EventoAudio opcional (tem prioridade sobre o ID em texto).")]
        [SerializeField] private EventoAudio eventoAsset;

        public override void Executar(string idPuzzle, Vector3 origem)
        {
            Vector3 posicao = transform.position;
            if (eventoAsset != null)
                SistemaAudio.Tocar(eventoAsset, posicao);
            else if (!string.IsNullOrEmpty(idEventoAudio))
                SistemaAudio.Tocar(idEventoAudio, posicao);
        }
    }
}
