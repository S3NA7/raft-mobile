using UnityEngine;

namespace Jogo.Combate
{
    /// <summary>
    /// Controle puro de cadência de disparo/golpe (E6, Jogo.Core).
    /// Recebe o relógio por parâmetro para testes determinísticos.
    /// </summary>
    public struct ControleCadencia
    {
        private double ultimoDisparo;
        private double proximoDisparo;
        private bool jaDisparou;

        public bool PodeDisparar(double tempoAtual) => !double.IsNaN(tempoAtual) && !double.IsInfinity(tempoAtual) && (!jaDisparou || tempoAtual >= proximoDisparo);

        public bool TentarDisparar(double tempoAtual, float intervaloSegundos)
        {
            if (!PodeDisparar(tempoAtual) || float.IsNaN(intervaloSegundos) || float.IsInfinity(intervaloSegundos)) return false;
            float intervalo = Mathf.Max(0f, intervaloSegundos);
            ultimoDisparo = tempoAtual;
            proximoDisparo = tempoAtual + intervalo;
            jaDisparou = true;
            return true;
        }

        /// <summary>0 = acabou de disparar, 1 = pronto para o próximo golpe/tiro.</summary>
        public float ProgressoRecarga(double tempoAtual)
        {
            if (!jaDisparou || proximoDisparo <= ultimoDisparo) return 1f;
            return Mathf.Clamp01((float)((tempoAtual - ultimoDisparo) / (proximoDisparo - ultimoDisparo)));
        }

        public void Reiniciar()
        {
            ultimoDisparo = 0d;
            proximoDisparo = 0d;
            jaDisparou = false;
        }
    }

    /// <summary>
    /// Controle puro de carga de armas à distância (arco e besta: segurar mira, soltar atira).
    /// </summary>
    public struct ControleCargaTiro
    {
        public bool Carregando { get; private set; }
        public float TempoCarregado { get; private set; }
        public float CargaNormalizada { get; private set; }

        public void Iniciar()
        {
            Carregando = true;
            TempoCarregado = 0f;
            CargaNormalizada = 0f;
        }

        public void Atualizar(float dt, float tempoCargaMaximo)
        {
            if (!Carregando || dt <= 0f) return;
            TempoCarregado += dt;
            CargaNormalizada = tempoCargaMaximo <= 0.001f
                ? 1f
                : Mathf.Clamp01(TempoCarregado / tempoCargaMaximo);
        }

        /// <summary>
        /// Conclui a carga e devolve true se atingiu o tempo mínimo para disparar.
        /// Sempre encerra o estado de carga.
        /// </summary>
        public bool Soltar(float tempoMinimo, out float cargaFinal)
        {
            if (!Carregando)
            {
                cargaFinal = 0f;
                return false;
            }
            bool valido = TempoCarregado >= Mathf.Max(0f, tempoMinimo);
            cargaFinal = valido ? CargaNormalizada : 0f;
            Cancelar();
            return valido;
        }

        public void Cancelar()
        {
            Carregando = false;
            TempoCarregado = 0f;
            CargaNormalizada = 0f;
        }
    }
}
