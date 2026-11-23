using Jogo.Audio;
using Jogo.Core;
using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>
    /// Símbolo giratório (GDD seção 8.1): avança em ciclo de 0 até quantidadePosicoes - 1.
    /// </summary>
    [RequireComponent(typeof(InteragivelPuzzle))] // E1b: Usar
    public class GatilhoSimbolo : Gatilho, IAcionavelPuzzle
    {
        [Tooltip("Total de faces/posições do símbolo (0 até N-1).")]
        [Min(2)]
        [SerializeField] private int quantidadePosicoes = 4;

        [Tooltip("Peça que gira em torno do eixo local configurado (opcional).")]
        [SerializeField] private Transform anelGiratorio;

        [SerializeField] private Vector3 eixoRotacao = Vector3.up;
        [SerializeField] private float duracaoTransicao = 0.22f;
        [SerializeField] private string eventoAudio = "alavanca";

        private Quaternion rotacaoOrigem;
        private Quaternion rotacaoDestino;
        private float tempoTransicao;

        public int QuantidadePosicoes => Mathf.Max(2, quantidadePosicoes);

        protected override void Awake()
        {
            base.Awake();
            enabled = false;
        }

        // Usar (E1b): o InteragivelPuzzle chama Acionar(itemNaMao).
        public bool Acionar(string itemNaMao = null)
        {
            int proximo = (Valor + 1) % QuantidadePosicoes;
            Definir(proximo);
            return true;
        }

        /// <summary>Texto pronto da tabela de localização para o botão Usar (E1b).</summary>
        public string RotuloSugerido() => Textos.T("puzzle.girar_simbolo");

        protected override void AoMudarValor(int novoValor, bool silencioso)
        {
            int total = QuantidadePosicoes;
            int indice = ((novoValor % total) + total) % total;
            float angulo = (360f / total) * indice;
            Vector3 eixo = eixoRotacao.sqrMagnitude > 1e-4f ? eixoRotacao.normalized : Vector3.up;
            Quaternion alvo = Quaternion.AngleAxis(angulo, eixo);

            if (anelGiratorio != null)
            {
                if (silencioso || duracaoTransicao <= 0f)
                {
                    anelGiratorio.localRotation = alvo;
                    enabled = false;
                }
                else
                {
                    rotacaoOrigem = anelGiratorio.localRotation;
                    rotacaoDestino = alvo;
                    tempoTransicao = 0f;
                    enabled = true;
                }
            }

            if (!silencioso && !string.IsNullOrEmpty(eventoAudio))
                SistemaAudio.Tocar(eventoAudio, transform.position);
        }

        private void Update()
        {
            if (anelGiratorio == null)
            {
                enabled = false;
                return;
            }

            tempoTransicao += Time.deltaTime;
            float t = Mathf.Clamp01(tempoTransicao / Mathf.Max(0.01f, duracaoTransicao));
            float suave = t * t * (3f - 2f * t);
            anelGiratorio.localRotation = Quaternion.Slerp(rotacaoOrigem, rotacaoDestino, suave);

            if (t >= 1f) enabled = false;
        }
    }
}
