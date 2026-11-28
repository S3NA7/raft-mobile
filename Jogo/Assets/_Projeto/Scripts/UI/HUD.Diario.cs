using System;
using System.Collections.Generic;
using Jogo.Core;
using Jogo.Progressao;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>
    /// Painel "Mapa e diário" acessível pelo menu de pausa (E2 / M3-01):
    /// organizado em 3 abas limpas (Ilhas, Pistas/Puzzles e Progresso) no estilo TemaUI (madeira, latão,
    /// pergaminho 9-slice e Fredoka). Reaproveita um único pool de cartões sem LayoutGroup nem trabalho no Update.
    /// </summary>
    public partial class HUD
    {
        private enum AbaDiario { Ilhas = 0, Pistas = 1, Progresso = 2 }

        private const float LarguraBarraXPDiario = 160f;
        private const float AlturaListaDiario = 464f;

        private sealed class CartaoDiarioUI
        {
            public GameObject objeto;
            public RectTransform rect;
            public Image fundo;
            public Image icone;
            public TextMeshProUGUI titulo;
            public TextMeshProUGUI detalhe;
            public bool destacado;
        }

        private TransicaoPainelUI painelDiario;
        private TextMeshProUGUI resumoNivelDiario;
        private TextMeshProUGUI resumoColecionaveisDiario;
        private Image barraXPDiario;
        private readonly Image[] fundosAbasDiario = new Image[3];
        private RectTransform listaConteudoDiario;
        private TextMeshProUGUI textoVazioDiario;
        private readonly List<CartaoDiarioUI> cartoesDiario = new List<CartaoDiarioUI>(16);
        private AbaDiario abaDiarioAtual = AbaDiario.Ilhas;

        public bool DiarioAberto => painelDiario != null && painelDiario.Aberto;

        private void CriarPainelDiario()
        {
            painelDiario = CriarPainelBase("Diario", Meio, new Vector2(0f, -12f), new Vector2(1340f, 700f), out RectTransform t);

            // Botão voltar ao menu de pausa + título com ícone + botão fechar.
            BotaoTexto("Voltar", t, CimaEsquerda, new Vector2(104f, -46f), new Vector2(152f, 56f),
                Textos.T("hud.voltar"), VoltarDoDiarioParaMenu, Superficie.Madeira, 21f, false);

            Image iconeTitulo = Imagem("Icone diario", t, CimaMeio, new Vector2(-176f, -44f), Vector2.one * 42f,
                IconeTemaOuReserva("ic_diario", "ancora"), TemaUI.Latao);
            iconeTitulo.preserveAspect = true;

            Texto("Titulo", t, CimaMeio, new Vector2(22f, -44f), new Vector2(400f, 52f),
                Textos.T("hud.mapa_diario"), 36f, TemaUI.TextoClaro);
            BotaoFechar(t, FecharDiarioTotal);

            // Faixa de resumo: nível/XP com barra fina à esquerda, colecionáveis X/Y à direita.
            resumoNivelDiario = Texto("Resumo nivel", t, CimaEsquerda, new Vector2(216f, -96f), new Vector2(352f, 32f),
                "", 21f, TemaUI.Latao, true, TextAlignmentOptions.MidlineLeft, true);

            Placa("XP diario trilho", t, CimaEsquerda, new Vector2(486f, -96f),
                new Vector2(LarguraBarraXPDiario + 4f, 12f), Superficie.Trilho);
            barraXPDiario = Placa("XP diario preenchimento", t, CimaEsquerda,
                new Vector2(486f - LarguraBarraXPDiario * 0.5f, -96f),
                new Vector2(LarguraBarraXPDiario, 8f), Superficie.Preenchimento);
            barraXPDiario.rectTransform.pivot = new Vector2(0f, 0.5f);
            barraXPDiario.color = TemaUI.Latao;

            resumoColecionaveisDiario = Texto("Resumo colecionaveis", t, CimaDireita, new Vector2(-216f, -96f), new Vector2(352f, 32f),
                "", 21f, TemaUI.TextoClaro, true, TextAlignmentOptions.MidlineRight, true);

            // 3 abas limpas (latão na ativa, madeira nas inativas).
            fundosAbasDiario[0] = CriarBotaoAbaDiario(t, "Aba ilhas", -310f, Textos.T("hud.diario_aba_ilhas"), AbaDiario.Ilhas);
            fundosAbasDiario[1] = CriarBotaoAbaDiario(t, "Aba pistas", 0f, Textos.T("hud.diario_aba_pistas"), AbaDiario.Pistas);
            fundosAbasDiario[2] = CriarBotaoAbaDiario(t, "Aba progresso", 310f, Textos.T("hud.diario_aba_progresso"), AbaDiario.Progresso);

            // Área única de pergaminho rolável sem LayoutGroup (cartões posicionados por coordenadas fixas).
            Image pergaminho = Placa("Pergaminho diario", t, CimaMeio, new Vector2(0f, -432f), new Vector2(1260f, 488f), Superficie.Pergaminho);
            CriarRolagem(pergaminho.transform, Vector2.zero, new Vector2(1232f, AlturaListaDiario), true, out listaConteudoDiario);

            textoVazioDiario = Texto("Vazio diario", listaConteudoDiario, CimaEsquerda, new Vector2(616f, -96f), new Vector2(1100f, 48f),
                "", 24f, Transparencia(TemaUI.TextoEscuro, 0.58f), false, TextAlignmentOptions.Center, false);
            textoVazioDiario.gameObject.SetActive(false);

            AtualizarVisualAbasDiario();
        }

        private Image CriarBotaoAbaDiario(Transform pai, string nome, float posX, string rotulo, AbaDiario aba)
        {
            Button botao = BotaoTexto(nome, pai, CimaMeio, new Vector2(posX, -148f), new Vector2(290f, 54f),
                rotulo, () => SelecionarAbaDiario(aba), Superficie.Madeira, 22f, false);
            return (Image)botao.targetGraphic;
        }

        public void AbrirDiario()
        {
            if (painelDiario == null) return;
            FecharPaineis();
            painelDiario.Mostrar(true);
            AtualizarVisualAbasDiario();
            AtualizarDiario();
            AtualizarBloqueio();
        }

        private void SelecionarAbaDiario(AbaDiario aba)
        {
            if (abaDiarioAtual == aba) return;
            abaDiarioAtual = aba;
            AtualizarVisualAbasDiario();
            AtualizarDiario();
        }

        private void AtualizarVisualAbasDiario()
        {
            int selecionada = (int)abaDiarioAtual;
            for (int i = 0; i < fundosAbasDiario.Length; i++)
            {
                if (fundosAbasDiario[i] == null) continue;
                PintarBotaoTexto(fundosAbasDiario[i], i == selecionada ? Superficie.Latao : Superficie.Madeira);
            }
        }

        private void VoltarDoDiarioParaMenu()
        {
            if (painelDiario != null) painelDiario.Mostrar(false);
            if (painelMenu != null) painelMenu.Mostrar(true);
            AtualizarBloqueio();
        }

        private void FecharDiarioTotal()
        {
            FecharPaineis();
            AtualizarBloqueio();
        }

        private void AtualizarDiario()
        {
            Partida partida = Partida.Instancia;
            EstadoJogo estado = partida != null ? partida.Estado : null;

            // Resumo de nível, XP e barra fina.
            SistemaProgressao prog = progressaoLigada != null ? progressaoLigada : SistemaProgressao.Instancia;
            int nivel = prog != null ? prog.Nivel : (estado != null && estado.progressao != null ? estado.progressao.nivel : 1);
            int xp = prog != null ? prog.XP : (estado != null && estado.progressao != null ? estado.progressao.xp : 0);
            int xpProx = prog != null ? prog.XPProximoNivel : 0;
            float fracaoXP = prog != null ? prog.FracaoNivel : (xpProx > 0 ? Mathf.Clamp01((float)xp / xpProx) : 1f);

            resumoNivelDiario.text = xpProx > 0
                ? Textos.F("hud.diario_resumo_nivel", nivel, xp, xpProx)
                : Textos.F("hud.nivel_maximo", nivel);

            if (barraXPDiario != null)
            {
                barraXPDiario.rectTransform.sizeDelta = new Vector2(LarguraBarraXPDiario * fracaoXP, 8f);
                barraXPDiario.enabled = fracaoXP > 0.002f;
            }

            // Contagem total de colecionáveis em todas as ilhas registradas.
            int totalColecionaveisAchados = 0;
            int totalColecionaveisEsperados = 0;
            if (estado != null && estado.ilhas != null)
            {
                for (int i = 0; i < estado.ilhas.Count; i++)
                {
                    DadosIlhaTematica ilha = estado.ilhas[i];
                    if (ilha == null) continue;
                    int achados = ilha.colecionaveis != null ? ilha.colecionaveis.Count : 0;
                    totalColecionaveisAchados += achados;
                    totalColecionaveisEsperados += TotalColecionaveisDoBioma(ilha.bioma, achados);
                }
            }
            resumoColecionaveisDiario.text = Textos.F("hud.diario_colecionaveis_contagem",
                totalColecionaveisAchados, totalColecionaveisEsperados);

            // Preenche a aba atual reaproveitando o mesmo pool de cartões (2 colunas, sem LayoutGroup).
            int quantidade = 0;
            string mensagemVazio;
            switch (abaDiarioAtual)
            {
                case AbaDiario.Pistas:
                    quantidade = PreencherAbaPistasDiario(estado);
                    mensagemVazio = Textos.T("hud.diario_sem_registros");
                    break;
                case AbaDiario.Progresso:
                    quantidade = PreencherAbaProgressoDiario(prog, nivel);
                    mensagemVazio = Textos.T("hud.diario_sem_registros");
                    break;
                default:
                    quantidade = PreencherAbaIlhasDiario(estado);
                    mensagemVazio = Textos.T("hud.diario_sem_ilhas");
                    break;
            }

            for (int i = quantidade; i < cartoesDiario.Count; i++)
            {
                if (cartoesDiario[i].objeto.activeSelf) cartoesDiario[i].objeto.SetActive(false);
            }

            bool vazio = quantidade == 0;
            textoVazioDiario.gameObject.SetActive(vazio);
            if (vazio) textoVazioDiario.text = mensagemVazio;

            int linhas = (quantidade + 1) / 2;
            listaConteudoDiario.sizeDelta = new Vector2(1232f, Mathf.Max(AlturaListaDiario, linhas * 98f + 22f));
            listaConteudoDiario.anchoredPosition = Vector2.zero;
        }

        private int PreencherAbaIlhasDiario(EstadoJogo estado)
        {
            int indice = 0;
            if (estado == null) return 0;

            if (estado.chegouNaIlha)
            {
                ConfigurarCartaoDiario(
                    indice++,
                    IconeTemaOuReserva("ic_ilha", "folha"),
                    TemaUI.TextoEscuro,
                    Textos.T("diario.ilha_comum"),
                    TemaUI.TextoEscuro,
                    Textos.T("hud.diario_visitada"),
                    destacado: false);
            }

            if (estado.ilhas != null)
            {
                for (int i = 0; i < estado.ilhas.Count; i++)
                {
                    DadosIlhaTematica ilha = estado.ilhas[i];
                    if (ilha == null) continue;

                    int achados = ilha.colecionaveis != null ? ilha.colecionaveis.Count : 0;
                    int puzzles = ilha.puzzlesResolvidos != null ? ilha.puzzlesResolvidos.Count : 0;
                    if (!ilha.visitada && achados == 0 && puzzles == 0) continue;

                    int esperados = TotalColecionaveisDoBioma(ilha.bioma, achados);
                    bool completa = ilha.visitada && esperados > 0 && achados >= esperados;
                    ConfigurarCartaoDiario(
                        indice++,
                        IconeTemaOuReserva("ic_ilha", "folha"),
                        completa ? TemaUI.LataoBorda : TemaUI.TextoEscuro,
                        NomeBiomaDiario(ilha.bioma, ilha.id),
                        TemaUI.TextoEscuro,
                        MontarDetalheIlha(ilha, achados, esperados),
                        destacado: completa);
                }
            }

            return indice;
        }

        private int PreencherAbaPistasDiario(EstadoJogo estado)
        {
            int indice = 0;
            if (estado == null || estado.ilhas == null) return 0;

            for (int i = 0; i < estado.ilhas.Count; i++)
            {
                DadosIlhaTematica ilha = estado.ilhas[i];
                if (ilha == null) continue;

                string nomeIlha = NomeBiomaDiario(ilha.bioma, ilha.id);
                int puzzles = ilha.puzzlesResolvidos != null ? ilha.puzzlesResolvidos.Count : 0;
                if (puzzles > 0)
                {
                    ConfigurarCartaoDiario(
                        indice++,
                        IconeTemaOuReserva("ic_xp", "martelo"),
                        TemaUI.LataoBorda,
                        Textos.F("hud.diario_puzzles_ilha", nomeIlha),
                        TemaUI.TextoEscuro,
                        Textos.F("hud.diario_puzzles", puzzles),
                        destacado: true);
                }

                if (ilha.colecionaveis == null) continue;
                for (int c = 0; c < ilha.colecionaveis.Count; c++)
                {
                    string idColecionavel = ilha.colecionaveis[c];
                    if (string.IsNullOrEmpty(idColecionavel)) continue;

                    bool ehPistaOuMapa =
                        idColecionavel.IndexOf("pista", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        idColecionavel.IndexOf("mapa", StringComparison.OrdinalIgnoreCase) >= 0;

                    string rotulo = Textos.Tentar("colecionavel." + idColecionavel, out string texto) ? texto : idColecionavel;
                    ConfigurarCartaoDiario(
                        indice++,
                        ehPistaOuMapa ? IconeTemaOuReserva("ic_diario", "folha") : IconeTemaOuReserva("ic_xp", "folha"),
                        ehPistaOuMapa ? TemaUI.TextoEscuro : TemaUI.LataoBorda,
                        rotulo,
                        TemaUI.TextoEscuro,
                        nomeIlha,
                        destacado: !ehPistaOuMapa);
                }
            }

            return indice;
        }

        private int PreencherAbaProgressoDiario(SistemaProgressao prog, int nivelAtual)
        {
            ConfigProgressao config = prog != null ? prog.Config : ConfigProgressao.Atual;
            if (config == null || config.desbloqueios == null) return 0;

            int indice = 0;
            Color corBloqueado = Transparencia(TemaUI.TextoEscuro, 0.52f);
            Color corIconeBloqueado = Transparencia(TemaUI.TextoEscuro, 0.42f);

            for (int i = 0; i < config.desbloqueios.Length; i++)
            {
                DesbloqueioNivel marco = config.desbloqueios[i];
                bool liberado = nivelAtual >= marco.nivel || (prog != null && prog.EstaDesbloqueado(marco.id));
                string detalhe = liberado
                    ? Textos.F("hud.diario_marco_liberado", marco.nivel)
                    : Textos.F("hud.diario_marco_nivel", marco.nivel);

                ConfigurarCartaoDiario(
                    indice++,
                    IconeMarcoDiario(marco.id),
                    liberado ? TemaUI.LataoBorda : corIconeBloqueado,
                    NomeDesbloqueio(marco),
                    liberado ? TemaUI.TextoEscuro : corBloqueado,
                    detalhe,
                    destacado: liberado);
            }

            return indice;
        }

        private void ConfigurarCartaoDiario(
            int indice,
            Sprite spriteIcone,
            Color corIcone,
            string textoTitulo,
            Color corTitulo,
            string textoDetalhe,
            bool destacado)
        {
            CartaoDiarioUI cartao = ObterCartaoDiario(indice);
            if (cartao.destacado != destacado)
            {
                cartao.destacado = destacado;
                EstiloUI.Aplicar(cartao.fundo, destacado ? Superficie.CartaoSelecionado : Superficie.Cartao);
            }

            cartao.icone.sprite = spriteIcone;
            cartao.icone.color = corIcone;
            cartao.titulo.text = textoTitulo;
            cartao.titulo.color = corTitulo;
            cartao.detalhe.text = textoDetalhe;

            int coluna = indice & 1;
            int linha = indice >> 1;
            cartao.rect.anchoredPosition = new Vector2(coluna == 0 ? 308f : 924f, -54f - linha * 98f);
            if (!cartao.objeto.activeSelf) cartao.objeto.SetActive(true);
        }

        private CartaoDiarioUI ObterCartaoDiario(int indice)
        {
            if (indice < cartoesDiario.Count) return cartoesDiario[indice];

            Image fundo = Placa("Cartao diario " + indice, listaConteudoDiario, CimaEsquerda,
                Vector2.zero, new Vector2(596f, 88f), Superficie.Cartao);
            Image icone = Imagem("Icone", fundo.transform, new Vector2(0f, 0.5f), new Vector2(40f, 0f),
                Vector2.one * 40f, IconeTemaOuReserva("ic_ilha", "folha"), TemaUI.TextoEscuro);
            icone.preserveAspect = true;

            TextMeshProUGUI titulo = Texto("Titulo", fundo.transform, new Vector2(0f, 0.5f), new Vector2(328f, 14f),
                new Vector2(492f, 42f), "", 21f, TemaUI.TextoEscuro, true, TextAlignmentOptions.MidlineLeft, false);
            titulo.enableAutoSizing = true;
            titulo.fontSizeMin = 14f;
            titulo.fontSizeMax = 21f;
            titulo.overflowMode = TextOverflowModes.Ellipsis;

            TextMeshProUGUI detalhe = Texto("Detalhe", fundo.transform, new Vector2(0f, 0.5f), new Vector2(328f, -22f),
                new Vector2(492f, 24f), "", 17f, Transparencia(TemaUI.TextoEscuro, 0.76f), false, TextAlignmentOptions.MidlineLeft, false);
            detalhe.overflowMode = TextOverflowModes.Ellipsis;

            var novo = new CartaoDiarioUI
            {
                objeto = fundo.gameObject,
                rect = fundo.rectTransform,
                fundo = fundo,
                icone = icone,
                titulo = titulo,
                detalhe = detalhe,
            };
            cartoesDiario.Add(novo);
            return novo;
        }

        private static Sprite IconeMarcoDiario(string idMarco)
        {
            if (string.IsNullOrEmpty(idMarco)) return IconeTemaOuReserva("ic_xp", "seta");
            if (idMarco.StartsWith("ilha_", StringComparison.Ordinal)) return IconeTemaOuReserva("ic_ilha", "folha");
            if (idMarco.StartsWith("aviao_", StringComparison.Ordinal)) return IconeTemaOuReserva("ic_aviao", "seta");
            if (idMarco.StartsWith("piratas_", StringComparison.Ordinal)) return IconeTemaOuReserva("ic_navio", "vela");
            if (string.Equals(idMarco, DesbloqueiosProgressao.FarolResgate, StringComparison.Ordinal))
                return IconeTemaOuReserva("ic_sinalizador", "ancora");
            return IconeTemaOuReserva("ic_xp", "seta");
        }

        private static string NomeBiomaDiario(string bioma, string idFallback)
        {
            if (!string.IsNullOrEmpty(bioma) && Textos.Tentar("diario.bioma." + bioma, out string nome))
                return nome;
            return !string.IsNullOrEmpty(idFallback) ? idFallback : Textos.T("diario.bioma.comum");
        }

        private static int TotalColecionaveisDoBioma(string bioma, int achados)
        {
            // Totais planejados no GDD seção 7.2 (Savana 5, Caverna 6, Pirata 7, Vulcão 5).
            int esperado = 0;
            switch (bioma)
            {
                case "savana": esperado = 5; break;
                case "caverna": esperado = 6; break;
                case "pirata": esperado = 7; break;
                case "vulcao": esperado = 5; break;
            }
            return achados > esperado ? achados : esperado;
        }

        private static string MontarDetalheIlha(DadosIlhaTematica ilha, int achados, int esperados)
        {
            string estadoTexto = ilha.visitada ? Textos.T("hud.diario_visitada") : Textos.T("hud.diario_no_horizonte");
            int puzzles = ilha.puzzlesResolvidos != null ? ilha.puzzlesResolvidos.Count : 0;

            if (esperados > 0 && puzzles > 0)
            {
                return estadoTexto + "  ·  " + Textos.F("hud.diario_colecionaveis_contagem", achados, esperados)
                    + "  ·  " + Textos.F("hud.diario_puzzles", puzzles);
            }
            if (esperados > 0)
                return estadoTexto + "  ·  " + Textos.F("hud.diario_colecionaveis_contagem", achados, esperados);
            if (puzzles > 0)
                return estadoTexto + "  ·  " + Textos.F("hud.diario_puzzles", puzzles);
            return estadoTexto;
        }
    }
}
