using UnityEngine;

namespace Jogo.Sobrevivencia
{
    /// <summary>
    /// Fôlego embaixo d'água (E8, GDD 7.2 "Ilha Caverna": oxigênio para mergulhar). Conta pura: gasta só com a
    /// cabeça submersa, enche rápido na superfície e, sem ar, devolve o dano por segundo de afogamento.
    /// O tanque de oxigênio aumenta o máximo; nada aqui depende da cena.
    /// </summary>
    public struct LogicaOxigenio
    {
        public const float MaximoBase = 30f;          // s de fôlego sem equipamento
        public const float BonusTanque = 45f;         // s a mais com o tanque de oxigênio
        public const float VelocidadeEncher = 12f;    // s de ar recuperados por segundo na superfície
        public const float DanoAfogamento = 8f;       // vida por segundo sem ar

        public float Atual { get; private set; }
        public float Maximo { get; private set; }
        public float Fracao => Maximo > 0f ? Atual / Maximo : 0f;
        public bool SemAr => Atual <= 0f;

        public static LogicaOxigenio Cheio(bool comTanque)
        {
            var o = new LogicaOxigenio();
            o.Maximo = MaximoBase + (comTanque ? BonusTanque : 0f);
            o.Atual = o.Maximo;
            return o;
        }

        /// <summary>Avança o tempo e devolve o dano por segundo (0 com ar). O máximo acompanha o tanque.</summary>
        public float Atualizar(float dt, bool cabecaSubmersa, bool comTanque)
        {
            float maximoNovo = MaximoBase + (comTanque ? BonusTanque : 0f);
            if (!Mathf.Approximately(maximoNovo, Maximo))
            {
                // Pegou ou largou o tanque: mantém a proporção de ar.
                float fracao = Maximo > 0f ? Atual / Maximo : 1f;
                Maximo = maximoNovo;
                Atual = Maximo * fracao;
            }
            if (dt <= 0f) return 0f;
            if (cabecaSubmersa) Atual = Mathf.Max(0f, Atual - dt);
            else Atual = Mathf.Min(Maximo, Atual + VelocidadeEncher * dt);
            return cabecaSubmersa && Atual <= 0f ? DanoAfogamento : 0f;
        }
    }
}
