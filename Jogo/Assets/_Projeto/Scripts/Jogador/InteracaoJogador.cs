using Jogo.Construcao;
using Jogo.Core;
using Jogo.Interacao;
using Jogo.Itens;
using UnityEngine;
namespace Jogo.Jogador
{
    /// <summary>Seleção por cone e prioridade, preservando o raio da mira para peças.</summary>
    [DefaultExecutionOrder(70)]
    public class InteracaoJogador : MonoBehaviour
    {
        [SerializeField] private JogadorControle jogador;
        [SerializeField] private ConstrutorJogador construtor;
        [SerializeField] private float alcance = 3f;
        [SerializeField] private float alcanceLanca = 4.5f;
        private IInteragivel alvo;
        private ContextoInteracao contexto;
        private FerramentasJogador ferramentas;
        private AnimacaoMao animacaoMao;
        public string Rotulo { get; private set; }
        public bool PodeAtacar
        {
            get
            {
                if (ferramentas == null) return false;
                foreach (string id in FerramentasJogador.Todas)
                    if (BancoItens.Item(id).acaoPrincipal == AcaoPrincipal.CorpoACorpo && ferramentas.Disponivel(id)) return true;
                return false;
            }
        }
        private void Awake()
        {
            ferramentas = GetComponent<FerramentasJogador>();
            animacaoMao = GetComponentInChildren<AnimacaoMao>(true);
        }
        private void Update()
        {
            if (Entrada.AcaoBloqueada || (construtor != null && construtor.Ativo)) { alvo = null; Rotulo = null; return; }
            EncontrarAlvo();
            if (Entrada.Interagir && alvo != null) { alvo.Interagir(contexto); alvo = null; Rotulo = null; }
            if (Entrada.Atacar || (Entrada.AcaoPrincipalApertou && ferramentas != null && ferramentas.Acao == AcaoPrincipal.CorpoACorpo)) Atacar();
        }
        private void EncontrarAlvo()
        {
            alvo = null; Rotulo = null;
            var partida = Partida.Instancia;
            if (partida == null || jogador == null) return;
            Transform cabeca = jogador.Cabeca;
            string item = ferramentas != null ? ferramentas.Selecionada : null;
            int prioridade = int.MinValue; float notaMelhor = float.MaxValue;
            var candidatos = RegistroInteracao.Cone;
            for (int i = 0; i < candidatos.Count; i++)
            {
                var candidato = candidatos[i];
                if (candidato.ponto == null) continue;
                Vector3 delta = candidato.ponto.position - cabeca.position;
                float distancia = delta.magnitude, angulo = Vector3.Angle(cabeca.forward, delta);
                if (!SelecaoInteracao.NoCone(distancia, angulo, alcance)) continue;
                var c = new ContextoInteracao(partida, item, distancia, jogador.Yaw);
                float nota = angulo + distancia * 5f;
                if (!candidato.alvo.PodeInteragir(c) || !SelecaoInteracao.Melhor(candidato.alvo.Prioridade, nota, prioridade, notaMelhor)) continue;
                alvo = candidato.alvo; contexto = c; prioridade = alvo.Prioridade; notaMelhor = nota;
            }
            if (Physics.Raycast(cabeca.position, cabeca.forward, out RaycastHit acerto, alcance, ~0, QueryTriggerInteraction.Ignore)
                && RegistroInteracao.Tentar(acerto.collider, out var peca))
            {
                var c = new ContextoInteracao(partida, item, acerto.distance, jogador.Yaw);
                if (peca.PodeInteragir(c) && SelecaoInteracao.Melhor(peca.Prioridade, acerto.distance * 5f, prioridade, notaMelhor))
                { alvo = peca; contexto = c; }
            }
            if (alvo != null) Rotulo = alvo.Rotulo(contexto);
        }
        private void Atacar()
        {
            if (!PodeAtacar) return;
            var partida = Partida.Instancia;
            if (animacaoMao != null) animacaoMao.Golpear();
            bool acertou = partida.Tubarao != null && partida.Tubarao.PodeSerAtingido(jogador.Cabeca, alcanceLanca);
            SensacaoCamera.TremerGolpe(acertou);
            if (acertou) partida.Tubarao.Atingir();
        }
    }
}
