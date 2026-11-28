using Jogo.Core;
using Jogo.Interacao;
using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>Peça de puzzle que reage ao botão Usar (alavanca, símbolo, braseiro, fechadura, encaixe, colecionável).</summary>
    public interface IAcionavelPuzzle
    {
        bool Acionar(string itemNaMao);
        string RotuloSugerido();
    }

    /// <summary>
    /// Liga as peças de puzzle ao Usar da E1b (IInteragivel) sem cada uma conhecer a interação: entra no
    /// registro em cone (a mesma seleção generosa dos itens boiando, boa no toque) e delega para a peça.
    /// Adicionado sozinho pelas peças que pedem o Usar ([RequireComponent]).
    /// </summary>
    [DisallowMultipleComponent]
    public class InteragivelPuzzle : MonoBehaviour, IInteragivel
    {
        [Tooltip("Maior = escolhido primeiro quando há mais de um alvo na mira.")]
        [SerializeField] private int prioridade = 20;

        private IAcionavelPuzzle peca;

        public int Prioridade => prioridade;

        private void Awake() => peca = GetComponent<IAcionavelPuzzle>();

        private void OnEnable() => RegistroInteracao.RegistrarCone(this, transform);
        private void OnDisable() => RegistroInteracao.RemoverCone(this);

        public bool PodeInteragir(in ContextoInteracao contexto) => peca != null && isActiveAndEnabled;

        public string Rotulo(in ContextoInteracao contexto)
        {
            if (peca == null) return string.Empty;
            if (peca is Colecionavel colecionavel)
            {
                switch (colecionavel.Tipo)
                {
                    case TipoColecionavel.Pista: return Textos.T("puzzle.pegar_pista");
                    case TipoColecionavel.Chave: return Textos.T("puzzle.pegar_chave");
                    case TipoColecionavel.Blueprint: return Textos.T("puzzle.pegar_projeto");
                    case TipoColecionavel.Recurso: return Textos.T("puzzle.pegar_recurso");
                    default: return Textos.T("puzzle.pegar_reliquia");
                }
            }
            return peca.RotuloSugerido();
        }

        public ResultadoInteracao Interagir(in ContextoInteracao contexto)
        {
            if (peca == null) return ResultadoInteracao.Indisponivel;
            return peca.Acionar(contexto.itemNaMao) ? ResultadoInteracao.Concluida : ResultadoInteracao.Indisponivel;
        }
    }
}
