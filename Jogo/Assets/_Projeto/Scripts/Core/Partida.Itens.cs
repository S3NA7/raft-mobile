using Jogo.Itens;
using Jogo.Jogador;
using UnityEngine;
namespace Jogo.Core
{
    public partial class Partida : IUsuarioItem
    {
        private FerramentasJogador ferramentasItens;
        public bool Caido => Estado.vida <= 0f;
        private FerramentasJogador FerramentasItens
        {
            get
            {
                if (ferramentasItens == null && jogador != null) ferramentasItens = jogador.GetComponent<FerramentasJogador>();
                return ferramentasItens;
            }
        }
        public bool PodeEquipar(string id) => FerramentasItens != null && FerramentasItens.Disponivel(id);
        public bool ConheceReceita(string id) => Estado.receitasConhecidas.Contains(id);
        public void Nutrir(float fome, float sede)
        { Estado.fome = Mathf.Clamp(Estado.fome + fome, 0f, 100f); Estado.sede = Mathf.Clamp(Estado.sede + sede, 0f, 100f); }
        public void Curar(float valor) => CurarJogador(valor);
        public void Reviver(float fracaoVida) { if (Caido) RestaurarVidaJogador(Mathf.Clamp01(fracaoVida) * Balanceamento.Atual.vidaMaximaJogador); }
        public void AprenderReceita(string id)
        { if (!string.IsNullOrEmpty(id) && !ConheceReceita(id)) Estado.receitasConhecidas.Add(id); }
        public void Equipar(string id) => FerramentasItens?.Selecionar(id);
        public bool PodeAmpliarMochila(int espacos) => Estado.espacosExtras + espacos <= Inventario.MaximoExtras;
        public void AmpliarMochila(int espacos)
        {
            Estado.espacosExtras += espacos;
            Inventario.Ampliar(Estado.espacosExtras);
            Avisar(Textos.F("aviso.mochila_maior", Inventario.EspacosMochila + Estado.espacosExtras));
        }
    }
}
