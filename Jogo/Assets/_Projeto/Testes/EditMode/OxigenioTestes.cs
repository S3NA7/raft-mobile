using Jogo.Sobrevivencia;
using NUnit.Framework;

namespace Jogo.Testes
{
    /// <summary>Fôlego no mergulho (E8).</summary>
    public class OxigenioTestes
    {
        [Test]
        public void Submerso_GastaEAfoga_NaSuperficieEnche()
        {
            var o = LogicaOxigenio.Cheio(false);
            Assert.AreEqual(LogicaOxigenio.MaximoBase, o.Atual, 1e-4);
            Assert.AreEqual(0f, o.Atualizar(10f, true, false), "ainda com ar: sem dano");
            Assert.AreEqual(20f, o.Atual, 1e-4);
            Assert.AreEqual(LogicaOxigenio.DanoAfogamento, o.Atualizar(25f, true, false), "sem ar: afoga");
            Assert.IsTrue(o.SemAr);
            Assert.AreEqual(0f, o.Atualizar(1f, false, false), "na superfície não afoga");
            Assert.AreEqual(LogicaOxigenio.VelocidadeEncher, o.Atual, 1e-4);
        }

        [Test]
        public void Tanque_AumentaOMaximo_MantendoAProporcao()
        {
            var o = LogicaOxigenio.Cheio(false);
            o.Atualizar(15f, true, false); // metade do ar
            o.Atualizar(0f, true, true);   // pegou o tanque
            Assert.AreEqual(LogicaOxigenio.MaximoBase + LogicaOxigenio.BonusTanque, o.Maximo, 1e-4);
            Assert.AreEqual(0.5f, o.Fracao, 1e-4);
        }
    }
}
