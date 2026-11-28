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
        private bool detalhesMarcados;

        /// <summary>Camada das peças pequenas (cortadas de longe pela câmera, E13). ProjectSettings: camada 8.</summary>
        public const int CamadaDetalhe = 8;
        /// <summary>Peça "pequena": a maior dimensão cabe nisto (m).</summary>
        public const float TamanhoDetalhe = 2.5f;

        /// <summary>Terminou de ligar todos os filhos?</summary>
        public bool Pronta => proximoFilho >= transform.childCount;

        /// <summary>Prepara a ativação em lotes (chame logo depois de carregar e posicionar).</summary>
        public void ComecarAtivacao()
        {
            proximoFilho = 0;
            for (int i = 0; i < transform.childCount; i++) transform.GetChild(i).gameObject.SetActive(false);
            MarcarDetalhes();
        }

        /// <summary>
        /// Otimização (E13): pedrinhas, capim, conchas, coletáveis… vão para a camada "Detalhe", que a câmera corta
        /// de longe (GerenciadorQualidade.AjustarCamera). Uma vez por carregamento, pela malha (funciona desligado).
        /// O terreno e as peças grandes ficam sempre visíveis.
        /// </summary>
        private void MarcarDetalhes()
        {
            if (detalhesMarcados) return;
            detalhesMarcados = true;
            MeshFilter[] malhas = GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < malhas.Length; i++)
                if (EhDetalhe(malhas[i])) malhas[i].gameObject.layer = CamadaDetalhe;
        }

        /// <summary>
        /// Peça pequena que pode sumir de longe? NUNCA para o que o jogador precisa achar (M1-04): qualquer coisa
        /// dentro de um interagível, gatilho, controlador de puzzle ou colecionável fica sempre visível.
        /// </summary>
        public static bool EhDetalhe(MeshFilter mf)
        {
            if (mf == null || mf.sharedMesh == null) return false;
            if (mf.GetComponentInParent<Jogo.Interacao.IInteragivel>(true) != null) return false;
            if (mf.GetComponentInParent<Jogo.Puzzles.Gatilho>(true) != null) return false;
            if (mf.GetComponentInParent<Jogo.Puzzles.ControladorPuzzle>(true) != null) return false;
            if (mf.GetComponentInParent<Jogo.Puzzles.Colecionavel>(true) != null) return false;
            Vector3 tamanho = Vector3.Scale(mf.sharedMesh.bounds.size, mf.transform.lossyScale);
            float maior = Mathf.Max(Mathf.Abs(tamanho.x), Mathf.Max(Mathf.Abs(tamanho.y), Mathf.Abs(tamanho.z)));
            return maior <= TamanhoDetalhe;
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
