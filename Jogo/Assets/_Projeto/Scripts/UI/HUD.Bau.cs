using Jogo.Core;
using Jogo.Itens;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>
    /// Tela dividida do baú (V1-03): mochila à esquerda, baú à direita (12 ou 24 espaços).
    /// Toque simples transfere a pilha. A mochila chega pelo aviso que a HUD já recebe do inventário; do baú, a tela
    /// continua assinando o último aberto, então abrir, fechar e transferir não criam lixo.
    /// Bloqueia os controles (Entrada.Bloqueado) sem pausar o jogo.
    /// </summary>
    public partial class HUD
    {
        private const int MaximoEspacosBau = BausDaJangada.EspacosGrande;
        private const int ColunasBau = 4;
        private const float LarguraSlotBau = 154f;
        private const float AlturaSlotBau = 88f;
        private const float PassoXBau = 164f;
        private const float PassoYBau = 94f;
        private const float MargemEsquerdaBau = 23f;
        private const float AlturaRolagemMochilaBau = 546f;
        private const float AlturaRolagemBau = 474f;

        private TransicaoPainelUI painelBau;
        private TextMeshProUGUI tituloBau;
        private TextMeshProUGUI subtituloBau;
        private RectTransform gradeMochilaBau;
        private RectTransform gradeBau;
        private readonly SlotGradeUI[] slotsMochilaBau = new SlotGradeUI[MaximoEspacosMochila];
        private readonly SlotGradeUI[] slotsBau = new SlotGradeUI[MaximoEspacosBau];
        private RecipienteItens mochilaInscritaBau;
        private RecipienteItens bauInscrito;
        private RecipienteItens bauAssinado; // o último aberto, mesmo com a tela fechada (bauInscrito = null ignora os avisos)
        private System.Action<int> avisoEspacoBau;
        private string ultimoTipoBau;
        private int versaoTextosBau = -1;
        private int ultimaCapacidadeMochilaBau = -1;
        private int ultimaCapacidadeBau = -1;
        private bool fechandoBauInterno;

        public bool BauAberto => painelBau != null && painelBau.Aberto;

        private void CriarPainelBau()
        {
            painelBau = CriarPainelBase("Bau", Meio, new Vector2(0f, -12f), new Vector2(1520f, 744f), out RectTransform t);

            Image iconeTitulo = Imagem("Icone", t, CimaMeio, new Vector2(-170f, -44f), Vector2.one * 44f,
                IconeTemaOuReserva("ic_bau", "mochila"), TemaUI.Latao);
            iconeTitulo.preserveAspect = true;
            tituloBau = Texto("Titulo", t, CimaMeio, new Vector2(20f, -44f), new Vector2(440f, 54f),
                Textos.T("hud.bau_pequeno"), 38f, TemaUI.TextoClaro);
            BotaoFechar(t, FecharPainelBauPeloBotao);

            // Lado esquerdo: mochila (barra de 8 separada + 20 a 28 espaços).
            Image esquerda = Placa("Mochila bau", t, Meio, new Vector2(-368f, -36f), new Vector2(716f, 620f), Superficie.Pergaminho);
            Texto("Cabecalho", esquerda.transform, CimaMeio, new Vector2(0f, -30f), new Vector2(600f, 40f),
                Textos.T("hud.mochila"), 26f, TemaUI.TextoEscuro, true, TextAlignmentOptions.Center, false);
            CriarRolagem(esquerda.transform, new Vector2(0f, -26f), new Vector2(692f, AlturaRolagemMochilaBau), true, out gradeMochilaBau);

            for (int i = 0; i < Inventario.EspacosBarra; i++)
            {
                int col = i % ColunasMochila;
                int lin = i / ColunasMochila;
                Vector2 pos = new Vector2(MargemEsquerdaGrade + LarguraSlotGrade * 0.5f + col * PassoXGrade,
                    -10f - AlturaSlotGrade * 0.5f - lin * PassoYGrade);
                int indiceLocal = i;
                slotsMochilaBau[i] = CriarSlotGrade("Mochila espaco " + i, gradeMochilaBau, pos,
                    new Vector2(LarguraSlotGrade, AlturaSlotGrade), i + 1, () => AoClicarEspacoMochilaBau(indiceLocal));
            }

            Image separador = Placa("Separador barra bau", gradeMochilaBau, CimaEsquerda,
                new Vector2(346f, -206f), new Vector2(640f, 3f), Superficie.Preenchimento);
            separador.color = Transparencia(TemaUI.LataoBorda, 0.55f);

            for (int i = Inventario.EspacosBarra; i < MaximoEspacosMochila; i++)
            {
                int k = i - Inventario.EspacosBarra;
                int col = k % ColunasMochila;
                int lin = k / ColunasMochila;
                Vector2 pos = new Vector2(MargemEsquerdaGrade + LarguraSlotGrade * 0.5f + col * PassoXGrade,
                    InicioYMochila - AlturaSlotGrade * 0.5f - lin * PassoYGrade);
                int indiceLocal = i;
                slotsMochilaBau[i] = CriarSlotGrade("Mochila espaco " + i, gradeMochilaBau, pos,
                    new Vector2(LarguraSlotGrade, AlturaSlotGrade), 0, () => AoClicarEspacoMochilaBau(indiceLocal));
                if (i >= Inventario.EspacosBarra + Inventario.EspacosMochila)
                    slotsMochilaBau[i].objeto.SetActive(false);
            }

            // Lado direito: conteúdo do baú (12 ou 24 espaços em 4 colunas) + botões de ação.
            Image direita = Placa("Conteudo bau", t, Meio, new Vector2(368f, -36f), new Vector2(716f, 620f), Superficie.Pergaminho);
            subtituloBau = Texto("Cabecalho", direita.transform, CimaMeio, new Vector2(0f, -30f), new Vector2(600f, 40f),
                Textos.T("hud.bau_pequeno"), 26f, TemaUI.TextoEscuro, true, TextAlignmentOptions.Center, false);
            CriarRolagem(direita.transform, new Vector2(0f, 10f), new Vector2(692f, AlturaRolagemBau), true, out gradeBau);

            for (int i = 0; i < MaximoEspacosBau; i++)
            {
                int col = i % ColunasBau;
                int lin = i / ColunasBau;
                Vector2 pos = new Vector2(MargemEsquerdaBau + LarguraSlotBau * 0.5f + col * PassoXBau,
                    -10f - AlturaSlotBau * 0.5f - lin * PassoYBau);
                int indiceLocal = i;
                slotsBau[i] = CriarSlotGrade("Bau espaco " + i, gradeBau, pos,
                    new Vector2(LarguraSlotBau, AlturaSlotBau), 0, () => AoClicarEspacoBau(indiceLocal));
                if (i >= BausDaJangada.EspacosPequeno)
                    slotsBau[i].objeto.SetActive(false);
            }

            BotaoTexto("Guardar iguais", direita.transform, Meio, new Vector2(-224f, -268f), new Vector2(212f, 54f),
                Textos.T("hud.guardar_iguais"), AoClicarGuardarIguaisBau, Superficie.Madeira, 19f, false);
            BotaoTexto("Pegar tudo", direita.transform, Meio, new Vector2(0f, -268f), new Vector2(212f, 54f),
                Textos.T("hud.pegar_tudo"), AoClicarPegarTudoBau, Superficie.Latao, 20f, false);
            BotaoTexto("Ordenar bau", direita.transform, Meio, new Vector2(224f, -268f), new Vector2(212f, 54f),
                Textos.T("hud.ordenar"), AoClicarOrdenarBau, Superficie.Madeira, 20f, false);
        }

        private void AoMudarBau()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || partida.BauAberto == null)
            {
                FecharPainelBau(avisarPartida: false);
                AtualizarBloqueio();
                return;
            }
            AbrirPainelBau(partida.BauAberto, partida.TipoBauAberto);
        }

        private void AtualizarBau()
        {
            if (!BauAberto) return;
            Partida partida = Partida.Instancia;
            if (partida == null || partida.BauAberto == null)
            {
                FecharPainelBau(avisarPartida: false);
                AtualizarBloqueio();
                return;
            }
            if (!ReferenceEquals(partida.BauAberto, bauInscrito))
            {
                AbrirPainelBau(partida.BauAberto, partida.TipoBauAberto);
            }
        }

        private void AbrirPainelBau(RecipienteItens bau, string tipo)
        {
            Partida partida = Partida.Instancia;
            if (painelBau == null || partida == null || bau == null) return;

            FecharPaineis(manterBau: true);
            DesinscreverBau();

            mochilaInscritaBau = partida.Inventario.Espacos;
            bauInscrito = bau;
            AssinarBau(bau);

            if (ultimoTipoBau != tipo || versaoTextosBau != Textos.Versao)
            {
                ultimoTipoBau = tipo;
                versaoTextosBau = Textos.Versao;
                string titulo = TituloBau(tipo);
                tituloBau.text = titulo;
                subtituloBau.text = titulo;
            }

            SincronizarGradeMochilaNoBau();
            SincronizarGradeBau();

            painelBau.Mostrar(true);
            AtualizarBloqueio();
        }

        private void ReatrelarMochilaNoBau()
        {
            Partida partida = Partida.Instancia;
            if (!BauAberto || partida == null || partida.Inventario == null) return;
            RecipienteItens novaMochila = partida.Inventario.Espacos;
            if (ReferenceEquals(novaMochila, mochilaInscritaBau))
            {
                SincronizarGradeMochilaNoBau();
                return;
            }
            mochilaInscritaBau = novaMochila;
            SincronizarGradeMochilaNoBau();
        }

        private void FecharPainelBauPeloBotao()
        {
            Partida partida = Partida.Instancia;
            if (partida != null && partida.BauAberto != null)
            {
                FecharPainelBau(avisarPartida: true);
            }
            else
            {
                FecharPainelBau(avisarPartida: false);
            }
            AtualizarBloqueio();
        }

        private void FecharPainelBau(bool avisarPartida)
        {
            DesinscreverBau();
            if (painelBau != null && painelBau.Aberto) painelBau.Mostrar(false);

            if (!avisarPartida || fechandoBauInterno) return;
            Partida partida = Partida.Instancia;
            if (partida == null || partida.BauAberto == null) return;

            fechandoBauInterno = true;
            try
            {
                partida.FecharBau();
            }
            finally
            {
                fechandoBauInterno = false;
            }
        }

        private void DesinscreverBau()
        {
            mochilaInscritaBau = null;
            bauInscrito = null;
        }

        /// <summary>Assina só quando muda de baú: assinar e cancelar a cada abertura criava ~860 B por vez.</summary>
        private void AssinarBau(RecipienteItens bau)
        {
            if (ReferenceEquals(bauAssinado, bau)) return;
            if (avisoEspacoBau == null) avisoEspacoBau = AoMudarEspacoNoBau;
            if (bauAssinado != null) bauAssinado.EspacoMudou -= avisoEspacoBau;
            bauAssinado = bau;
            if (bauAssinado != null) bauAssinado.EspacoMudou += avisoEspacoBau;
        }

        private void SincronizarGradeMochilaNoBau()
        {
            if (mochilaInscritaBau == null) return;
            int cap = Mathf.Min(mochilaInscritaBau.Capacidade, MaximoEspacosMochila);
            if (cap != ultimaCapacidadeMochilaBau)
            {
                ultimaCapacidadeMochilaBau = cap;
                int linhasAposBarra = (Mathf.Max(0, cap - Inventario.EspacosBarra) + ColunasMochila - 1) / ColunasMochila;
                gradeMochilaBau.sizeDelta = new Vector2(692f, Mathf.Max(AlturaRolagemMochilaBau, -InicioYMochila + linhasAposBarra * PassoYGrade + 16f));
            }
            for (int i = 0; i < MaximoEspacosMochila; i++)
            {
                bool ativo = i < cap;
                if (slotsMochilaBau[i].objeto.activeSelf != ativo) slotsMochilaBau[i].objeto.SetActive(ativo);
                if (ativo) AoMudarEspacoMochilaNoBau(i);
            }
        }

        private void SincronizarGradeBau()
        {
            if (bauInscrito == null) return;
            int cap = Mathf.Min(bauInscrito.Capacidade, MaximoEspacosBau);
            if (cap != ultimaCapacidadeBau)
            {
                ultimaCapacidadeBau = cap;
                int linhas = (cap + ColunasBau - 1) / ColunasBau;
                gradeBau.sizeDelta = new Vector2(692f, Mathf.Max(AlturaRolagemBau, linhas * PassoYBau + 20f));
            }
            for (int i = 0; i < MaximoEspacosBau; i++)
            {
                bool ativo = i < cap;
                if (slotsBau[i].objeto.activeSelf != ativo) slotsBau[i].objeto.SetActive(ativo);
                if (ativo) AoMudarEspacoNoBau(i);
            }
        }

        private void AoMudarEspacoMochilaNoBau(int indice)
        {
            if (mochilaInscritaBau == null || indice < 0 || indice >= MaximoEspacosMochila || indice >= mochilaInscritaBau.Capacidade) return;
            EspacoItem espaco = mochilaInscritaBau.Espaco(indice);
            bool temDurabilidade = !espaco.Vazio && mochilaInscritaBau.Regra(espaco.id).usos > 0;
            AplicarVisualSlotGrade(slotsMochilaBau[indice], espaco, temDurabilidade, false);
        }

        private void AoMudarEspacoNoBau(int indice)
        {
            if (bauInscrito == null || indice < 0 || indice >= MaximoEspacosBau || indice >= bauInscrito.Capacidade) return;
            EspacoItem espaco = bauInscrito.Espaco(indice);
            bool temDurabilidade = !espaco.Vazio && bauInscrito.Regra(espaco.id).usos > 0;
            AplicarVisualSlotGrade(slotsBau[indice], espaco, temDurabilidade, false);
        }

        private void AoClicarEspacoMochilaBau(int indice)
        {
            Partida partida = Partida.Instancia;
            if (partida == null || mochilaInscritaBau == null || bauInscrito == null) return;
            if (indice < 0 || indice >= mochilaInscritaBau.Capacidade) return;

            EspacoItem antes = mochilaInscritaBau.Espaco(indice);
            if (antes.Vazio || mochilaInscritaBau.Regra(antes.id).fixo) return;

            int movidos = TransferenciaItens.MoverPilha(mochilaInscritaBau, indice, bauInscrito);
            if (movidos > 0) partida.Inventario.GuardarSobras();
            if (movidos < antes.quantidade) partida.Avisar(Textos.T("hud.mochila_cheia"));
        }

        private void AoClicarEspacoBau(int indice)
        {
            Partida partida = Partida.Instancia;
            if (partida == null || mochilaInscritaBau == null || bauInscrito == null) return;
            if (indice < 0 || indice >= bauInscrito.Capacidade) return;

            EspacoItem antes = bauInscrito.Espaco(indice);
            if (antes.Vazio) return;

            int movidos = TransferenciaItens.MoverPilha(bauInscrito, indice, mochilaInscritaBau, Inventario.EspacosBarra);
            if (movidos > 0) partida.Inventario.GuardarSobras();
            if (movidos < antes.quantidade) partida.Avisar(Textos.T("hud.mochila_cheia"));
        }

        private void AoClicarGuardarIguaisBau()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || mochilaInscritaBau == null || bauInscrito == null) return;

            int movidos = TransferenciaItens.GuardarIguais(mochilaInscritaBau, bauInscrito, Inventario.EspacosBarra);
            if (movidos > 0) partida.Inventario.GuardarSobras();
            if (TemItemIgualNaoMovido(mochilaInscritaBau, bauInscrito, Inventario.EspacosBarra))
                partida.Avisar(Textos.T("hud.mochila_cheia"));
        }

        private void AoClicarPegarTudoBau()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || mochilaInscritaBau == null || bauInscrito == null) return;

            int movidos = TransferenciaItens.PegarTudo(bauInscrito, mochilaInscritaBau, Inventario.EspacosBarra);
            if (movidos > 0) partida.Inventario.GuardarSobras();
            if (TemItemNoRecipiente(bauInscrito))
                partida.Avisar(Textos.T("hud.mochila_cheia"));
        }

        private void AoClicarOrdenarBau()
        {
            if (bauInscrito == null) return;
            bauInscrito.Ordenar(CompararEspacos, 0);
        }

        private static bool TemItemNoRecipiente(RecipienteItens recipiente)
        {
            for (int i = 0; i < recipiente.Capacidade; i++)
                if (!recipiente.Espaco(i).Vazio) return true;
            return false;
        }

        private static bool TemItemIgualNaoMovido(RecipienteItens origem, RecipienteItens destino, int inicio)
        {
            for (int i = inicio; i < origem.Capacidade; i++)
            {
                EspacoItem e = origem.Espaco(i);
                if (!e.Vazio && !origem.Regra(e.id).fixo && destino.Quantidade(e.id) > 0) return true;
            }
            return false;
        }

        private static string TituloBau(string tipo)
        {
            if (tipo == BausDaJangada.Pequeno) return Textos.T("hud.bau_pequeno");
            if (tipo == BausDaJangada.Grande) return Textos.T("hud.bau_grande");
            return string.IsNullOrEmpty(tipo) ? Textos.T("hud.bau_pequeno") : Textos.T("hud." + tipo);
        }
    }
}
