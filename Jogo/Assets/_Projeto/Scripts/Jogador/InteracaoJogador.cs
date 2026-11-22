using System.Collections.Generic;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Jogador
{
    /// <summary>
    /// Descobre com o que o jogador pode interagir (item perto, estação, fundação
    /// danificada) e executa ao apertar Usar. Também cuida do golpe de lança.
    /// </summary>
    [DefaultExecutionOrder(70)]
    public class InteracaoJogador : MonoBehaviour
    {
        [SerializeField] private JogadorControle jogador;
        [SerializeField] private ConstrutorJogador construtor;
        [SerializeField] private float alcance = 3f;
        [SerializeField] private float alcanceLanca = 4.5f;

        private ItemFlutuante alvoItem;
        private PecaJangada alvoPeca;
        private FerramentasJogador ferramentas;

        private AnimacaoMao animacaoMao;

        private void Awake()
        {
            ferramentas = GetComponent<FerramentasJogador>();
        }

        /// <summary>Texto da ação disponível agora ("Pegar Tábua"...), ou null.</summary>
        public string Rotulo { get; private set; }

        public bool PodeAtacar => Partida.Instancia != null && Partida.Instancia.Inventario.Tem("lanca");

        private void Update()
        {
            if (construtor != null && construtor.Ativo)
            {
                Rotulo = null;
                return;
            }

            EncontrarAlvo();
            if (Entrada.Interagir) Interagir();

            // Com a lança na mão, o botão principal ataca.
            bool golpe = Entrada.Atacar || (Entrada.GanchoApertou && ferramentas != null && ferramentas.Selecionada == "lanca");
            if (golpe) Atacar();
        }

        // "Pegar Tábua" montado uma vez por item (montar todo quadro criaria lixo de memória).
        private static readonly Dictionary<string, string> rotulosPegar = new Dictionary<string, string>();
        private static int versaoRotulos = -1;

        private static string RotuloPegar(string nomeItem)
        {
            if (versaoRotulos != Textos.Versao)
            {
                rotulosPegar.Clear();
                versaoRotulos = Textos.Versao;
            }
            if (!rotulosPegar.TryGetValue(nomeItem, out string rotulo))
            {
                rotulo = Textos.F("interacao.pegar", nomeItem);
                rotulosPegar[nomeItem] = rotulo;
            }
            return rotulo;
        }

        private void EncontrarAlvo()
        {
            alvoItem = null;
            alvoPeca = null;
            Rotulo = null;

            Transform cabeca = jogador.Cabeca;

            // Itens soltos perto e na frente.
            float melhorNota = float.MaxValue;
            foreach (ItemFlutuante item in ItemFlutuante.Todos)
            {
                if (item.Preso) continue;
                Vector3 paraItem = item.transform.position - cabeca.position;
                float distancia = paraItem.magnitude;
                if (distancia > alcance) continue;
                float angulo = Vector3.Angle(cabeca.forward, paraItem);
                if (angulo > 30f) continue;
                float nota = angulo + distancia * 5f;
                if (nota < melhorNota)
                {
                    melhorNota = nota;
                    alvoItem = item;
                }
            }
            if (alvoItem != null)
            {
                Rotulo = RotuloPegar(Jogo.Itens.BancoItens.Nome(alvoItem.Definicao.id));
                return;
            }

            // Peças da jangada na mira.
            if (Physics.Raycast(cabeca.position, cabeca.forward, out RaycastHit acerto, alcance, ~0, QueryTriggerInteraction.Ignore))
            {
                PecaJangada peca = acerto.collider.GetComponentInParent<PecaJangada>();
                if (peca != null)
                {
                    string rotulo = peca.Jangada.RotuloInteracao(peca.Celula, peca.EhEstacao);
                    if (rotulo != null)
                    {
                        alvoPeca = peca;
                        Rotulo = rotulo;
                    }
                }
            }
        }

        private void Interagir()
        {
            Partida partida = Partida.Instancia;
            if (alvoItem != null)
            {
                Vector3 posItem = alvoItem.transform.position;
                bool naAgua = alvoItem.Boiando;
                string idItem = alvoItem.Definicao != null ? alvoItem.Definicao.id : null;
                partida.Coletar(alvoItem.Definicao, alvoItem.Quantidade);
                if (!string.IsNullOrEmpty(alvoItem.IdIlha)) partida.Estado.coletadosNaIlha.Add(alvoItem.IdIlha);
                alvoItem.Devolver(); // volta para o pool
                alvoItem = null;
                EfeitosColeta.AoColetar(idItem, posItem, naAgua); // P7-03: folhas e respingo ao coletar
            }
            else if (alvoPeca != null)
            {
                alvoPeca.Jangada.Interagir(alvoPeca.Celula, alvoPeca.EhEstacao);
            }
        }

        private void Atacar()
        {
            Partida partida = Partida.Instancia;
            if (!PodeAtacar) return;
            if (animacaoMao == null) animacaoMao = GetComponentInChildren<AnimacaoMao>();
            if (animacaoMao != null) animacaoMao.Golpear(); // P4-03
            bool acertou = partida.Tubarao != null && partida.Tubarao.PodeSerAtingido(jogador.Cabeca, alcanceLanca);
            SensacaoCamera.TremerGolpe(acertou); // P7-02: tremida curta ao golpear
            if (acertou)
            {
                partida.Tubarao.Atingir();
            }
        }
    }
}
