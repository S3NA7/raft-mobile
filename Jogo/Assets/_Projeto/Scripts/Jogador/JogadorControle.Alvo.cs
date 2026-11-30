using Jogo.Core;
using Jogo.Interacao;
using UnityEngine;

namespace Jogo.Jogador
{
    public partial class JogadorControle : IJogadorAlvo, IJogadorLocal, ICorpoJogador
    {
        public int IdJogador => 0;
        public Vector3 Posicao => transform.position;
        public float Vida => Partida.Instancia != null && Partida.Instancia.Estado != null
            ? Partida.Instancia.Estado.vida : 0f;
        public string IdPlataforma => plataforma != null && !PlataformaSumiu(plataforma)
            ? plataforma.IdPlataforma : "mundo";
        public EstadoJogadorAlvo Estado => Partida.Instancia != null && Partida.Instancia.Estado != null && Partida.Instancia.Caido
            ? EstadoJogadorAlvo.Caido : EstadoJogadorAlvo.Vivo;
        public bool Local => true;
        public bool Ativo => this != null && enabled;
        public Transform Transform => this != null ? transform : null;
        public bool Habilitado => this != null && enabled;

        private void OnEnable() => RegistroJogadores.Registrar(this);
        private void OnDisable() => RegistroJogadores.Remover(this);
    }
}
