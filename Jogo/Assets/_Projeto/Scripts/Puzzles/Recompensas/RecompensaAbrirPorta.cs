using Jogo.Audio;
using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>
    /// Abre uma porta por animação curta de Transform local (sem Animator, imune à origem flutuante).
    /// Fica desligado em repouso para custo zero por quadro.
    /// </summary>
    public class RecompensaAbrirPorta : RecompensaPuzzle
    {
        [Tooltip("Transform da folha/bloco da porta. Se vazio, move o próprio objeto.")]
        [SerializeField] private Transform alvo;

        [Tooltip("Deslocamento local em metros até a posição aberta (ex.: subir 2,6 m).")]
        [SerializeField] private Vector3 deslocamentoLocal = new Vector3(0f, 2.6f, 0f);

        [Tooltip("Rotação local extra em graus (ex.: 90° em Y para porta com dobradiça).")]
        [SerializeField] private Vector3 rotacaoLocalExtra = Vector3.zero;

        [Min(0.05f)]
        [SerializeField] private float duracao = 0.8f;

        [Tooltip("Colisor sólido para desligar quando a porta abrir (opcional).")]
        [SerializeField] private Collider colisorBloqueio;

        [SerializeField] private string eventoAudio = "porta_abre";

        private Vector3 posicaoFechada;
        private Quaternion rotacaoFechada;
        private Vector3 posicaoAberta;
        private Quaternion rotacaoAberta;
        private bool inicializado;
        private float tempo;

        private void Awake()
        {
            GarantirInicializado();
            enabled = false;
        }

        private void GarantirInicializado()
        {
            if (inicializado) return;
            inicializado = true;
            Transform t = alvo != null ? alvo : transform;
            posicaoFechada = t.localPosition;
            rotacaoFechada = t.localRotation;
            posicaoAberta = posicaoFechada + deslocamentoLocal;
            rotacaoAberta = rotacaoFechada * Quaternion.Euler(rotacaoLocalExtra);
        }

        public override void Executar(string idPuzzle, Vector3 origem)
        {
            GarantirInicializado();
            Transform t = alvo != null ? alvo : transform;
            if (!string.IsNullOrEmpty(eventoAudio))
                SistemaAudio.Tocar(eventoAudio, t.position);
            if (colisorBloqueio != null)
                colisorBloqueio.enabled = false;

            tempo = 0f;
            enabled = true;
        }

        public override void AplicarEstadoResolvido()
        {
            GarantirInicializado();
            Transform t = alvo != null ? alvo : transform;
            t.localPosition = posicaoAberta;
            t.localRotation = rotacaoAberta;
            if (colisorBloqueio != null)
                colisorBloqueio.enabled = false;
            enabled = false;
        }

        private void Update()
        {
            Transform t = alvo != null ? alvo : transform;
            tempo += Time.deltaTime;
            float u = Mathf.Clamp01(tempo / Mathf.Max(0.05f, duracao));
            float suave = u * u * (3f - 2f * u);
            t.localPosition = Vector3.LerpUnclamped(posicaoFechada, posicaoAberta, suave);
            t.localRotation = Quaternion.SlerpUnclamped(rotacaoFechada, rotacaoAberta, suave);

            if (u >= 1f) enabled = false;
        }
    }
}
