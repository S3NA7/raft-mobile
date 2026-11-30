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
        Transform IJogadorLocal.transform => Transform;
        public bool Habilitado
        {
            get => this != null && enabled;
            set { if (this != null) enabled = value; }
        }

        private void OnEnable() => RegistroJogadores.Registrar(this);
        // Só sai do registro ao ser destruído. Desligar o controle (carregamento, provas) deixa o jogador sem se mover,
        // mas ele continua existindo, como quando os scripts usavam o JogadorControle direto. Veja Ativo.
        private void OnDestroy() => RegistroJogadores.Remover(this);
    }
}
