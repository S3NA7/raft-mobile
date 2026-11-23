using Jogo.Combate;
using UnityEngine;
namespace Jogo.Core
{
    public partial class Partida
    {
        public Vida VidaJogador { get; private set; }
        private string avisoDano;
        private void PrepararVidaJogador()
        {
            if (VidaJogador != null) return;
            var objeto = jogador != null ? jogador.gameObject : gameObject;
            VidaJogador = objeto.GetComponent<Vida>() ?? objeto.AddComponent<Vida>();
            var b = Balanceamento.Atual;
            var estado = new EstadoVida(b.vidaMaximaJogador, Estado.vida, Faccao.Jogador, b.invencibilidadeJogador);
            estado.Mudou += AoMudarVidaJogador;
            VidaJogador.Configurar(estado);
            VidaJogador.Invencivel = Invencivel;
            VidaJogador.Ferida += AoFerirJogador;
            VidaJogador.Morreu += AoMorrerJogador;
        }
        private void AoMudarVidaJogador(float valor) => Estado.vida = valor;
        private void AoFerirJogador(Dano dano)
        {
            if (avisoDano != null) Avisar(avisoDano);
            Eventos.AvisarJogadorFerido(dano.valor);
        }
        private void AoMorrerJogador(Dano dano) => Desmaiar();
        public void DanoNoJogador(in Dano dano, string aviso = null)
        {
            if (Invencivel) return;
            PrepararVidaJogador();
            avisoDano = aviso;
            VidaJogador.ReceberDano(dano);
            avisoDano = null;
        }
        public void CurarJogador(float valor)
        {
            PrepararVidaJogador(); VidaJogador.Curar(valor);
        }
        public void RestaurarVidaJogador(float valor)
        {
            PrepararVidaJogador(); VidaJogador.Restaurar(valor);
        }
    }
}
