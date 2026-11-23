using Jogo.Puzzles;
using UnityEngine;

namespace Jogo.Mundo.Caverna
{
    /// <summary>
    /// Recompensa visual do puzzle das engrenagens na Ilha Caverna:
    /// gira suavemente as duas engrenagens encaixadas em sentidos opostos na razão dos dentes
    /// (12 dentes na grande : 8 dentes na pequena = razão 1,5), sem Animator nem alocação por quadro.
    /// </summary>
    public class RecompensaGirarEngrenagens : RecompensaPuzzle
    {
        [SerializeField] private Transform engrenagemGrande;
        [SerializeField] private Transform engrenagemPequena;

        [Tooltip("Velocidade angular da engrenagem grande em graus por segundo (eixo Z local).")]
        [SerializeField] private float grausPorSegundoGrande = 32f;

        private const float RazaoDentes = 12f / 8f;

        private void Awake()
        {
            enabled = false;
        }

        public override void Executar(string idPuzzle, Vector3 origem)
        {
            enabled = true;
        }

        public override void AplicarEstadoResolvido()
        {
            enabled = true;
        }

        private void Update()
        {
            float passoGrande = grausPorSegundoGrande * Time.deltaTime;
            if (engrenagemGrande != null)
                engrenagemGrande.Rotate(0f, 0f, passoGrande, Space.Self);
            if (engrenagemPequena != null)
                engrenagemPequena.Rotate(0f, 0f, -passoGrande * RazaoDentes, Space.Self);
        }
    }
}
