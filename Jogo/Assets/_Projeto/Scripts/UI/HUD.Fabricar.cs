using System;
using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>
    /// Aba FABRICAR (FIX-04 / P6-05):
    /// - 4 filtros por categoria no topo (Ferramentas e armas, Sobrevivência, Jangada e estações, Materiais), ≥ 88 px;
    /// - À esquerda, grade de receitas (2 colunas, ícone + nome + indicador de disponibilidade); receitas fabricáveis vêm
    ///   primeiro com borda destacada; projetos não aprendidos ficam no fim com cadeado claro e "???";
    /// - À direita, cartão de detalhe com ícone grande, nome, efeito em 1 linha, ingredientes em pílulas "tem/precisa"
    ///   (verde quando dá, vermelho quando falta) e botão grande FABRICAR (ou "hud.falta_projeto" se bloqueado).
    /// A ordem só muda ao abrir a tela, trocar de aba ou de categoria — nunca ao fabricar.
    /// Zero alocação por quadro; todos os cartões e pílulas são criados uma única vez.
    /// </summary>
    public partial class HUD
    {
        private const int ColunasReceitasFabricar = 2;
        private const int MaximoPilulasIngredientes = 6;
        private const float LarguraViewportReceitas = 800f;
        private const float AlturaViewportReceitas = 496f;
        private const float LarguraCartaoReceita = 386f;
        private const float AlturaCartaoReceita = 96f;
        private const float PassoXCartaoReceita = 398f;
        private const float PassoYCartaoReceita = 106f;
        private const float MargemEsquerdaCartaoReceita = 8f;
        private const float MargemTopoCartaoReceita = 8f;

        private const string TextoProjetoOculto = "???";

        private sealed class CartaoReceitaUI
        {
            public ReceitaDefinicao receita;
            public CategoriaFabricacao categoria;
            public GameObject objeto;
            public RectTransform rect;
            public Image fundo;
            public Image faixaDestaque;
            public Image icone;
            public GameObject cadeado;
            public TextMeshProUGUI nome;
            public GameObject indicadorPode;
            public int ultimoEstado = -1;
            public bool ultimaSelecionada;
            public bool inicializado;
        }

        private sealed class PilulaIngredienteUI
        {
            public GameObject objeto;
            public Image icone;
            public TextMeshProUGUI nome;
            public TextMeshProUGUI quantidade;
            public string ultimoId;
            public int ultimoTem = int.MinValue;
            public int ultimoPrecisa = int.MinValue;
        }

        private readonly BotaoAbaUI[] filtrosFabricar = new BotaoAbaUI[LogicaFabricacao.QuantidadeCategorias];
        private RectTransform conteudoReceitasFabricar;
        private readonly List<CartaoReceitaUI> todosCartoesReceita = new List<CartaoReceitaUI>(32);
        private readonly Dictionary<ReceitaDefinicao, CartaoReceitaUI> mapaCartoesReceita =
            new Dictionary<ReceitaDefinicao, CartaoReceitaUI>(32);
        private readonly List<ReceitaDefinicao> receitasCategoriaAtual = new List<ReceitaDefinicao>(32);

        private GameObject blocoDetalheFabricar;
        private Image iconeDetalheFabricar;
        private GameObject cadeadoDetalheFabricar;
        private TextMeshProUGUI quantidadeResultadoFabricar;
        private TextMeshProUGUI nomeDetalheFabricar;
        private TextMeshProUGUI descricaoDetalheFabricar;
        private readonly PilulaIngredienteUI[] pilulasIngredientesFabricar = new PilulaIngredienteUI[MaximoPilulasIngredientes];
        private Button botaoFabricarDetalhe;
        private Image fundoBotaoFabricarDetalhe;
        private RotuloAlternavelUI rotuloBotaoFabricar;
        private GameObject placaFaltaProjetoFabricar;

        private CategoriaFabricacao categoriaFabricarAtual = CategoriaFabricacao.Ferramentas;
        private ReceitaDefinicao receitaSelecionadaFabricar;
        private ReceitaDefinicao ultimaReceitaDetalhe;
        private int ultimoEstadoDetalhe = -1;
        private bool detalheFabricarInicializado;
        private bool precisaReordenarFabricar = true;
        private bool selecionarPrimeiraFabricar = true;
        private Func<ReceitaDefinicao, int> funcaoEstadoReceita;

        private void CriarAbaFabricar(RectTransform pagina)
        {
            funcaoEstadoReceita = EstadoReceitaAtual;

            // 4 filtros de categoria no topo (360×88 cada, espaçamento 16 px = 1488 px exatos).
            CriarFiltroFabricar(pagina, CategoriaFabricacao.Ferramentas, 0, "Filtro ferramentas",
                "lanca", Textos.T("fabricar.ferramentas"));
            CriarFiltroFabricar(pagina, CategoriaFabricacao.Sobrevivencia, 1, "Filtro sobrevivencia",
                "comida", Textos.T("fabricar.sobrevivencia"));
            CriarFiltroFabricar(pagina, CategoriaFabricacao.Jangada, 2, "Filtro jangada",
                "vela", Textos.T("fabricar.jangada"));
            CriarFiltroFabricar(pagina, CategoriaFabricacao.Materiais, 3, "Filtro materiais",
                "tabua", Textos.T("fabricar.materiais"));

            // Lado esquerdo (824×520): grade rolável de receitas (2 colunas).
            Image esquerda = Placa("Grade receitas", pagina, CimaEsquerda, new Vector2(412f, -362f),
                new Vector2(824f, 520f), Superficie.Pergaminho);
            CriarRolagem(esquerda.transform, Vector2.zero,
                new Vector2(LarguraViewportReceitas, AlturaViewportReceitas), true, out conteudoReceitasFabricar);

            // Lado direito (648×520): cartão de detalhe da receita selecionada.
            Image direita = Placa("Detalhe receita", pagina, CimaEsquerda, new Vector2(1164f, -362f),
                new Vector2(648f, 520f), Superficie.Pergaminho);
            CriarCartaoDetalheFabricar(direita.transform);

            // Cria uma vez todos os cartões das receitas existentes no BancoItens (sem Instantiate/Destroy depois).
            GarantirCartoesReceita();
            AtualizarVisualFiltrosFabricar();
        }

        private void CriarFiltroFabricar(RectTransform pagina, CategoriaFabricacao categoria, int indice,
            string nomeObj, string iconeId, string rotulo)
        {
            float centroX = 180f + indice * 376f;
            CategoriaFabricacao catLocal = categoria;
            filtrosFabricar[indice] = CriarBotaoAbaComIcone(
                nomeObj, pagina, CimaEsquerda, new Vector2(centroX, -44f), new Vector2(360f, 88f),
                iconeId, rotulo, 36f, 21f, 14f, () => AoClicarCategoriaFabricar(catLocal));
        }

        private void CriarCartaoDetalheFabricar(Transform pai)
        {
            RectTransform conteudo = Novo("Conteudo detalhe", pai, Meio, Vector2.zero, new Vector2(648f, 520f));
            blocoDetalheFabricar = conteudo.gameObject;

            // Moldura do ícone grande (100×100).
            Image molduraIcone = Placa("Moldura icone", conteudo, CimaEsquerda, new Vector2(72f, -72f),
                new Vector2(100f, 100f), Superficie.Cartao);
            iconeDetalheFabricar = Imagem("Icone detalhe", molduraIcone.transform, Meio, Vector2.zero,
                Vector2.one * 72f, null, TemaUI.TextoEscuro);
            iconeDetalheFabricar.preserveAspect = true;

            cadeadoDetalheFabricar = CriarVisualCadeado("Cadeado detalhe", molduraIcone.transform, Meio, Vector2.zero, 56f);
            cadeadoDetalheFabricar.SetActive(false);

            quantidadeResultadoFabricar = Texto("Qtd resultado", molduraIcone.transform, BaixoDireita,
                new Vector2(-6f, 15f), new Vector2(56f, 22f), "", 18f, TemaUI.TextoClaro,
                true, TextAlignmentOptions.MidlineRight, true);
            quantidadeResultadoFabricar.gameObject.SetActive(false);

            // Nome + efeito em 1 linha.
            nomeDetalheFabricar = Texto("Nome detalhe", conteudo, CimaEsquerda, new Vector2(382f, -52f),
                new Vector2(484f, 44f), "", 30f, TemaUI.TextoEscuro, true, TextAlignmentOptions.MidlineLeft, false);
            nomeDetalheFabricar.enableAutoSizing = true;
            nomeDetalheFabricar.fontSizeMin = 20f;
            nomeDetalheFabricar.fontSizeMax = 30f;
            nomeDetalheFabricar.overflowMode = TextOverflowModes.Ellipsis;

            descricaoDetalheFabricar = Texto("Descricao detalhe", conteudo, CimaEsquerda, new Vector2(382f, -100f),
                new Vector2(484f, 34f), "", 20f, Transparencia(TemaUI.TextoEscuro, 0.82f), false,
                TextAlignmentOptions.MidlineLeft, false);
            descricaoDetalheFabricar.enableAutoSizing = true;
            descricaoDetalheFabricar.fontSizeMin = 14f;
            descricaoDetalheFabricar.fontSizeMax = 20f;
            descricaoDetalheFabricar.textWrappingMode = TextWrappingModes.NoWrap;
            descricaoDetalheFabricar.overflowMode = TextOverflowModes.Ellipsis;

            Image separador = Placa("Separador detalhe", conteudo, CimaMeio, new Vector2(0f, -136f),
                new Vector2(604f, 2f), Superficie.Preenchimento);
            separador.color = Transparencia(TemaUI.LataoBorda, 0.45f);

            // Até 6 pílulas de ingredientes pré-criadas (2 colunas × 3 linhas).
            for (int i = 0; i < MaximoPilulasIngredientes; i++)
            {
                int col = i & 1;
                int lin = i >> 1;
                Vector2 pos = new Vector2(col == 0 ? 169f : 479f, -188f - lin * 78f);
                pilulasIngredientesFabricar[i] = CriarPilulaIngrediente(i, conteudo, pos);
            }

            // Botão grande FABRICAR (580×92, ≥ 88 px).
            botaoFabricarDetalhe = BotaoTexto("Fabricar", conteudo, CimaMeio, new Vector2(0f, -454f),
                new Vector2(580f, 92f), Textos.T("hud.fabricar_botao"), AoClicarFabricarSelecionada,
                Superficie.Latao, 28f, false);
            fundoBotaoFabricarDetalhe = (Image)botaoFabricarDetalhe.targetGraphic;
            rotuloBotaoFabricar = new RotuloAlternavelUI(botaoFabricarDetalhe.GetComponentInChildren<TextMeshProUGUI>(true));

            // Placa "hud.falta_projeto" no lugar do botão quando o projeto ainda não foi aprendido.
            Image falta = Placa("Falta projeto", conteudo, CimaMeio, new Vector2(0f, -454f),
                new Vector2(580f, 92f), Superficie.Cartao);
            CriarVisualCadeado("Cadeado aviso", falta.transform, new Vector2(0f, 0.5f), new Vector2(44f, 0f), 36f);
            TextMeshProUGUI txtFalta = Texto("Texto falta projeto", falta.transform, new Vector2(0f, 0.5f),
                new Vector2(320f, 0f), new Vector2(484f, 64f), Textos.T("hud.falta_projeto"),
                23f, TemaUI.TextoEscuro, true, TextAlignmentOptions.MidlineLeft, false);
            txtFalta.enableAutoSizing = true;
            txtFalta.fontSizeMin = 15f;
            txtFalta.fontSizeMax = 23f;
            txtFalta.overflowMode = TextOverflowModes.Ellipsis;
            placaFaltaProjetoFabricar = falta.gameObject;
            placaFaltaProjetoFabricar.SetActive(false);
        }

        private PilulaIngredienteUI CriarPilulaIngrediente(int indice, Transform pai, Vector2 pos)
        {
            Image fundo = Placa("Ingrediente " + indice, pai, CimaEsquerda, pos,
                new Vector2(294f, 68f), Superficie.Cartao);

            Image icone = Imagem("Icone", fundo.transform, new Vector2(0f, 0.5f), new Vector2(30f, 0f),
                Vector2.one * 38f, null, TemaUI.TextoEscuro);
            icone.preserveAspect = true;

            TextMeshProUGUI nome = Texto("Nome", fundo.transform, new Vector2(0f, 0.5f), new Vector2(124f, 0f),
                new Vector2(134f, 44f), "", 17f, TemaUI.TextoEscuro, false, TextAlignmentOptions.MidlineLeft, false);
            nome.enableAutoSizing = true;
            nome.fontSizeMin = 12f;
            nome.fontSizeMax = 17f;
            nome.overflowMode = TextOverflowModes.Ellipsis;

            TextMeshProUGUI quantidade = Texto("Quantidade", fundo.transform, new Vector2(1f, 0.5f), new Vector2(-50f, 0f),
                new Vector2(86f, 40f), "", 21f, TemaUI.Disponivel, true, TextAlignmentOptions.MidlineRight, false);
            quantidade.enableAutoSizing = true;
            quantidade.fontSizeMin = 15f;
            quantidade.fontSizeMax = 21f;

            fundo.gameObject.SetActive(false);
            return new PilulaIngredienteUI
            {
                objeto = fundo.gameObject,
                icone = icone,
                nome = nome,
                quantidade = quantidade,
            };
        }

        /// <summary>
        /// Ícone de cadeado claro usando o sprite ic_cadeado do TemaUI quando existir, ou uma silhueta composta
        /// com sprites do AtlasUI (0 texturas extras e 0 toques indevidos).
        /// </summary>
        private GameObject CriarVisualCadeado(string nome, Transform pai, Vector2 ancora, Vector2 posicao, float tamanho)
        {
            RectTransform raizCadeado = Novo(nome, pai, ancora, posicao, Vector2.one * tamanho);

            TemaUI tema = EstiloUI.Tema;
            Sprite spriteCadeado = tema != null ? tema.Icone("ic_cadeado") : null;
            if (spriteCadeado != null)
            {
                Image img = Imagem("Icone cadeado", raizCadeado, Meio, Vector2.zero,
                    Vector2.one * tamanho, spriteCadeado, TemaUI.TextoEscuro);
                img.preserveAspect = true;
                return raizCadeado.gameObject;
            }

            // Arco superior (alça do cadeado) em tom de latão/madeira.
            float largArco = tamanho * 0.54f;
            float altArco = tamanho * 0.44f;
            Image arco = Placa("Arco", raizCadeado, Meio, new Vector2(0f, tamanho * 0.20f),
                new Vector2(largArco, altArco), Superficie.Preenchimento);
            arco.color = TemaUI.BordaBaixo;

            Image recorteArco = Placa("Arco miolo", arco.transform, Meio, new Vector2(0f, -tamanho * 0.04f),
                new Vector2(largArco * 0.52f, altArco * 0.58f), Superficie.Preenchimento);
            recorteArco.color = TemaUI.Pergaminho;

            // Corpo do cadeado em latão claro com miolo escuro bem legível.
            Image corpo = Placa("Corpo", raizCadeado, Meio, new Vector2(0f, -tamanho * 0.14f),
                new Vector2(tamanho * 0.72f, tamanho * 0.56f), Superficie.Latao);

            Image miolo = Placa("Miolo", corpo.transform, Meio, Vector2.zero,
                new Vector2(tamanho * 0.14f, tamanho * 0.22f), Superficie.Preenchimento);
            miolo.color = TemaUI.BordaBaixo;

            return raizCadeado.gameObject;
        }

        private void GarantirCartoesReceita()
        {
            IReadOnlyList<ReceitaDefinicao> todas = BancoItens.Receitas;
            if (todas == null) return;

            for (int i = 0; i < todas.Count; i++)
            {
                ReceitaDefinicao receita = todas[i];
                if (receita == null || mapaCartoesReceita.ContainsKey(receita)) continue;

                CartaoReceitaUI cartao = CriarCartaoReceita(receita);
                todosCartoesReceita.Add(cartao);
                mapaCartoesReceita.Add(receita, cartao);
            }
        }

        private CartaoReceitaUI CriarCartaoReceita(ReceitaDefinicao receita)
        {
            ItemDefinicao item = BancoItens.Item(receita.resultado);
            CategoriaItem catItem = item != null ? item.categoria : CategoriaItem.Material;
            CategoriaFabricacao catFab = LogicaFabricacao.CategoriaDe(receita.resultado, catItem);

            Image fundo = Placa("Receita " + receita.resultado, conteudoReceitasFabricar, CimaEsquerda,
                Vector2.zero, new Vector2(LarguraCartaoReceita, AlturaCartaoReceita), Superficie.Cartao, true);
            var botao = fundo.gameObject.AddComponent<BotaoUI>();
            botao.targetGraphic = fundo;
            botao.colors = EstiloUI.CoresBotao();
            ReceitaDefinicao receitaLocal = receita;
            botao.onClick.AddListener(() => AoClicarCartaoReceita(receitaLocal));
            fundo.gameObject.AddComponent<RespostaBotaoUI>();

            // Barra lateral de destaque (dourada na selecionada, verde quando dá para fabricar).
            Image faixa = Placa("Destaque", fundo.transform, new Vector2(0f, 0.5f),
                new Vector2(10f, 0f), new Vector2(8f, 70f), Superficie.Preenchimento);
            faixa.color = TemaUI.Disponivel;
            faixa.gameObject.SetActive(false);

            // Ícone do item (centralizado à esquerda).
            Image icone = Icone("Icone", fundo.transform, new Vector2(0f, 0.5f),
                new Vector2(52f, 0f), 54f, receita.resultado, TemaUI.TextoEscuro);

            // Cadeado claro para projetos ainda não aprendidos.
            GameObject cadeado = CriarVisualCadeado("Cadeado", fundo.transform, new Vector2(0f, 0.5f),
                new Vector2(52f, 0f), 44f);
            cadeado.SetActive(false);

            // Nome da receita (sem ingredientes na grade).
            TextMeshProUGUI nome = Texto("Nome", fundo.transform, new Vector2(0f, 0.5f),
                new Vector2(214f, 0f), new Vector2(244f, 70f), BancoItens.Nome(receita.resultado),
                21f, TemaUI.TextoEscuro, true, TextAlignmentOptions.MidlineLeft, false);
            nome.enableAutoSizing = true;
            nome.fontSizeMin = 14f;
            nome.fontSizeMax = 21f;
            nome.overflowMode = TextOverflowModes.Ellipsis;

            // Indicador visual claro de que já dá para fabricar agora.
            Image indicador = Placa("Indicador pode", fundo.transform, new Vector2(1f, 0.5f),
                new Vector2(-24f, 0f), new Vector2(24f, 24f), Superficie.Preenchimento);
            indicador.color = TemaUI.Disponivel;
            Image centroIndicador = Placa("Ponto", indicador.transform, Meio, Vector2.zero,
                new Vector2(10f, 10f), Superficie.Preenchimento);
            centroIndicador.color = TemaUI.TextoClaro;
            indicador.gameObject.SetActive(false);

            fundo.gameObject.SetActive(false);

            return new CartaoReceitaUI
            {
                receita = receita,
                categoria = catFab,
                objeto = fundo.gameObject,
                rect = fundo.rectTransform,
                fundo = fundo,
                faixaDestaque = faixa,
                icone = icone,
                cadeado = cadeado,
                nome = nome,
                indicadorPode = indicador.gameObject,
            };
        }

        private void AoClicarCategoriaFabricar(CategoriaFabricacao categoria)
        {
            if (categoriaFabricarAtual == categoria) return;
            categoriaFabricarAtual = categoria;
            precisaReordenarFabricar = true;
            selecionarPrimeiraFabricar = true;
            AtualizarVisualFiltrosFabricar();
            AtualizarFabricar();
        }

        private void AtualizarVisualFiltrosFabricar()
        {
            int ativa = (int)categoriaFabricarAtual;
            for (int i = 0; i < filtrosFabricar.Length; i++)
                PintarBotaoAba(filtrosFabricar[i], i == ativa);
        }

        private void AoClicarCartaoReceita(ReceitaDefinicao receita)
        {
            if (receita == null || receitaSelecionadaFabricar == receita) return;
            receitaSelecionadaFabricar = receita;
            AtualizarEstadosCartoesFabricar();
            AtualizarDetalheFabricar();
        }

        private void AoClicarFabricarSelecionada()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || receitaSelecionadaFabricar == null) return;
            // Não marca precisaReordenarFabricar: a ordem da lista não pula ao fabricar e a seleção permanece.
            partida.Fabricar(receitaSelecionadaFabricar);
            mochilaSuja = false;
            AtualizarFabricar();
        }

        private void AtualizarFabricar()
        {
            GarantirCartoesReceita();
            AtualizarVisualFiltrosFabricar();

            if (precisaReordenarFabricar)
            {
                ReordenarGradeFabricar();
            }

            AtualizarEstadosCartoesFabricar();
            AtualizarDetalheFabricar();

            Partida partida = Partida.Instancia;
            if (partida != null && partida.Estado != null)
                receitasConhecidasMostradas = partida.Estado.receitasConhecidas.Count;
        }

        private void ReordenarGradeFabricar()
        {
            precisaReordenarFabricar = false;
            receitasCategoriaAtual.Clear();

            for (int i = 0; i < todosCartoesReceita.Count; i++)
            {
                CartaoReceitaUI cartao = todosCartoesReceita[i];
                bool daCategoria = cartao.categoria == categoriaFabricarAtual;
                if (daCategoria)
                {
                    receitasCategoriaAtual.Add(cartao.receita);
                }
                else if (cartao.objeto.activeSelf)
                {
                    cartao.objeto.SetActive(false);
                }
            }

            LogicaFabricacao.Ordenar(receitasCategoriaAtual, funcaoEstadoReceita);

            int qtd = receitasCategoriaAtual.Count;
            for (int i = 0; i < qtd; i++)
            {
                CartaoReceitaUI cartao = mapaCartoesReceita[receitasCategoriaAtual[i]];
                int col = i % ColunasReceitasFabricar;
                int lin = i / ColunasReceitasFabricar;
                cartao.rect.anchoredPosition = new Vector2(
                    MargemEsquerdaCartaoReceita + LarguraCartaoReceita * 0.5f + col * PassoXCartaoReceita,
                    -MargemTopoCartaoReceita - AlturaCartaoReceita * 0.5f - lin * PassoYCartaoReceita);
                if (!cartao.objeto.activeSelf) cartao.objeto.SetActive(true);
            }

            int linhas = (qtd + ColunasReceitasFabricar - 1) / ColunasReceitasFabricar;
            float altura = linhas > 0
                ? MargemTopoCartaoReceita * 2f + linhas * AlturaCartaoReceita + (linhas - 1) * (PassoYCartaoReceita - AlturaCartaoReceita)
                : AlturaViewportReceitas;
            conteudoReceitasFabricar.sizeDelta = new Vector2(LarguraViewportReceitas, Mathf.Max(AlturaViewportReceitas, altura));

            if (selecionarPrimeiraFabricar)
                conteudoReceitasFabricar.anchoredPosition = Vector2.zero;

            bool selecaoValida = !selecionarPrimeiraFabricar
                && receitaSelecionadaFabricar != null
                && ContemReceitaAtual(receitaSelecionadaFabricar);

            if (!selecaoValida)
                receitaSelecionadaFabricar = qtd > 0 ? receitasCategoriaAtual[0] : null;

            selecionarPrimeiraFabricar = false;
        }

        private bool ContemReceitaAtual(ReceitaDefinicao alvo)
        {
            for (int i = 0; i < receitasCategoriaAtual.Count; i++)
                if (receitasCategoriaAtual[i] == alvo) return true;
            return false;
        }

        private int EstadoReceitaAtual(ReceitaDefinicao receita)
        {
            if (receita == null) return LogicaFabricacao.EstadoBloqueado;
            Partida partida = Partida.Instancia;
            bool bloqueada = receita.precisaBlueprint && (partida == null || !partida.ConheceReceita(receita.resultado));
            if (bloqueada) return LogicaFabricacao.EstadoBloqueado;

            bool pode = partida != null && partida.Inventario != null && partida.Inventario.TemIngredientes(receita);
            return pode ? LogicaFabricacao.EstadoPodeFabricar : LogicaFabricacao.EstadoFaltaMaterial;
        }

        private void AtualizarEstadosCartoesFabricar()
        {
            for (int i = 0; i < receitasCategoriaAtual.Count; i++)
            {
                ReceitaDefinicao receita = receitasCategoriaAtual[i];
                CartaoReceitaUI cartao = mapaCartoesReceita[receita];
                int estado = EstadoReceitaAtual(receita);
                bool selecionada = receita == receitaSelecionadaFabricar;
                AplicarVisualCartaoReceita(cartao, estado, selecionada);
            }
        }

        private static void AplicarVisualCartaoReceita(CartaoReceitaUI cartao, int estado, bool selecionada)
        {
            if (cartao.inicializado && cartao.ultimoEstado == estado && cartao.ultimaSelecionada == selecionada)
                return;

            cartao.inicializado = true;
            cartao.ultimoEstado = estado;
            cartao.ultimaSelecionada = selecionada;

            bool pode = estado == LogicaFabricacao.EstadoPodeFabricar;
            bool bloqueada = estado == LogicaFabricacao.EstadoBloqueado;

            // Borda destacada para selecionada e para receitas fabricáveis; demais ficam discretas e legíveis.
            EstiloUI.Aplicar(cartao.fundo, (selecionada || pode) ? Superficie.CartaoSelecionado : Superficie.Cartao);
            if (selecionada)
                cartao.fundo.color = Color.white;
            else if (pode)
                cartao.fundo.color = new Color(0.95f, 0.99f, 0.92f, 1f);
            else if (bloqueada)
                cartao.fundo.color = Transparencia(Color.white, 0.68f);
            else
                cartao.fundo.color = Transparencia(Color.white, 0.84f);

            bool mostrarFaixa = selecionada || pode;
            if (cartao.faixaDestaque.gameObject.activeSelf != mostrarFaixa)
                cartao.faixaDestaque.gameObject.SetActive(mostrarFaixa);
            if (mostrarFaixa)
                cartao.faixaDestaque.color = selecionada ? TemaUI.Latao : TemaUI.Disponivel;

            if (cartao.icone.gameObject.activeSelf == bloqueada)
                cartao.icone.gameObject.SetActive(!bloqueada);
            if (cartao.cadeado.activeSelf != bloqueada)
                cartao.cadeado.SetActive(bloqueada);

            if (!bloqueada)
                cartao.icone.color = pode || selecionada ? TemaUI.TextoEscuro : Transparencia(TemaUI.TextoEscuro, 0.68f);

            string nomeAlvo = bloqueada ? TextoProjetoOculto : BancoItens.Nome(cartao.receita.resultado);
            if (!ReferenceEquals(cartao.nome.text, nomeAlvo))
                cartao.nome.text = nomeAlvo;
            cartao.nome.color = pode || selecionada
                ? TemaUI.TextoEscuro
                : Transparencia(TemaUI.TextoEscuro, bloqueada ? 0.62f : 0.76f);

            if (cartao.indicadorPode.activeSelf != pode)
                cartao.indicadorPode.SetActive(pode);
        }

        private void AtualizarDetalheFabricar()
        {
            ReceitaDefinicao receita = receitaSelecionadaFabricar;
            bool temReceita = receita != null;
            if (blocoDetalheFabricar.activeSelf != temReceita)
                blocoDetalheFabricar.SetActive(temReceita);
            if (!temReceita) return;

            int estado = EstadoReceitaAtual(receita);
            bool bloqueada = estado == LogicaFabricacao.EstadoBloqueado;
            bool pode = estado == LogicaFabricacao.EstadoPodeFabricar;
            bool trocouReceita = !detalheFabricarInicializado || ultimaReceitaDetalhe != receita;
            bool trocouEstado = !detalheFabricarInicializado || ultimoEstadoDetalhe != estado;

            if (trocouReceita || trocouEstado)
            {
                detalheFabricarInicializado = true;
                ultimaReceitaDetalhe = receita;
                ultimoEstadoDetalhe = estado;

                if (iconeDetalheFabricar.gameObject.activeSelf == bloqueada)
                    iconeDetalheFabricar.gameObject.SetActive(!bloqueada);
                if (cadeadoDetalheFabricar.activeSelf != bloqueada)
                    cadeadoDetalheFabricar.SetActive(bloqueada);

                if (!bloqueada)
                    iconeDetalheFabricar.sprite = EstiloUI.Icone(receita.resultado);

                bool mostrarQtd = !bloqueada && receita.quantidade > 1;
                if (quantidadeResultadoFabricar.gameObject.activeSelf != mostrarQtd)
                    quantidadeResultadoFabricar.gameObject.SetActive(mostrarQtd);
                if (mostrarQtd)
                    quantidadeResultadoFabricar.SetText("x{0}", receita.quantidade);

                nomeDetalheFabricar.text = bloqueada ? TextoProjetoOculto : BancoItens.Nome(receita.resultado);
                descricaoDetalheFabricar.text = bloqueada ? string.Empty : DescricaoItem(receita.resultado);

                if (botaoFabricarDetalhe.gameObject.activeSelf == bloqueada)
                    botaoFabricarDetalhe.gameObject.SetActive(!bloqueada);
                if (placaFaltaProjetoFabricar.activeSelf != bloqueada)
                    placaFaltaProjetoFabricar.SetActive(bloqueada);

                if (!bloqueada)
                {
                    botaoFabricarDetalhe.interactable = pode;
                    EstiloUI.Aplicar(fundoBotaoFabricarDetalhe, pode ? Superficie.Latao : Superficie.Madeira);
                    rotuloBotaoFabricar.Mostrar(escuro: pode);
                }
            }

            // Ingredientes em pílulas: ocultos quando projeto ainda não aprendido; "tem/precisa" verde/vermelho.
            Ingrediente[] ingredientes = !bloqueada && receita.ingredientes != null ? receita.ingredientes : null;
            int totalIng = ingredientes != null ? Mathf.Min(ingredientes.Length, MaximoPilulasIngredientes) : 0;
            Partida partida = Partida.Instancia;
            Inventario inventario = partida != null ? partida.Inventario : null;

            for (int i = 0; i < MaximoPilulasIngredientes; i++)
            {
                PilulaIngredienteUI pilula = pilulasIngredientesFabricar[i];
                bool ativa = i < totalIng;
                if (pilula.objeto.activeSelf != ativa) pilula.objeto.SetActive(ativa);
                if (!ativa) continue;

                Ingrediente ing = ingredientes[i];
                if (pilula.ultimoId != ing.id)
                {
                    pilula.ultimoId = ing.id;
                    pilula.ultimoTem = int.MinValue;
                    pilula.ultimoPrecisa = int.MinValue;
                    pilula.icone.sprite = EstiloUI.Icone(ing.id);
                    pilula.nome.text = BancoItens.Nome(ing.id);
                }

                int tem = inventario != null ? inventario.QuantidadeComBaus(ing.id) : 0;
                if (pilula.ultimoTem != tem || pilula.ultimoPrecisa != ing.quantidade)
                {
                    pilula.ultimoTem = tem;
                    pilula.ultimoPrecisa = ing.quantidade;
                    pilula.quantidade.SetText("{0}/{1}", tem, ing.quantidade);
                    bool da = tem >= ing.quantidade;
                    pilula.quantidade.color = da ? TemaUI.Disponivel : TemaUI.Perigo;
                    pilula.icone.color = da ? TemaUI.TextoEscuro : TemaUI.Perigo;
                }
            }
        }
    }
}
