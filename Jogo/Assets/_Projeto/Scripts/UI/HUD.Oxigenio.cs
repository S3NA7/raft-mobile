using Jogo.Core;
using UnityEngine;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>
    /// Fôlego embaixo d'água (E8): barra fina com ícone de bolha no topo central, abaixo da bússola, que só
    /// aparece com a cabeça submersa ou enquanto o ar ainda não encheu. Fica vermelha e pisca com pouco ar.
    /// </summary>
    public partial class HUD
    {
        private const float LarguraOxigenio = 260f;
        private RectTransform grupoOxigenio;
        private Image barraOxigenio;
        private float oxigenioMostrado = -1f;

        private void CriarOxigenio()
        {
            grupoOxigenio = Novo("Oxigenio", dinamico, CimaMeio, new Vector2(0f, -222f), new Vector2(LarguraOxigenio + 60f, 30f));
            Image icone = Imagem("Icone", grupoOxigenio, Meio, new Vector2(-LarguraOxigenio * 0.5f - 18f, 0f), Vector2.one * 26f,
                IconeTemaOuReserva("ic_sede", "gota"), TemaUI.TextoClaro);
            icone.preserveAspect = true;
            Placa("Trilho", grupoOxigenio, Meio, new Vector2(10f, 0f), new Vector2(LarguraOxigenio + 4f, 12f), Superficie.Trilho);
            barraOxigenio = Placa("Ar", grupoOxigenio, Meio, new Vector2(10f - LarguraOxigenio * 0.5f, 0f),
                new Vector2(LarguraOxigenio, 8f), Superficie.Preenchimento);
            barraOxigenio.rectTransform.pivot = new Vector2(0f, 0.5f);
            barraOxigenio.color = TemaUI.BarraSede;
            grupoOxigenio.gameObject.SetActive(false);
        }

        private void AtualizarOxigenio()
        {
            if (grupoOxigenio == null) return;
            var jogador = Partida.Instancia != null ? Partida.Instancia.Jogador : null;
            float fracao = jogador != null ? jogador.FracaoOxigenio : 1f;
            bool mostrar = jogador != null && (jogador.CabecaSubmersa || fracao < 0.999f);
            if (grupoOxigenio.gameObject.activeSelf != mostrar) grupoOxigenio.gameObject.SetActive(mostrar);
            if (!mostrar) return;
            if (!Mathf.Approximately(fracao, oxigenioMostrado))
            {
                oxigenioMostrado = fracao;
                barraOxigenio.rectTransform.sizeDelta = new Vector2(LarguraOxigenio * fracao, 8f);
                barraOxigenio.enabled = fracao > 0.001f;
            }
            bool pouco = fracao < 0.25f;
            barraOxigenio.color = pouco
                ? Color.Lerp(TemaUI.Perigo, TemaUI.TextoClaro, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f))
                : TemaUI.BarraSede;
        }
    }
}
