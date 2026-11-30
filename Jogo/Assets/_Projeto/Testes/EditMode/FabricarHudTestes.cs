using System;
using System.Collections.Generic;
using System.Reflection;
using Jogo.Itens;
using Jogo.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Jogo.Testes
{
    /// <summary>
    /// FIX-04: provas da lógica de fabricação (classificação de todas as receitas do BancoItens,
    /// casos especiais, ordenação e estabilidade), geometria das duas abas nas 3 larguras
    /// (1920, 2340 e 2520), reaproveitamento sem criar/destruir objetos e ToquesIndevidos vazio.
    /// </summary>
    public class FabricarHudTestes
    {
        private const float Tolerancia = 0.5f;
        private const float AlvoMinimo = 88f;

        private GameObject objeto;
        private HUD hud;

        [SetUp]
        public void Montar()
        {
            objeto = new GameObject("HUD Fabricar (teste)");
            hud = objeto.AddComponent<HUD>();
            typeof(HUD).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
        }

        [TearDown]
        public void Desmontar()
        {
            if (objeto != null) Object.DestroyImmediate(objeto);
            foreach (EventSystem sistema in Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (sistema.name == "EventSystem") Object.DestroyImmediate(sistema.gameObject);
        }

        // ---------- 1. LogicaFabricacao ----------

        [Test]
        public void LogicaFabricacao_TodasReceitasDoBancoTemCategoriaValida()
        {
            IReadOnlyList<ReceitaDefinicao> receitas = BancoItens.Receitas;
            Assert.IsNotNull(receitas);
            Assert.Greater(receitas.Count, 0, "BancoItens.Receitas não pode estar vazio");

            var contagem = new int[LogicaFabricacao.QuantidadeCategorias];
            for (int i = 0; i < receitas.Count; i++)
            {
                ReceitaDefinicao receita = receitas[i];
                Assert.IsNotNull(receita, "receita nula no índice " + i);
                ItemDefinicao item = BancoItens.Item(receita.resultado);
                CategoriaItem catItem = item != null ? item.categoria : CategoriaItem.Material;
                CategoriaFabricacao catFab = LogicaFabricacao.CategoriaDe(receita.resultado, catItem);

                Assert.IsTrue(Enum.IsDefined(typeof(CategoriaFabricacao), catFab),
                    $"receita '{receita.resultado}' ficou sem categoria válida");
                contagem[(int)catFab]++;
            }

            for (int c = 0; c < contagem.Length; c++)
            {
                Assert.Greater(contagem[c], 0,
                    $"categoria {(CategoriaFabricacao)c} não recebeu nenhuma receita do BancoItens");
            }
        }

        [Test]
        public void LogicaFabricacao_CasosEspeciaisFicamOndeOJogadorProcura()
        {
            // Ferramentas, armas e munições.
            Assert.AreEqual(CategoriaFabricacao.Sobrevivencia, LogicaFabricacao.CategoriaDe("tocha", CategoriaItem.Ferramenta));
            Assert.AreEqual(CategoriaFabricacao.Sobrevivencia, LogicaFabricacao.CategoriaDe("pistola_sinalizadora", CategoriaItem.Ferramenta));
            Assert.AreEqual(CategoriaFabricacao.Sobrevivencia, LogicaFabricacao.CategoriaDe("cartucho", CategoriaItem.Material));
            Assert.AreEqual(CategoriaFabricacao.Ferramentas, LogicaFabricacao.CategoriaDe("flecha", CategoriaItem.Material));
            Assert.AreEqual(CategoriaFabricacao.Ferramentas, LogicaFabricacao.CategoriaDe("virote", CategoriaItem.Material));
            Assert.AreEqual(CategoriaFabricacao.Ferramentas, LogicaFabricacao.CategoriaDe("bala_canhao", CategoriaItem.Material));
            Assert.AreEqual(CategoriaFabricacao.Ferramentas, LogicaFabricacao.CategoriaDe("lanca", CategoriaItem.Ferramenta));
            Assert.AreEqual(CategoriaFabricacao.Ferramentas, LogicaFabricacao.CategoriaDe("arco", CategoriaItem.Ferramenta));
            Assert.AreEqual(CategoriaFabricacao.Ferramentas, LogicaFabricacao.CategoriaDe("besta", CategoriaItem.Ferramenta));

            // Sobrevivência.
            Assert.AreEqual(CategoriaFabricacao.Sobrevivencia, LogicaFabricacao.CategoriaDe("roupa_termica", CategoriaItem.Equipamento));
            Assert.AreEqual(CategoriaFabricacao.Sobrevivencia, LogicaFabricacao.CategoriaDe("tanque_oxigenio", CategoriaItem.Equipamento));
            Assert.AreEqual(CategoriaFabricacao.Sobrevivencia, LogicaFabricacao.CategoriaDe("nadadeiras", CategoriaItem.Equipamento));
            Assert.AreEqual(CategoriaFabricacao.Sobrevivencia, LogicaFabricacao.CategoriaDe("kit_reviver", CategoriaItem.Equipamento));
            Assert.AreEqual(CategoriaFabricacao.Sobrevivencia, LogicaFabricacao.CategoriaDe("purificador", CategoriaItem.Estacao));
            Assert.AreEqual(CategoriaFabricacao.Sobrevivencia, LogicaFabricacao.CategoriaDe("grelha", CategoriaItem.Estacao));
            Assert.AreEqual(CategoriaFabricacao.Sobrevivencia, LogicaFabricacao.CategoriaDe("copo", CategoriaItem.Material));

            // Jangada e estações.
            Assert.AreEqual(CategoriaFabricacao.Jangada, LogicaFabricacao.CategoriaDe("bau_pequeno", CategoriaItem.Estacao));
            Assert.AreEqual(CategoriaFabricacao.Jangada, LogicaFabricacao.CategoriaDe("bau_grande", CategoriaItem.Estacao));
            Assert.AreEqual(CategoriaFabricacao.Jangada, LogicaFabricacao.CategoriaDe("cama", CategoriaItem.Estacao));
            Assert.AreEqual(CategoriaFabricacao.Jangada, LogicaFabricacao.CategoriaDe("vela", CategoriaItem.Estacao));
            Assert.AreEqual(CategoriaFabricacao.Jangada, LogicaFabricacao.CategoriaDe("ancora", CategoriaItem.Estacao));
            Assert.AreEqual(CategoriaFabricacao.Jangada, LogicaFabricacao.CategoriaDe("canhao", CategoriaItem.Estacao));
            Assert.AreEqual(CategoriaFabricacao.Jangada, LogicaFabricacao.CategoriaDe("farol", CategoriaItem.Estacao));

            // Materiais.
            Assert.AreEqual(CategoriaFabricacao.Materiais, LogicaFabricacao.CategoriaDe("corda", CategoriaItem.Material));
            Assert.AreEqual(CategoriaFabricacao.Materiais, LogicaFabricacao.CategoriaDe("carvao", CategoriaItem.Material));
            Assert.AreEqual(CategoriaFabricacao.Materiais, LogicaFabricacao.CategoriaDe("polvora", CategoriaItem.Material));
            Assert.AreEqual(CategoriaFabricacao.Materiais, LogicaFabricacao.CategoriaDe("tinta", CategoriaItem.Material));
        }

        [Test]
        public void LogicaFabricacao_OrdenaPorEstadoOrdemEResultado()
        {
            ReceitaDefinicao rBloq = NovaReceita("z_bloq", ordem: 1);
            ReceitaDefinicao rFaltaB = NovaReceita("beta", ordem: 5);
            ReceitaDefinicao rFaltaA = NovaReceita("alfa", ordem: 5);
            ReceitaDefinicao rFaltaPrimeiro = NovaReceita("gama", ordem: 2);
            ReceitaDefinicao rPode2 = NovaReceita("pode_b", ordem: 10);
            ReceitaDefinicao rPode1 = NovaReceita("pode_a", ordem: 3);

            var lista = new List<ReceitaDefinicao> { rBloq, rFaltaB, rPode2, rFaltaA, rFaltaPrimeiro, rPode1 };
            try
            {
                var estados = new Dictionary<ReceitaDefinicao, int>
                {
                    { rBloq, LogicaFabricacao.EstadoBloqueado },
                    { rFaltaB, LogicaFabricacao.EstadoFaltaMaterial },
                    { rFaltaA, LogicaFabricacao.EstadoFaltaMaterial },
                    { rFaltaPrimeiro, LogicaFabricacao.EstadoFaltaMaterial },
                    { rPode2, LogicaFabricacao.EstadoPodeFabricar },
                    { rPode1, LogicaFabricacao.EstadoPodeFabricar },
                };

                LogicaFabricacao.Ordenar(lista, r => estados[r]);

                Assert.AreSame(rPode1, lista[0], "pode fabricar com menor ordem deve vir primeiro");
                Assert.AreSame(rPode2, lista[1]);
                Assert.AreSame(rFaltaPrimeiro, lista[2], "falta material com ordem 2 vem antes da ordem 5");
                Assert.AreSame(rFaltaA, lista[3], "empate de ordem desempata por resultado (alfa antes de beta)");
                Assert.AreSame(rFaltaB, lista[4]);
                Assert.AreSame(rBloq, lista[5], "projeto bloqueado deve ir para o fim");
            }
            finally
            {
                for (int i = 0; i < lista.Count; i++) Object.DestroyImmediate(lista[i]);
            }
        }

        [Test]
        public void LogicaFabricacao_OrdenacaoEhEstavel()
        {
            ReceitaDefinicao primeiro = NovaReceita("igual", ordem: 10);
            ReceitaDefinicao segundo = NovaReceita("igual", ordem: 10);
            ReceitaDefinicao terceiro = NovaReceita("igual", ordem: 10);
            ReceitaDefinicao disponivel = NovaReceita("pronto", ordem: 20);

            var lista = new List<ReceitaDefinicao> { primeiro, segundo, terceiro, disponivel };
            try
            {
                LogicaFabricacao.Ordenar(lista, r => ReferenceEquals(r, disponivel)
                    ? LogicaFabricacao.EstadoPodeFabricar
                    : LogicaFabricacao.EstadoFaltaMaterial);

                Assert.AreSame(disponivel, lista[0]);
                Assert.AreSame(primeiro, lista[1], "estabilidade violada: primeiro empatado mudou de posição");
                Assert.AreSame(segundo, lista[2], "estabilidade violada: segundo empatado mudou de posição");
                Assert.AreSame(terceiro, lista[3], "estabilidade violada: terceiro empatado mudou de posição");
            }
            finally
            {
                for (int i = 0; i < lista.Count; i++) Object.DestroyImmediate(lista[i]);
            }
        }

        // ---------- 2. Geometria da Aba FABRICAR nas 3 larguras ----------

        [TestCase(1920f)]
        [TestCase(2340f)]
        [TestCase(2520f)]
        public void AbaFabricar_GeometriaEAlvosRespeitamLimitesEmTresLarguras(float largura)
        {
            RectTransform tela = PrepararTela(largura, out RectTransform segura);
            hud.FotoAbrirFabricar();
            hud.ConcluirTransicoes();
            Canvas.ForceUpdateCanvases();
            tela.ForceUpdateRectTransforms();

            Transform fundoPainel = segura.Find("Conteudo dinamico/Mochila/Fundo");
            Assert.IsNotNull(fundoPainel, "painel Mochila/Fundo não encontrado");
            Rect areaPainel = RetanguloEmPixels((RectTransform)fundoPainel, tela);

            Assert.GreaterOrEqual(areaPainel.xMin, -Tolerancia);
            Assert.LessOrEqual(areaPainel.xMax, largura + Tolerancia);
            Assert.GreaterOrEqual(areaPainel.yMin, -Tolerancia);
            Assert.LessOrEqual(areaPainel.yMax, 1080f + Tolerancia);

            Rect status = RetanguloEmPixels((RectTransform)segura.Find("Status fundo"), tela);
            Rect barra = RetanguloEmPixels((RectTransform)segura.Find("Barra de itens"), tela);
            AssertSemSobreposicao(areaPainel, status, "Painel Fabricar", "Status");
            AssertSemSobreposicao(areaPainel, barra, "Painel Fabricar", "Barra de itens");

            Transform pagina = fundoPainel.Find("Pagina fabricar");
            Assert.IsNotNull(pagina);
            Assert.IsTrue(pagina.gameObject.activeSelf, "Pagina fabricar deveria estar ativa");

            string[] nomesFiltros =
            {
                "Filtro ferramentas",
                "Filtro sobrevivencia",
                "Filtro jangada",
                "Filtro materiais",
            };

            var retFiltros = new List<(string nome, Rect area)>(nomesFiltros.Length);
            for (int f = 0; f < nomesFiltros.Length; f++)
            {
                Transform filtro = pagina.Find(nomesFiltros[f]);
                Assert.IsNotNull(filtro, "falta " + nomesFiltros[f]);
                Rect r = RetanguloEmPixels((RectTransform)filtro, tela);
                AssertAlvoMinimo(r, AlvoMinimo, nomesFiltros[f]);
                AssertDentro(r, areaPainel, nomesFiltros[f]);
                retFiltros.Add((nomesFiltros[f], r));
            }
            for (int i = 0; i < retFiltros.Count; i++)
                for (int j = i + 1; j < retFiltros.Count; j++)
                    AssertSemSobreposicao(retFiltros[i].area, retFiltros[j].area, retFiltros[i].nome, retFiltros[j].nome);

            Rect rGrade = RetanguloEmPixels((RectTransform)pagina.Find("Grade receitas"), tela);
            Rect rDetalhe = RetanguloEmPixels((RectTransform)pagina.Find("Detalhe receita"), tela);
            AssertDentro(rGrade, areaPainel, "Grade receitas");
            AssertDentro(rDetalhe, areaPainel, "Detalhe receita");
            AssertSemSobreposicao(rGrade, rDetalhe, "Grade receitas", "Detalhe receita");
            for (int i = 0; i < retFiltros.Count; i++)
            {
                AssertSemSobreposicao(retFiltros[i].area, rGrade, retFiltros[i].nome, "Grade receitas");
                AssertSemSobreposicao(retFiltros[i].area, rDetalhe, retFiltros[i].nome, "Detalhe receita");
            }

            Transform conteudoReceitas = pagina.Find("Grade receitas/Rolagem/Conteudo");
            Transform conteudoDetalhe = pagina.Find("Detalhe receita/Conteudo detalhe");
            Assert.IsNotNull(conteudoReceitas);
            Assert.IsNotNull(conteudoDetalhe);

            for (int f = 0; f < nomesFiltros.Length; f++)
            {
                pagina.Find(nomesFiltros[f]).GetComponent<Button>().onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                tela.ForceUpdateRectTransforms();

                Rect areaConteudo = RetanguloEmPixels((RectTransform)conteudoReceitas, tela);
                var cartoes = new List<(string nome, Rect area)>();
                foreach (Button botao in conteudoReceitas.GetComponentsInChildren<Button>(false))
                {
                    Rect r = RetanguloEmPixels((RectTransform)botao.transform, tela);
                    AssertAlvoMinimo(r, AlvoMinimo, nomesFiltros[f] + "/" + botao.name);
                    Assert.GreaterOrEqual(r.xMin, rGrade.xMin - Tolerancia, botao.name + " vaza à esquerda da grade");
                    Assert.LessOrEqual(r.xMax, rGrade.xMax + Tolerancia, botao.name + " vaza à direita da grade");
                    AssertDentro(r, areaConteudo, botao.name + " no conteúdo");
                    cartoes.Add((botao.name, r));
                }

                Assert.Greater(cartoes.Count, 0, nomesFiltros[f] + ": categoria deveria ter ao menos 1 receita");
                for (int i = 0; i < cartoes.Count; i++)
                    for (int j = i + 1; j < cartoes.Count; j++)
                        AssertSemSobreposicao(cartoes[i].area, cartoes[j].area, cartoes[i].nome, cartoes[j].nome);

                // Ao trocar de categoria, a primeira receita fica selecionada e preenche o detalhe.
                Assert.IsTrue(conteudoDetalhe.gameObject.activeSelf, nomesFiltros[f] + ": detalhe deveria estar ativo");

                Transform btnFabricar = conteudoDetalhe.Find("Fabricar");
                Transform placaFalta = conteudoDetalhe.Find("Falta projeto");
                Assert.IsNotNull(btnFabricar);
                Assert.IsNotNull(placaFalta);
                Assert.AreNotEqual(btnFabricar.gameObject.activeSelf, placaFalta.gameObject.activeSelf,
                    "ou o botão Fabricar ou a placa Falta projeto deve estar visível (nunca ambos)");

                Rect areaAcaoDetalhe = RetanguloEmPixels(
                    (RectTransform)(btnFabricar.gameObject.activeSelf ? btnFabricar : placaFalta), tela);
                AssertDentro(areaAcaoDetalhe, rDetalhe, "Ação detalhe");
                if (btnFabricar.gameObject.activeSelf)
                    AssertAlvoMinimo(areaAcaoDetalhe, AlvoMinimo, "Botão Fabricar");

                var pilulas = new List<(string nome, Rect area)>();
                for (int p = 0; p < 6; p++)
                {
                    Transform pilula = conteudoDetalhe.Find("Ingrediente " + p);
                    if (pilula == null || !pilula.gameObject.activeSelf) continue;
                    Rect rp = RetanguloEmPixels((RectTransform)pilula, tela);
                    AssertDentro(rp, rDetalhe, "Ingrediente " + p);
                    AssertSemSobreposicao(rp, areaAcaoDetalhe, "Ingrediente " + p, "Ação detalhe");
                    pilulas.Add(("Ingrediente " + p, rp));
                }
                for (int i = 0; i < pilulas.Count; i++)
                    for (int j = i + 1; j < pilulas.Count; j++)
                        AssertSemSobreposicao(pilulas[i].area, pilulas[j].area, pilulas[i].nome, pilulas[j].nome);
            }
        }

        // ---------- 3. Reaproveitamento (50 trocas) e ToquesIndevidos ----------

        [Test]
        public void TrocarAbaECategoria50Vezes_MantemMesmaQuantidadeDeObjetosNaHierarquia()
        {
            hud.FotoAbrirMochila();
            hud.ConcluirTransicoes();

            Transform fundo = objeto.transform.Find("Interface/Area segura/Conteudo dinamico/Mochila/Fundo");
            Button abaMochila = fundo.Find("Aba mochila").GetComponent<Button>();
            Button abaFabricar = fundo.Find("Aba fabricar").GetComponent<Button>();
            Transform paginaFabricar = fundo.Find("Pagina fabricar");
            Button[] filtros =
            {
                paginaFabricar.Find("Filtro ferramentas").GetComponent<Button>(),
                paginaFabricar.Find("Filtro sobrevivencia").GetComponent<Button>(),
                paginaFabricar.Find("Filtro jangada").GetComponent<Button>(),
                paginaFabricar.Find("Filtro materiais").GetComponent<Button>(),
            };
            Transform conteudoReceitas = paginaFabricar.Find("Grade receitas/Rolagem/Conteudo");

            int totalInicial = objeto.GetComponentsInChildren<Transform>(true).Length;

            for (int i = 0; i < 50; i++)
            {
                abaFabricar.onClick.Invoke();
                filtros[i % filtros.Length].onClick.Invoke();

                Button[] cartoesAtivos = conteudoReceitas.GetComponentsInChildren<Button>(false);
                if (cartoesAtivos.Length > 0)
                    cartoesAtivos[i % cartoesAtivos.Length].onClick.Invoke();

                abaMochila.onClick.Invoke();
            }

            int totalFinal = objeto.GetComponentsInChildren<Transform>(true).Length;
            Assert.AreEqual(totalInicial, totalFinal,
                $"trocar de aba e categoria 50 vezes alterou a hierarquia ({totalInicial} -> {totalFinal})");
        }

        [Test]
        public void MochilaEFabricar_ToquesIndevidosVazio()
        {
            hud.FotoAbrirMochila();
            hud.ConcluirTransicoes();
            List<string> indevidosMochila = HUD.ToquesIndevidos(objeto.transform);
            Assert.IsEmpty(indevidosMochila, "toques indevidos na aba Mochila:\n" + string.Join("\n", indevidosMochila));

            hud.FotoAbrirFabricar();
            hud.ConcluirTransicoes();
            Transform paginaFabricar = objeto.transform.Find("Interface/Area segura/Conteudo dinamico/Mochila/Fundo/Pagina fabricar");
            foreach (string nomeFiltro in new[] { "Filtro ferramentas", "Filtro sobrevivencia", "Filtro jangada", "Filtro materiais" })
            {
                paginaFabricar.Find(nomeFiltro).GetComponent<Button>().onClick.Invoke();
                List<string> indevidos = HUD.ToquesIndevidos(objeto.transform);
                Assert.IsEmpty(indevidos, $"toques indevidos em {nomeFiltro}:\n" + string.Join("\n", indevidos));
            }
        }

        // ---------- Ajudantes ----------

        private static ReceitaDefinicao NovaReceita(string resultado, int ordem)
        {
            var r = ScriptableObject.CreateInstance<ReceitaDefinicao>();
            r.resultado = resultado;
            r.ordem = ordem;
            r.quantidade = 1;
            r.ingredientes = Array.Empty<Ingrediente>();
            return r;
        }

        private RectTransform PrepararTela(float largura, out RectTransform segura)
        {
            var canvas = objeto.transform.Find("Interface").GetComponent<Canvas>();
            canvas.GetComponent<CanvasScaler>().enabled = false;
            canvas.renderMode = RenderMode.WorldSpace;
            var tela = (RectTransform)canvas.transform;
            tela.sizeDelta = new Vector2(largura, 1080f);
            tela.localScale = Vector3.one;
            segura = (RectTransform)tela.Find("Area segura");
            segura.GetComponent<AreaSegura>().enabled = false;
            segura.anchorMin = Vector2.zero;
            segura.anchorMax = Vector2.one;
            segura.offsetMin = segura.offsetMax = Vector2.zero;
            Canvas.ForceUpdateCanvases();
            tela.ForceUpdateRectTransforms();
            return tela;
        }

        private static Rect RetanguloEmPixels(RectTransform alvo, RectTransform tela)
        {
            var cantos = new Vector3[4];
            alvo.GetWorldCorners(cantos);
            Vector2 min = Vector2.positiveInfinity;
            Vector2 max = Vector2.negativeInfinity;
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = tela.InverseTransformPoint(cantos[i]);
                Vector2 px = new Vector2(p.x - tela.rect.xMin, p.y - tela.rect.yMin);
                min = Vector2.Min(min, px);
                max = Vector2.Max(max, px);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static void AssertAlvoMinimo(Rect r, float minimo, string nome)
        {
            Assert.GreaterOrEqual(r.width, minimo - Tolerancia, $"{nome}: largura {r.width:0.0} < {minimo}");
            Assert.GreaterOrEqual(r.height, minimo - Tolerancia, $"{nome}: altura {r.height:0.0} < {minimo}");
        }

        private static void AssertDentro(Rect interno, Rect externo, string nome)
        {
            Assert.GreaterOrEqual(interno.xMin, externo.xMin - Tolerancia, $"{nome}: xMin {interno.xMin:0.0} < {externo.xMin:0.0}");
            Assert.LessOrEqual(interno.xMax, externo.xMax + Tolerancia, $"{nome}: xMax {interno.xMax:0.0} > {externo.xMax:0.0}");
            Assert.GreaterOrEqual(interno.yMin, externo.yMin - Tolerancia, $"{nome}: yMin {interno.yMin:0.0} < {externo.yMin:0.0}");
            Assert.LessOrEqual(interno.yMax, externo.yMax + Tolerancia, $"{nome}: yMax {interno.yMax:0.0} > {externo.yMax:0.0}");
        }

        private static void AssertSemSobreposicao(Rect a, Rect b, string nomeA, string nomeB)
        {
            float sobreX = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            float sobreY = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            float area = Mathf.Max(0f, sobreX) * Mathf.Max(0f, sobreY);
            Assert.AreEqual(0f, area, $"{nomeA} ({a}) sobrepõe {nomeB} ({b})");
        }
    }
}
