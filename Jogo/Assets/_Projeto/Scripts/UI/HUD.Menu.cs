using Jogo.Core;
using TMPro;
using UnityEngine;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>Menu de pausa: Continuar em latão, Salvar em madeira e Novo jogo em perigo.</summary>
    public partial class HUD
    {
        private void CriarPainelMenu()
        {
            painelMenu = CriarPainelBase("Pausa", Meio, Vector2.zero, new Vector2(580f, 600f), out RectTransform t);

            Texto("Titulo", t, CimaMeio, new Vector2(0f, -52f), new Vector2(440f, 54f),
                Textos.T("hud.pausa"), 40f, TemaUI.TextoClaro);
            BotaoFechar(t, AlternarMenu);

            BotaoTexto("Continuar", t, Meio, new Vector2(0f, 118f), new Vector2(410f, 80f),
                Textos.T("hud.continuar"), AlternarMenu, Superficie.Latao, 28f);

            BotaoTexto("Diario", t, Meio, new Vector2(0f, 20f), new Vector2(410f, 80f),
                Textos.T("hud.mapa_diario"), AbrirDiario, Superficie.Madeira, 26f);

            BotaoTexto("Salvar", t, Meio, new Vector2(0f, -78f), new Vector2(410f, 80f),
                Textos.T("hud.salvar"), () =>
                {
                    if (Partida.Instancia == null) return;
                    // Só diz "Jogo salvo" quando gravou de verdade (E1a).
                    bool salvou = Partida.Instancia.Salvar();
                    Partida.Instancia.Avisar(Textos.T(salvou ? "aviso.jogo_salvo" : "aviso.jogo_nao_salvo"));
                }, Superficie.Madeira, 28f);

            BotaoTexto("Novo", t, Meio, new Vector2(0f, -176f), new Vector2(410f, 80f),
                Textos.T("hud.novo_jogo"), () =>
                {
                    if (Partida.Instancia != null) Partida.Instancia.NovoJogo();
                }, Superficie.Perigo, 28f);

            Texto("Aviso", t, Meio, new Vector2(0f, -244f), new Vector2(520f, 30f),
                Textos.T("hud.apagar_progresso"), 17f, Transparencia(TemaUI.TextoClaro, 0.72f),
                false, TextAlignmentOptions.Center, false);
        }
    }
}
