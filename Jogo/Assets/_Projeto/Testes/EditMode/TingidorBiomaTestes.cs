using Jogo.Ferramentas;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Bioma = Jogo.Ferramentas.TingidorBioma.Bioma;

namespace Jogo.Testes
{
    /// <summary>A8-03/04/05: contas de cor da folhagem, da madeira seca e da rocha da Caverna (sem depender do olho).</summary>
    public class TingidorBiomaTestes
    {
        // Médias medidas no Blender (sRGB) em 29/11/2026.
        private static readonly Color Arbusto = new Color(0.29f, 0.59f, 0.23f);
        private static readonly Color Capim = new Color(0.42f, 0.69f, 0.24f);
        private static readonly Color ArvoreSecaFerrugem = new Color(0.73f, 0.36f, 0.19f);
        private static readonly Color Tronco = new Color(0.55f, 0.38f, 0.28f);
        private static readonly Color[] Pedras =
        {
            new Color(0.41f, 0.44f, 0.46f), new Color(0.48f, 0.52f, 0.54f), new Color(0.44f, 0.48f, 0.50f),
        };

        private static float Saturacao(Color c)
        {
            Color.RGBToHSV(c.gamma, out _, out float s, out _);
            return s;
        }

        private static float Luminancia(Color linear) => 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;

        [TestCase(Bioma.Savana)]
        [TestCase(Bioma.Pirata)]
        [TestCase(Bioma.Caverna)]
        public void FolhagemDeixaDeSerNeon(Bioma bioma)
        {
            float lumOriginal = Luminancia(Capim.linear);
            foreach (Color original in new[] { Arbusto, Capim })
                for (int passo = 0; passo <= 4; passo++)
                {
                    Color final = TingidorBioma.CorFolhagem(original, passo / 4f, bioma, 1f);
                    Assert.Less(Luminancia(final), lumOriginal * 0.85f, $"{bioma}: claro demais na altura {passo / 4f}");
                    Assert.Less(Saturacao(final), 0.70f, $"{bioma}: saturado demais (neon) na altura {passo / 4f}");
                    Assert.GreaterOrEqual(final.g, final.b, $"{bioma}: folha azulada");
                }
        }

        [TestCase(Bioma.Savana)]
        [TestCase(Bioma.Pirata)]
        [TestCase(Bioma.Caverna)]
        public void BaseDaFolhagemEhMaisEscuraQueOTopo(Bioma bioma)
        {
            float pe = Luminancia(TingidorBioma.CorFolhagem(Arbusto, 0f, bioma, 1f));
            float topo = Luminancia(TingidorBioma.CorFolhagem(Arbusto, 1f, bioma, 1f));
            Assert.Less(pe, topo * 0.6f, $"{bioma}: pé {pe:0.000} × topo {topo:0.000}");
        }

        [Test]
        public void CadaIlhaTemSeuVerde()
        {
            Color savana = TingidorBioma.CorFolhagem(Arbusto, 1f, Bioma.Savana, 1f);
            Color pirata = TingidorBioma.CorFolhagem(Arbusto, 1f, Bioma.Pirata, 1f);
            Color caverna = TingidorBioma.CorFolhagem(Arbusto, 1f, Bioma.Caverna, 1f);
            Assert.Greater(savana.r, pirata.r * 2f, "a Savana é oliva (tem vermelho); a Pirata é verde fundo");
            Assert.Less(Luminancia(caverna), Luminancia(savana), "o musgo da Caverna é mais escuro que o oliva da Savana");
        }

        [Test]
        public void TroncoDaArvoreComFolhaNaoMuda()
        {
            Assert.IsFalse(TingidorBioma.EhFolha(Tronco));
            Color final = TingidorBioma.CorFolhagem(Tronco, 0.5f, Bioma.Pirata, 1f);
            Assert.AreEqual(Tronco.linear.r, final.r, 0.001f);
            Assert.AreEqual(Tronco.linear.g, final.g, 0.001f);
        }

        [Test]
        public void ArvoreSecaDaSavanaEhCinzaBegeENaoVermelha()
        {
            for (int passo = 0; passo <= 4; passo++)
            {
                Color final = TingidorBioma.CorMadeiraSeca(ArvoreSecaFerrugem, passo / 4f, Bioma.Savana, 1f);
                Assert.Less(Saturacao(final), 0.32f, "madeira desbotada tem pouca saturação");
                Assert.Less(final.r, final.g * 1.6f, "não pode puxar para o vermelho");
            }
        }

        [Test]
        public void RochaDaCavernaEhArdosiaMediaENaoPreta()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(ImportarPacotesCC0.CaminhoMatRochaCaverna);
            Assert.IsNotNull(material, "rode ImportarPacotesKayKit.GarantirImportados");
            Color tom = material.GetColor("_BaseColor").linear;
            foreach (Color pedra in Pedras)
            {
                Color p = pedra.linear;
                Color srgb = new Color(p.r * tom.r, p.g * tom.g, p.b * tom.b).gamma;
                float brilho = (srgb.r + srgb.g + srgb.b) / 3f;
                Assert.That(brilho, Is.InRange(0.42f, 0.62f), $"pedra {pedra} × material → {srgb}");
                Assert.Greater(srgb.g, srgb.r, "levemente azul-esverdeada");
            }
        }

        [Test]
        public void PixelBrancoDoAtlasEstaNaMargem()
        {
            Vector2 uv = TingidorBioma.UvBranco;
            for (int celula = 0; celula < 16; celula++)
                Assert.IsFalse(ImportarPacotesKayKit.RetanguloCelula(celula).Contains(uv), "célula " + celula);
        }
    }
}
