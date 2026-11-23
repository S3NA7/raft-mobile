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
    /// Painel "Mapa e diário" acessível pelo menu de pausa (E2, GDD seções 6 e 15):
    /// mostra as ilhas descobertas e "Colecionáveis X/Y" (registro puro, sem tom de tutorial).
    /// Reaproveita cartões sem destruir/recriar.
    /// </summary>
    public partial class HUD
    {
        private sealed class CartaoDiarioUI
        {
            public GameObject objeto;
            public RectTransform rect;
            public Image icone;
            public TextMeshProUGUI titulo;
            public TextMeshProUGUI detalhe;
        }

        private TransicaoPainelUI painelDiario;
        private TextMeshProUGUI resumoNivelDiario;
        private TextMeshProUGUI resumoColecionaveisDiario;
        private RectTransform listaIlhasDiario;
        private RectTransform listaColecionaveisDiario;
        private GameObject textoSemIlhasDiario;
        private GameObject textoSemRegistrosDiario;
        private readonly List<CartaoDiarioUI> cartoesIlhasDiario = new List<CartaoDiarioUI>(6);
        private readonly List<CartaoDiarioUI> cartoesColecionaveisDiario = new List<CartaoDiarioUI>(12);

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

            // Faixa de resumo: nível/XP à esquerda, colecionáveis X/Y à direita.
            resumoNivelDiario = Texto("Resumo nivel", t, CimaEsquerda, new Vector2(346f, -98f), new Vector2(616f, 34f),
                "", 22f, TemaUI.Latao, true, TextAlignmentOptions.MidlineLeft, true);
            resumoColecionaveisDiario = Texto("Resumo colecionaveis", t, CimaDireita, new Vector2(-346f, -98f), new Vector2(616f, 34f),
                "", 22f, TemaUI.TextoClaro, true, TextAlignmentOptions.MidlineRight, true);

            // Coluna esquerda: Ilhas descobertas.
            Image esquerda = Placa("Ilhas", t, Meio, new Vector2(-324f, -52f), new Vector2(616f, 524f), Superficie.Pergaminho);
            Texto("Cabecalho", esquerda.transform, CimaMeio, new Vector2(0f, -28f), new Vector2(560f, 38f),
                Textos.T("hud.diario_ilhas"), 24f, TemaUI.TextoEscuro, true, TextAlignmentOptions.Center, false);
            CriarRolagem(esquerda.transform, new Vector2(0f, -24f), new Vector2(592f, 452f), true, out listaIlhasDiario);
            textoSemIlhasDiario = Texto("Vazio ilhas", listaIlhasDiario, CimaEsquerda, new Vector2(296f, -64f), new Vector2(540f, 44f),
                Textos.T("hud.diario_sem_ilhas"), 22f, Transparencia(TemaUI.TextoEscuro, 0.58f), false,
                TextAlignmentOptions.Center, false).gameObject;

            // Coluna direita: Colecionáveis e registros.
            Image direita = Placa("Colecionaveis", t, Meio, new Vector2(324f, -52f), new Vector2(616f, 524f), Superficie.Pergaminho);
            Texto("Cabecalho", direita.transform, CimaMeio, new Vector2(0f, -28f), new Vector2(560f, 38f),
                Textos.T("hud.diario_colecionaveis"), 24f, TemaUI.TextoEscuro, true, TextAlignmentOptions.Center, false);
            CriarRolagem(direita.transform, new Vector2(0f, -24f), new Vector2(592f, 452f), true, out listaColecionaveisDiario);
            textoSemRegistrosDiario = Texto("Vazio registros", listaColecionaveisDiario, CimaEsquerda, new Vector2(296f, -64f), new Vector2(540f, 44f),
                Textos.T("hud.diario_sem_registros"), 22f, Transparencia(TemaUI.TextoEscuro, 0.58f), false,
                TextAlignmentOptions.Center, false).gameObject;
        }

        private void AbrirDiario()
        {
            if (painelDiario == null) return;
            FecharPaineis();
            painelDiario.Mostrar(true);
            AtualizarDiario();
            AtualizarBloqueio();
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

            // Resumo de nível e XP.
            SistemaProgressao prog = progressaoLigada != null ? progressaoLigada : SistemaProgressao.Instancia;
            int nivel = prog != null ? prog.Nivel : (estado != null && estado.progressao != null ? estado.progressao.nivel : 1);
            int xp = prog != null ? prog.XP : (estado != null && estado.progressao != null ? estado.progressao.xp : 0);
            int xpProx = prog != null ? prog.XPProximoNivel : 0;

            resumoNivelDiario.text = xpProx > 0
                ? Textos.F("hud.diario_resumo_nivel", nivel, xp, xpProx)
                : Textos.F("hud.nivel_maximo", nivel);

            // Ilhas descobertas (ilha comum atual + ilhas temáticas do save v3).
            int indiceIlha = 0;
            int totalColecionaveisAchados = 0;
            int totalColecionaveisEsperados = 0;
            int indiceColecionavel = 0;

            if (estado != null && estado.chegouNaIlha)
            {
                CartaoDiarioUI cartao = ObterCartaoDiario(cartoesIlhasDiario, listaIlhasDiario, indiceIlha, 86f);
                cartao.icone.sprite = IconeTemaOuReserva("ic_ilha", "folha");
                cartao.titulo.text = Textos.T("diario.ilha_comum");
                cartao.detalhe.text = Textos.T("hud.diario_visitada");
                cartao.rect.anchoredPosition = new Vector2(296f, -52f - indiceIlha * 96f);
                cartao.objeto.SetActive(true);
                indiceIlha++;
            }

            if (estado != null && estado.ilhas != null)
            {
                for (int i = 0; i < estado.ilhas.Count; i++)
                {
                    DadosIlhaTematica ilha = estado.ilhas[i];
                    if (ilha == null) continue;

                    int achados = ilha.colecionaveis != null ? ilha.colecionaveis.Count : 0;
                    int esperados = TotalColecionaveisDoBioma(ilha.bioma, achados);
                    totalColecionaveisAchados += achados;
                    totalColecionaveisEsperados += esperados;

                    // Mostra no diário as ilhas já descobertas (ou com progresso registrado).
                    if (!ilha.visitada && achados == 0 && (ilha.puzzlesResolvidos == null || ilha.puzzlesResolvidos.Count == 0))
                        continue;

                    CartaoDiarioUI cartao = ObterCartaoDiario(cartoesIlhasDiario, listaIlhasDiario, indiceIlha, 86f);
                    cartao.icone.sprite = IconeTemaOuReserva("ic_ilha", "folha");
                    string nomeIlha = NomeBiomaDiario(ilha.bioma, ilha.id);
                    cartao.titulo.text = nomeIlha;
                    cartao.detalhe.text = MontarDetalheIlha(ilha, achados, esperados);
                    cartao.rect.anchoredPosition = new Vector2(296f, -52f - indiceIlha * 96f);
                    cartao.objeto.SetActive(true);
                    indiceIlha++;

                    if (ilha.colecionaveis != null)
                    {
                        for (int c = 0; c < ilha.colecionaveis.Count; c++)
                        {
                            string idColecionavel = ilha.colecionaveis[c];
                            if (string.IsNullOrEmpty(idColecionavel)) continue;

                            CartaoDiarioUI item = ObterCartaoDiario(cartoesColecionaveisDiario, listaColecionaveisDiario, indiceColecionavel, 68f);
                            item.icone.sprite = IconeTemaOuReserva("ic_xp", "folha");
                            item.titulo.text = Textos.Tentar("colecionavel." + idColecionavel, out string rotulo) ? rotulo : idColecionavel;
                            item.detalhe.text = nomeIlha;
                            item.rect.anchoredPosition = new Vector2(296f, -44f - indiceColecionavel * 78f);
                            item.objeto.SetActive(true);
                            indiceColecionavel++;
                        }
                    }
                }
            }

            // Desativa cartões excedentes reaproveitados.
            for (int i = indiceIlha; i < cartoesIlhasDiario.Count; i++)
                cartoesIlhasDiario[i].objeto.SetActive(false);
            for (int i = indiceColecionavel; i < cartoesColecionaveisDiario.Count; i++)
                cartoesColecionaveisDiario[i].objeto.SetActive(false);

            textoSemIlhasDiario.SetActive(indiceIlha == 0);
            textoSemRegistrosDiario.SetActive(indiceColecionavel == 0);

            listaIlhasDiario.sizeDelta = new Vector2(592f, Mathf.Max(452f, indiceIlha * 96f + 20f));
            listaColecionaveisDiario.sizeDelta = new Vector2(592f, Mathf.Max(452f, indiceColecionavel * 78f + 20f));

            resumoColecionaveisDiario.text = Textos.F("hud.diario_colecionaveis_contagem",
                totalColecionaveisAchados, totalColecionaveisEsperados);
        }

        private CartaoDiarioUI ObterCartaoDiario(List<CartaoDiarioUI> pool, RectTransform pai, int indice, float altura)
        {
            if (indice < pool.Count) return pool[indice];

            Image fundo = Placa("Cartao diario " + indice, pai, CimaEsquerda, Vector2.zero, new Vector2(572f, altura), Superficie.Cartao);
            Image icone = Imagem("Icone", fundo.transform, new Vector2(0f, 0.5f), new Vector2(40f, 0f), Vector2.one * 40f,
                IconeTemaOuReserva("ic_ilha", "folha"), TemaUI.TextoEscuro);
            icone.preserveAspect = true;

            TextMeshProUGUI titulo = Texto("Titulo", fundo.transform, new Vector2(0f, 0.5f), new Vector2(316f, 15f), new Vector2(470f, 32f),
                "", 23f, TemaUI.TextoEscuro, true, TextAlignmentOptions.MidlineLeft, false);
            TextMeshProUGUI detalhe = Texto("Detalhe", fundo.transform, new Vector2(0f, 0.5f), new Vector2(316f, -16f), new Vector2(470f, 26f),
                "", 18f, Transparencia(TemaUI.TextoEscuro, 0.76f), false, TextAlignmentOptions.MidlineLeft, false);

            var novo = new CartaoDiarioUI
            {
                objeto = fundo.gameObject,
                rect = fundo.rectTransform,
                icone = icone,
                titulo = titulo,
                detalhe = detalhe,
            };
            pool.Add(novo);
            return novo;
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
