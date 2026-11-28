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
    /// <summary>Painel da mochila e fabricação: cartões em pergaminho, ingredientes com ícone e destaque em latão.</summary>
    public partial class HUD
    {
        private sealed class CelulaMochila
        {
            public string id;
            public RectTransform caixa;
            public Image fundo;
            public TextMeshProUGUI quantidade;
            public int quantidadeMostrada = int.MinValue;
            public bool selecionada;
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

        private RectTransform gradeItens, listaReceitas;
        private readonly Dictionary<string, CelulaMochila> celulasMochila = new Dictionary<string, CelulaMochila>();
        private readonly List<LinhaMochila> linhasReceita = new List<LinhaMochila>();
        private readonly List<PilhaItem> itensMochila = new List<PilhaItem>();
        private readonly List<string> idsSumidos = new List<string>();
        private GameObject textoMochilaVazia;
        private string itemSelecionadoMochila;
        private ReceitaDefinicao receitaSelecionadaMochila;
        private bool mochilaSuja;
        private int receitasConhecidasMostradas = -1;

        // Aprender um blueprint não mexe no inventário: confere a contagem e marca a mochila para refazer.
        // (Chamado a cada quadro pelo AtualizarCalor; o HUD.Dano já usa o LateUpdate.)
        private void VerificarReceitasAprendidas()
        {
            Partida partida = Partida.Instancia;
            if (partida != null && partida.Estado != null && partida.Estado.receitasConhecidas.Count != receitasConhecidasMostradas)
                mochilaSuja = true;
        }

        private static readonly Comparison<PilhaItem> PorNome =
            (a, b) => string.Compare(BancoItens.Nome(a.id), BancoItens.Nome(b.id), StringComparison.CurrentCulture);

        private void CriarPainelMochila()
        {
            painelMochila = CriarPainelBase("Mochila", Meio, new Vector2(0f, -12f), new Vector2(1520f, 744f), out RectTransform t);
            // Altura limitada: começa abaixo do status (em 16:9 o painel encosta nele) e termina acima da barra.

            Icone("Icone", t, CimaMeio, new Vector2(-115f, -44f), 46f, "mochila", TemaUI.Latao);
            Texto("Titulo", t, CimaMeio, new Vector2(20f, -44f), new Vector2(300f, 54f), Textos.T("hud.mochila"), 38f, TemaUI.TextoClaro);
            BotaoFechar(t, AlternarMochila);

            Image esquerda = Placa("Itens", t, Meio, new Vector2(-368f, -36f), new Vector2(716f, 620f), Superficie.Pergaminho);
            Texto("Cabecalho", esquerda.transform, CimaMeio, new Vector2(0f, -30f), new Vector2(600f, 40f),
                Textos.T("hud.itens"), 26f, TemaUI.TextoEscuro, true, TextAlignmentOptions.Center, false);
            CriarRolagem(esquerda.transform, new Vector2(0f, -26f), new Vector2(692f, 546f), true, out gradeItens);

            Image direita = Placa("Fabricar", t, Meio, new Vector2(368f, -36f), new Vector2(716f, 620f), Superficie.Pergaminho);
            Texto("Cabecalho", direita.transform, CimaMeio, new Vector2(0f, -30f), new Vector2(600f, 40f),
                Textos.T("hud.fabricar"), 26f, TemaUI.TextoEscuro, true, TextAlignmentOptions.Center, false);
            CriarRolagem(direita.transform, new Vector2(0f, -26f), new Vector2(692f, 546f), true, out listaReceitas);
        }

        private void AoMudarInventario()
        {
            // Fabricar tira vários ingredientes de uma vez: junta tudo numa atualização só no Update.
            mochilaSuja = true;
            construcaoSuja = true;
        }

        private void AtualizarMochila()
        {
            mochilaSuja = false;
            Partida partida = Partida.Instancia;
            if (partida == null) return;
            Inventario inventario = partida.Inventario;

            // Itens em grade (3 colunas), em ordem de nome.
            itensMochila.Clear();
            itensMochila.AddRange(inventario.ParaSalvar());
            itensMochila.Sort(PorNome);

            idsSumidos.Clear();
            foreach (KeyValuePair<string, CelulaMochila> par in celulasMochila)
            {
                if (inventario.Quantidade(par.Key) <= 0) idsSumidos.Add(par.Key);
            }
            for (int i = 0; i < idsSumidos.Count; i++)
            {
                string id = idsSumidos[i];
                if (itemSelecionadoMochila == id) itemSelecionadoMochila = null;
                Destroy(celulasMochila[id].caixa.gameObject);
                celulasMochila.Remove(id);
            }

            for (int i = 0; i < itensMochila.Count; i++)
            {
                PilhaItem pilha = itensMochila[i];
                if (!celulasMochila.TryGetValue(pilha.id, out CelulaMochila celula))
                {
                    celula = CriarCelulaItem(pilha.id);
                    celulasMochila[pilha.id] = celula;
                }
                if (celula.quantidadeMostrada != pilha.quantidade)
                {
                    celula.quantidadeMostrada = pilha.quantidade;
                    celula.quantidade.text = Textos.F("hud.quantidade", pilha.quantidade);
                }
                bool selecionada = pilha.id == itemSelecionadoMochila;
                if (celula.selecionada != selecionada)
                {
                    celula.selecionada = selecionada;
                    EstiloUI.Aplicar(celula.fundo, selecionada ? Superficie.CartaoSelecionado : Superficie.Cartao);
                }
                celula.caixa.anchoredPosition = new Vector2(120f + (i % 3) * 226f, -72f - (i / 3) * 138f);
            }

            if (textoMochilaVazia == null)
            {
                textoMochilaVazia = Texto("Vazio", gradeItens, CimaEsquerda, new Vector2(346f, -70f), new Vector2(600f, 48f),
                    Textos.T("hud.vazia"), 24f, Transparencia(TemaUI.TextoEscuro, 0.55f), true,
                    TextAlignmentOptions.Center, false).gameObject;
            }
            textoMochilaVazia.SetActive(itensMochila.Count == 0);
            int linhas = Mathf.Max(1, (itensMochila.Count + 2) / 3);
            gradeItens.sizeDelta = new Vector2(692f, Mathf.Max(622f, linhas * 138f + 16f));

            // Receitas: criadas uma vez; depois só ingredientes, seleção e botão mudam.
            if (linhasReceita.Count == 0)
            {
                int indice = 0;
                foreach (ReceitaDefinicao receita in BancoItens.Receitas)
                {
                    linhasReceita.Add(CriarLinhaReceita(receita, new Vector2(346f, -70f - indice * 136f)));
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

        private CelulaMochila CriarCelulaItem(string id)
        {
            ItemDefinicao item = BancoItens.Item(id);
            bool consumivel = item != null && item.Consumivel;
            Image celula = Placa("Item " + id, gradeItens, CimaEsquerda, Vector2.zero, new Vector2(214f, 128f),
                Superficie.Cartao, true);
            Transform t = celula.transform;

            var botaoCartao = celula.gameObject.AddComponent<Button>();
            botaoCartao.targetGraphic = celula;
            botaoCartao.colors = EstiloUI.CoresBotao();
            botaoCartao.onClick.AddListener(() => SelecionarItemMochila(id));
            celula.gameObject.AddComponent<RespostaBotaoUI>();

            float yConteudo = consumivel ? 20f : 0f;
            Icone("Icone", t, Meio, new Vector2(-62f, yConteudo), 56f, id, TemaUI.TextoEscuro);
            Texto("Nome", t, Meio, new Vector2(36f, yConteudo + 18f), new Vector2(124f, 44f),
                BancoItens.Nome(id), 21f, TemaUI.TextoEscuro, true, TextAlignmentOptions.MidlineLeft, false);
            TextMeshProUGUI quantidade = Texto("Quantidade", t, Meio, new Vector2(36f, yConteudo - 16f), new Vector2(124f, 32f),
                "", 26f, TemaUI.TextoEscuro, true, TextAlignmentOptions.MidlineLeft, false);

            if (consumivel)
            {
                string acaoTexto = item.sede > item.fome ? Textos.T("hud.beber") : Textos.T("hud.comer");
                BotaoTexto("Usar", t, Meio, new Vector2(0f, -38f), new Vector2(190f, 38f), acaoTexto,
                    () =>
                    {
                        SelecionarItemMochila(id);
                        if (Partida.Instancia != null) Partida.Instancia.UsarItem(id);
                    }, Superficie.Latao, 18f);
            }

            return new CelulaMochila { id = id, caixa = celula.rectTransform, fundo = celula, quantidade = quantidade };
        }

        private void SelecionarItemMochila(string id)
        {
            if (itemSelecionadoMochila == id) return;
            itemSelecionadoMochila = id;
            foreach (KeyValuePair<string, CelulaMochila> par in celulasMochila)
            {
                bool selecionada = par.Key == id;
                if (par.Value.selecionada == selecionada) continue;
                par.Value.selecionada = selecionada;
                EstiloUI.Aplicar(par.Value.fundo, selecionada ? Superficie.CartaoSelecionado : Superficie.Cartao);
            }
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
                int tem = inventario.Quantidade(custo.id);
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
