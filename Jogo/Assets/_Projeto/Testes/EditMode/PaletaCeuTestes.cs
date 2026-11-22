using Jogo.Mundo;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>Testes da paleta dos momentos do dia (Mundo/PaletaCeu.cs, P1-02).</summary>
    public class PaletaCeuTestes
    {
        private static float Distancia(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        [Test]
        public void MeioDia_EOCeuDoPlano()
        {
            MomentoDoDia m = PaletaCeu.Avaliar(0.5f);
            ColorUtility.TryParseHtmlString("#2FA8E8", out Color topo);
            Assert.Less(Distancia(m.ceuTopo, topo), 0.01f);
            Assert.AreEqual(0f, m.estrelas, 0.001f);
        }

        [Test]
        public void MeiaNoite_TemEstrelasENaoEPreta()
        {
            MomentoDoDia m = PaletaCeu.Avaliar(0f);
            Assert.AreEqual(1f, m.estrelas, 0.001f);
            Assert.AreEqual(0f, m.hora, 0.0001f);
            // "Noite azulada legível, nunca preta": o horizonte e o ambiente têm cor.
            Assert.Greater(m.ceuHorizonte.b, 0.3f);
            Assert.Greater(m.ambienteCeu.b, 0.3f);
        }

        [Test]
        public void ViradaDaMeiaNoite_NaoDaSalto()
        {
            MomentoDoDia antes = PaletaCeu.Avaliar(0.9999f);
            MomentoDoDia depois = PaletaCeu.Avaliar(0f);
            Assert.Less(Distancia(antes.ceuMeio, depois.ceuMeio), 0.01f);
            Assert.Less(Distancia(antes.aguaRasa, depois.aguaRasa), 0.01f);
        }

        [Test]
        public void ADiaInteiro_MudaSemSaltos()
        {
            MomentoDoDia anterior = PaletaCeu.Avaliar(0f);
            for (int i = 1; i <= 1000; i++)
            {
                MomentoDoDia atual = PaletaCeu.Avaliar(i / 1000f);
                Assert.Less(Distancia(anterior.ceuHorizonte, atual.ceuHorizonte), 0.08f, $"salto na hora {i / 1000f}");
                anterior = atual;
            }
        }

        [Test]
        public void PorDoSol_MarNuncaFicaVerde()
        {
            // O mar do pôr do sol puxa para azul-lilás: o azul domina o verde.
            MomentoDoDia m = PaletaCeu.Avaliar(0.745f);
            Assert.Greater(m.aguaRasa.b, m.aguaRasa.g);
            Assert.Greater(m.aguaFunda.b, m.aguaFunda.g);
        }

        [Test]
        public void Tempestade_EscureceECobreOCeu()
        {
            MomentoDoDia dia = PaletaCeu.Avaliar(0.5f);
            MomentoDoDia comTempestade = PaletaCeu.ComTempestade(dia, 1f, 1f);
            Assert.Greater(comTempestade.nuvemCobertura, 0.85f);
            Assert.Less(comTempestade.ceuTopo.grayscale, dia.ceuTopo.grayscale + 0.05f);
            Assert.Less(comTempestade.luzIntensidade, dia.luzIntensidade);
        }

        [Test]
        public void TempestadeDeNoite_NaoMexeNoAlfa()
        {
            MomentoDoDia noite = PaletaCeu.ComTempestade(PaletaCeu.Avaliar(0f), 1f, 0f);
            Assert.AreEqual(1f, noite.ceuHorizonte.a, 0.001f);
            Assert.AreEqual(1f, noite.ambienteCeu.a, 0.001f);
        }
    }
}
