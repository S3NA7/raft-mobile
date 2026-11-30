using System;
using System.Collections.Generic;
using System.Reflection;
using Jogo.Core;
using Jogo.Itens;
using Jogo.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Jogo.Testes
{
    /// <summary>
    /// V1-03: testes da barra de 8 espaços (+ Construir, Âncora e Mochila), da ordenação da mochila/baú
    /// e da área mínima de toque na referência 1080.
    /// </summary>
    public class MochilaHudTestes
    {
        private const float MinimoToque1080 = 80f;

        private GameObject objeto;
        private HUD hud;

        [SetUp]
        public void Montar()
        {
            objeto = new GameObject("HUD (teste mochila)");
            hud = objeto.AddComponent<HUD>();
            typeof(HUD).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
        }

        [TearDown]
        public void Desmontar()
        {
            Jogo.Core.PausaJogo.EncerrarPartida(); // abrir as configurações pausa o jogo
            UnityEngine.Object.DestroyImmediate(objeto);
            foreach (EventSystem sistema in UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (sistema.name == "EventSystem") UnityEngine.Object.DestroyImmediate(sistema.gameObject);
        }

        [Test]
        public void Ordenar_ClassificaPorCategoriaEDepoisPorNome()
        {
            var lista = new List<EspacoItem>();
            var recipiente = new RecipienteItens(lista, Inventario.EspacosBarra + Inventario.EspacosMochila, RegrasItens.DoBanco);

            // Itens na barra (0..7) não podem mudar de lugar ao ordenar a partir do espaço 8.
            recipiente.Adicionar("gancho", 1, 1f, 0);
            recipiente.Adicionar("pedra", 5, 1f, 1);

            // Itens fora de ordem na mochila (a partir do espaço 8).
            recipiente.Adicionar("rede", 1, 1f, Inventario.EspacosBarra);
            recipiente.Adicionar("vara", 1, 1f, Inventario.EspacosBarra);
            recipiente.Adicionar("copo_agua", 2, 1f, Inventario.EspacosBarra);
            recipiente.Adicionar("peixe_assado", 3, 1f, Inventario.EspacosBarra);
            recipiente.Adicionar("tabua", 4, 1f, Inventario.EspacosBarra);
            recipiente.Adicionar("grelha", 1, 1f, Inventario.EspacosBarra);
            recipiente.Adicionar("lanca", 1, 1f, Inventario.EspacosBarra);
            recipiente.Adicionar("batata", 2, 1f, Inventario.EspacosBarra);
            recipiente.Adicionar("folha", 6, 1f, Inventario.EspacosBarra);
            recipiente.Adicionar("plastico", 3, 1f, Inventario.EspacosBarra);
            recipiente.Adicionar("corda", 2, 1f, Inventario.EspacosBarra);

            recipiente.Ordenar(HUD.CompararEspacos, Inventario.EspacosBarra);

            Assert.AreEqual("gancho", recipiente.Espaco(0).id, "espaço 0 da barra não deve ser movido");
            Assert.AreEqual("pedra", recipiente.Espaco(1).id, "espaço 1 da barra não deve ser movido");

            var ocupados = new List<EspacoItem>();
            bool viuVazio = false;
            for (int i = Inventario.EspacosBarra; i < recipiente.Capacidade; i++)
            {
                EspacoItem e = recipiente.Espaco(i);
                if (e.Vazio) { viuVazio = true; continue; }
                Assert.IsFalse(viuVazio, "espaço ocupado apareceu depois de vazio na posição " + i);
                ocupados.Add(e);
            }

            Assert.AreEqual(11, ocupados.Count, "devem existir exatamente os 11 itens ordenados na mochila");

            for (int i = 0; i < ocupados.Count - 1; i++)
            {
                ItemDefinicao atual = BancoItens.Item(ocupados[i].id);
                ItemDefinicao proximo = BancoItens.Item(ocupados[i + 1].id);
                Assert.IsNotNull(atual, ocupados[i].id);
                Assert.IsNotNull(proximo, ocupados[i + 1].id);
                if (atual.categoria != proximo.categoria)
                {
                    Assert.Less((int)atual.categoria, (int)proximo.categoria,
                        $"{atual.id} ({atual.categoria}) deveria vir antes de {proximo.id} ({proximo.categoria})");
                }
                else
                {
                    int cmp = string.Compare(BancoItens.Nome(atual.id), BancoItens.Nome(proximo.id), StringComparison.CurrentCulture);
                    Assert.LessOrEqual(cmp, 0,
                        $"{atual.id} ({BancoItens.Nome(atual.id)}) deveria vir antes de {proximo.id} ({BancoItens.Nome(proximo.id)})");
                }
            }

            int idxMaterial = ocupados.FindIndex(e => BancoItens.Item(e.id).categoria == CategoriaItem.Material);
            int idxAlimento = ocupados.FindIndex(e => BancoItens.Item(e.id).categoria == CategoriaItem.Alimento);
            int idxBebida = ocupados.FindIndex(e => BancoItens.Item(e.id).categoria == CategoriaItem.Bebida);
            int idxFerramenta = ocupados.FindIndex(e => BancoItens.Item(e.id).categoria == CategoriaItem.Ferramenta);
            int idxEstacao = ocupados.FindIndex(e => BancoItens.Item(e.id).categoria == CategoriaItem.Estacao);
            Assert.Less(idxMaterial, idxAlimento, "materiais devem vir antes de alimentos");
            Assert.Less(idxAlimento, idxBebida, "alimentos devem vir antes de bebidas");
            Assert.Less(idxBebida, idxFerramenta, "bebidas devem vir antes de ferramentas");
            Assert.Less(idxFerramenta, idxEstacao, "ferramentas devem vir antes de estações");
        }

        [Test]
        public void Ordenar_VaziosSempreNoFim()
        {
            var cheio = new EspacoItem("tabua", 3, 1f);
            Assert.AreEqual(0, HUD.CompararEspacos(default, default));
            Assert.Greater(HUD.CompararEspacos(default, cheio), 0);
            Assert.Less(HUD.CompararEspacos(cheio, default), 0);
        }

        [TestCase(16f / 9f)]
        [TestCase(19.5f / 9f)]
        [TestCase(20f / 9f)]
        public void BarraCom11Icones_CabeNoEspacoLivre(float proporcao)
        {
            RectTransform tela = PrepararTela(proporcao, out RectTransform segura);
            ForcarBarraCom11Icones(tela);

            Rect barra = RetanguloEmReferencia((RectTransform)segura.Find("Barra de itens"), tela);
            Rect joystick = RetanguloEmReferencia((RectTransform)ControlesToque.Joystick.transform, tela);
            Rect usar = RetanguloEmReferencia((RectTransform)ControlesToque.Interagir.transform, tela);
            Rect principal = RetanguloEmReferencia((RectTransform)ControlesToque.Gancho.transform, tela);

            Assert.Greater(barra.xMin, joystick.xMax,
                $"Barra invade o joystick em {proporcao:0.00}: barra.xMin={barra.xMin:0.0} <= joystick.xMax={joystick.xMax:0.0}");
            Assert.Less(barra.xMax, usar.xMin,
                $"Barra invade o botão Usar em {proporcao:0.00}: barra.xMax={barra.xMax:0.0} >= usar.xMin={usar.xMin:0.0}");
            Assert.Less(barra.xMax, principal.xMin,
                $"Barra invade o botão Principal em {proporcao:0.00}: barra.xMax={barra.xMax:0.0} >= principal.xMin={principal.xMin:0.0}");

            Transform barraObj = segura.Find("Barra de itens");
            var botoes = new List<Rect>();
            var nomes = new HashSet<string>();
            foreach (Button botao in barraObj.GetComponentsInChildren<Button>(false))
            {
                Rect r = RetanguloEmReferencia((RectTransform)botao.transform, tela);
                botoes.Add(r);
                nomes.Add(botao.name);
                Assert.GreaterOrEqual(r.xMin, barra.xMin - 0.5f, botao.name + " sai da barra pela esquerda");
                Assert.LessOrEqual(r.xMax, barra.xMax + 0.5f, botao.name + " sai da barra pela direita");
            }

            Assert.AreEqual(11, botoes.Count, "A barra com âncora deve ter exatamente 11 ícones ativos");
            Assert.IsTrue(nomes.Contains("Construir"));
            Assert.IsTrue(nomes.Contains("Ancora"));
            Assert.IsTrue(nomes.Contains("Mochila"));
            for (int i = 0; i < Inventario.EspacosBarra; i++)
                Assert.IsTrue(nomes.Contains("Espaco " + i), "faltou Espaco " + i);

            botoes.Sort((a, b) => a.xMin.CompareTo(b.xMin));
            for (int i = 0; i < botoes.Count - 1; i++)
                Assert.LessOrEqual(botoes[i].xMax, botoes[i + 1].xMin + 0.1f, "ícones da barra se sobrepõem no índice " + i);
        }

        [Test]
        public void Barra_TodosOs11BotoesRespeitamTamanhoMinimoDeToque()
        {
            RectTransform tela = PrepararTela(16f / 9f, out RectTransform segura);
            ForcarBarraCom11Icones(tela);

            Transform barraObj = segura.Find("Barra de itens");
            Button[] botoes = barraObj.GetComponentsInChildren<Button>(false);
            Assert.AreEqual(11, botoes.Length);
            for (int i = 0; i < botoes.Length; i++)
            {
                Rect r = RetanguloEmReferencia((RectTransform)botoes[i].transform, tela);
                Assert.GreaterOrEqual(r.width, MinimoToque1080, botoes[i].name + ": largura menor que 80 px");
                Assert.GreaterOrEqual(r.height, MinimoToque1080, botoes[i].name + ": altura menor que 80 px");
            }
        }

        [Test]
        public void NenhumGraficoRoubaToqueNaBarraMochilaEBau()
        {
            List<string> indevidos = HUD.ToquesIndevidos(objeto.transform);
            Assert.IsEmpty(indevidos, "pegam toque sem botão/arrasto:\n" + string.Join("\n", indevidos));
        }

        [TestCase(1920f)]
        [TestCase(2340f)]
        [TestCase(2520f)]
        public void AbaMochila_GeometriaEAlvosRespeitamLimitesEmTresLarguras(float largura)
        {
            const float tol = 0.5f;
            RectTransform tela = PrepararTela(largura / 1080f, out RectTransform segura);

            hud.FotoAbrirMochila();
            hud.ConcluirTransicoes();
            Canvas.ForceUpdateCanvases();
            tela.ForceUpdateRectTransforms();

            Transform fundoPainel = segura.Find("Conteudo dinamico/Mochila/Fundo");
            Assert.IsNotNull(fundoPainel, "painel Mochila não encontrado");
            Rect areaPainel = RetanguloEmReferencia((RectTransform)fundoPainel, tela);

            // Painel 100% dentro da tela, abaixo do status e acima da barra inferior.
            Assert.GreaterOrEqual(areaPainel.xMin, -tol, "painel vaza à esquerda");
            Assert.LessOrEqual(areaPainel.xMax, largura + tol, "painel vaza à direita");
            Assert.GreaterOrEqual(areaPainel.yMin, -tol, "painel vaza embaixo");
            Assert.LessOrEqual(areaPainel.yMax, 1080f + tol, "painel vaza em cima");

            Rect status = RetanguloEmReferencia((RectTransform)segura.Find("Status fundo"), tela);
            Rect barra = RetanguloEmReferencia((RectTransform)segura.Find("Barra de itens"), tela);
            AssertSemSobreposicao(areaPainel, status, "Painel Mochila", "Status");
            AssertSemSobreposicao(areaPainel, barra, "Painel Mochila", "Barra de itens");

            // Cabeçalho: duas abas e botão Fechar >= 88 px, dentro do painel e sem sobreposição.
            Transform abaMochila = fundoPainel.Find("Aba mochila");
            Transform abaFabricar = fundoPainel.Find("Aba fabricar");
            Transform fechar = fundoPainel.Find("Fechar");
            Assert.IsNotNull(abaMochila);
            Assert.IsNotNull(abaFabricar);
            Assert.IsNotNull(fechar);

            Rect rAbaMochila = RetanguloEmReferencia((RectTransform)abaMochila, tela);
            Rect rAbaFabricar = RetanguloEmReferencia((RectTransform)abaFabricar, tela);
            Rect rFechar = RetanguloEmReferencia((RectTransform)fechar, tela);
            AssertDentro(rAbaMochila, areaPainel, "Aba mochila");
            AssertDentro(rAbaFabricar, areaPainel, "Aba fabricar");
            AssertDentro(rFechar, areaPainel, "Fechar");
            AssertAlvoMinimo(rAbaMochila, 88f, "Aba mochila");
            AssertAlvoMinimo(rAbaFabricar, 88f, "Aba fabricar");
            AssertAlvoMinimo(rFechar, 88f, "Fechar");
            AssertSemSobreposicao(rAbaMochila, rAbaFabricar, "Aba mochila", "Aba fabricar");
            AssertSemSobreposicao(rAbaFabricar, rFechar, "Aba fabricar", "Fechar");

            Transform pagina = fundoPainel.Find("Pagina mochila");
            Assert.IsNotNull(pagina);
            Assert.IsTrue(pagina.gameObject.activeSelf, "Pagina mochila deveria estar ativa");

            Rect rEsquerda = RetanguloEmReferencia((RectTransform)pagina.Find("Grade mochila"), tela);
            Rect rDireita = RetanguloEmReferencia((RectTransform)pagina.Find("Lateral mochila"), tela);
            Rect rRodape = RetanguloEmReferencia((RectTransform)pagina.Find("Acoes mochila"), tela);

            AssertDentro(rEsquerda, areaPainel, "Grade mochila");
            AssertDentro(rDireita, areaPainel, "Lateral mochila");
            AssertDentro(rRodape, areaPainel, "Acoes mochila");
            AssertSemSobreposicao(rEsquerda, rDireita, "Grade mochila", "Lateral mochila");
            AssertSemSobreposicao(rEsquerda, rRodape, "Grade mochila", "Acoes mochila");
            AssertSemSobreposicao(rDireita, rRodape, "Lateral mochila", "Acoes mochila");
            AssertSemSobreposicao(rAbaMochila, rEsquerda, "Aba mochila", "Grade mochila");
            AssertSemSobreposicao(rFechar, rDireita, "Fechar", "Lateral mochila");

            // 20 espaços padrão da mochila (5×4, >= 88 px) sem sobreposição dentro do viewport.
            Transform rolagemMochila = pagina.Find("Grade mochila/Rolagem");
            Rect rViewport = RetanguloEmReferencia((RectTransform)rolagemMochila, tela);
            var slotsGrade = new List<(string nome, Rect area)>(Inventario.EspacosMochila);
            for (int i = Inventario.EspacosBarra; i < Inventario.EspacosBarra + Inventario.EspacosMochila; i++)
            {
                Transform slot = rolagemMochila.Find("Conteudo/Espaco " + i);
                Assert.IsNotNull(slot, "falta Espaco " + i);
                Assert.IsTrue(slot.gameObject.activeSelf, "Espaco " + i + " deveria estar ativo");
                Rect r = RetanguloEmReferencia((RectTransform)slot, tela);
                AssertAlvoMinimo(r, 88f, "Espaco " + i);
                AssertDentro(r, rViewport, "Espaco " + i);
                slotsGrade.Add(("Espaco " + i, r));
            }
            for (int i = 0; i < slotsGrade.Count; i++)
                for (int j = i + 1; j < slotsGrade.Count; j++)
                    AssertSemSobreposicao(slotsGrade[i].area, slotsGrade[j].area, slotsGrade[i].nome, slotsGrade[j].nome);

            // 8 espaços da barra (>= 80 px) separados, dentro da placa esquerda e sem sobreposição.
            var slotsBarraMochila = new List<(string nome, Rect area)>(Inventario.EspacosBarra);
            for (int i = 0; i < Inventario.EspacosBarra; i++)
            {
                Transform slot = pagina.Find("Grade mochila/Espaco " + i);
                Assert.IsNotNull(slot, "falta espaço da barra " + i);
                Assert.IsTrue(slot.gameObject.activeSelf, "espaço da barra " + i + " deveria estar ativo");
                Rect r = RetanguloEmReferencia((RectTransform)slot, tela);
                AssertAlvoMinimo(r, MinimoToque1080, "Espaco barra " + i);
                AssertDentro(r, rEsquerda, "Espaco barra " + i);
                AssertSemSobreposicao(r, rViewport, "Espaco barra " + i, "Grade 5x4");
                slotsBarraMochila.Add(("Espaco barra " + i, r));
            }
            for (int i = 0; i < slotsBarraMochila.Count; i++)
                for (int j = i + 1; j < slotsBarraMochila.Count; j++)
                    AssertSemSobreposicao(slotsBarraMochila[i].area, slotsBarraMochila[j].area,
                        slotsBarraMochila[i].nome, slotsBarraMochila[j].nome);

            // Botão Ordenar (>= 88 px) e botões do rodapé (>= 88 px).
            Transform ordenar = pagina.Find("Lateral mochila/Ordenar");
            Assert.IsNotNull(ordenar);
            Rect rOrdenar = RetanguloEmReferencia((RectTransform)ordenar, tela);
            AssertAlvoMinimo(rOrdenar, 88f, "Ordenar");
            AssertDentro(rOrdenar, rDireita, "Ordenar");

            foreach (string nomeBotao in new[] { "Acao consumir", "Acao equipar", "Acao construir", "Acao soltar" })
            {
                Transform b = pagina.Find("Acoes mochila/" + nomeBotao);
                Assert.IsNotNull(b, "falta botão do rodapé: " + nomeBotao);
                Rect r = RetanguloEmReferencia((RectTransform)b, tela);
                AssertAlvoMinimo(r, 88f, nomeBotao);
                AssertDentro(r, rRodape, nomeBotao);
            }
        }

        [Test]
        public void PainelMochila_LembraUltimaAbaAbertaEConcluiTransicoes()
        {
            Transform fundo = objeto.transform.Find("Interface/Area segura/Conteudo dinamico/Mochila/Fundo");
            Assert.IsNotNull(fundo);
            GameObject pgMochila = fundo.Find("Pagina mochila").gameObject;
            GameObject pgFabricar = fundo.Find("Pagina fabricar").gameObject;

            hud.AlternarMochila();
            Assert.IsTrue(pgMochila.activeSelf, "deveria iniciar na aba MOCHILA");
            Assert.IsFalse(pgFabricar.activeSelf);

            fundo.Find("Aba fabricar").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(pgMochila.activeSelf);
            Assert.IsTrue(pgFabricar.activeSelf, "deveria trocar para a aba FABRICAR");

            // Fecha e reabre: última aba aberta (FABRICAR) continua lembrada.
            hud.AlternarMochila();
            Assert.IsFalse(hud.MochilaAberta);
            hud.AlternarMochila();
            Assert.IsTrue(hud.MochilaAberta);
            Assert.IsTrue(pgFabricar.activeSelf, "deveria lembrar a aba FABRICAR ao reabrir");
            Assert.IsFalse(pgMochila.activeSelf);

            // ConcluirTransicoes também conclui o painel de configurações.
            hud.AbrirConfiguracoes();
            hud.ConcluirTransicoes();
            Transform config = objeto.transform.Find("Interface/Area segura/Conteudo dinamico/Configuracoes");
            Assert.IsNotNull(config);
            Assert.AreEqual(1f, config.GetComponent<CanvasGroup>().alpha, 0.001f);
        }

        private static void AssertAlvoMinimo(Rect r, float minimo, string nome)
        {
            Assert.GreaterOrEqual(r.width, minimo - 0.5f, $"{nome}: largura {r.width:0.0} < {minimo}");
            Assert.GreaterOrEqual(r.height, minimo - 0.5f, $"{nome}: altura {r.height:0.0} < {minimo}");
        }

        private static void AssertDentro(Rect interno, Rect externo, string nome)
        {
            Assert.GreaterOrEqual(interno.xMin, externo.xMin - 0.5f, $"{nome}: xMin {interno.xMin:0.0} < {externo.xMin:0.0}");
            Assert.LessOrEqual(interno.xMax, externo.xMax + 0.5f, $"{nome}: xMax {interno.xMax:0.0} > {externo.xMax:0.0}");
            Assert.GreaterOrEqual(interno.yMin, externo.yMin - 0.5f, $"{nome}: yMin {interno.yMin:0.0} < {externo.yMin:0.0}");
            Assert.LessOrEqual(interno.yMax, externo.yMax + 0.5f, $"{nome}: yMax {interno.yMax:0.0} > {externo.yMax:0.0}");
        }

        private static void AssertSemSobreposicao(Rect a, Rect b, string nomeA, string nomeB)
        {
            float sobreX = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            float sobreY = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            float area = Mathf.Max(0f, sobreX) * Mathf.Max(0f, sobreY);
            Assert.AreEqual(0f, area, $"{nomeA} ({a}) sobrepõe {nomeB} ({b})");
        }

        private RectTransform PrepararTela(float proporcao, out RectTransform segura)
        {
            var canvas = objeto.transform.Find("Interface").GetComponent<Canvas>();
            canvas.GetComponent<CanvasScaler>().enabled = false;
            canvas.renderMode = RenderMode.WorldSpace;
            var tela = (RectTransform)canvas.transform;
            tela.sizeDelta = new Vector2(1080f * proporcao, 1080f);
            tela.localScale = Vector3.one;
            segura = (RectTransform)tela.Find("Area segura");
            segura.GetComponent<AreaSegura>().enabled = false;
            segura.anchorMin = Vector2.zero;
            segura.anchorMax = Vector2.one;
            segura.offsetMin = segura.offsetMax = Vector2.zero;
            return tela;
        }

        private void ForcarBarraCom11Icones(RectTransform tela)
        {
            typeof(HUD).GetMethod("ReposicionarBarra", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(hud, new object[] { true });
            Canvas.ForceUpdateCanvases();
            tela.ForceUpdateRectTransforms();
        }

        private static Rect RetanguloEmReferencia(RectTransform alvo, RectTransform tela)
        {
            var cantos = new Vector3[4];
            alvo.GetWorldCorners(cantos);
            Vector2 minimo = Vector2.positiveInfinity, maximo = Vector2.negativeInfinity;
            for (int i = 0; i < cantos.Length; i++)
            {
                Vector3 p = tela.InverseTransformPoint(cantos[i]);
                Vector2 px = new Vector2(p.x - tela.rect.xMin, p.y - tela.rect.yMin);
                minimo = Vector2.Min(minimo, px);
                maximo = Vector2.Max(maximo, px);
            }
            return Rect.MinMaxRect(minimo.x, minimo.y, maximo.x, maximo.y);
        }
    }
}
