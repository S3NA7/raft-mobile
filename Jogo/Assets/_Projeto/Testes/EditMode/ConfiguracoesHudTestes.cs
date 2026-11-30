using System.Collections.Generic;
using System.Reflection;
using Jogo.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Jogo.Testes
{
    /// <summary>
    /// V1-05 / V1-02: provas de conversão posição ↔ valor do controle deslizante, integridade do painel de
    /// configurações e menu de pausa (dentro do painel, >= 88 px, sem sobreposição) e posição segura do
    /// painel de construção 3D (fora do centro e dos botões em 16:9, 19.5:9 e 20:9).
    /// </summary>
    public class ConfiguracoesHudTestes
    {
        private const float Tolerancia = 0.5f;

        private GameObject objeto;
        private HUD hud;

        [SetUp]
        public void Montar()
        {
            objeto = new GameObject("HUD Config (teste)");
            hud = objeto.AddComponent<HUD>();
            typeof(HUD).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
        }

        [TearDown]
        public void Desmontar()
        {
            Jogo.Core.PausaJogo.EncerrarPartida(); // abrir as configurações pausa o jogo
            if (objeto != null) Object.DestroyImmediate(objeto);
            foreach (EventSystem sistema in Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (sistema.name == "EventSystem") Object.DestroyImmediate(sistema.gameObject);
        }

        // ---------- 0. Fechar o painel grava no aparelho ----------

        /// <summary>Sem gravar ao sair, fechar o jogo à força logo depois perderia a escolha (V1-05).</summary>
        [TestCase("FecharTodosOsPaineis")]
        [TestCase("VoltarDeConfiguracoesParaMenu")]
        public void FecharConfiguracoes_GravaNoAparelho(string comoFecha)
        {
            const BindingFlags Todos = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            FieldInfo pendente = typeof(Jogo.Core.Configuracoes).GetField("pendente", Todos);
            Assert.IsNotNull(pendente);
            bool antes = Jogo.Core.Configuracoes.InverterY;
            try
            {
                hud.AbrirConfiguracoes();
                Jogo.Core.Configuracoes.InverterY = !antes;
                Assert.IsTrue((bool)pendente.GetValue(null), "a mudança precisa estar esperando para ser gravada");
                typeof(HUD).GetMethod(comoFecha, Todos).Invoke(hud, null);
                Assert.IsFalse(hud.ConfiguracoesAbertas);
                Assert.IsFalse((bool)pendente.GetValue(null), "fechar o painel tem que gravar");
            }
            finally
            {
                Jogo.Core.Configuracoes.InverterY = antes;
                Jogo.Core.Configuracoes.Gravar();
            }
        }

        // ---------- 1. Conversão posição ↔ valor do ControleDeslizanteUI ----------

        [Test]
        public void Deslizante_ConversaoPosicaoValor_RespeitaLimitesEPasso()
        {
            const float xMin = -200f;
            const float xMax = 200f;

            // Limites nas extremidades e fora da pista.
            Assert.AreEqual(0.3f, ControleDeslizanteUI.ValorDePosicaoLocal(xMin - 50f, xMin, xMax, 0.3f, 3f, 0.05f), 0.0001f);
            Assert.AreEqual(0.3f, ControleDeslizanteUI.ValorDePosicaoLocal(xMin, xMin, xMax, 0.3f, 3f, 0.05f), 0.0001f);
            Assert.AreEqual(3.0f, ControleDeslizanteUI.ValorDePosicaoLocal(xMax, xMin, xMax, 0.3f, 3f, 0.05f), 0.0001f);
            Assert.AreEqual(3.0f, ControleDeslizanteUI.ValorDePosicaoLocal(xMax + 80f, xMin, xMax, 0.3f, 3f, 0.05f), 0.0001f);

            // Arredondamento para o passo mais próximo (0,05 a partir de 0,3).
            Assert.AreEqual(0.30f, ControleDeslizanteUI.AjustarValor(0.32f, 0.3f, 3f, 0.05f), 0.0001f);
            Assert.AreEqual(0.35f, ControleDeslizanteUI.AjustarValor(0.33f, 0.3f, 3f, 0.05f), 0.0001f);
            Assert.AreEqual(1.00f, ControleDeslizanteUI.AjustarValor(1.01f, 0.3f, 3f, 0.05f), 0.0001f);

            // Ida e volta exata em todos os graus inteiros de campo de visão (65..85, passo 1).
            for (int grau = 65; grau <= 85; grau++)
            {
                float x = ControleDeslizanteUI.PosicaoLocalDeValor(grau, 65f, 85f, xMin, xMax);
                float volta = ControleDeslizanteUI.ValorDePosicaoLocal(x, xMin, xMax, 65f, 85f, 1f);
                Assert.AreEqual(grau, volta, 0.0001f, "ida e volta falhou para grau " + grau);
            }

            // Ida e volta em todos os passos de opacidade (0,35..1,00, passo 0,05).
            for (int i = 0; i <= 13; i++)
            {
                float esperado = 0.35f + i * 0.05f;
                float x = ControleDeslizanteUI.PosicaoLocalDeValor(esperado, 0.35f, 1f, xMin, xMax);
                float volta = ControleDeslizanteUI.ValorDePosicaoLocal(x, xMin, xMax, 0.35f, 1f, 0.05f);
                Assert.AreEqual(esperado, volta, 0.0001f, "ida e volta falhou para opacidade " + esperado);
            }

            // Modo contínuo (passo = 0): meio exato da pista dá o ponto médio.
            Assert.AreEqual(0.5f, ControleDeslizanteUI.ValorDePosicaoLocal(0f, xMin, xMax, 0f, 1f, 0f), 0.0001f);
        }

        [Test]
        public void Deslizante_ComponenteDisparaEventoSoQuandoMudaEPinoFicaDentro()
        {
            RectTransform tela = ConfigurarTela(16f / 9f);
            int disparos = 0;
            float ultimoRecebido = -1f;

            ControleDeslizanteUI controle = ControleDeslizanteUI.Criar(
                "Teste deslizante", tela, new Vector2(0.5f, 0.5f), Vector2.zero,
                540f, 65f, 85f, 1f, 73f, v => { disparos++; ultimoRecebido = v; });

            Assert.AreEqual(0, disparos, "valor inicial não deve disparar evento");
            Assert.AreEqual(73f, controle.Valor, 0.0001f);
            Assert.GreaterOrEqual(((RectTransform)controle.transform).sizeDelta.y, 88f);

            controle.DefinirSemAvisar(80f);
            Assert.AreEqual(0, disparos, "DefinirSemAvisar não pode disparar evento");
            Assert.AreEqual(80f, controle.Valor, 0.0001f);

            controle.Definir(80.2f); // arredonda para 80 (mesmo valor)
            Assert.AreEqual(0, disparos, "mesmo valor quantizado não deve disparar evento");

            controle.Definir(82.7f); // arredonda para 83
            Assert.AreEqual(1, disparos);
            Assert.AreEqual(83f, ultimoRecebido, 0.0001f);

            // Pino visual permanece dentro da caixa do controle nos extremos 0 e 1.
            Rect caixaControle = RetanguloEmPixels((RectTransform)controle.transform, tela);
            foreach (float extremo in new[] { 65f, 73f, 85f })
            {
                controle.DefinirSemAvisar(extremo);
                Canvas.ForceUpdateCanvases();
                tela.ForceUpdateRectTransforms();
                Rect caixaPino = RetanguloEmPixels(controle.Pino, tela);
                AssertDentro(caixaPino, caixaControle, "Pino em " + extremo);
            }
        }

        // ---------- 2. Painel de Configurações e Menu de Pausa ----------

        [Test]
        public void Configuracoes_TodosOsControlesDentroDoPainelSemSobreposicaoEAlvoMinimo88()
        {
            RectTransform tela = ConfigurarTela(16f / 9f);
            hud.AbrirConfiguracoes();
            hud.ConcluirTransicaoConfiguracoes();
            Canvas.ForceUpdateCanvases();
            tela.ForceUpdateRectTransforms();

            Transform raizPainel = tela.Find("Area segura/Conteudo dinamico/Configuracoes");
            Assert.IsNotNull(raizPainel, "painel Configuracoes não encontrado");
            Transform fundo = raizPainel.Find("Fundo");
            Assert.IsNotNull(fundo, "fundo do painel Configuracoes não encontrado");

            Rect areaPainel = RetanguloEmPixels((RectTransform)fundo, tela);

            // Testa cada uma das 3 abas.
            string[] nomesAbas = { "Aba controles", "Aba tela", "Aba som" };
            for (int a = 0; a < nomesAbas.Length; a++)
            {
                Transform botaoAba = fundo.Find(nomesAbas[a]);
                Assert.IsNotNull(botaoAba, "falta " + nomesAbas[a]);
                botaoAba.GetComponent<Button>().onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                tela.ForceUpdateRectTransforms();

                var fixos = new List<(string nome, Rect area)>();
                var daLista = new List<(string nome, Rect area)>();

                Transform conteudoLista = fundo.Find("Pergaminho configuracoes/Rolagem/Conteudo");
                Assert.IsNotNull(conteudoLista, "conteúdo da rolagem não encontrado");
                Rect areaPergaminho = RetanguloEmPixels((RectTransform)fundo.Find("Pergaminho configuracoes"), tela);

                // Coleta botões e deslizantes ativos na aba atual.
                foreach (Button botao in fundo.GetComponentsInChildren<Button>(false))
                {
                    Rect r = RetanguloEmPixels((RectTransform)botao.transform, tela);
                    Assert.GreaterOrEqual(r.height, 88f - Tolerancia, $"{nomesAbas[a]}/{botao.name}: altura {r.height:0.0} < 88 px");
                    if (botao.transform.IsChildOf(conteudoLista))
                        daLista.Add((botao.name, r));
                    else
                        fixos.Add((botao.name, r));
                }

                foreach (ControleDeslizanteUI deslizante in fundo.GetComponentsInChildren<ControleDeslizanteUI>(false))
                {
                    Rect r = RetanguloEmPixels((RectTransform)deslizante.transform, tela);
                    Assert.GreaterOrEqual(r.height, 88f - Tolerancia, $"{nomesAbas[a]}/{deslizante.name}: altura {r.height:0.0} < 88 px");
                    daLista.Add((deslizante.name, r));
                }

                Assert.GreaterOrEqual(fixos.Count, 6, nomesAbas[a] + ": faltam botões fixos (Voltar, Fechar, 3 Abas, Restaurar)");
                Assert.GreaterOrEqual(daLista.Count, 3, nomesAbas[a] + ": faltam controles na aba");

                // Controles fixos 100% dentro do painel e sem sobreposição entre si nem com o pergaminho.
                for (int i = 0; i < fixos.Count; i++)
                {
                    AssertDentro(fixos[i].area, areaPainel, $"{nomesAbas[a]}/{fixos[i].nome}");
                    AssertSemSobreposicao(fixos[i].area, areaPergaminho, $"{nomesAbas[a]}/{fixos[i].nome}", "Pergaminho");
                    for (int j = i + 1; j < fixos.Count; j++)
                        AssertSemSobreposicao(fixos[i].area, fixos[j].area, fixos[i].nome, fixos[j].nome);
                }

                // Controles dentro da lista: 100% dentro da largura do pergaminho e sem sobreposição entre si.
                Rect areaConteudo = RetanguloEmPixels((RectTransform)conteudoLista, tela);
                for (int i = 0; i < daLista.Count; i++)
                {
                    Assert.GreaterOrEqual(daLista[i].area.xMin, areaPergaminho.xMin - Tolerancia,
                        $"{nomesAbas[a]}/{daLista[i].nome} vaza à esquerda do pergaminho");
                    Assert.LessOrEqual(daLista[i].area.xMax, areaPergaminho.xMax + Tolerancia,
                        $"{nomesAbas[a]}/{daLista[i].nome} vaza à direita do pergaminho");
                    AssertDentro(daLista[i].area, areaConteudo, $"{nomesAbas[a]}/{daLista[i].nome} no conteúdo");
                    // Abas que não precisam rolar (Tela e Som) ficam 100% visíveis dentro do pergaminho.
                    if (a > 0) AssertDentro(daLista[i].area, areaPergaminho, $"{nomesAbas[a]}/{daLista[i].nome} no pergaminho");

                    for (int j = i + 1; j < daLista.Count; j++)
                        AssertSemSobreposicao(daLista[i].area, daLista[j].area, daLista[i].nome, daLista[j].nome);
                }
            }

            // Menu de pausa reorganizado: botão Configuracoes presente, sem botão Som, tudo >= 88 px e sem sobreposição.
            Transform fundoMenu = tela.Find("Area segura/Conteudo dinamico/Pausa/Fundo");
            Assert.IsNotNull(fundoMenu);
            Assert.IsNotNull(fundoMenu.Find("Configuracoes"), "falta botão Configurações no menu de pausa");
            Assert.IsNull(fundoMenu.Find("Som"), "botão Som antigo deveria ter ido para a tela de Configurações");

            Rect areaMenu = RetanguloEmPixels((RectTransform)fundoMenu, tela);
            var botoesMenu = new List<(string nome, Rect area)>();
            foreach (Button b in fundoMenu.GetComponentsInChildren<Button>(true))
            {
                Rect r = RetanguloEmPixels((RectTransform)b.transform, tela);
                Assert.GreaterOrEqual(r.height, 88f - Tolerancia, $"Pausa/{b.name}: altura {r.height:0.0} < 88 px");
                AssertDentro(r, areaMenu, "Pausa/" + b.name);
                botoesMenu.Add((b.name, r));
            }
            for (int i = 0; i < botoesMenu.Count; i++)
                for (int j = i + 1; j < botoesMenu.Count; j++)
                    AssertSemSobreposicao(botoesMenu[i].area, botoesMenu[j].area, botoesMenu[i].nome, botoesMenu[j].nome);

            // Nenhum gráfico novo pode roubar toque sem tratar.
            List<string> indevidos = HUD.ToquesIndevidos(objeto.transform);
            Assert.IsEmpty(indevidos, "gráficos roubando toque:\n" + string.Join("\n", indevidos));
        }

        // ---------- 3. Painel de Construção em 3 proporções ----------

        [TestCase(16f / 9f)]
        [TestCase(19.5f / 9f)]
        [TestCase(20f / 9f)]
        public void PainelConstrucao_ForaDoCentroEDosBotoesEmTresProporcoes(float proporcao)
        {
            RectTransform tela = ConfigurarTela(proporcao);
            hud.AlternarConstrucao();
            hud.ConcluirTransicoes();
            Canvas.ForceUpdateCanvases();
            tela.ForceUpdateRectTransforms();

            Transform segura = tela.Find("Area segura");
            Transform raizConstrucao = segura.Find("Conteudo dinamico/Construcao");
            Assert.IsNotNull(raizConstrucao, "painel Construcao não encontrado");
            var rectConstrucao = (RectTransform)raizConstrucao;
            Assert.LessOrEqual(rectConstrucao.sizeDelta.y, 240f + Tolerancia, "altura do painel de construção passou de 240 px");

            Transform fundo = raizConstrucao.Find("Fundo");
            Rect painelUv = RetanguloNormalizado((RectTransform)fundo, tela);
            Rect painelPx = RetanguloEmPixels((RectTransform)fundo, tela);

            // Não pode encostar no centro da tela (onde ficam a mira e o fantasma).
            Rect centroTela = Rect.MinMaxRect(0.44f, 0.44f, 0.56f, 0.56f);
            AssertSemSobreposicao(painelUv, centroTela, "Painel Construcao", "Centro da tela (fantasma)");

            // Não pode encostar na barra de ferramentas, no joystick nem nos botões de ação.
            Rect barraUv = RetanguloNormalizado((RectTransform)segura.Find("Barra de itens"), tela);
            AssertSemSobreposicao(painelUv, barraUv, "Painel Construcao", "Barra de itens");

            Rect joystickUv = RetanguloNormalizado((RectTransform)ControlesToque.Joystick.transform, tela);
            AssertSemSobreposicao(painelUv, joystickUv, "Painel Construcao", "Joystick");

            foreach (BotaoToque botao in objeto.GetComponentsInChildren<BotaoToque>(true))
            {
                Rect botaoUv = RetanguloNormalizado((RectTransform)botao.transform, tela);
                AssertSemSobreposicao(painelUv, botaoUv, "Painel Construcao", botao.name);
            }

            // Controles fixos do painel de construção (abas, girar, motivo, confirmar e sair) dentro do painel e sem sobreposição.
            string[] controlesFixos = { "Aba construir", "Aba remover", "Aba pintar", "Girar", "Motivo", "Confirmar", "Sair" };
            var retFixos = new List<(string nome, Rect area)>(controlesFixos.Length);
            for (int i = 0; i < controlesFixos.Length; i++)
            {
                Transform alvo = fundo.Find(controlesFixos[i]);
                Assert.IsNotNull(alvo, "falta controle no painel de construção: " + controlesFixos[i]);
                Rect r = RetanguloEmPixels((RectTransform)alvo, tela);
                AssertDentro(r, painelPx, "Construcao/" + controlesFixos[i]);
                retFixos.Add((controlesFixos[i], r));
            }
            for (int i = 0; i < retFixos.Count; i++)
                for (int j = i + 1; j < retFixos.Count; j++)
                    AssertSemSobreposicao(retFixos[i].area, retFixos[j].area, retFixos[i].nome, retFixos[j].nome);

            // Modo Pintar: 8 botões de cor dentro do painel, >= 88 px de altura e sem sobreposição entre si.
            fundo.Find("Aba pintar").GetComponent<Button>().onClick.Invoke();
            Canvas.ForceUpdateCanvases();
            tela.ForceUpdateRectTransforms();
            Transform blocoPintar = fundo.Find("Bloco pintar");
            Assert.IsNotNull(blocoPintar);
            Assert.IsTrue(blocoPintar.gameObject.activeSelf, "aba Pintar deveria ativar Bloco pintar");

            var botoesCor = new List<(string nome, Rect area)>();
            foreach (Button b in blocoPintar.GetComponentsInChildren<Button>(false))
            {
                Rect r = RetanguloEmPixels((RectTransform)b.transform, tela);
                Assert.GreaterOrEqual(r.height, 88f - Tolerancia, $"Pintar/{b.name}: altura {r.height:0.0} < 88 px");
                AssertDentro(r, painelPx, "Pintar/" + b.name);
                botoesCor.Add((b.name, r));
            }
            Assert.AreEqual(8, botoesCor.Count, "modo Pintar precisa ter 8 botões de cor");
            for (int i = 0; i < botoesCor.Count; i++)
                for (int j = i + 1; j < botoesCor.Count; j++)
                    AssertSemSobreposicao(botoesCor[i].area, botoesCor[j].area, botoesCor[i].nome, botoesCor[j].nome);
        }

        // ---------- Ajudantes geométricos ----------

        private RectTransform ConfigurarTela(float proporcao)
        {
            var canvas = objeto.transform.Find("Interface").GetComponent<Canvas>();
            canvas.GetComponent<CanvasScaler>().enabled = false;
            canvas.renderMode = RenderMode.WorldSpace;
            var tela = (RectTransform)canvas.transform;
            tela.sizeDelta = new Vector2(1080f * proporcao, 1080f);
            tela.localScale = Vector3.one;
            var segura = (RectTransform)tela.Find("Area segura");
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
                min = Vector2.Min(min, new Vector2(p.x, p.y));
                max = Vector2.Max(max, new Vector2(p.x, p.y));
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static Rect RetanguloNormalizado(RectTransform alvo, RectTransform tela)
        {
            Rect px = RetanguloEmPixels(alvo, tela);
            Rect rTela = tela.rect;
            return Rect.MinMaxRect(
                (px.xMin - rTela.xMin) / rTela.width,
                (px.yMin - rTela.yMin) / rTela.height,
                (px.xMax - rTela.xMin) / rTela.width,
                (px.yMax - rTela.yMin) / rTela.height);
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
