using System;

namespace Jogo.Core
{
    [Serializable]
    public sealed class EscalaCoop
    {
        public float doisJogadores = 1f;
        public float tresJogadores = 1f;
        public float quatroJogadores = 1f;

        public float Multiplicador(int jogadores)
        {
            if (jogadores <= 1) return 1f;
            float valor = jogadores == 2 ? doisJogadores : jogadores == 3 ? tresJogadores : quatroJogadores;
            return float.IsNaN(valor) || float.IsInfinity(valor) || valor < 0f ? 1f : valor;
        }
    }
}
