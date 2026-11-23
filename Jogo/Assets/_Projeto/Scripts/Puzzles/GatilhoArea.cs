using System.Collections.Generic;
using Jogo.Audio;
using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>
    /// Gatilho de área (GDD seção 8.1): vale 1 enquanto o jogador está dentro do volume trigger, 0 fora.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class GatilhoArea : Gatilho
    {
        [Tooltip("Se ligado, entrar uma vez mantém o gatilho em 1 mesmo depois que o jogador sai.")]
        [SerializeField] private bool manterAtivoAposEntrar = false;

        [Tooltip("Gancho de áudio opcional ao entrar (vazio = silencioso).")]
        [SerializeField] private string eventoAudio = "";

        private readonly List<Collider> ocupantes = new List<Collider>(4);

        public override bool EhFisico => !manterAtivoAposEntrar;

        protected override void Awake()
        {
            Collider colisor = GetComponent<Collider>();
            if (colisor != null && !colisor.isTrigger) colisor.isTrigger = true;
            base.Awake();
        }

        private void OnDisable()
        {
            ocupantes.Clear();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!EhJogador(other)) return;
            if (!ocupantes.Contains(other)) ocupantes.Add(other);
            Definir(1);
        }

        private void OnTriggerExit(Collider other)
        {
            if (!ocupantes.Remove(other)) return;
            if (!manterAtivoAposEntrar && ocupantes.Count == 0)
                Definir(0);
        }

        protected override void AoMudarValor(int novoValor, bool silencioso)
        {
            if (!silencioso && novoValor != 0 && !string.IsNullOrEmpty(eventoAudio))
                SistemaAudio.Tocar(eventoAudio, transform.position);
        }
    }
}
