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
        private void AoMorrerJogador(Dano dano)
        {
            // E7 (GDD 13): com kit de reviver na mochila, levanta na hora com parte da vida, sem desmaiar.
            if (TentarSegundaChance()) return;
            Desmaiar();
        }

        /// <summary>Id do kit de reviver (GDD 13). Pilha máxima 3; vem dos drops dos aviões.</summary>
        public const string IdKitReviver = "kit_reviver";

        /// <summary>
        /// "Segunda chance" do singleplayer: gasta 1 kit e devolve a fração de vida do EfeitoReviver
        /// (padrão 50%), no mesmo lugar e sem perder nada. No cooperativo, o mesmo efeito vai servir
        /// para levantar outro jogador caído (IUsuarioItem/EfeitoReviver).
        /// </summary>
        private bool TentarSegundaChance()
        {
            if (Inventario.Quantidade(IdKitReviver) <= 0) return false;
            float fracao = 0.5f;
            Jogo.Itens.ItemDefinicao kit = Jogo.Itens.BancoItens.Item(IdKitReviver);
            if (kit != null && kit.efeitos != null)
                foreach (Jogo.Itens.EfeitoItem efeito in kit.efeitos)
                    if (efeito is Jogo.Itens.EfeitoReviver reviver) fracao = reviver.fracaoVida;
            Inventario.Remover(IdKitReviver, 1);
            RestaurarVidaJogador(Balanceamento.Atual.vidaMaximaJogador * Mathf.Clamp01(fracao));
            Avisar(Textos.T("aviso.kit_reviver_usado"));
            Eventos.AvisarRevivido();
            return true;
        }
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
