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
        private float[] multiplicadoresTipo;
        public event Action<float> Mudou;
        public event Action<Dano> Ferida;
        public event Action<Dano> Morreu;
        public event Action<float> Curada;
        public EstadoVida(float maximo, float atual, Faccao faccao, float invencibilidade = 0f)
        {
            Maximo = Mathf.Max(1f, maximo); Atual = Mathf.Clamp(atual, 0f, Maximo);
            Faccao = faccao; Invencibilidade = Mathf.Max(0f, invencibilidade);
        }
        /// <summary>Define multiplicador de dano para um tipo (0 = imune, 0,5 = resistente, 1 = normal, &gt;1 = vulnerável).</summary>
        public void DefinirResistencia(TipoDano tipo, float multiplicador)
        {
            int indice = (int)tipo;
            if (indice < 0) return;
            if (multiplicadoresTipo == null || multiplicadoresTipo.Length <= indice)
            {
                int tamanho = Math.Max(indice + 1, Enum.GetValues(typeof(TipoDano)).Length);
                int anterior = multiplicadoresTipo != null ? multiplicadoresTipo.Length : 0;
                Array.Resize(ref multiplicadoresTipo, tamanho);
                for (int i = anterior; i < tamanho; i++) multiplicadoresTipo[i] = 1f;
            }
            multiplicadoresTipo[indice] = Mathf.Max(0f, multiplicador);
        }
        public float MultiplicadorTipo(TipoDano tipo)
        {
            int indice = (int)tipo;
            if (multiplicadoresTipo == null || indice < 0 || indice >= multiplicadoresTipo.Length) return 1f;
            return multiplicadoresTipo[indice];
        }
        public bool Receber(in Dano dano, double tempo)
        {
            if (!Vivo || float.IsNaN(dano.valor) || float.IsInfinity(dano.valor) || dano.valor <= 0f ||
                Aliancas.Aliados(Faccao, dano.origem) || (!dano.Continuo && tempo < invencivelAte)) return false;
            float efetivo = dano.valor * MultiplicadorTipo(dano.tipo);
            if (efetivo <= 0f || float.IsNaN(efetivo) || float.IsInfinity(efetivo)) return false;
            Atual = Mathf.Max(0f, Atual - efetivo);
            if (!dano.Continuo) invencivelAte = tempo + Invencibilidade;
            bool morreu = !Vivo;
            Dano aplicado = efetivo == dano.valor
                ? dano
                : new Dano(efetivo, dano.tipo, dano.origem, dano.atacanteId, dano.ponto, dano.direcao);
            Mudou?.Invoke(Atual); Ferida?.Invoke(aplicado);
            if (morreu) Morreu?.Invoke(aplicado);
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
