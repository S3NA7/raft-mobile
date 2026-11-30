using UnityEngine;

namespace Jogo.Core
{
    public enum EstadoJogadorAlvo { Vivo, Caido }

    public interface IJogadorAlvo
    {
        int IdJogador { get; }
        Vector3 Posicao { get; }
        float Vida { get; }
        string IdPlataforma { get; }
        EstadoJogadorAlvo Estado { get; }
        bool Local { get; }
        bool Ativo { get; }
    }

    public interface IAlvoRevivivel
    {
        bool PodeReviver { get; }
        void Reviver(float fracaoVida);
    }
}
