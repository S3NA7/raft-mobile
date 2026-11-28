using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Jogador
{
    /// <summary>
    /// Qual ferramenta está na mão: gancho (sempre), vara de pesca e lança (quando o
    /// jogador tem o item). O botão principal faz a ação da ferramenta escolhida.
    /// </summary>
    [DefaultExecutionOrder(55)]
    public class FerramentasJogador : MonoBehaviour
    {
        /// <summary>Ordem na barra. O id é o mesmo do item (o gancho não precisa de item).</summary>
        public static string[] Todas => BancoItens.Equipaveis;

        [SerializeField] private GanchoJogador gancho;
        [SerializeField] private PescaJogador pesca;
        [SerializeField] private Transform mao;

        private readonly Dictionary<string, GameObject> modelos = new Dictionary<string, GameObject>();
        private bool guardadaParaNadar;

        public string Selecionada { get; private set; } = "gancho";
        public Jogo.Combate.Arma Combate { get; private set; }
        public Transform PontoDaFerramenta(string id, string ponto = null) => modelos.TryGetValue(id, out var modelo) && modelo != null
            ? (string.IsNullOrEmpty(ponto) ? modelo.transform : modelo.transform.Find(ponto)) : null;

        public AcaoPrincipal Acao => Combate != null && Combate.Canhao != null ? AcaoPrincipal.Nenhuma : BancoItens.Item(Selecionada)?.acaoPrincipal ?? AcaoPrincipal.Nenhuma;
        private void Awake()
        {
            if (gancho == null) gancho = GetComponent<GanchoJogador>();
            if (pesca == null) pesca = GetComponent<PescaJogador>();
            if (mao == null)
            {
                Camera camera = GetComponentInChildren<Camera>();
                if (camera != null) mao = camera.transform.Find("Mao");
            }
            if (mao != null)
            {
                foreach (string id in Todas) modelos[id] = FabricaVisual.CriarFerramenta(id, mao);
            }
            AtualizarModelo();
            Combate = GetComponent<Jogo.Combate.Arma>() ?? gameObject.AddComponent<Jogo.Combate.Arma>();
        }

        public bool Disponivel(string id)
        {
            var item = BancoItens.Item(id);
            if (item == null || !item.equipavel) return false;
            if (item.sempreDisponivel) return true;
            Partida partida = Partida.Instancia;
            return partida != null && partida.Inventario.Tem(id);
        }

        public void Selecionar(string id)
        {
            if (id == Selecionada || !Disponivel(id)) return;
            CancelarAcao();
            if (Combate != null) Combate.SairDoCanhao();
            Selecionada = id;
            AtualizarModelo();
        }

        public void CancelarAcao()
        {
            if (Combate != null) Combate.Cancelar();
            if (gancho != null) gancho.Cancelar();
            if (pesca != null) pesca.Cancelar();
            Entrada.CancelarAcaoPrincipal();
        }
        private void OnDisable() => CancelarAcao();
        private bool bloqueadaAntes;
        private void Update()
        {
            bool bloqueada = Entrada.AcaoBloqueada;
            if (bloqueada && !bloqueadaAntes) CancelarAcao();
            bloqueadaAntes = bloqueada;
            // Perdeu a ferramenta (usou na receita, etc.): volta para o gancho.
            if (!Disponivel(Selecionada)) Selecionar("gancho");
            AtualizarModelo();
        }

        private void AtualizarModelo()
        {
            foreach (KeyValuePair<string, GameObject> par in modelos)
            {
                bool visivel = !guardadaParaNadar && par.Key == Selecionada && (Combate == null || Combate.Canhao == null);
                // Com o gancho ou a linha lançados, a mão fica vazia.
                if (visivel && Acao == AcaoPrincipal.Gancho && gancho != null && gancho.Fora) visivel = false;
                if (par.Value.activeSelf != visivel) par.Value.SetActive(visivel);
            }
        }

        /// <summary>Só guarda o visual durante a braçada; seleção, carga e pontos da arma permanecem intactos.</summary>
        public void GuardarParaNadar(bool guardar)
        {
            if (guardadaParaNadar == guardar) return;
            guardadaParaNadar = guardar;
            AtualizarModelo();
        }
    }
}
