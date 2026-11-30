using System;
using Jogo.Core;
using Jogo.Interacao;
using UnityEngine;

namespace Jogo.Construcao
{
    /// <summary>
    /// Folha articulada de uma porta da construção 3D (fica fora da malha combinada do setor).
    /// Anima o giro local de 0° a 100° em 0,35 s sem alocação e desliga o <see cref="Update"/>
    /// (<c>enabled = false</c>) quando chega à pose final.
    /// <para>
    /// Implementa <see cref="IInteragivel"/>: o registro no <see cref="RegistroInteracao"/> acompanha
    /// o ciclo de vida do objeto (<see cref="Configurar"/> / <see cref="OnDestroy"/>) para que
    /// desligar <c>enabled</c> ao fim da animação não impeça novas interações.
    /// </para>
    /// </summary>
    public sealed class PortaConstruida : MonoBehaviour, IInteragivel
    {
        public const float AnguloAberta = 100f;
        public const float DuracaoAnimacao = 0.35f;

        private PecaConstruida peca;
        private Action<PecaConstruida> aoAlternar;
        private Collider[] colisores;
        private Quaternion rotacaoBase = Quaternion.identity;
        private bool baseCapturada;
        private float progresso;
        private float progressoAlvo;
        private float anguloAtual;

        public PecaConstruida Peca => peca;
        public float AnguloAtual => anguloAtual;
        public bool Animando => enabled;
        public int Prioridade => 25;

        private void Awake()
        {
            CapturarBaseSeNecessario();
            if (peca == null) enabled = false;
        }

        private void OnDestroy()
        {
            RegistroInteracao.Remover(colisores);
            colisores = null;
        }

        /// <summary>
        /// Vincula a folha aos dados da peça e ao callback do dono. Começa já na pose de
        /// <see cref="PecaConstruida.aberta"/>, sem animar e com <c>enabled = false</c>.
        /// </summary>
        public void Configurar(PecaConstruida peca, Action<PecaConstruida> aoAlternar)
        {
            CapturarBaseSeNecessario();
            RegistroInteracao.Remover(colisores);

            this.peca = peca;
            this.aoAlternar = aoAlternar;
            colisores = GetComponentsInChildren<Collider>(true);
            if (this.peca != null && colisores != null && colisores.Length > 0)
            {
                RegistroInteracao.Registrar(this, colisores);
            }

            progressoAlvo = this.peca != null && this.peca.aberta ? 1f : 0f;
            progresso = progressoAlvo;
            AplicarGiro();
            enabled = false;
        }

        /// <summary>
        /// Acompanha o valor atual de <see cref="PecaConstruida.aberta"/> alterado pelo dono
        /// e liga a animação suave apenas se a folha precisar se mover.
        /// </summary>
        public void AtualizarEstado()
        {
            progressoAlvo = peca != null && peca.aberta ? 1f : 0f;
            if (Mathf.Approximately(progresso, progressoAlvo))
            {
                progresso = progressoAlvo;
                AplicarGiro();
                enabled = false;
                return;
            }
            enabled = true;
        }

        /// <summary>Avança a animação em <paramref name="dt"/> segundos. Usado pelo <see cref="Update"/> e pelos testes.</summary>
        public void AvancarAnimacao(float dt)
        {
            if (dt <= 0f) return;

            progresso = Mathf.MoveTowards(progresso, progressoAlvo, dt / DuracaoAnimacao);
            AplicarGiro();

            if (Mathf.Approximately(progresso, progressoAlvo))
            {
                progresso = progressoAlvo;
                AplicarGiro();
                enabled = false;
            }
        }

        public bool PodeInteragir(in ContextoInteracao contexto)
        {
            return this != null && gameObject.activeInHierarchy && peca != null;
        }

        public string Rotulo(in ContextoInteracao contexto)
        {
            if (peca == null) return null;
            return Textos.T(peca.aberta ? "porta.fechar" : "porta.abrir");
        }

        public ResultadoInteracao Interagir(in ContextoInteracao contexto)
        {
            if (!PodeInteragir(in contexto)) return ResultadoInteracao.Indisponivel;
            aoAlternar?.Invoke(peca);
            return ResultadoInteracao.Concluida;
        }

        private void Update()
        {
            AvancarAnimacao(Time.deltaTime);
        }

        private void CapturarBaseSeNecessario()
        {
            if (baseCapturada) return;
            rotacaoBase = transform.localRotation;
            baseCapturada = true;
        }

        private void AplicarGiro()
        {
            float suave = progresso * progresso * (3f - 2f * progresso);
            anguloAtual = suave * AnguloAberta;
            transform.localRotation = rotacaoBase * Quaternion.Euler(0f, anguloAtual, 0f);
        }
    }
}
