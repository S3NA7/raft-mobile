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
