using System.Collections.Generic;
using Jogo.Audio;
using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>
    /// Placa de pressão (GDD seção 8.1): vale 1 quando pisada pelo jogador ou por um objeto pesado, 0 quando livre.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class GatilhoPlaca : Gatilho
    {
        [Tooltip("Parte visual que afunda levemente quando pisada (opcional).")]
        [SerializeField] private Transform parteMovel;

        [Tooltip("Quanto a placa desce em metros ao ser pisada.")]
        [SerializeField] private float afundamento = 0.06f;

        [Tooltip("Também aceita qualquer Rigidbody com massa igual ou maior que este valor.")]
        [SerializeField] private bool aceitarRigidbodyPesado = true;

        [Min(0.1f)]
        [SerializeField] private float massaMinima = 5f;

        [SerializeField] private string eventoAudio = "placa";

        private readonly List<Collider> ocupantes = new List<Collider>(4);
        private Vector3 posicaoInicialParte;
        private bool posicaoGuardada;

        public override bool EhFisico => true;

        protected override void Awake()
        {
            Collider colisor = GetComponent<Collider>();
            if (colisor != null && !colisor.isTrigger) colisor.isTrigger = true;
            GuardarPosicaoInicial();
            base.Awake();
            enabled = false;
        }

        private void OnDisable()
        {
            if (!gameObject.activeInHierarchy) ocupantes.Clear();
        }

        private void FixedUpdate()
        {
            // Só roda enquanto há ocupantes; protege contra objeto destruído/desativado em cima da placa.
            bool removeu = false;
            for (int i = ocupantes.Count - 1; i >= 0; i--)
            {
                Collider c = ocupantes[i];
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy)
                {
                    ocupantes.RemoveAt(i);
                    removeu = true;
                }
            }

            if (removeu && ocupantes.Count == 0)
            {
                enabled = false;
                Definir(0);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!PodePisar(other)) return;
            if (!ocupantes.Contains(other)) ocupantes.Add(other);
            enabled = true;
            Definir(1);
        }

        private void OnTriggerExit(Collider other)
        {
            if (!ocupantes.Remove(other)) return;
            if (ocupantes.Count == 0)
            {
                enabled = false;
                Definir(0);
            }
        }

        protected override void AoMudarValor(int novoValor, bool silencioso)
        {
            GuardarPosicaoInicial();
            if (parteMovel != null)
            {
                Vector3 pos = posicaoInicialParte;
                if (novoValor != 0) pos.y -= afundamento;
                parteMovel.localPosition = pos;
            }

            if (!silencioso && novoValor != 0 && !string.IsNullOrEmpty(eventoAudio))
                SistemaAudio.Tocar(eventoAudio, transform.position);
        }

        private bool PodePisar(Collider colisor)
        {
            if (colisor == null || colisor.isTrigger) return false;
            if (EhJogador(colisor)) return true;
            if (colisor.TryGetComponent<ObjetoPesado>(out _) || colisor.GetComponentInParent<ObjetoPesado>() != null)
                return true;
            if (aceitarRigidbodyPesado && colisor.attachedRigidbody != null && colisor.attachedRigidbody.mass >= massaMinima)
                return true;
            return false;
        }

        private void GuardarPosicaoInicial()
        {
            if (posicaoGuardada || parteMovel == null) return;
            posicaoInicialParte = parteMovel.localPosition;
            posicaoGuardada = true;
        }
    }
}
