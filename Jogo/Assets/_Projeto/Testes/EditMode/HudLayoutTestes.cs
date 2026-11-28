using System.Collections.Generic;
using System.Reflection;
using Jogo.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Jogo.Testes
{
    /// <summary>
    /// M3-02: a HUD montada de verdade (Awake) não tem gráfico que roube toque sem tratá-lo, e o topo central
    /// usa faixas que não se sobrepõem — nem na tela mais estreita (16:9, 1920 de largura de referência).
    /// </summary>
    public class HudLayoutTestes
    {
        private GameObject objeto;
        private HUD hud;

        [SetUp]
        public void Montar()
        {
            objeto = new GameObject("HUD (teste)");
            hud = objeto.AddComponent<HUD>();
            typeof(HUD).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
        }

        [TearDown]
        public void Desmontar()
        {
            Object.DestroyImmediate(objeto);
            foreach (EventSystem sistema in Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (sistema.name == "EventSystem") Object.DestroyImmediate(sistema.gameObject);
        }

        [Test]
        public void NenhumGraficoRoubaToqueSemTratar()
        {
            List<string> indevidos = HUD.ToquesIndevidos(objeto.transform);
            Assert.IsEmpty(indevidos, "pegam toque sem botão/arrasto:\n" + string.Join("\n", indevidos));
        }

        [Test]
        public void FaixasDoTopo_NaoSeSobrepoem()
        {
            var bussola = Faixa("Bussola");
            var alerta = Faixa("Alerta");
            var nivel = Faixa("Faixa nivel");
            var aviso = Faixa("Aviso");
            var alvo = Faixa("Vida do alvo");
            var folego = Faixa("Oxigenio");
            var todas = new[] { bussola, alerta, nivel, aviso, alvo, folego };
            for (int i = 0; i < todas.Length; i++)
                for (int j = i + 1; j < todas.Length; j++)
                {
                    var a = todas[i];
                    var b = todas[j];
                    // Dividem a mesma faixa de propósito, com prioridade no código: alerta/nível e fôlego/alvo.
                    bool dividem = (a.nome == "Alerta" && b.nome == "Faixa nivel") || (a.nome == "Vida do alvo" && b.nome == "Oxigenio");
                    if (dividem) continue;
                    bool sobrepoe = a.baixo < b.cima && b.baixo < a.cima;
                    Assert.IsFalse(sobrepoe, $"{a.nome} ({a.baixo:0}..{a.cima:0}) encosta em {b.nome} ({b.baixo:0}..{b.cima:0})");
                }

            // 16:9 é a mais estreita: metade da largura = 960. O bloco da esquerda (status, nível, calor) vai até 470 da borda.
            const float limite = 960f - 470f - 8f;
            foreach (var f in todas) Assert.LessOrEqual(f.meiaLargura, limite, f.nome + " largo demais: invade o bloco da esquerda em 16:9");
        }

        private (string nome, float cima, float baixo, float meiaLargura) Faixa(string nome)
        {
            Transform t = objeto.transform.Find("Interface/Area segura/Conteudo dinamico/" + nome);
            Assert.IsNotNull(t, "não achei " + nome);
            var r = (RectTransform)t;
            Assert.AreEqual(new Vector2(0.5f, 1f), r.anchorMin, nome + ": âncora fora do topo central");
            float y = r.anchoredPosition.y;
            float h = r.sizeDelta.y;
            return (nome, y + h * 0.5f, y - h * 0.5f, r.sizeDelta.x * 0.5f);
        }
    }
}
