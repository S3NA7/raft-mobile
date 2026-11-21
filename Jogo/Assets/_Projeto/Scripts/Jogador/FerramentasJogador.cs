using System.Collections.Generic;
using Jogo.Core;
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
        public static readonly string[] Todas = { "gancho", "vara", "lanca" };

        [SerializeField] private GanchoJogador gancho;
        [SerializeField] private PescaJogador pesca;
        [SerializeField] private Transform mao;

        private readonly Dictionary<string, GameObject> modelos = new Dictionary<string, GameObject>();

        public string Selecionada { get; private set; } = "gancho";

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
        }

        public bool Disponivel(string id)
        {
            if (id == "gancho") return true;
            Partida partida = Partida.Instancia;
            return partida != null && partida.Inventario.Tem(id);
        }

        public void Selecionar(string id)
        {
            if (id == Selecionada || !Disponivel(id)) return;
            Selecionada = id;
            AtualizarModelo();
        }

        private void Update()
        {
            // Perdeu a ferramenta (usou na receita, etc.): volta para o gancho.
            if (!Disponivel(Selecionada)) Selecionar("gancho");
            AtualizarModelo();
        }

        private void AtualizarModelo()
        {
            foreach (KeyValuePair<string, GameObject> par in modelos)
            {
                bool visivel = par.Key == Selecionada;
                // Com o gancho ou a linha lançados, a mão fica vazia.
                if (par.Key == "gancho" && gancho != null && gancho.Fora) visivel = false;
                if (par.Value.activeSelf != visivel) par.Value.SetActive(visivel);
            }
        }
    }
}
