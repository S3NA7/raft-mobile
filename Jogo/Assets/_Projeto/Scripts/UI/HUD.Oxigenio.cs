using Jogo.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>
    /// Fôlego embaixo d'água (E8 / M3-01): placa compacta no estilo TemaUI no topo central, abaixo dos avisos,
    /// com ícone de bolha (ou sede como reserva), trilho + preenchimento e leitura numérica em Fredoka.
    /// Só aparece com a cabeça submersa ou enquanto o ar ainda está enchendo. Zero alocação por quadro.
    /// </summary>
    public partial class HUD
    {
        private const float LarguraOxigenio = 230f;

        private Image placaOxigenio;
        private Image iconeOxigenio;
        private Image barraOxigenio;
        private TextMeshProUGUI numeroOxigenio;
        private float oxigenioMostrado = -1f;
        private int porcentagemOxigenioMostrada = -1;
        private bool poucoOxigenioMostrado;
        private bool estadoOxigenioAplicado;

        private void CriarOxigenio()
        {
            placaOxigenio = Placa("Oxigenio", dinamico, CimaMeio, new Vector2(0f, FaixaBarraY), new Vector2(356f, 44f), Superficie.Painel);
            placaOxigenio.color = new Color(1f, 1f, 1f, 0.86f);

            // Usa ícone de bolha se existir no TemaUI; caso contrário cai no ícone de sede sem inventar arte.
            iconeOxigenio = Imagem("Icone", placaOxigenio.transform, Meio, new Vector2(-148f, 0f), Vector2.one * 26f,
                IconeTemaOuReserva("ic_bolha", "gota"), TemaUI.BarraSede);
            iconeOxigenio.preserveAspect = true;

            Placa("Trilho", placaOxigenio.transform, Meio, new Vector2(-4f, 0f),
                new Vector2(LarguraOxigenio + 4f, 14f), Superficie.Trilho);

            barraOxigenio = Placa("Ar", placaOxigenio.transform, Meio, new Vector2(-4f - LarguraOxigenio * 0.5f, 0f),
                new Vector2(LarguraOxigenio, 10f), Superficie.Preenchimento);
            barraOxigenio.rectTransform.pivot = new Vector2(0f, 0.5f);
            barraOxigenio.color = TemaUI.BarraSede;

            numeroOxigenio = Texto("Numero", placaOxigenio.transform, Meio, new Vector2(142f, 0f),
                new Vector2(52f, 30f), "", 20f, TemaUI.TextoClaro, true, TextAlignmentOptions.Center, true);

            placaOxigenio.gameObject.SetActive(false);
            dinamico.SetAsLastSibling();
        }

        private void AtualizarOxigenio()
        {
            if (placaOxigenio == null) return;
            var jogador = Partida.Instancia != null ? Partida.Instancia.Jogador : null;
            float fracao = jogador != null ? Mathf.Clamp01(jogador.FracaoOxigenio) : 1f;
            bool mostrar = (jogador != null && (jogador.CabecaSubmersa || fracao < 0.999f)) || ModoFoto == ModoFotoHUD.Perigo;
            if (placaOxigenio.gameObject.activeSelf != mostrar)
            {
                placaOxigenio.gameObject.SetActive(mostrar);
                if (!mostrar) return;
                estadoOxigenioAplicado = false;
            }
            if (!mostrar) return;

            if (oxigenioMostrado < 0f || Mathf.Abs(fracao - oxigenioMostrado) > 0.0005f)
            {
                oxigenioMostrado = fracao;
                barraOxigenio.rectTransform.sizeDelta = new Vector2(LarguraOxigenio * fracao, 10f);
                bool temAr = fracao > 0.001f;
                if (barraOxigenio.enabled != temAr) barraOxigenio.enabled = temAr;
            }

            int porcentagem = Mathf.CeilToInt(fracao * 100f);
            if (porcentagem != porcentagemOxigenioMostrada)
            {
                porcentagemOxigenioMostrada = porcentagem;
                numeroOxigenio.SetText("{0}", porcentagem);
            }

            bool pouco = fracao < 0.25f;
            if (!estadoOxigenioAplicado || pouco != poucoOxigenioMostrado)
            {
                estadoOxigenioAplicado = true;
                poucoOxigenioMostrado = pouco;
                EstiloUI.Aplicar(placaOxigenio, pouco ? Superficie.Perigo : Superficie.Painel);
                placaOxigenio.color = pouco ? Color.white : new Color(1f, 1f, 1f, 0.86f);
                iconeOxigenio.color = pouco ? TemaUI.TextoClaro : TemaUI.BarraSede;
                if (!pouco) barraOxigenio.color = TemaUI.BarraSede;
            }

            if (pouco)
            {
                float onda = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
                barraOxigenio.color = Color.Lerp(TemaUI.Latao, TemaUI.TextoClaro, onda);
                placaOxigenio.color = Transparencia(Color.white, 0.86f + 0.14f * onda);
            }
        }
    }
}
