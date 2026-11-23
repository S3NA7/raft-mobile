using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>Ativa (ou desativa) um ou mais objetos na cena quando o puzzle é resolvido.</summary>
    public class RecompensaAtivarObjeto : RecompensaPuzzle
    {
        [SerializeField] private GameObject[] alvos = new GameObject[0];

        [Tooltip("True = liga os objetos ao resolver; False = desliga (ex.: remover uma barreira).")]
        [SerializeField] private bool estadoAtivo = true;

        public override void Executar(string idPuzzle, Vector3 origem) => Aplicar();

        public override void AplicarEstadoResolvido() => Aplicar();

        private void Aplicar()
        {
            if (alvos == null) return;
            for (int i = 0; i < alvos.Length; i++)
            {
                if (alvos[i] != null) alvos[i].SetActive(estadoAtivo);
            }
        }
    }
}
