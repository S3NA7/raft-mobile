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

        // ---------- Soltar ----------

        /// <summary>
        /// Dá para soltar o que está neste espaço? O gancho não sai da mochila. O que gasta com o uso também não é
        /// solto, porque voltaria novo ao ser pego (guarde num baú).
        /// </summary>
        public bool PodeSoltar(int indiceEspaco)
        {
            if (indiceEspaco < 0 || indiceEspaco >= Inventario.Espacos.Capacidade) return false;
            EspacoItem espaco = Inventario.Espacos.Espaco(indiceEspaco);
            if (espaco.Vazio || BancoItens.Item(espaco.id) == null) return false;
            RegraItem regra = Inventario.Espacos.Regra(espaco.id);
            return !regra.fixo && regra.usos == 0;
        }

        /// <summary>Solta a pilha inteira: no chão da ilha, aos pés do jogador; na jangada ou no mar, na água.</summary>
        public void SoltarItem(int indiceEspaco)
        {
            if (!PodeSoltar(indiceEspaco)) return;
            EspacoItem solto = Inventario.Espacos.RemoverDoEspaco(indiceEspaco, int.MaxValue);
            ItemDefinicao item = BancoItens.Item(solto.id);
            bool noChao = PontoParaSoltar(out Vector3 ponto);
            Jogo.Mundo.ItemFlutuante criado = Jogo.Mundo.ItemFlutuante.Criar(item, ponto, solto.quantidade);
            if (criado != null && noChao) criado.Boiando = false;
            Inventario.GuardarSobras();
        }

        private bool PontoParaSoltar(out Vector3 ponto)
        {
            var local = RegistroJogadores.Local as Jogo.Jogador.IJogadorLocal;
            Vector3 posicao = PosicaoJogador;
            float rumo = local != null ? local.Yaw : 0f;
            Vector3 frente = Quaternion.Euler(0f, rumo, 0f) * Vector3.forward;
            if (local != null && !local.NaPlataforma && !local.Nadando &&
                Physics.Raycast(posicao + frente * 0.9f + Vector3.up, Vector3.down, out RaycastHit chao, 3f, ~0, QueryTriggerInteraction.Ignore))
            {
                ponto = chao.point + Vector3.up * 0.05f;
                return true;
            }
            // Na jangada ou no navio: vai andando para a frente até sair do piso, para cair na água.
            ponto = posicao + frente * 1.5f;
            for (int i = 0; i < 24 && EmCimaDePiso(ponto); i++) ponto += frente * 0.75f;
            ponto += frente * 0.6f;
            ponto.y = ondas != null ? ondas.AlturaEm(ponto) : 0f;
            return false;
        }

        private static bool EmCimaDePiso(Vector3 ponto)
        {
            var ativas = Jogo.Mundo.RegistroPlataformas.Ativas;
            for (int i = 0; i < ativas.Count; i++)
            {
                Jogo.Mundo.IPlataforma plataforma = ativas[i];
                if (plataforma == null || plataforma.Referencia == null) continue;
                Vector3 local = plataforma.Referencia.InverseTransformPoint(ponto);
                local.y = 50f; // qualquer piso conta, mesmo de outro andar
                if (plataforma.PisoEm(local, out _)) return true;
            }
            return false;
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
