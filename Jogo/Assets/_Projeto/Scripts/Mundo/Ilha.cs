using System.Collections.Generic;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Itens;
using Jogo.Jogador;
using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// A primeira ilha. O visual (praia, morro, palmeiras) é montado pelo menu do editor;
    /// este script coloca a ilha no caminho da jangada, cria os recursos no chão e avisa
    /// quando ela aparece e quando o jogador pisa nela. Se a jangada passar direto,
    /// uma nova ilha aparece mais à frente (o jogador nunca fica sem saída).
    /// </summary>
    public class Ilha : MonoBehaviour
    {
        /// <summary>O jogador pisou na ilha comum pela primeira vez (E4: XP de descoberta, uma vez só).</summary>
        public static event System.Action PrimeiraChegada;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEventos() => PrimeiraChegada = null;

        [SerializeField] private Transform jangada;
        [SerializeField] private FlutuacaoJangada flutuacao;
        private IJogadorLocal jogador;

        // Recursos espalhados pela ilha (posição local; a altura é achada no chão).
        private static readonly string[] TiposRecurso =
        {
            "peca_motor", "peca_motor", "pedra", "pedra", "pedra",
            "batata", "batata", "batata", "folha", "folha", "tabua", "tabua",
            "coco", "coco", "coco", "coco", "coco",
        };
        private static readonly Vector3[] PosicoesRecurso =
        {
            new Vector3(4f, 0f, -5f), new Vector3(-6f, 0f, 3f), new Vector3(8f, 0f, 2f), new Vector3(-3f, 0f, -8f),
            new Vector3(10f, 0f, -4f), new Vector3(-9f, 0f, -2f), new Vector3(2f, 0f, 9f), new Vector3(-1f, 0f, -10f),
            new Vector3(7f, 0f, 6f), new Vector3(-8f, 0f, 6f), new Vector3(9f, 0f, -7f), new Vector3(-11f, 0f, 1f),
            // cocos caídos ao pé das palmeiras
            new Vector3(-7.2f, 0f, -3.3f), new Vector3(6.9f, 0f, 6.3f), new Vector3(-4.1f, 0f, 7.3f), new Vector3(9.1f, 0f, -0.4f), new Vector3(-9.1f, 0f, 3.7f),
        };

        private readonly List<ItemFlutuante> recursos = new List<ItemFlutuante>();
        private bool avistada;
        private bool jogadorEstavaNaIlha; // para salvar a cada chegada (de fora para dentro)

        public void Posicionar(Vector3 posicao, List<string> coletados)
        {
            transform.position = new Vector3(posicao.x, 0f, posicao.z);
            // Também vale quando a cena de estresse posiciona a ilha por fora da Partida.
            if (Partida.Instancia != null && Partida.Instancia.Estado != null)
            {
                Partida.Instancia.Estado.posicaoIlha = transform.position;
                Partida.Instancia.Estado.ilhaPosicionada = true;
            }
            Physics.SyncTransforms();
            CriarRecursos(coletados);
        }

        private void CriarRecursos(List<string> coletados)
        {
            // Só devolve o que ainda é desta ilha: um recurso já pego pode ter voltado ao mundo como
            // entulho (o pool reaproveita), e aí ele não tem mais o IdIlha.
            foreach (ItemFlutuante recurso in recursos)
            {
                if (recurso != null && recurso.gameObject.activeSelf && !string.IsNullOrEmpty(recurso.IdIlha)) recurso.Devolver();
            }
            recursos.Clear();

            for (int i = 0; i < TiposRecurso.Length; i++)
            {
                string id = "ilha_" + i;
                if (coletados != null && coletados.Contains(id)) continue;

                Vector3 ponto = transform.TransformPoint(PosicoesRecurso[i]);
                if (!Physics.Raycast(ponto + Vector3.up * 30f, Vector3.down, out RaycastHit chao, 60f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (chao.collider.GetComponentInParent<Ilha>() != this) continue;

                ItemDefinicao definicao = BancoItens.Item(TiposRecurso[i]);
                if (definicao == null) continue;

                ItemFlutuante item = ItemFlutuante.Criar(definicao, chao.point + Vector3.up * 0.05f);
                item.Boiando = false;
                item.IdIlha = id;
                recursos.Add(item);
            }
        }

        private void Update()
        {
            Partida partida = Partida.Instancia;
            if (partida == null) return;
            jogador = RegistroJogadores.Local as IJogadorLocal;
            if (jogador == null) return;
            EstadoJogo estado = partida.Estado;

            Vector3 distancia = transform.position - jangada.position;
            distancia.y = 0f;

            if (!avistada && distancia.magnitude < 125f)
            {
                avistada = true;
                partida.Avisar(Textos.T("aviso.ilha"));
            }
            else if (distancia.magnitude > 170f)
            {
                avistada = false;
            }

            // Save automático a cada chegada num local (seção 7.8); o aviso só na primeira vez.
            if (jogador.NaIlha && !jogadorEstavaNaIlha)
            {
                if (!estado.chegouNaIlha)
                {
                    estado.chegouNaIlha = true;
                    partida.Avisar(Textos.T("aviso.terra"));
                    PrimeiraChegada?.Invoke();
                }
                partida.Salvar();
            }
            jogadorEstavaNaIlha = jogador.NaIlha;

            // A jangada passou direto (ou foi para longe com a vela): uma ilha nova aparece à frente.
            bool ficouParaTras = Vector3.Dot(distancia, partida.DirecaoMovimento) < -160f || distancia.magnitude > 450f;
            if (!flutuacao.Ancorada && !jogador.NaIlha && !jogador.Nadando && ficouParaTras)
            {
                estado.posicaoIlha = partida.PosicaoIlhaAFrente();
                estado.coletadosNaIlha.Clear();
                Posicionar(estado.posicaoIlha, estado.coletadosNaIlha);
            }
        }
    }
}
