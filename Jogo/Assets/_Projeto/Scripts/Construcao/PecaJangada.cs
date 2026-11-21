using UnityEngine;

namespace Jogo.Construcao
{
    /// <summary>Marca um objeto da cena como peça da jangada (fundação ou estação), para mirar e interagir.</summary>
    public class PecaJangada : MonoBehaviour
    {
        public Jangada Jangada { get; private set; }
        public Vector2Int Celula { get; private set; }
        public bool EhEstacao { get; private set; }

        public void Configurar(Jangada jangada, Vector2Int celula, bool ehEstacao)
        {
            Jangada = jangada;
            Celula = celula;
            EhEstacao = ehEstacao;
        }
    }
}
