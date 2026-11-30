using Jogo.Core;
using UnityEngine;

namespace Jogo.Interacao
{
    /// <summary>Corpo de um alvo na cena, local ou remoto, para nado e armas dos piratas.</summary>
    public interface ICorpoJogador : IJogadorAlvo
    {
        // Nome do Unity preservado para a parte de nado que usa este contrato.
        Transform transform { get; }
        bool Nadando { get; }
    }
}
