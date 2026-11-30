using System;
using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>
    /// Painel unificado da mochila e da fabricação (FIX-04 / V1-03):
    /// - Duas abas grandes no topo (MOCHILA e FABRICAR) no estilo madeira e latão da P6, lembrando a última aba aberta;
    /// - Aba MOCHILA: grade 5×4 dos 20 espaços da mochila (extras até 28 com rolagem vertical), fileira separada e
    ///   identificada dos 8 espaços da barra, faixa compacta de itens-chave com rolagem lateral, aviso de sobras,
    ///   botão Ordenar e rodapé fixo do item selecionado com ícone, nome, descrição de 1 linha e botões diretos
    ///   (USAR/COMER/BEBER, EQUIPAR, CONSTRUIR e SOLTAR);
    /// - Aba FABRICAR: ver <c>HUD.Fabricar.cs</c>.
    /// Zero alocação por quadro; todos os espaços e cartões são criados uma única vez.
    /// </summary>
    public partial class HUD
    {
        private enum AbaPainelMochila { Mochila = 0, Fabricar = 1 }

        // Constantes preservadas para compatibilidade direta com HUD.Bau.cs (não alterar valores).
        private const int MaximoEspacosMochila =
            Inventario.EspacosBarra + Inventario.EspacosMochila + Inventario.MaximoExtras;
        private const int ColunasMochila = 5;
        private const float LarguraSlotGrade = 120f;
        private const float AlturaSlotGrade = 88f;
        private const float PassoXGrade = 130f;
        private const float PassoYGrade = 94f;
        private const float MargemEsquerdaGrade = 26f;
        private const float InicioYMochila = -218f;

        // Dimensões do novo painel unificado (1540×752 em 0,-11: respeita status no topo e barra embaixo em 1920/2340/2520).
        private const float LarguraPainelMochila = 1540f;
        private const float AlturaPainelMochila = 752f;
        private const float LarguraPaginaMochila = 1488f;
        private const float AlturaPaginaMochila = 622f;

        // Grade da aba MOCHILA (5×4 = 20 espaços visíveis sem rolar; extras até 28 entram com rolagem vertical).
        private const float LarguraViewportMochila = 936f;
        private const float AlturaViewportMochila = 374f;
        private const float LarguraSlotMochila = 172f;
        private const float AlturaSlotMochila = 88f;
        private const float PassoXMochila = 184f;
        private const float PassoYMochila = 94f;
        private const float MargemEsquerdaSlotMochila = 14f;
        private const float MargemTopoSlotMochila = 2f;

        // Fileira dos 8 espaços da barra dentro da aba MOCHILA.
        private const float LarguraSlotBarraMochila = 106f;
        private const float AlturaSlotBarraMochila = 88f;
        private const float PassoXBarraMochila = 116f;
        private const float MargemEsquerdaBarraMochila = 23f;

        // Faixa lateral de itens-chave com rolagem horizontal.
        private const float LarguraViewportChaves = 468f;
        private const float AlturaViewportChaves = 140f;
        private const float LarguraCartaoChave = 128f;
        private const float AlturaCartaoChave = 120f;
        private const float PassoXCartaoChave = 138f;

        // Rodapé fixo do item selecionado (botões 172×88 posicionados da direita para a esquerda).
        private const float LarguraBotaoRodapeMochila = 172f;
        private const float AlturaBotaoRodapeMochila = 88f;
        private const float PassoXBotaoRodapeMochila = 182f;
        private const float InicioXBotaoRodapeMochila = 646f;

        /// <summary>Célula reaproveitada de um espaço (usada na mochila e na tela do baú, sem alocação).</summary>
        private sealed class SlotGradeUI
        {
            public GameObject objeto;
            public Image fundo;
            public Image icone;
            public TextMeshProUGUI quantidade;
            public GameObject trilhoDurabilidade;
            public Image barraDurabilidade;
            public float larguraDurabilidade;
            public string ultimoId;
            public int ultimaQuantidade = int.MinValue;
            public float ultimaDurabilidade = -1f;
            public bool ultimoTemDurabilidade;
            public bool ultimoVazio;
            public bool ultimoSelecionado;
            public bool inicializado;
        }

        private sealed class BotaoAbaUI
        {
            public Button botao;
            public Image fundo;
            public Image icone;
            public RotuloAlternavelUI rotulo;
            public bool ativo;
            public bool inicializado;
        }

        private sealed class CartaoChaveUI
        {
            public GameObject objeto;
            public RectTransform rect;
            public Image icone;
            public TextMeshProUGUI nome;
            public string ultimoId;
        }

        /// <summary>Ordem padrão do botão Ordenar: categoria do item e depois nome.</summary>
        public static readonly Comparison<EspacoItem> CompararEspacos = CompararEspacoOrdenacao;

        public static int CompararEspacoOrdenacao(EspacoItem a, EspacoItem b)
        {
            if (a.Vazio && b.Vazio) return 0;
            if (a.Vazio) return 1;
            if (b.Vazio) return -1;

            int catA = OrdemCategoriaItem(a.id);
            int catB = OrdemCategoriaItem(b.id);
            if (catA != catB) return catA.CompareTo(catB);

            int nome = string.Compare(BancoItens.Nome(a.id), BancoItens.Nome(b.id), StringComparison.CurrentCulture);
            if (nome != 0) return nome;

            int idOrd = string.CompareOrdinal(a.id, b.id);
            if (idOrd != 0) return idOrd;

            return b.durabilidade.CompareTo(a.durabilidade);
        }

        private static int OrdemCategoriaItem(string id)
        {
            ItemDefinicao item = BancoItens.Item(id);
            return item != null ? (int)item.categoria : int.MaxValue;
        }

        private readonly BotaoAbaUI[] abasPainelMochila = new BotaoAbaUI[2];
        private GameObject paginaMochila;
        private GameObject paginaFabricar;
        private AbaPainelMochila abaMochilaAtual = AbaPainelMochila.Mochila;

        private RectTransform gradeItens;
        private RectTransform conteudoItensChave;
        private readonly SlotGradeUI[] slotsMochila = new SlotGradeUI[MaximoEspacosMochila];
        private readonly List<CartaoChaveUI> cartoesChave = new List<CartaoChaveUI>(10);
        private GameObject textoSemItensChave;
        private GameObject faixaSobrasMochila;
        private TextMeshProUGUI textoSobrasMochila;

        private Image iconeSelecionadoMochila;
        private TextMeshProUGUI nomeSelecionadoMochila;
        private TextMeshProUGUI descricaoSelecionadoMochila;
        private Button botaoComerBeberMochila;
        private TextMeshProUGUI textoComerBeberMochila;
        private Button botaoEquiparMochila;
        private Button botaoConstruirMochila;
        private Button botaoSoltarMochila;

        private int espacoSelecionadoMochila = -1;
        private string ultimoIdRodapeMochila;
        private bool rodapeMochilaInicializado;
        private int capacidadeMochilaMostrada = -1;
        private int totalSobrasMostrado = -1;
        private int chavesMostradas = -1;
        private bool mochilaSuja;
        private bool espacosMochilaSujos = true;
        private int receitasConhecidasMostradas = -1;

        private readonly Dictionary<string, string> cacheDescricoes = new Dictionary<string, string>(48);
        private int versaoDescricoes = -1;

        // Aprender um blueprint não mexe no inventário: confere a contagem e marca a mochila/fabricação para atualizar.
        // (Chamado a cada quadro pelo AtualizarCalor; 0 alocação.)
        private void VerificarReceitasAprendidas()
        {
            Partida partida = Partida.Instancia;
            if (partida != null && partida.Estado != null && partida.Estado.receitasConhecidas.Count != receitasConhecidasMostradas)
            {
                mochilaSuja = true;
                precisaReordenarFabricar = true;
            }
        }

        /// <summary>Abre o painel diretamente na aba MOCHILA (para o fotógrafo e provas automáticas).</summary>
        public void FotoAbrirMochila()
        {
            SelecionarAbaPainelMochila(AbaPainelMochila.Mochila, forcarReordenacao: false);
            if (!MochilaAberta) AlternarMochila();
            else AtualizarMochila();
        }

        /// <summary>Abre o painel diretamente na aba FABRICAR (para o fotógrafo e provas automáticas).</summary>
        public void FotoAbrirFabricar()
        {
            SelecionarAbaPainelMochila(AbaPainelMochila.Fabricar, forcarReordenacao: true);
            if (!MochilaAberta) AlternarMochila();
            else AtualizarMochila();
        }

        private void CriarPainelMochila()
        {
            painelMochila = CriarPainelBase("Mochila", Meio, new Vector2(0f, -11f),
                new Vector2(LarguraPainelMochila, AlturaPainelMochila), out RectTransform t);

            // Cabeçalho: duas abas grandes (380×88) + botão Fechar (88×88).
            abasPainelMochila[(int)AbaPainelMochila.Mochila] = CriarBotaoAbaComIcone(
                "Aba mochila", t, CimaMeio, new Vector2(-210f, -58f), new Vector2(380f, 88f),
                "mochila", Textos.T("hud.aba_mochila"), 40f, 28f, 20f,
                () => AoClicarAbaPainelMochila(AbaPainelMochila.Mochila));

            abasPainelMochila[(int)AbaPainelMochila.Fabricar] = CriarBotaoAbaComIcone(
                "Aba fabricar", t, CimaMeio, new Vector2(210f, -58f), new Vector2(380f, 88f),
                "martelo", Textos.T("hud.aba_fabricar"), 40f, 28f, 20f,
                () => AoClicarAbaPainelMochila(AbaPainelMochila.Fabricar));

            BotaoIcone("Fechar", t, CimaDireita, new Vector2(-58f, -58f), 88f, "fechar", AlternarMochila, Superficie.Madeira);

            // Página 1: MOCHILA (1488×622, abaixo do cabeçalho).
            RectTransform raizMochila = Novo("Pagina mochila", t, CimaMeio, new Vector2(0f, -425f),
                new Vector2(LarguraPaginaMochila, AlturaPaginaMochila));
            paginaMochila = raizMochila.gameObject;
            CriarConteudoAbaMochila(raizMochila);

            // Página 2: FABRICAR (1488×622, ver HUD.Fabricar.cs).
            RectTransform raizFabricar = Novo("Pagina fabricar", t, CimaMeio, new Vector2(0f, -425f),
                new Vector2(LarguraPaginaMochila, AlturaPaginaMochila));
            paginaFabricar = raizFabricar.gameObject;
            CriarAbaFabricar(raizFabricar);

            AplicarAbaPainelMochila();
        }

        private void CriarConteudoAbaMochila(RectTransform pagina)
        {
            // Placa esquerda (964×508): grade 5×4 da mochila + fileira dos 8 espaços da barra.
            Image esquerda = Placa("Grade mochila", pagina, CimaEsquerda, new Vector2(482f, -254f),
                new Vector2(964f, 508f), Superficie.Pergaminho);

            CriarRolagem(esquerda.transform, new Vector2(0f, 57f),
                new Vector2(LarguraViewportMochila, AlturaViewportMochila), true, out gradeItens);

            // 20 espaços padrão da mochila (5×4) + até 8 extras (índices 8..35), criados uma única vez.
            for (int i = Inventario.EspacosBarra; i < MaximoEspacosMochila; i++)
            {
                int k = i - Inventario.EspacosBarra;
                int col = k % ColunasMochila;
                int lin = k / ColunasMochila;
                Vector2 pos = new Vector2(
                    MargemEsquerdaSlotMochila + LarguraSlotMochila * 0.5f + col * PassoXMochila,
                    -MargemTopoSlotMochila - AlturaSlotMochila * 0.5f - lin * PassoYMochila);
                int indiceLocal = i;
                slotsMochila[i] = CriarSlotGrade("Espaco " + i, gradeItens, pos,
                    new Vector2(LarguraSlotMochila, AlturaSlotMochila), 0, () => AoClicarEspacoMochila(indiceLocal));
                if (i >= Inventario.EspacosBarra + Inventario.EspacosMochila)
                    slotsMochila[i].objeto.SetActive(false);
            }
            gradeItens.sizeDelta = new Vector2(LarguraViewportMochila, AlturaViewportMochila);

            // Separador + identificação da barra.
            Image separador = Placa("Separador barra mochila", esquerda.transform, CimaEsquerda,
                new Vector2(482f, -390f), new Vector2(920f, 2f), Superficie.Preenchimento);
            separador.color = Transparencia(TemaUI.LataoBorda, 0.55f);

            Texto("Rotulo barra", esquerda.transform, CimaEsquerda, new Vector2(160f, -402f), new Vector2(280f, 20f),
                Textos.T("hud.barra"), 16f, TemaUI.TextoEscuro, true, TextAlignmentOptions.MidlineLeft, false);

            // Fileira separada dos 8 espaços da barra (índices 0..7, 106×88, numerados 1..8).
            for (int i = 0; i < Inventario.EspacosBarra; i++)
            {
                Vector2 pos = new Vector2(
                    MargemEsquerdaBarraMochila + LarguraSlotBarraMochila * 0.5f + i * PassoXBarraMochila,
                    -458f);
                int indiceLocal = i;
                slotsMochila[i] = CriarSlotGrade("Espaco " + i, esquerda.transform, pos,
                    new Vector2(LarguraSlotBarraMochila, AlturaSlotBarraMochila), i + 1,
                    () => AoClicarEspacoMochila(indiceLocal));
            }

            // Placa direita (510×508): botão Ordenar (88 px), faixa compacta de itens-chave com rolagem lateral e sobras.
            Image direita = Placa("Lateral mochila", pagina, CimaEsquerda, new Vector2(1233f, -254f),
                new Vector2(510f, 508f), Superficie.Pergaminho);

            BotaoTexto("Ordenar", direita.transform, CimaMeio, new Vector2(0f, -60f), new Vector2(468f, 88f),
                Textos.T("hud.ordenar"), AoClicarOrdenarMochila, Superficie.Madeira, 24f, false);

            Image sepDireita = Placa("Separador lateral", direita.transform, CimaMeio,
                new Vector2(0f, -118f), new Vector2(468f, 2f), Superficie.Preenchimento);
            sepDireita.color = Transparencia(TemaUI.LataoBorda, 0.45f);

            Texto("Rotulo chaves", direita.transform, CimaEsquerda, new Vector2(171f, -142f), new Vector2(300f, 30f),
                Textos.T("hud.itens_chave"), 21f, TemaUI.TextoEscuro, true, TextAlignmentOptions.MidlineLeft, false);

            CriarRolagem(direita.transform, new Vector2(0f, 18f),
                new Vector2(LarguraViewportChaves, AlturaViewportChaves), false, out conteudoItensChave);

            textoSemItensChave = Texto("Sem chaves", direita.transform, CimaMeio, new Vector2(0f, -236f),
                new Vector2(420f, 34f), "\u2014", 24f, Transparencia(TemaUI.TextoEscuro, 0.5f),
                false, TextAlignmentOptions.Center, false).gameObject;

            for (int i = 0; i < 10; i++) CriarCartaoChave(i);

            // Aviso de sobras (visível apenas quando Inventario.Sobras não está vazio).
            Image faixaSobras = Placa("Sobras aviso", direita.transform, CimaMeio, new Vector2(0f, -372f),
                new Vector2(468f, 72f), Superficie.Latao);
            textoSobrasMochila = Texto("Texto sobras", faixaSobras.transform, Meio, Vector2.zero, new Vector2(440f, 56f),
                "", 20f, TemaUI.TextoEscuro, true, TextAlignmentOptions.Center, false);
            textoSobrasMochila.enableAutoSizing = true;
            textoSobrasMochila.fontSizeMin = 14f;
            textoSobrasMochila.fontSizeMax = 20f;
            faixaSobrasMochila = faixaSobras.gameObject;
            faixaSobrasMochila.SetActive(false);

            // Rodapé FIXO do item selecionado (1488×104): ícone, nome, descrição de 1 linha e botões diretos (≥ 88 px).
            Image rodape = Placa("Acoes mochila", pagina, CimaEsquerda, new Vector2(744f, -570f),
                new Vector2(LarguraPaginaMochila, 104f), Superficie.Cartao);

            iconeSelecionadoMochila = Imagem("Icone selecionado", rodape.transform, new Vector2(0f, 0.5f),
                new Vector2(54f, 0f), Vector2.one * 64f, null, TemaUI.TextoEscuro);
            iconeSelecionadoMochila.preserveAspect = true;
            iconeSelecionadoMochila.gameObject.SetActive(false);

            nomeSelecionadoMochila = Texto("Item selecionado", rodape.transform, new Vector2(0f, 0.5f),
                new Vector2(408f, 20f), new Vector2(612f, 36f), "", 24f, TemaUI.TextoEscuro, true,
                TextAlignmentOptions.MidlineLeft, false);
            nomeSelecionadoMochila.enableAutoSizing = true;
            nomeSelecionadoMochila.fontSizeMin = 16f;
            nomeSelecionadoMochila.fontSizeMax = 24f;
            nomeSelecionadoMochila.overflowMode = TextOverflowModes.Ellipsis;

            descricaoSelecionadoMochila = Texto("Descricao selecionado", rodape.transform, new Vector2(0f, 0.5f),
                new Vector2(408f, -19f), new Vector2(612f, 30f), "", 18f, Transparencia(TemaUI.TextoEscuro, 0.80f),
                false, TextAlignmentOptions.MidlineLeft, false);
            descricaoSelecionadoMochila.enableAutoSizing = true;
            descricaoSelecionadoMochila.fontSizeMin = 13f;
            descricaoSelecionadoMochila.fontSizeMax = 18f;
            descricaoSelecionadoMochila.textWrappingMode = TextWrappingModes.NoWrap;
            descricaoSelecionadoMochila.overflowMode = TextOverflowModes.Ellipsis;

            Vector2 tamBotaoRodape = new Vector2(LarguraBotaoRodapeMochila, AlturaBotaoRodapeMochila);

            botaoComerBeberMochila = BotaoTexto("Acao consumir", rodape.transform, Meio,
                new Vector2(InicioXBotaoRodapeMochila, 0f), tamBotaoRodape,
                Textos.T("hud.usar"), AoClicarConsumirMochila, Superficie.Latao, 22f, false);
            textoComerBeberMochila = botaoComerBeberMochila.GetComponentInChildren<TextMeshProUGUI>(true);
            botaoComerBeberMochila.gameObject.SetActive(false);

            botaoEquiparMochila = BotaoTexto("Acao equipar", rodape.transform, Meio,
                new Vector2(InicioXBotaoRodapeMochila, 0f), tamBotaoRodape,
                Textos.T("hud.equipar"), AoClicarEquiparMochila, Superficie.Latao, 22f, false);
            botaoEquiparMochila.gameObject.SetActive(false);

            botaoConstruirMochila = BotaoTexto("Acao construir", rodape.transform, Meio,
                new Vector2(InicioXBotaoRodapeMochila, 0f), tamBotaoRodape,
                Textos.T("hud.construir_item"), AoClicarConstruirMochila, Superficie.Latao, 22f, false);
            botaoConstruirMochila.gameObject.SetActive(false);

            botaoSoltarMochila = BotaoTexto("Acao soltar", rodape.transform, Meio,
                new Vector2(InicioXBotaoRodapeMochila, 0f), tamBotaoRodape,
                Textos.T("hud.soltar"), AoClicarSoltarMochila, Superficie.Madeira, 22f, false);
            botaoSoltarMochila.gameObject.SetActive(false);
        }

        private BotaoAbaUI CriarBotaoAbaComIcone(string nome, Transform pai, Vector2 ancora, Vector2 posicao,
            Vector2 tamanho, string iconeId, string textoRotulo, float tamanhoIcone, float tamanhoFonte,
            float fonteMinima, UnityAction aoClicar)
        {
            Image fundo = Placa(nome, pai, ancora, posicao, tamanho, Superficie.Madeira, true, false);
            var botao = fundo.gameObject.AddComponent<BotaoUI>();
            botao.targetGraphic = fundo;
            botao.colors = EstiloUI.CoresBotao();
            if (aoClicar != null) botao.onClick.AddListener(aoClicar);
            fundo.gameObject.AddComponent<RespostaBotaoUI>();

            float margemEsq = 20f;
            float centroIconeX = margemEsq + tamanhoIcone * 0.5f;
            Image icone = Icone("Icone", fundo.transform, new Vector2(0f, 0.5f),
                new Vector2(centroIconeX, 0f), tamanhoIcone, iconeId, TemaUI.TextoClaro);

            float inicioTexto = margemEsq + tamanhoIcone + 12f;
            float larguraTexto = Mathf.Max(40f, tamanho.x - inicioTexto - 14f);
            TextMeshProUGUI rotulo = Texto("Rotulo", fundo.transform, new Vector2(0f, 0.5f),
                new Vector2(inicioTexto + larguraTexto * 0.5f, 0f), new Vector2(larguraTexto, tamanho.y - 16f),
                textoRotulo, tamanhoFonte, TemaUI.TextoClaro, true, TextAlignmentOptions.MidlineLeft, true);
            rotulo.enableAutoSizing = true;
            rotulo.fontSizeMin = fonteMinima;
            rotulo.fontSizeMax = tamanhoFonte;
            rotulo.overflowMode = TextOverflowModes.Ellipsis;

            return new BotaoAbaUI
            {
                botao = botao,
                fundo = fundo,
                icone = icone,
                rotulo = new RotuloAlternavelUI(rotulo),
            };
        }

        private static void PintarBotaoAba(BotaoAbaUI aba, bool ativo)
        {
            if (aba == null || (aba.inicializado && aba.ativo == ativo)) return;
            aba.inicializado = true;
            aba.ativo = ativo;
            Superficie sup = ativo ? Superficie.Latao : Superficie.Madeira;
            EstiloUI.Aplicar(aba.fundo, sup);
            Color corConteudo = CorConteudo(sup);
            if (aba.icone != null) aba.icone.color = corConteudo;
            aba.rotulo.Mostrar(escuro: ativo); // latão = texto escuro sem contorno
        }

        private void AoClicarAbaPainelMochila(AbaPainelMochila aba)
        {
            if (abaMochilaAtual == aba) return;
            SelecionarAbaPainelMochila(aba, forcarReordenacao: aba == AbaPainelMochila.Fabricar);
            AtualizarMochila();
        }

        private void SelecionarAbaPainelMochila(AbaPainelMochila aba, bool forcarReordenacao)
        {
            abaMochilaAtual = aba;
            if (forcarReordenacao) precisaReordenarFabricar = true;
            AplicarAbaPainelMochila();
        }

        private void AplicarAbaPainelMochila()
        {
            bool emMochila = abaMochilaAtual == AbaPainelMochila.Mochila;
            PintarBotaoAba(abasPainelMochila[(int)AbaPainelMochila.Mochila], emMochila);
            PintarBotaoAba(abasPainelMochila[(int)AbaPainelMochila.Fabricar], !emMochila);
            if (paginaMochila != null && paginaMochila.activeSelf != emMochila)
                paginaMochila.SetActive(emMochila);
            if (paginaFabricar != null && paginaFabricar.activeSelf == emMochila)
                paginaFabricar.SetActive(!emMochila);
        }

        private SlotGradeUI CriarSlotGrade(string nome, Transform pai, Vector2 posicao, Vector2 tamanho,
            int numeroBarra, UnityAction aoClicar)
        {
            Image fundo = Placa(nome, pai, CimaEsquerda, posicao, tamanho, Superficie.Cartao, true);
            var botao = fundo.gameObject.AddComponent<BotaoUI>();
            botao.targetGraphic = fundo;
            botao.colors = EstiloUI.CoresBotao();
            if (aoClicar != null) botao.onClick.AddListener(aoClicar);
            fundo.gameObject.AddComponent<RespostaBotaoUI>();

            if (numeroBarra > 0)
            {
                TextMeshProUGUI num = Texto("Indice barra", fundo.transform, CimaEsquerda,
                    new Vector2(14f, -13f), new Vector2(22f, 20f), "", 14f,
                    Transparencia(TemaUI.TextoEscuro, 0.55f), true, TextAlignmentOptions.MidlineLeft, false);
                num.SetText("{0}", numeroBarra);
            }

            float tamanhoIcone = Mathf.Clamp(Mathf.Min(tamanho.x, tamanho.y) * 0.58f, 44f, 56f);
            Image icone = Imagem("Icone", fundo.transform, Meio, new Vector2(0f, 4f),
                Vector2.one * tamanhoIcone, null, TemaUI.TextoEscuro);
            icone.preserveAspect = true;
            icone.gameObject.SetActive(false);

            // Quantidade embaixo à direita com contorno #24160C (preset TemaUI.contornoBold).
            TextMeshProUGUI quantidade = Texto("Quantidade", fundo.transform, BaixoDireita,
                new Vector2(-8f, 17f), new Vector2(68f, 24f), "", 20f, TemaUI.TextoClaro,
                true, TextAlignmentOptions.MidlineRight, true);
            quantidade.gameObject.SetActive(false);

            float larguraDur = tamanho.x - 24f;
            Image trilho = Placa("Durabilidade trilho", fundo.transform, BaixoMeio,
                new Vector2(0f, 7f), new Vector2(larguraDur + 4f, 7f), Superficie.Trilho);
            Image barra = Placa("Durabilidade", trilho.transform, new Vector2(0f, 0.5f),
                new Vector2(2f, 0f), new Vector2(larguraDur, 3f), Superficie.Preenchimento);
            barra.rectTransform.pivot = new Vector2(0f, 0.5f);
            barra.color = TemaUI.Disponivel;
            trilho.gameObject.SetActive(false);

            var slot = new SlotGradeUI
            {
                objeto = fundo.gameObject,
                fundo = fundo,
                icone = icone,
                quantidade = quantidade,
                trilhoDurabilidade = trilho.gameObject,
                barraDurabilidade = barra,
                larguraDurabilidade = larguraDur,
            };
            AplicarVisualSlotGrade(slot, default, false, false);
            return slot;
        }

        private static void AplicarVisualSlotGrade(SlotGradeUI slot, in EspacoItem espaco, bool temDurabilidade, bool selecionado)
        {
            bool vazio = espaco.Vazio;
            if (!slot.inicializado || slot.ultimoVazio != vazio || slot.ultimoSelecionado != selecionado)
            {
                slot.ultimoVazio = vazio;
                slot.ultimoSelecionado = selecionado;
                EstiloUI.Aplicar(slot.fundo, selecionado ? Superficie.CartaoSelecionado : Superficie.Cartao);
                if (vazio && !selecionado) slot.fundo.color = Transparencia(Color.white, 0.55f);
            }

            if (vazio)
            {
                if (!slot.inicializado || slot.ultimoId != null)
                {
                    slot.ultimoId = null;
                    slot.ultimaQuantidade = 0;
                    slot.ultimaDurabilidade = -1f;
                    slot.ultimoTemDurabilidade = false;
                    slot.icone.gameObject.SetActive(false);
                    slot.quantidade.gameObject.SetActive(false);
                    slot.trilhoDurabilidade.SetActive(false);
                }
                slot.inicializado = true;
                return;
            }

            if (!slot.inicializado || slot.ultimoId != espaco.id)
            {
                slot.ultimoId = espaco.id;
                slot.icone.sprite = EstiloUI.Icone(espaco.id);
                if (!slot.icone.gameObject.activeSelf) slot.icone.gameObject.SetActive(true);
            }

            if (!slot.inicializado || slot.ultimaQuantidade != espaco.quantidade)
            {
                slot.ultimaQuantidade = espaco.quantidade;
                bool mostrarQtd = espaco.quantidade > 1;
                if (slot.quantidade.gameObject.activeSelf != mostrarQtd)
                    slot.quantidade.gameObject.SetActive(mostrarQtd);
                if (mostrarQtd) slot.quantidade.SetText("{0}", espaco.quantidade);
            }

            float dur = temDurabilidade ? Mathf.Clamp01(espaco.durabilidade) : -1f;
            if (!slot.inicializado || slot.ultimoTemDurabilidade != temDurabilidade || Mathf.Abs(slot.ultimaDurabilidade - dur) > 0.001f)
            {
                slot.ultimoTemDurabilidade = temDurabilidade;
                slot.ultimaDurabilidade = dur;
                if (slot.trilhoDurabilidade.activeSelf != temDurabilidade)
                    slot.trilhoDurabilidade.SetActive(temDurabilidade);
                if (temDurabilidade)
                {
                    slot.barraDurabilidade.rectTransform.sizeDelta = new Vector2(slot.larguraDurabilidade * dur, 3f);
                    slot.barraDurabilidade.enabled = dur > 0.001f;
                    slot.barraDurabilidade.color = dur < RegrasItens.AvisoDurabilidade ? TemaUI.Perigo : TemaUI.Disponivel;
                }
            }

            slot.inicializado = true;
        }

        private CartaoChaveUI CriarCartaoChave(int indice)
        {
            Vector2 pos = new Vector2(8f + LarguraCartaoChave * 0.5f + indice * PassoXCartaoChave, -AlturaViewportChaves * 0.5f);
            Image fundo = Placa("Chave " + indice, conteudoItensChave, CimaEsquerda, pos,
                new Vector2(LarguraCartaoChave, AlturaCartaoChave), Superficie.Cartao);
            Image icone = Imagem("Icone", fundo.transform, Meio, new Vector2(0f, 18f),
                Vector2.one * 48f, null, TemaUI.TextoEscuro);
            icone.preserveAspect = true;
            TextMeshProUGUI nome = Texto("Nome", fundo.transform, Meio, new Vector2(0f, -34f),
                new Vector2(LarguraCartaoChave - 12f, 38f), "", 14f, TemaUI.TextoEscuro, true,
                TextAlignmentOptions.Center, false);
            nome.enableAutoSizing = true;
            nome.fontSizeMin = 11f;
            nome.fontSizeMax = 14f;
            nome.overflowMode = TextOverflowModes.Ellipsis;
            fundo.gameObject.SetActive(false);

            var cartao = new CartaoChaveUI
            {
                objeto = fundo.gameObject,
                rect = fundo.rectTransform,
                icone = icone,
                nome = nome,
            };
            cartoesChave.Add(cartao);
            return cartao;
        }

        private string DescricaoItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return string.Empty;
            if (versaoDescricoes != Textos.Versao)
            {
                cacheDescricoes.Clear();
                versaoDescricoes = Textos.Versao;
            }
            if (cacheDescricoes.TryGetValue(id, out string pronta)) return pronta;
            string texto = Textos.Tentar("descricao." + id, out string achada) ? achada : string.Empty;
            cacheDescricoes[id] = texto;
            return texto;
        }

        private void AoMudarInventario()
        {
            // Fabricar tira vários ingredientes de uma vez: junta tudo numa atualização só no Update.
            // Não marca precisaReordenarFabricar para a lista de receitas não pular debaixo do dedo.
            mochilaSuja = true;
            construcaoSuja = true;
        }

        private void AoMudarEspacoInventario(int indice)
        {
            if (indice >= 0 && indice < Inventario.EspacosBarra)
                AtualizarSlotBarra(indice);
            AoMudarEspacoMochilaNoBau(indice); // só faz algo com a tela do baú aberta
            if (MochilaAberta && abaMochilaAtual == AbaPainelMochila.Mochila)
            {
                AtualizarEspacoMochila(indice);
                if (indice == espacoSelecionadoMochila)
                    AtualizarBarraAcoesMochila();
            }
            else
            {
                espacosMochilaSujos = true;
            }
        }

        private void AoRecarregarInventario()
        {
            AtualizarTodosSlotsBarra();
            espacosMochilaSujos = true;
            mochilaSuja = true;
            precisaReordenarFabricar = true;
            construcaoSuja = true;
            if (BauAberto) ReatrelarMochilaNoBau();
        }

        private void LimparSelecaoMochila()
        {
            // Ao fechar ou antes de reabrir o painel, a aba Fabricar reordena na próxima abertura.
            precisaReordenarFabricar = true;
            if (espacoSelecionadoMochila < 0) return;
            int anterior = espacoSelecionadoMochila;
            espacoSelecionadoMochila = -1;
            AtualizarEspacoMochila(anterior);
            AtualizarBarraAcoesMochila();
        }

        private void AtualizarMochila()
        {
            mochilaSuja = false;
            AplicarAbaPainelMochila();

            if (abaMochilaAtual == AbaPainelMochila.Fabricar)
            {
                AtualizarFabricar();
                return;
            }

            Partida partida = Partida.Instancia;
            if (partida == null)
            {
                AtualizarBarraAcoesMochila();
                return;
            }
            Inventario inventario = partida.Inventario;
            RecipienteItens espacos = inventario.Espacos;

            int capacidade = Mathf.Min(espacos.Capacidade, MaximoEspacosMochila);
            bool mudouCapacidade = capacidade != capacidadeMochilaMostrada;
            if (mudouCapacidade || espacosMochilaSujos)
            {
                espacosMochilaSujos = false;
                capacidadeMochilaMostrada = capacidade;
                for (int i = 0; i < MaximoEspacosMochila; i++)
                {
                    bool ativo = i < capacidade;
                    if (slotsMochila[i].objeto.activeSelf != ativo)
                        slotsMochila[i].objeto.SetActive(ativo);
                    if (ativo) AtualizarEspacoMochila(i);
                }

                int espacosAposBarra = Mathf.Max(0, capacidade - Inventario.EspacosBarra);
                int linhasMochila = (espacosAposBarra + ColunasMochila - 1) / ColunasMochila;
                float alturaConteudo = linhasMochila > 0
                    ? MargemTopoSlotMochila * 2f + linhasMochila * AlturaSlotMochila + (linhasMochila - 1) * (PassoYMochila - AlturaSlotMochila)
                    : AlturaViewportMochila;
                gradeItens.sizeDelta = new Vector2(LarguraViewportMochila, Mathf.Max(AlturaViewportMochila, alturaConteudo));
            }

            AtualizarItensChaveMochila(inventario.BolsaChave);
            AtualizarSobrasMochila(inventario.Sobras);
            AtualizarBarraAcoesMochila();
            if (partida.Estado != null)
                receitasConhecidasMostradas = partida.Estado.receitasConhecidas.Count;
        }

        private void AtualizarEspacoMochila(int indice)
        {
            if (indice < 0 || indice >= MaximoEspacosMochila) return;
            Partida partida = Partida.Instancia;
            RecipienteItens espacos = partida != null && partida.Inventario != null ? partida.Inventario.Espacos : null;
            if (espacos == null || indice >= espacos.Capacidade) return;

            EspacoItem espaco = espacos.Espaco(indice);
            bool temDurabilidade = !espaco.Vazio && espacos.Regra(espaco.id).usos > 0;
            bool selecionado = indice == espacoSelecionadoMochila && !espaco.Vazio;
            if (indice == espacoSelecionadoMochila && espaco.Vazio) espacoSelecionadoMochila = -1;
            AplicarVisualSlotGrade(slotsMochila[indice], espaco, temDurabilidade, selecionado);
        }

        private void AtualizarItensChaveMochila(IReadOnlyList<PilhaItem> bolsaChave)
        {
            int qtd = bolsaChave != null ? bolsaChave.Count : 0;
            if (qtd != chavesMostradas)
            {
                chavesMostradas = qtd;
                textoSemItensChave.SetActive(qtd == 0);
                float larguraConteudo = qtd > 0
                    ? 16f + qtd * LarguraCartaoChave + (qtd - 1) * (PassoXCartaoChave - LarguraCartaoChave)
                    : LarguraViewportChaves;
                conteudoItensChave.sizeDelta = new Vector2(Mathf.Max(LarguraViewportChaves, larguraConteudo), AlturaViewportChaves);
            }

            while (cartoesChave.Count < qtd) CriarCartaoChave(cartoesChave.Count);
            for (int i = 0; i < cartoesChave.Count; i++)
            {
                CartaoChaveUI cartao = cartoesChave[i];
                bool ativo = i < qtd;
                if (cartao.objeto.activeSelf != ativo) cartao.objeto.SetActive(ativo);
                if (!ativo) continue;
                string id = bolsaChave[i].id;
                if (cartao.ultimoId != id)
                {
                    cartao.ultimoId = id;
                    cartao.icone.sprite = EstiloUI.Icone(id);
                    cartao.nome.text = BancoItens.Nome(id);
                }
            }
        }

        private void AtualizarSobrasMochila(IReadOnlyList<PilhaItem> sobras)
        {
            int total = 0;
            if (sobras != null)
            {
                for (int i = 0; i < sobras.Count; i++) total += sobras[i].quantidade;
            }
            if (total == totalSobrasMostrado) return;
            totalSobrasMostrado = total;
            bool mostrar = total > 0;
            if (faixaSobrasMochila.activeSelf != mostrar) faixaSobrasMochila.SetActive(mostrar);
            if (mostrar) textoSobrasMochila.text = Textos.F("hud.esperando_espaco", total);
        }

        private void AoClicarEspacoMochila(int indice)
        {
            Partida partida = Partida.Instancia;
            if (partida == null || partida.Inventario == null) return;
            RecipienteItens espacos = partida.Inventario.Espacos;
            if (indice < 0 || indice >= espacos.Capacidade) return;

            if (espacoSelecionadoMochila < 0)
            {
                if (espacos.Espaco(indice).Vazio) return;
                espacoSelecionadoMochila = indice;
                AtualizarEspacoMochila(indice);
                AtualizarBarraAcoesMochila();
                return;
            }

            if (espacoSelecionadoMochila == indice)
            {
                LimparSelecaoMochila();
                return;
            }

            int origem = espacoSelecionadoMochila;
            espacoSelecionadoMochila = -1;
            espacos.Mover(origem, indice);
            partida.Inventario.GuardarSobras();
            AtualizarEspacoMochila(origem);
            AtualizarEspacoMochila(indice);
            AtualizarBarraAcoesMochila();
        }

        private void AtualizarBarraAcoesMochila()
        {
            Partida partida = Partida.Instancia;
            RecipienteItens espacos = partida != null && partida.Inventario != null ? partida.Inventario.Espacos : null;
            EspacoItem espaco = espacos != null && espacoSelecionadoMochila >= 0 && espacoSelecionadoMochila < espacos.Capacidade
                ? espacos.Espaco(espacoSelecionadoMochila)
                : default;

            if (espaco.Vazio)
            {
                espacoSelecionadoMochila = -1;
                if (!rodapeMochilaInicializado || ultimoIdRodapeMochila != null)
                {
                    rodapeMochilaInicializado = true;
                    ultimoIdRodapeMochila = null;
                    iconeSelecionadoMochila.gameObject.SetActive(false);
                    nomeSelecionadoMochila.text = string.Empty;
                    descricaoSelecionadoMochila.text = string.Empty;
                }
                if (botaoComerBeberMochila.gameObject.activeSelf) botaoComerBeberMochila.gameObject.SetActive(false);
                if (botaoEquiparMochila.gameObject.activeSelf) botaoEquiparMochila.gameObject.SetActive(false);
                if (botaoConstruirMochila.gameObject.activeSelf) botaoConstruirMochila.gameObject.SetActive(false);
                if (botaoSoltarMochila.gameObject.activeSelf) botaoSoltarMochila.gameObject.SetActive(false);
                return;
            }

            ItemDefinicao item = BancoItens.Item(espaco.id);
            if (!rodapeMochilaInicializado || ultimoIdRodapeMochila != espaco.id)
            {
                rodapeMochilaInicializado = true;
                ultimoIdRodapeMochila = espaco.id;
                iconeSelecionadoMochila.sprite = EstiloUI.Icone(espaco.id);
                if (!iconeSelecionadoMochila.gameObject.activeSelf) iconeSelecionadoMochila.gameObject.SetActive(true);
                nomeSelecionadoMochila.text = BancoItens.Nome(espaco.id);
                descricaoSelecionadoMochila.text = DescricaoItem(espaco.id);
            }

            bool consumivel = item != null && item.Consumivel;
            bool equipavel = item != null && (item.equipavel || item.categoria == CategoriaItem.Ferramenta);
            bool estacao = item != null && item.categoria == CategoriaItem.Estacao;
            bool podeSoltar = partida != null && partida.PodeSoltar(espacoSelecionadoMochila);

            float x = InicioXBotaoRodapeMochila;
            PosicionarAcaoMochila(botaoSoltarMochila, podeSoltar, ref x);
            PosicionarAcaoMochila(botaoConstruirMochila, estacao, ref x);
            PosicionarAcaoMochila(botaoEquiparMochila, equipavel, ref x);
            PosicionarAcaoMochila(botaoComerBeberMochila, consumivel, ref x);

            if (consumivel)
            {
                string rotulo = item.sede > item.fome ? Textos.T("hud.beber")
                    : item.fome > 0f ? Textos.T("hud.comer")
                    : Textos.T("hud.usar");
                if (!ReferenceEquals(textoComerBeberMochila.text, rotulo))
                    textoComerBeberMochila.text = rotulo;
            }
        }

        private static void PosicionarAcaoMochila(Button botao, bool visivel, ref float x)
        {
            if (botao.gameObject.activeSelf != visivel) botao.gameObject.SetActive(visivel);
            if (!visivel) return;
            ((RectTransform)botao.transform).anchoredPosition = new Vector2(x, 0f);
            x -= PassoXBotaoRodapeMochila;
        }

        private void AoClicarConsumirMochila()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || espacoSelecionadoMochila < 0) return;
            RecipienteItens espacos = partida.Inventario.Espacos;
            if (espacoSelecionadoMochila >= espacos.Capacidade) return;
            EspacoItem espaco = espacos.Espaco(espacoSelecionadoMochila);
            if (espaco.Vazio) return;
            partida.UsarItem(espaco.id);
            AtualizarBarraAcoesMochila();
        }

        private void AoClicarEquiparMochila()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || espacoSelecionadoMochila < 0) return;
            RecipienteItens espacos = partida.Inventario.Espacos;
            if (espacoSelecionadoMochila >= espacos.Capacidade) return;
            EspacoItem espaco = espacos.Espaco(espacoSelecionadoMochila);
            if (espaco.Vazio) return;
            if (espacoSelecionadoMochila < Inventario.EspacosBarra) espacoBarraPreferido = espacoSelecionadoMochila;
            if (ferramentas != null) ferramentas.Selecionar(espaco.id);
        }

        private void AoClicarConstruirMochila()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || espacoSelecionadoMochila < 0) return;
            RecipienteItens espacos = partida.Inventario.Espacos;
            if (espacoSelecionadoMochila >= espacos.Capacidade) return;
            EspacoItem espaco = espacos.Espaco(espacoSelecionadoMochila);
            if (espaco.Vazio) return;
            AbrirConstrucaoComItem(espaco.id);
        }

        private void AoClicarSoltarMochila()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || espacoSelecionadoMochila < 0) return;
            int indice = espacoSelecionadoMochila;
            if (!partida.PodeSoltar(indice)) return;
            partida.SoltarItem(indice);
            AtualizarEspacoMochila(indice);
            AtualizarBarraAcoesMochila();
        }

        private void AoClicarOrdenarMochila()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || partida.Inventario == null) return;
            LimparSelecaoMochila();
            partida.Inventario.Espacos.Ordenar(CompararEspacos, Inventario.EspacosBarra);
            partida.Inventario.GuardarSobras();
        }
    }
}
