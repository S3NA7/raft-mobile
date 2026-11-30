using System;
using Jogo.Construcao;
using Jogo.Itens;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Mochila com limite, baús e durabilidade (V1-03).</summary>
    public partial class Partida
    {
        private const string IdGancho = "gancho";
        private const string IdBarril = "barril";
        private int bausDaMigracao;
        private BausJangada baus;

        public Vector3 PosicaoJogador => jogador != null ? jogador.transform.position : Vector3.zero;

        /// <summary>
        /// A mochila trabalha direto nas listas do save: não existe cópia para dessincronizar. Chame antes de a
        /// jangada receber os dados, porque um save antigo pode ganhar baús novos nela.
        /// </summary>
        private void VincularMochila()
        {
            bool mochilaAntiga = Estado.inventario.Count > 0;
            Inventario.Vincular(Estado);
            if (!Inventario.Tem(IdGancho)) Inventario.Adicionar(IdGancho); // o gancho sempre ocupa um espaço da barra
            if (mochilaAntiga) bausDaMigracao = MigracaoMochila.GuardarSobrasEmBaus(Estado.jangada, Estado.sobras, RegrasItens.DoBanco);
        }

        /// <summary>
        /// Dá para pegar isto do mundo agora? Com sobras esperando lugar, não: elas não podem virar uma mochila sem
        /// limite. O barril abre em vários itens, então pede um espaço livre. Itens-chave sempre cabem.
        /// </summary>
        public bool PodeColetar(string id, int quantidade)
        {
            int cabe = Inventario.CabeQuantos(id);
            if (cabe == int.MaxValue) return true;
            if (Inventario.Sobras.Count > 0) return false;
            return id == IdBarril ? Inventario.Espacos.EspacosLivres > 0 : cabe >= quantidade;
        }

        // ---------- Baú aberto ----------

        /// <summary>O baú aberto agora, ou null.</summary>
        public RecipienteItens BauAberto { get; private set; }
        /// <summary>"bau_pequeno" ou "bau_grande" (vazio sem baú aberto).</summary>
        public string TipoBauAberto { get; private set; } = "";
        /// <summary>O baú abriu ou fechou.</summary>
        public event Action BauMudou;

        public BausJangada Baus
        {
            get
            {
                if (baus == null && jangada != null && !jangada.TryGetComponent(out baus))
                    baus = jangada.gameObject.AddComponent<BausJangada>();
                return baus;
            }
        }

        public void AbrirBau(DadosEstacao estacao)
        {
            RecipienteItens recipiente = Baus != null ? Baus.De(estacao) : null;
            if (recipiente == null || recipiente == BauAberto) return;
            BauAberto = recipiente;
            TipoBauAberto = estacao.tipo;
            BauMudou?.Invoke();
        }

        public void FecharBau()
        {
            if (BauAberto == null) return;
            BauAberto = null;
            TipoBauAberto = "";
            Inventario.GuardarSobras();
            BauMudou?.Invoke();
        }

        /// <summary>
        /// Um baú com itens saiu da jangada (a fundação quebrou, por exemplo): tudo volta para o jogador, com a
        /// durabilidade que tinha. O que não couber espera nas sobras.
        /// </summary>
        public void DevolverConteudoDoBau(DadosEstacao estacao)
        {
            if (estacao == null || estacao.bau == null) return;
            bool tinha = false;
            for (int i = 0; i < estacao.bau.Count; i++)
            {
                EspacoItem espaco = estacao.bau[i];
                estacao.bau[i] = default;
                if (espaco.Vazio) continue;
                tinha = true;
                int resto = Inventario.TentarAdicionar(espaco.id, espaco.quantidade, espaco.durabilidade);
                if (resto > 0) Inventario.Adicionar(espaco.id, resto);
            }
            Baus?.Esquecer(estacao);
            if (tinha) Avisar(Textos.T("aviso.bau_perdido"));
        }

        // ---------- Durabilidade ----------

        private string avisadaGasta;

        /// <summary>
        /// Gasta um uso da ferramenta ou arma. Avisa uma vez quando ela está quase quebrando e de novo ao quebrar.
        /// Sem efeito nos itens que não gastam (o gancho, a tocha...).
        /// </summary>
        public void GastarUso(string id)
        {
            bool quebrou = Inventario.GastarUso(id, out float restante);
            if (quebrou)
            {
                avisadaGasta = null;
                Avisar(Textos.F("aviso.ferramenta_quebrou", BancoItens.Nome(id)));
            }
            else if (restante >= RegrasItens.AvisoDurabilidade)
            {
                if (avisadaGasta == id) avisadaGasta = null; // trocou por uma nova: pode avisar de novo
            }
            else if (avisadaGasta != id)
            {
                avisadaGasta = id;
                Avisar(Textos.F("aviso.ferramenta_gasta", BancoItens.Nome(id)));
            }
        }
    }
}
