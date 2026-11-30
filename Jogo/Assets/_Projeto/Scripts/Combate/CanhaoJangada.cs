using Jogo.Core;
using Jogo.Interacao;
using Jogo.Jogador;
using UnityEngine;

namespace Jogo.Combate
{
    [DefaultExecutionOrder(49)] // segura os pés antes do movimento do jogador (50), mantendo o olhar livre
    public sealed class CanhaoJangada : MonoBehaviour, IInteragivel
    {
        [SerializeField] private Transform articulacao, cano;
        private Arma operador;
        public Transform Cano => cano;
        public int Prioridade => 50;
        private void Start() => BuscarOperador();
        private void BuscarOperador()
        {
            var local = RegistroJogadores.Local as IJogadorLocal;
            var ferramentas = local != null && local.Transform != null ? local.Transform.GetComponent<FerramentasJogador>() : null;
            operador = ferramentas != null ? ferramentas.Combate : null;
        }
        private void Update()
        {
            if (operador == null || operador.Canhao != this || Entrada.AcaoBloqueada) return;
            Entrada.Mover = Vector2.zero; Entrada.Pular = false;
        }
        private void OnEnable() => RegistroInteracao.RegistrarCone(this, transform);
        private void OnDisable()
        {
            RegistroInteracao.RemoverCone(this);
            if (operador != null && operador.Canhao == this) operador.SairDoCanhao();
        }
        public bool PodeOperar(IJogadorAlvo jogador)
        {
            var config = ConfiguracaoCombate.Atual;
            return isActiveAndEnabled && cano != null && jogador != null && jogador.Ativo &&
                jogador.Estado == EstadoJogadorAlvo.Vivo && jogador.IdPlataforma == "jangada" && config != null &&
                Vector3.Distance(jogador.Posicao, transform.position) <= config.distanciaOperarCanhao;
        }
        public bool PodeInteragir(in ContextoInteracao contexto) => contexto.capacidades is Partida && PodeOperar(RegistroJogadores.Local);
        public string Rotulo(in ContextoInteracao contexto) => Textos.T("combate.usar_canhao");
        public ResultadoInteracao Interagir(in ContextoInteracao contexto)
        {
            if (!PodeInteragir(contexto)) return ResultadoInteracao.Indisponivel;
            BuscarOperador();
            if (operador == null) return ResultadoInteracao.Indisponivel;
            operador.Assumir(this); return ResultadoInteracao.Concluida;
        }
        public void Mirar(Vector3 direcao)
        {
            if (articulacao != null && direcao.sqrMagnitude > 0f) articulacao.rotation = Quaternion.LookRotation(direcao, transform.up);
        }
    }
}
