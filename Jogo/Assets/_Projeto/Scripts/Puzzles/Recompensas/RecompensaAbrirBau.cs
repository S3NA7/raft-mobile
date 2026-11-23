using Jogo.Audio;
using Jogo.Core;
using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>
    /// Abre a tampa de um baú por animação curta de Transform local (sem Animator),
    /// entrega os itens configurados (se houver) e pode ativar um brilho/conteúdo interno.
    /// </summary>
    public class RecompensaAbrirBau : RecompensaPuzzle
    {
        [Tooltip("Pivô da tampa do baú que gira ao abrir.")]
        [SerializeField] private Transform tampa;

        [Tooltip("Rotação local extra em graus ao abrir (ex.: -95 em X).")]
        [SerializeField] private Vector3 rotacaoAbertaExtra = new Vector3(-95f, 0f, 0f);

        [Min(0.05f)]
        [SerializeField] private float duracao = 0.55f;

        [Tooltip("Itens entregues ao jogador quando o baú abre pela primeira vez (opcional).")]
        [SerializeField] private PilhaItem[] itens = new PilhaItem[0];

        [Tooltip("Objeto visual opcional ligado quando o baú abre (ex.: brilho interno).")]
        [SerializeField] private GameObject conteudoVisual;

        [SerializeField] private string eventoAudio = "bau_abre";

        private Quaternion rotacaoFechada;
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
            if (tampa != null)
            {
                rotacaoFechada = tampa.localRotation;
                rotacaoAberta = rotacaoFechada * Quaternion.Euler(rotacaoAbertaExtra);
            }
        }

        public override void Executar(string idPuzzle, Vector3 origem)
        {
            GarantirInicializado();
            if (!string.IsNullOrEmpty(eventoAudio))
                SistemaAudio.Tocar(eventoAudio, transform.position);

            if (conteudoVisual != null)
                conteudoVisual.SetActive(true);

            Partida partida = Partida.Instancia;
            if (partida != null && itens != null)
            {
                for (int i = 0; i < itens.Length; i++)
                {
                    if (!string.IsNullOrEmpty(itens[i].id) && itens[i].quantidade > 0)
                        partida.Dar(itens[i].id, itens[i].quantidade);
                }
            }

            if (tampa != null)
            {
                tempo = 0f;
                enabled = true;
            }
        }

        public override void AplicarEstadoResolvido()
        {
            GarantirInicializado();
            if (tampa != null) tampa.localRotation = rotacaoAberta;
            if (conteudoVisual != null) conteudoVisual.SetActive(false);
            enabled = false;
        }

        private void Update()
        {
            if (tampa == null)
            {
                enabled = false;
                return;
            }

            tempo += Time.deltaTime;
            float u = Mathf.Clamp01(tempo / Mathf.Max(0.05f, duracao));
            float suave = u * u * (3f - 2f * u);
            tampa.localRotation = Quaternion.SlerpUnclamped(rotacaoFechada, rotacaoAberta, suave);

            if (u >= 1f) enabled = false;
        }
    }
}
