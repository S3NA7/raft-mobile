using Jogo.Core;
using Jogo.Eventos;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>
    /// Tela do resgate (E12, GDD 14): abre ~4 s depois do <see cref="DiretorFinal.Resgatado"/> (dá para ver o bote
    /// chegando), pausa o jogo e mostra os números da campanha, "Continuar no modo livre" e "Créditos"
    /// (Resources/Textos/creditos.txt). Não reabre depois de vista (EstadoJogo.final.telaVista).
    /// </summary>
    public partial class HUD
    {
        private TransicaoPainelUI painelFinal;
        private TextMeshProUGUI textoEstatisticasFinal;
        private TextMeshProUGUI textoCreditosFinal;
        private GameObject blocoEstatisticasFinal;
        private GameObject blocoCreditosFinal;
        private float abrirFinalEm = -1f;

        public bool FinalAberto => painelFinal != null && painelFinal.Visivel;

        private void CriarPainelFinal()
        {
            painelFinal = CriarPainelBase("Final", Meio, Vector2.zero, new Vector2(1100f, 680f), out RectTransform t);
            Texto("Titulo", t, CimaMeio, new Vector2(0f, -62f), new Vector2(900f, 70f), Textos.T("final.titulo"), 52f, TemaUI.Latao);
            Texto("Frase", t, CimaMeio, new Vector2(0f, -122f), new Vector2(900f, 40f), Textos.T("final.frase"), 24f, TemaUI.TextoClaro);

            blocoEstatisticasFinal = new GameObject("Estatisticas", typeof(RectTransform));
            blocoEstatisticasFinal.transform.SetParent(t, false);
            textoEstatisticasFinal = Texto("Numeros", blocoEstatisticasFinal.transform, Meio, new Vector2(0f, 10f), new Vector2(760f, 300f),
                "", 27f, TemaUI.TextoClaro, true, TextAlignmentOptions.Center, true);

            blocoCreditosFinal = new GameObject("Creditos", typeof(RectTransform));
            blocoCreditosFinal.transform.SetParent(t, false);
            textoCreditosFinal = Texto("Texto", blocoCreditosFinal.transform, Meio, new Vector2(0f, 10f), new Vector2(940f, 380f),
                "", 19f, TemaUI.TextoClaro, true, TextAlignmentOptions.Top, true);
            blocoCreditosFinal.SetActive(false);

            BotaoTexto("Continuar", t, BaixoMeio, new Vector2(-190f, 70f), new Vector2(340f, 72f),
                Textos.T("final.continuar"), FecharFinal, Superficie.Latao, 24f, true);
            BotaoTexto("Creditos", t, BaixoMeio, new Vector2(190f, 70f), new Vector2(300f, 72f),
                Textos.T("final.creditos"), AlternarCreditosFinal, Superficie.Madeira, 24f, false);
            painelFinal.Mostrar(false);

            DiretorFinal.Resgatado -= AoResgatar;
            DiretorFinal.Resgatado += AoResgatar;
        }

        private void AoResgatar()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || partida.Estado.final.telaVista) return;
            abrirFinalEm = Time.unscaledTime + 4f;
        }

        /// <summary>Menu de depuração ("Ver tela do resgate") e o resgate.</summary>
        public void AbrirTelaFinal()
        {
            Partida partida = Partida.Instancia;
            if (painelFinal == null || partida == null) return;
            FecharPaineis();
            var s = EstatisticasFinal.Montar(partida.Estado, Mathf.Max(1f, Balanceamento.Atual.duracaoDiaMinutos * 60f));
            textoEstatisticasFinal.text = Textos.F("final.estatisticas", s.dias, s.nivel, s.ilhasVisitadas, s.colecionaveis,
                s.itensColetados, s.tubaroesRepelidos, s.receitas);
            blocoEstatisticasFinal.SetActive(true);
            blocoCreditosFinal.SetActive(false);
            painelFinal.Mostrar(true);
            partida.Estado.final.telaVista = true;
        }

        private void AtualizarFinal()
        {
            if (abrirFinalEm < 0f || Time.unscaledTime < abrirFinalEm) return;
            abrirFinalEm = -1f;
            AbrirTelaFinal();
        }

        private void AlternarCreditosFinal()
        {
            bool creditos = !blocoCreditosFinal.activeSelf;
            if (creditos && string.IsNullOrEmpty(textoCreditosFinal.text))
            {
                TextAsset arquivo = Resources.Load<TextAsset>("Textos/creditos");
                textoCreditosFinal.text = arquivo != null ? arquivo.text : "";
            }
            blocoCreditosFinal.SetActive(creditos);
            blocoEstatisticasFinal.SetActive(!creditos);
        }

        private void FecharFinal()
        {
            if (painelFinal != null) painelFinal.Mostrar(false);
            Partida.Instancia?.Avisar(Textos.T("final.modo_livre"));
        }
    }
}
