using Jogo.Core;
using TMPro;
using UnityEngine;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>Menu de pausa: Continuar em latão, Diário, Salvar e Configurações em madeira e Novo jogo em perigo.</summary>
    public partial class HUD
    {
        private void CriarPainelMenu()
        {
            painelMenu = CriarPainelBase("Pausa", Meio, Vector2.zero, new Vector2(600f, 700f), out RectTransform t);

            Texto("Titulo", t, CimaMeio, new Vector2(0f, -52f), new Vector2(380f, 54f),
                Textos.T("hud.pausa"), 40f, TemaUI.TextoClaro);
            BotaoIcone("Fechar", t, CimaDireita, new Vector2(-52f, -52f), 88f, "fechar",
                AlternarMenu, Superficie.Madeira);

            BotaoTexto("Continuar", t, Meio, new Vector2(0f, 196f), new Vector2(420f, 88f),
                Textos.T("hud.continuar"), AlternarMenu, Superficie.Latao, 28f);

            BotaoTexto("Diario", t, Meio, new Vector2(0f, 94f), new Vector2(420f, 88f),
                Textos.T("hud.mapa_diario"), AbrirDiario, Superficie.Madeira, 26f);

            BotaoTexto("Salvar", t, Meio, new Vector2(0f, -8f), new Vector2(420f, 88f),
                Textos.T("hud.salvar"), () =>
                {
                    if (Partida.Instancia == null) return;
                    // Só diz "Jogo salvo" quando gravou de verdade (E1a).
                    bool salvou = Partida.Instancia.Salvar();
                    Partida.Instancia.Avisar(Textos.T(salvou ? "aviso.jogo_salvo" : "aviso.jogo_nao_salvo"));
                }, Superficie.Madeira, 28f);

            BotaoTexto("Configuracoes", t, Meio, new Vector2(0f, -110f), new Vector2(420f, 88f),
                Textos.T("config.titulo"), AbrirConfiguracoes, Superficie.Madeira, 26f);

            BotaoTexto("Novo", t, Meio, new Vector2(0f, -212f), new Vector2(420f, 88f),
                Textos.T("hud.novo_jogo"), () =>
                {
                    if (Partida.Instancia != null) Partida.Instancia.NovoJogo();
                }, Superficie.Perigo, 28f);

            Texto("Aviso", t, Meio, new Vector2(0f, -298f), new Vector2(520f, 32f),
                Textos.T("hud.apagar_progresso"), 17f, Transparencia(TemaUI.TextoClaro, 0.72f),
                false, TextAlignmentOptions.Center, false);
        }
    }
}
