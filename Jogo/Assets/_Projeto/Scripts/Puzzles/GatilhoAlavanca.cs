using Jogo.Audio;
using Jogo.Core;
using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>
    /// Alavanca de duas posições (GDD seção 8.1): alterna entre 0 (desligado) e 1 (ligado).
    /// </summary>
    [RequireComponent(typeof(InteragivelPuzzle))] // E1b: Usar
    public class GatilhoAlavanca : Gatilho, IAcionavelPuzzle
    {
        [Tooltip("Pivô da haste que inclina entre desligado e ligado (opcional).")]
        [SerializeField] private Transform haste;

        [SerializeField] private float anguloDesligado = -35f;
        [SerializeField] private float anguloLigado = 35f;
        [SerializeField] private float duracaoTransicao = 0.18f;
        [SerializeField] private bool travarAposAtivar = false;
        [SerializeField] private string eventoAudio = "alavanca";

        private float anguloOrigem;
        private float anguloDestino;
        private float tempoTransicao;

        protected override void Awake()
        {
            base.Awake();
            enabled = false;
        }

        // Usar (E1b): o InteragivelPuzzle chama Acionar(itemNaMao).
        public bool Acionar(string itemNaMao = null)
        {
            if (travarAposAtivar && Valor != 0) return false;
            Definir(Valor == 0 ? 1 : 0);
            return true;
        }

        /// <summary>Texto pronto da tabela de localização para o botão Usar (E1b).</summary>
        public string RotuloSugerido() => Textos.T("puzzle.puxar_alavanca");

        protected override void AoMudarValor(int novoValor, bool silencioso)
        {
            float alvo = novoValor != 0 ? anguloLigado : anguloDesligado;
            if (haste != null)
            {
                if (silencioso || duracaoTransicao <= 0f)
                {
                    haste.localRotation = Quaternion.Euler(alvo, 0f, 0f);
                    enabled = false;
                }
                else
                {
                    anguloOrigem = Mathf.DeltaAngle(0f, haste.localEulerAngles.x);
                    anguloDestino = alvo;
                    tempoTransicao = 0f;
                    enabled = true;
                }
            }

            if (!silencioso && !string.IsNullOrEmpty(eventoAudio))
                SistemaAudio.Tocar(eventoAudio, transform.position);
        }

        private void Update()
        {
            if (haste == null)
            {
                enabled = false;
                return;
            }

            tempoTransicao += Time.deltaTime;
            float t = Mathf.Clamp01(tempoTransicao / Mathf.Max(0.01f, duracaoTransicao));
            float suave = t * t * (3f - 2f * t);
            float angulo = Mathf.Lerp(anguloOrigem, anguloDestino, suave);
            haste.localRotation = Quaternion.Euler(angulo, 0f, 0f);

            if (t >= 1f) enabled = false;
        }
    }
}
