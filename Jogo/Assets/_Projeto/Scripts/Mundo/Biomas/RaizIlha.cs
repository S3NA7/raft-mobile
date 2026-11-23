using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Fica na RAIZ da cena de uma ilha temática (E4). O SistemaIlhas acha esta raiz depois de carregar,
    /// posiciona pela origem flutuante, registra na OrigemFlutuante e liga os filhos em lotes por quadro
    /// (a cena é salva com os filhos desligados para a ativação não travar: GDD 0.2).
    /// </summary>
    [DisallowMultipleComponent]
    public class RaizIlha : MonoBehaviour
    {
        [Tooltip("Id do BiomaDefinicao desta ilha.")]
        public string idBioma = "";
        [Tooltip("Quantos filhos ligar por quadro ao chegar perto.")]
        [Min(1)] public int filhosPorQuadro = 8;

        private int proximoFilho;

        /// <summary>Terminou de ligar todos os filhos?</summary>
        public bool Pronta => proximoFilho >= transform.childCount;

        /// <summary>Prepara a ativação em lotes (chame logo depois de carregar e posicionar).</summary>
        public void ComecarAtivacao()
        {
            proximoFilho = 0;
            for (int i = 0; i < transform.childCount; i++) transform.GetChild(i).gameObject.SetActive(false);
        }

        /// <summary>Liga o próximo lote de filhos. Devolve true quando todos já estão ligados.</summary>
        public bool AtivarProximoLote()
        {
            int fim = Mathf.Min(transform.childCount, proximoFilho + filhosPorQuadro);
            for (; proximoFilho < fim; proximoFilho++) transform.GetChild(proximoFilho).gameObject.SetActive(true);
            return Pronta;
        }
    }
}
