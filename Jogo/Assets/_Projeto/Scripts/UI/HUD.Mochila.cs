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
    /// Painel da mochila e fabricação (V1-03):
    /// à esquerda, 28 espaços (barra de 8 separada + 20 da mochila + até 8 extras) em grade fixa de 5 colunas,
    /// linha "Itens-chave", aviso de sobras, ações do espaço selecionado e botão Ordenar;
    /// à direita, receitas usando mochila + baús próximos (QuantidadeComBaus).
    /// </summary>
    public partial class HUD
    {
        private const int MaximoEspacosMochila =
            Inventario.EspacosBarra + Inventario.EspacosMochila + Inventario.MaximoExtras;
        private const int ColunasMochila = 5;
        private const float LarguraSlotGrade = 120f;
        private const float AlturaSlotGrade = 88f;
        private const float PassoXGrade = 130f;
        private const float PassoYGrade = 94f;
        private const float MargemEsquerdaGrade = 26f;
        private const float InicioYMochila = -218f;
        private const float AlturaRolagemMochila = 454f;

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

        private sealed class CartaoChaveUI
        {
            public GameObject objeto;
            public RectTransform rect;
            public Image icone;
            public TextMeshProUGUI nome;
            public string ultimoId;
        }

        private sealed class CustoIngredienteUI
        {
            public string id;
            public int precisa;
            public Image icone;
            public TextMeshProUGUI texto;
            public int ultimoTem = int.MinValue;
        }

        private sealed class LinhaMochila
        {
            public ReceitaDefinicao receita;
            public Image fundo;
            public CustoIngredienteUI[] custos;
            public Button botao;
            public Image fundoBotao;
            public bool podeMostrado;
            public bool pintado;
            public bool selecionada;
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

        private RectTransform gradeItens, listaReceitas;
        private readonly SlotGradeUI[] slotsMochila = new SlotGradeUI[MaximoEspacosMochila];
        private readonly List<CartaoChaveUI> cartoesChave = new List<CartaoChaveUI>(10);
        private readonly List<LinhaMochila> linhasReceita = new List<LinhaMochila>();
        private RectTransform blocoItensChave;
        private GameObject textoSemItensChave;
        private GameObject faixaSobrasMochila;
        private TextMeshProUGUI textoSobrasMochila;
        private TextMeshProUGUI nomeSelecionadoMochila;
        private Button botaoComerBeberMochila;
        private TextMeshProUGUI textoComerBeberMochila;
        private Button botaoEquiparMochila;
        private Button botaoConstruirMochila;
        private int espacoSelecionadoMochila = -1;
        private int capacidadeMochilaMostrada = -1;
        private int totalSobrasMostrado = -1;
        private int chavesMostradas = -1;
        private ReceitaDefinicao receitaSelecionadaMochila;
        private bool mochilaSuja;
        private bool espacosMochilaSujos = true;
        private int receitasConhecidasMostradas = -1;

        // Aprender um blueprint não mexe no inventário: confere a contagem e marca a mochila para refazer.
        // (Chamado a cada quadro pelo AtualizarCalor; o HUD.Dano já usa o LateUpdate.)
        private void VerificarReceitasAprendidas()
        {
            Partida partida = Partida.Instancia;
            if (partida != null && partida.Estado != null && partida.Estado.receitasConhecidas.Count != receitasConhecidasMostradas)
                mochilaSuja = true;
        }

        private void CriarPainelMochila()
        {
            painelMochila = CriarPainelBase("Mochila", Meio, new Vector2(0f, -12f), new Vector2(1520f, 744f), out RectTransform t);
            // Altura limitada: começa abaixo do status (em 16:9 o painel encosta nele) e termina acima da barra.

            Icone("Icone", t, CimaMeio, new Vector2(-115f, -44f), 46f, "mochila", TemaUI.Latao);
            Texto("Titulo", t, CimaMeio, new Vector2(20f, -44f), new Vector2(300f, 54f), Textos.T("hud.mochila"), 38f, TemaUI.TextoClaro);
            BotaoFechar(t, AlternarMochila);

            // Lado esquerdo: grade fixa de espaços + itens-chave + aviso de sobras + barra de ações.
            Image esquerda = Placa("Itens", t, Meio, new Vector2(-368f, -36f), new Vector2(716f, 620f), Superficie.Pergaminho);
            Texto("Cabecalho", esquerda.transform, CimaEsquerda, new Vector2(166f, -28f), new Vector2(280f, 38f),
                Textos.T("hud.itens"), 26f, TemaUI.TextoEscuro, true, TextAlignmentOptions.MidlineLeft, false);
            BotaoTexto("Ordenar", esquerda.transform, CimaDireita, new Vector2(-92f, -28f), new Vector2(152f, 40f),
                Textos.T("hud.ordenar"), AoClicarOrdenarMochila, Superficie.Madeira, 20f, false);

            CriarRolagem(esquerda.transform, new Vector2(0f, 29f), new Vector2(692f, AlturaRolagemMochila), true, out gradeItens);

            // 8 espaços da barra (2 linhas de 5 colunas), criados uma única vez.
            for (int i = 0; i < Inventario.EspacosBarra; i++)
            {
                int col = i % ColunasMochila;
                int lin = i / ColunasMochila;
                Vector2 pos = new Vector2(MargemEsquerdaGrade + LarguraSlotGrade * 0.5f + col * PassoXGrade,
                    -10f - AlturaSlotGrade * 0.5f - lin * PassoYGrade);
                int indiceLocal = i;
                slotsMochila[i] = CriarSlotGrade("Espaco " + i, gradeItens, pos,
                    new Vector2(LarguraSlotGrade, AlturaSlotGrade), i + 1, () => AoClicarEspacoMochila(indiceLocal));
            }

            // Separador visual entre a barra de 8 e os espaços da mochila.
            Image separador = Placa("Separador barra mochila", gradeItens, CimaEsquerda,
                new Vector2(346f, -206f), new Vector2(640f, 3f), Superficie.Preenchimento);
            separador.color = Transparencia(TemaUI.LataoBorda, 0.55f);

            // 20 espaços padrão + até 8 extras (28 ao todo após a barra), criados uma única vez.
            for (int i = Inventario.EspacosBarra; i < MaximoEspacosMochila; i++)
            {
                int k = i - Inventario.EspacosBarra;
                int col = k % ColunasMochila;
                int lin = k / ColunasMochila;
                Vector2 pos = new Vector2(MargemEsquerdaGrade + LarguraSlotGrade * 0.5f + col * PassoXGrade,
                    InicioYMochila - AlturaSlotGrade * 0.5f - lin * PassoYGrade);
                int indiceLocal = i;
                slotsMochila[i] = CriarSlotGrade("Espaco " + i, gradeItens, pos,
                    new Vector2(LarguraSlotGrade, AlturaSlotGrade), 0, () => AoClicarEspacoMochila(indiceLocal));
                if (i >= Inventario.EspacosBarra + Inventario.EspacosMochila)
                    slotsMochila[i].objeto.SetActive(false);
            }

            // Bloco "Itens-chave" abaixo da grade (reposicionado quando a capacidade da mochila muda).
            blocoItensChave = Novo("Itens chave", gradeItens, CimaEsquerda, new Vector2(0f, -606f), new Vector2(692f, 96f));
            blocoItensChave.pivot = new Vector2(0f, 1f);
            Texto("Rotulo chaves", blocoItensChave, CimaEsquerda, new Vector2(166f, -18f), new Vector2(280f, 30f),
                Textos.T("hud.itens_chave"), 20f, TemaUI.TextoEscuro, true, TextAlignmentOptions.MidlineLeft, false);
            textoSemItensChave = Texto("Sem chaves", blocoItensChave, CimaEsquerda, new Vector2(346f, -18f), new Vector2(180f, 30f),
                "—", 20f, Transparencia(TemaUI.TextoEscuro, 0.5f), false, TextAlignmentOptions.MidlineLeft, false).gameObject;
            for (int i = 0; i < 10; i++) CriarCartaoChave(i);

            // Aviso de sobras (esperando espaço) — visível apenas quando Inventario.Sobras não está vazio.
            Image faixaSobras = Placa("Sobras aviso", esquerda.transform, Meio, new Vector2(0f, -216f),
                new Vector2(672f, 32f), Superficie.Latao);
            textoSobrasMochila = Texto("Texto sobras", faixaSobras.transform, Meio, Vector2.zero, new Vector2(648f, 28f),
                "", 18f, TemaUI.TextoEscuro, true, TextAlignmentOptions.Center, false);
            faixaSobrasMochila = faixaSobras.gameObject;
            faixaSobrasMochila.SetActive(false);

            // Rodapé de ações do espaço selecionado (mostra só as ações possíveis).
            Image rodape = Placa("Acoes mochila", esquerda.transform, Meio, new Vector2(0f, -272f),
                new Vector2(672f, 64f), Superficie.Cartao);
            nomeSelecionadoMochila = Texto("Item selecionado", rodape.transform, new Vector2(0f, 0.5f),
                new Vector2(178f, 0f), new Vector2(320f, 44f), "", 21f, TemaUI.TextoEscuro, true,
                TextAlignmentOptions.MidlineLeft, false);
            nomeSelecionadoMochila.overflowMode = TextOverflowModes.Ellipsis;

            botaoComerBeberMochila = BotaoTexto("Acao consumir", rodape.transform, Meio, new Vector2(244f, 0f),
                new Vector2(150f, 46f), Textos.T("hud.comer"), AoClicarConsumirMochila, Superficie.Latao, 19f, false);
            textoComerBeberMochila = botaoComerBeberMochila.GetComponentInChildren<TextMeshProUGUI>(true);
            botaoComerBeberMochila.gameObject.SetActive(false);

            botaoEquiparMochila = BotaoTexto("Acao equipar", rodape.transform, Meio, new Vector2(244f, 0f),
                new Vector2(150f, 46f), Textos.T("hud.equipar"), AoClicarEquiparMochila, Superficie.Latao, 19f, false);
            botaoEquiparMochila.gameObject.SetActive(false);

            botaoConstruirMochila = BotaoTexto("Acao construir", rodape.transform, Meio, new Vector2(244f, 0f),
                new Vector2(150f, 46f), Textos.T("hud.construir_item"), AoClicarConstruirMochila, Superficie.Latao, 19f, false);
            botaoConstruirMochila.gameObject.SetActive(false);

            // Lado direito: receitas (mesmo layout, usando QuantidadeComBaus).
            Image direita = Placa("Fabricar", t, Meio, new Vector2(368f, -36f), new Vector2(716f, 620f), Superficie.Pergaminho);
            Texto("Cabecalho", direita.transform, CimaMeio, new Vector2(0f, -30f), new Vector2(600f, 40f),
                Textos.T("hud.fabricar"), 26f, TemaUI.TextoEscuro, true, TextAlignmentOptions.Center, false);
            CriarRolagem(direita.transform, new Vector2(0f, -26f), new Vector2(692f, 546f), true, out listaReceitas);
        }

        private SlotGradeUI CriarSlotGrade(string nome, Transform pai, Vector2 posicao, Vector2 tamanho,
            int numeroBarra, UnityAction aoClicar)
        {
            Image fundo = Placa(nome, pai, CimaEsquerda, posicao, tamanho, Superficie.Cartao, true);
            var botao = fundo.gameObject.AddComponent<Button>();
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

            Image icone = Imagem("Icone", fundo.transform, Meio, new Vector2(0f, 5f),
                Vector2.one * 46f, null, TemaUI.TextoEscuro);
            icone.preserveAspect = true;
            icone.gameObject.SetActive(false);

            TextMeshProUGUI quantidade = Texto("Quantidade", fundo.transform, BaixoDireita,
                new Vector2(-8f, 16f), new Vector2(66f, 22f), "", 19f, TemaUI.TextoEscuro,
                true, TextAlignmentOptions.MidlineRight, false);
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
            int col = indice % ColunasMochila;
            int lin = indice / ColunasMochila;
            Vector2 pos = new Vector2(MargemEsquerdaGrade + LarguraSlotGrade * 0.5f + col * PassoXGrade,
                -60f - lin * 50f);
            Image fundo = Placa("Chave " + indice, blocoItensChave, CimaEsquerda, pos,
                new Vector2(LarguraSlotGrade, 44f), Superficie.Cartao);
            Image icone = Imagem("Icone", fundo.transform, new Vector2(0f, 0.5f),
                new Vector2(20f, 0f), Vector2.one * 26f, null, TemaUI.TextoEscuro);
            icone.preserveAspect = true;
            TextMeshProUGUI nome = Texto("Nome", fundo.transform, new Vector2(0f, 0.5f),
                new Vector2(76f, 0f), new Vector2(80f, 34f), "", 14f, TemaUI.TextoEscuro, true,
                TextAlignmentOptions.MidlineLeft, false);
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

        private void AoMudarInventario()
        {
            // Fabricar tira vários ingredientes de uma vez: junta tudo numa atualização só no Update.
            mochilaSuja = true;
            construcaoSuja = true;
        }

        private void AoMudarEspacoInventario(int indice)
        {
            if (indice >= 0 && indice < Inventario.EspacosBarra)
                AtualizarSlotBarra(indice);
            if (MochilaAberta)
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
            construcaoSuja = true;
            if (BauAberto) ReatrelarMochilaNoBau();
        }

        private void LimparSelecaoMochila()
        {
            if (espacoSelecionadoMochila < 0) return;
            int anterior = espacoSelecionadoMochila;
            espacoSelecionadoMochila = -1;
            AtualizarEspacoMochila(anterior);
            AtualizarBarraAcoesMochila();
        }

        private void AtualizarMochila()
        {
            mochilaSuja = false;
            Partida partida = Partida.Instancia;
            if (partida == null) return;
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
            }

            AtualizarItensChaveMochila(inventario.BolsaChave, capacidade, mudouCapacidade);
            AtualizarSobrasMochila(inventario.Sobras);
            AtualizarBarraAcoesMochila();

            // Receitas: criadas uma vez; depois só ingredientes, seleção e botão mudam.
            if (linhasReceita.Count == 0)
            {
                int indice = 0;
                IReadOnlyList<ReceitaDefinicao> todasReceitas = BancoItens.Receitas;
                for (int i = 0; i < todasReceitas.Count; i++)
                {
                    linhasReceita.Add(CriarLinhaReceita(todasReceitas[i], new Vector2(346f, -70f - indice * 136f)));
                    indice++;
                }
                listaReceitas.sizeDelta = new Vector2(692f, Mathf.Max(622f, indice * 136f + 16f));
            }
            // E5: receitas de blueprint só aparecem depois de aprendidas; as visíveis se reorganizam.
            int visiveis = 0;
            for (int i = 0; i < linhasReceita.Count; i++)
            {
                LinhaMochila linha = linhasReceita[i];
                bool visivel = !linha.receita.precisaBlueprint || partida.ConheceReceita(linha.receita.resultado);
                if (linha.fundo.gameObject.activeSelf != visivel) linha.fundo.gameObject.SetActive(visivel);
                if (!visivel) continue;
                linha.fundo.rectTransform.anchoredPosition = new Vector2(346f, -70f - visiveis * 136f);
                visiveis++;
                AtualizarLinhaReceita(linha, inventario);
            }
            listaReceitas.sizeDelta = new Vector2(692f, Mathf.Max(622f, visiveis * 136f + 16f));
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

        private void AtualizarItensChaveMochila(IReadOnlyList<PilhaItem> bolsaChave, int capacidade, bool mudouCapacidade)
        {
            int qtd = bolsaChave != null ? bolsaChave.Count : 0;
            int espacosAposBarra = Mathf.Max(0, capacidade - Inventario.EspacosBarra);
            int linhasMochila = (espacosAposBarra + ColunasMochila - 1) / ColunasMochila;
            float yBloco = InicioYMochila - linhasMochila * PassoYGrade - 10f;

            if (mudouCapacidade || qtd != chavesMostradas)
            {
                blocoItensChave.anchoredPosition = new Vector2(0f, yBloco);
                textoSemItensChave.SetActive(qtd == 0);
                chavesMostradas = qtd;
                int linhasChave = qtd > 0 ? (qtd + ColunasMochila - 1) / ColunasMochila : 0;
                float alturaBloco = 38f + linhasChave * 50f;
                blocoItensChave.sizeDelta = new Vector2(692f, alturaBloco);
                gradeItens.sizeDelta = new Vector2(692f, Mathf.Max(AlturaRolagemMochila, -yBloco + alturaBloco + 16f));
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
                nomeSelecionadoMochila.text = "";
                if (botaoComerBeberMochila.gameObject.activeSelf) botaoComerBeberMochila.gameObject.SetActive(false);
                if (botaoEquiparMochila.gameObject.activeSelf) botaoEquiparMochila.gameObject.SetActive(false);
                if (botaoConstruirMochila.gameObject.activeSelf) botaoConstruirMochila.gameObject.SetActive(false);
                return;
            }

            ItemDefinicao item = BancoItens.Item(espaco.id);
            nomeSelecionadoMochila.text = BancoItens.Nome(espaco.id);

            bool consumivel = item != null && item.Consumivel;
            bool equipavel = item != null && (item.equipavel || item.categoria == CategoriaItem.Ferramenta);
            bool estacao = item != null && item.categoria == CategoriaItem.Estacao;

            float x = 244f;
            PosicionarAcaoMochila(botaoConstruirMochila, estacao, ref x);
            PosicionarAcaoMochila(botaoEquiparMochila, equipavel, ref x);
            PosicionarAcaoMochila(botaoComerBeberMochila, consumivel, ref x);
            if (consumivel)
                textoComerBeberMochila.text = item.sede > item.fome ? Textos.T("hud.beber") : Textos.T("hud.comer");
        }

        private static void PosicionarAcaoMochila(Button botao, bool visivel, ref float x)
        {
            if (botao.gameObject.activeSelf != visivel) botao.gameObject.SetActive(visivel);
            if (!visivel) return;
            ((RectTransform)botao.transform).anchoredPosition = new Vector2(x, 0f);
            x -= 160f;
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

        private void AoClicarOrdenarMochila()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || partida.Inventario == null) return;
            LimparSelecaoMochila();
            partida.Inventario.Espacos.Ordenar(CompararEspacos, Inventario.EspacosBarra);
            partida.Inventario.GuardarSobras();
        }

        private LinhaMochila CriarLinhaReceita(ReceitaDefinicao receita, Vector2 posicao)
        {
            Image linha = Placa("Receita " + receita.resultado, listaReceitas, CimaEsquerda, posicao, new Vector2(672f, 126f),
                Superficie.Cartao, true);
            Transform t = linha.transform;

            var botaoCartao = linha.gameObject.AddComponent<Button>();
            botaoCartao.targetGraphic = linha;
            botaoCartao.colors = EstiloUI.CoresBotao();
            ReceitaDefinicao receitaLocal = receita;
            botaoCartao.onClick.AddListener(() => SelecionarReceitaMochila(receitaLocal));
            linha.gameObject.AddComponent<RespostaBotaoUI>();

            Icone("Icone", t, new Vector2(0f, 0.5f), new Vector2(54f, 0f), 62f, receita.resultado, TemaUI.TextoEscuro);
            Texto("Nome", t, new Vector2(0f, 0.5f), new Vector2(284f, 24f), new Vector2(368f, 40f),
                BancoItens.Nome(receita.resultado), 27f, TemaUI.TextoEscuro, true, TextAlignmentOptions.MidlineLeft, false);

            Ingrediente[] ingredientes = receita.ingredientes;
            var custos = new CustoIngredienteUI[ingredientes.Length];
            for (int i = 0; i < ingredientes.Length; i++)
            {
                Ingrediente ing = ingredientes[i];
                float baseX = 114f + i * 124f;
                Image icone = Icone("Mat " + ing.id, t, new Vector2(0f, 0.5f), new Vector2(baseX, -22f), 36f, ing.id, TemaUI.TextoEscuro);
                TextMeshProUGUI texto = Texto("Qtd " + ing.id, t, new Vector2(0f, 0.5f), new Vector2(baseX + 60f, -22f),
                    new Vector2(84f, 34f), "", 25f, TemaUI.TextoEscuro, true, TextAlignmentOptions.MidlineLeft, false);
                custos[i] = new CustoIngredienteUI { id = ing.id, precisa = ing.quantidade, icone = icone, texto = texto };
            }

            Button botao = BotaoTexto("Fazer", t, new Vector2(1f, 0.5f), new Vector2(-88f, 0f), new Vector2(144f, 74f),
                Textos.T("hud.fazer"), () =>
                {
                    SelecionarReceitaMochila(receitaLocal);
                    if (Partida.Instancia != null) Partida.Instancia.Fabricar(receitaLocal);
                }, Superficie.Madeira, 25f);

            return new LinhaMochila
            {
                receita = receita,
                fundo = linha,
                custos = custos,
                botao = botao,
                fundoBotao = (Image)botao.targetGraphic,
            };
        }

        private void SelecionarReceitaMochila(ReceitaDefinicao receita)
        {
            if (receitaSelecionadaMochila == receita) return;
            receitaSelecionadaMochila = receita;
            for (int i = 0; i < linhasReceita.Count; i++)
            {
                LinhaMochila linha = linhasReceita[i];
                bool selecionada = linha.receita == receita;
                if (linha.selecionada == selecionada) continue;
                linha.selecionada = selecionada;
                EstiloUI.Aplicar(linha.fundo, selecionada ? Superficie.CartaoSelecionado : Superficie.Cartao);
            }
        }

        private static void AtualizarLinhaReceita(LinhaMochila linha, Inventario inventario)
        {
            CustoIngredienteUI[] custos = linha.custos;
            for (int i = 0; i < custos.Length; i++)
            {
                CustoIngredienteUI custo = custos[i];
                int tem = inventario.QuantidadeComBaus(custo.id);
                if (tem == custo.ultimoTem) continue;
                custo.ultimoTem = tem;
                // M3-05: "precisa (tem)": o que precisa em destaque, o que tem pequeno; verde dá, vermelho falta.
                custo.texto.SetText("<b>{0}</b> <size=72%>({1})</size>", custo.precisa, tem);
                bool da = tem >= custo.precisa;
                custo.texto.color = da ? TemaUI.Disponivel : TemaUI.Perigo;
                custo.icone.color = da ? TemaUI.TextoEscuro : TemaUI.Perigo;
            }

            bool pode = inventario.TemIngredientes(linha.receita);
            if (!linha.pintado || pode != linha.podeMostrado)
            {
                linha.pintado = true;
                linha.podeMostrado = pode;
                linha.botao.interactable = pode;
                PintarBotaoTexto(linha.fundoBotao, pode ? Superficie.Latao : Superficie.Madeira);
            }
        }
    }
}
