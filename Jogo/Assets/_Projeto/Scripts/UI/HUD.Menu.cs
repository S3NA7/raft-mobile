using Jogo.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>Menu de pausa: Continuar em latão, Salvar em madeira e Novo jogo em perigo.</summary>
    public partial class HUD
    {
        private void CriarPainelMenu()
        {
            painelMenu = CriarPainelBase("Pausa", Meio, Vector2.zero, new Vector2(580f, 660f), out RectTransform t);

            Texto("Titulo", t, CimaMeio, new Vector2(0f, -52f), new Vector2(440f, 54f),
                Textos.T("hud.pausa"), 40f, TemaUI.TextoClaro);
            BotaoFechar(t, AlternarMenu);

            BotaoTexto("Continuar", t, Meio, new Vector2(0f, 162f), new Vector2(410f, 80f),
                Textos.T("hud.continuar"), AlternarMenu, Superficie.Latao, 28f);

            BotaoTexto("Diario", t, Meio, new Vector2(0f, 68f), new Vector2(410f, 80f),
                Textos.T("hud.mapa_diario"), AbrirDiario, Superficie.Madeira, 26f);

            BotaoTexto("Salvar", t, Meio, new Vector2(0f, -26f), new Vector2(410f, 80f),
                Textos.T("hud.salvar"), () =>
                {
                    if (Partida.Instancia == null) return;
                    // Só diz "Jogo salvo" quando gravou de verdade (E1a).
                    bool salvou = Partida.Instancia.Salvar();
                    Partida.Instancia.Avisar(Textos.T(salvou ? "aviso.jogo_salvo" : "aviso.jogo_nao_salvo"));
                }, Superficie.Madeira, 28f);

            // M2-04: som ligado/desligado (fica salvo no aparelho).
            TextMeshProUGUI textoSom = null;
            Button botaoSom = BotaoTexto("Som", t, Meio, new Vector2(0f, -110f), new Vector2(410f, 64f),
                TextoSom(), () =>
                {
                    Jogo.Audio.SistemaAudio.Mudo = !Jogo.Audio.SistemaAudio.Mudo;
                    if (textoSom != null) textoSom.text = TextoSom();
                }, Superficie.Madeira, 24f);
            textoSom = botaoSom.GetComponentInChildren<TextMeshProUGUI>(true);

            BotaoTexto("Novo", t, Meio, new Vector2(0f, -200f), new Vector2(410f, 80f),
                Textos.T("hud.novo_jogo"), () =>
                {
                    if (Partida.Instancia != null) Partida.Instancia.NovoJogo();
                }, Superficie.Perigo, 28f);

            Texto("Aviso", t, Meio, new Vector2(0f, -268f), new Vector2(520f, 30f),
                Textos.T("hud.apagar_progresso"), 17f, Transparencia(TemaUI.TextoClaro, 0.72f),
                false, TextAlignmentOptions.Center, false);
        }

        private static string TextoSom() =>
            Textos.T(Jogo.Audio.SistemaAudio.Mudo ? "hud.som_desligado" : "hud.som_ligado");
    }
}
