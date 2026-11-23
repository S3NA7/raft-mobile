using System;
using Jogo.Core;
using Jogo.Jogador;
using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>
    /// Base para todos os gatilhos de puzzle (GDD seção 8.1).
    /// Guarda um ID estável em texto, um estado inteiro e notifica mudanças sem alocar memória.
    /// </summary>
    public abstract class Gatilho : MonoBehaviour
    {
        [Tooltip("ID estável salvo no EstadoJogo (ex.: \"teste/alavancas/alavanca_1\").")]
        [SerializeField] private string id = "";

        [Tooltip("Valor inicial antes de qualquer interação ou carregamento de save.")]
        [SerializeField] private int valorInicial = 0;

        private int valor;
        private bool inicializado;

        public string Id => id;
        public int Valor => valor;

        /// <summary>
        /// Verdadeiro para gatilhos ligados à presença física (área, placa), cujo estado
        /// não deve ser zerado à força pelo controlador ao reiniciar uma sequência.
        /// </summary>
        public virtual bool EhFisico => false;

        /// <summary>Disparado quando o valor muda via <see cref="Definir"/> (nunca durante carregamento silencioso).</summary>
        public event Action<Gatilho, int> Mudou;

        protected virtual void Awake()
        {
            GarantirInicializado();
        }

        private void GarantirInicializado()
        {
            if (inicializado) return;
            inicializado = true;
            valor = valorInicial;
            AoMudarValor(valor, silencioso: true);
        }

        /// <summary>Altera o estado do gatilho e avisa os ouvintes se o valor realmente mudou.</summary>
        public void Definir(int novoValor)
        {
            GarantirInicializado();
            if (valor == novoValor) return;
            valor = novoValor;
            AoMudarValor(valor, silencioso: false);
            Mudou?.Invoke(this, valor);
        }

        /// <summary>
        /// Restaura o estado vindo do save ou de um reinício do controlador,
        /// atualizando o visual sem tocar som nem disparar <see cref="Mudou"/>.
        /// </summary>
        public void RestaurarValor(int valorSalvo)
        {
            inicializado = true;
            valor = valorSalvo;
            AoMudarValor(valor, silencioso: true);
        }

        /// <summary>Atualiza o visual/áudio do gatilho quando o valor muda.</summary>
        protected virtual void AoMudarValor(int novoValor, bool silencioso) { }

        /// <summary>Identifica se o colisor pertence ao jogador sem alocar memória nem depender de Tag.</summary>
        protected static bool EhJogador(Collider colisor)
        {
            if (colisor == null) return false;

            Partida partida = Partida.Instancia;
            if (partida != null && partida.Jogador != null)
            {
                Transform raizJogador = partida.Jogador.transform;
                Transform t = colisor.transform;
                return t == raizJogador || t.IsChildOf(raizJogador);
            }

            // Reserva para cenas de teste isoladas sem Partida.
            return colisor.TryGetComponent<JogadorControle>(out _)
                || colisor.GetComponentInParent<JogadorControle>() != null;
        }
    }
}
