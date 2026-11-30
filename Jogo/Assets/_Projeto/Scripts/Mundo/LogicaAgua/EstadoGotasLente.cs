using System;

namespace Jogo.Mundo
{
    /// <summary>Estado puro: confirma imersão contínua antes de permitir gotas ao emergir.</summary>
    public struct EstadoGotasLente
    {
        private float tempoImerso;
        private float tempoDesdeSaida;
        private bool mergulhoConfirmado;
        private bool secando;

        public float Atualizar(float profundidade, bool lenteInteiraSubmersa, bool podeMergulhar,
            float deltaTempo, float duracao, float profundidadeMinima, float tempoConfirmacao)
        {
            float dt = Math.Max(0f, deltaTempo);
            if (secando) tempoDesdeSaida += dt;
            if (podeMergulhar && lenteInteiraSubmersa && profundidade >= profundidadeMinima)
            {
                tempoImerso += dt;
                if (tempoImerso >= tempoConfirmacao) mergulhoConfirmado = true;
                secando = false;
            }
            else
            {
                tempoImerso = 0f;
                if (profundidade <= -0.015f && mergulhoConfirmado)
                {
                    mergulhoConfirmado = false;
                    tempoDesdeSaida = 0f;
                    secando = true;
                }
            }
            return secando ? Intensidade(tempoDesdeSaida, duracao) : 0f;
        }

        /// <summary>1 no instante da saída, queda contínua, exatamente 0 em no máximo 3 segundos.</summary>
        public static float Intensidade(float tempoDesdeSaida, float duracao)
        {
            float limite = Math.Max(0.1f, Math.Min(3f, duracao));
            float restante = Math.Max(0f, 1f - Math.Max(0f, tempoDesdeSaida) / limite);
            return restante * restante;
        }

        public void Limpar() => this = default;
    }
}
