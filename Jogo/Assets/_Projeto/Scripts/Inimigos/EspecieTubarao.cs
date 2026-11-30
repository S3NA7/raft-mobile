using Jogo.Core;
using UnityEngine;

namespace Jogo.Inimigos
{
    [CreateAssetMenu(fileName = "comum", menuName = "Jogo/Inimigos/Espécie de tubarão")]
    public sealed class EspecieTubarao : ScriptableObject
    {
        public string id = LogicaTubarao.IdComum;
        [Min(1f)] public float vida = 280f;
        [Min(0f)] public float velocidade = 3.2f;
        [Tooltip("Velocidade máxima da investida, em metros por segundo.")]
        [Min(0f)] public float investida = 4.5f;
        [Min(0f)] public float danoJangada = 12f;
        [Tooltip("Intervalo mínimo e máximo entre encontros, como no Balanceamento atual.")]
        public Vector2 intervaloAtaques = new Vector2(90f, 130f);
        [Tooltip("Intervalo entre mordidas durante o ataque à jangada (Tubarao.Update atual).")]
        [Min(0f)] public float intervaloMordidas = 2.5f;
        [Min(1)] public int golpesParaEspantar = 3;
        [Min(0f)] public float invulnerabilidade = 0.35f;
        [Tooltip("Ajuste inicial proposto: após este tempo sem dano aceito, começa outra sequência.")]
        [Min(0f)] public float tempoSemApanhar = 5f;
        [Min(0f)] public float tempoRenascer = 150f;
        [Min(1)] public int atoMinimo = 1;
        [Tooltip("Multiplica a suavidadeDirecao do nado; 1 preserva a curva atual.")]
        [Min(0f)] public float multiplicadorCurva = 1f;
        public PilhaItem[] saque = { new PilhaItem { id = "carne_tubarao", quantidade = 2 } };
        public GameObject prefab;

        /// <summary>Copiar na inicialização; nenhum acesso ao Resources por quadro.</summary>
        public ParametrosTubarao Parametros => new ParametrosTubarao(id, vida, invulnerabilidade,
            tempoSemApanhar, tempoRenascer, golpesParaEspantar, atoMinimo);

        /// <summary>
        /// Somente para assets NOVOS. Números da V2-03 e propostas ajustáveis ficam neste SO.
        /// Comum copia o balanceamento atual, exceto vida, invulnerabilidade e os três golpes.
        /// O martelo rende mais do item já existente; não depende de item ou modelo inventado.
        /// </summary>
        public void AplicarPadroesIniciais(Balanceamento atual, bool martelo)
        {
            if (atual != null)
            {
                danoJangada = atual.danoMordidaJangada;
                intervaloAtaques = new Vector2(atual.intervaloAtaqueMinimo, atual.intervaloAtaqueMaximo);
                tempoRenascer = atual.tempoRenascerTubarao;
                saque = new[] { new PilhaItem { id = "carne_tubarao", quantidade = atual.carnePorTubarao } };
            }
            if (!martelo) return;
            id = LogicaTubarao.IdMartelo;
            vida = 450f;
            velocidade = 4f;
            investida = 5.5f;
            danoJangada *= 1.5f;
            atoMinimo = 3;
            multiplicadorCurva = 1.25f;
            saque = new[] { new PilhaItem { id = "carne_tubarao", quantidade =
                atual != null ? (int)System.Math.Min(int.MaxValue, (long)System.Math.Max(1, atual.carnePorTubarao) * 2) : 4 } };
            prefab = null;
        }
    }
}
