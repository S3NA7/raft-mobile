using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Jogador
{
    /// <summary>Controles e apresentação exclusivos do jogador deste aparelho.</summary>
    public interface IJogadorLocal
    {
        Transform Cabeca { get; }
        float Yaw { get; }
        bool Nadando { get; }
        bool NaJangada { get; }
        bool NaPlataforma { get; }
        IPlataforma Plataforma { get; }
        Vector3 PosicaoLocalNaPlataforma { get; }
        bool NaIlha { get; }
        float FracaoOxigenio { get; }
        bool CabecaSubmersa { get; }
        void Teleportar(Vector3 posicao, float novoYaw, bool manterOlhar = false);
        void EntrarNaPlataforma(IPlataforma nova, Vector3 local);
        void EncherOxigenio();
        Transform Transform { get; }
        // Compatibilidade com consumidores de Partida.Jogador fora desta migração.
        Transform transform { get; }
        bool Habilitado { get; set; }
    }
}
