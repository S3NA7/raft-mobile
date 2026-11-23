using System;
using UnityEngine;
namespace Jogo.Combate
{
    /// <summary>Regras de vida sem cena. O relógio é recebido para permitir testes determinísticos.</summary>
    public sealed class EstadoVida
    {
        public float Maximo { get; private set; }
        public float Atual { get; private set; }
        public Faccao Faccao { get; private set; }
        public float Invencibilidade { get; private set; }
        public bool Vivo => Atual > 0f;
        private double invencivelAte;
        public event Action<float> Mudou;
        public event Action<Dano> Ferida;
        public event Action<Dano> Morreu;
        public event Action<float> Curada;
        public EstadoVida(float maximo, float atual, Faccao faccao, float invencibilidade = 0f)
        {
            Maximo = Mathf.Max(1f, maximo); Atual = Mathf.Clamp(atual, 0f, Maximo);
            Faccao = faccao; Invencibilidade = Mathf.Max(0f, invencibilidade);
        }
        public bool Receber(in Dano dano, double tempo)
        {
            if (!Vivo || float.IsNaN(dano.valor) || float.IsInfinity(dano.valor) || dano.valor <= 0f ||
                Aliancas.Aliados(Faccao, dano.origem) || (!dano.Continuo && tempo < invencivelAte)) return false;
            Atual = Mathf.Max(0f, Atual - dano.valor);
            if (!dano.Continuo) invencivelAte = tempo + Invencibilidade;
            bool morreu = !Vivo;
            Mudou?.Invoke(Atual); Ferida?.Invoke(dano);
            if (morreu) Morreu?.Invoke(dano);
            return true;
        }
        public void Curar(float valor)
        {
            if (!Vivo || valor <= 0f || float.IsNaN(valor) || float.IsInfinity(valor)) return;
            float antes = Atual; Atual = Mathf.Min(Maximo, Atual + valor);
            if (Atual == antes) return;
            Mudou?.Invoke(Atual); Curada?.Invoke(Atual - antes);
        }
        /// <summary>Carregar save, renascer e proteção da última fundação. Não é cura de um morto.</summary>
        public void Restaurar(float valor)
        {
            Atual = Mathf.Clamp(valor, 0f, Maximo); invencivelAte = 0d; Mudou?.Invoke(Atual);
        }
    }
}
