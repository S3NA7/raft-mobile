using Jogo.Core;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>Conta do calor (E4, GDD seção 9).</summary>
    public class CalorTestes
    {
        private CalorConfig config;

        [SetUp]
        public void Preparar() => config = ScriptableObject.CreateInstance<CalorConfig>();

        [TearDown]
        public void Limpar() => Object.DestroyImmediate(config);

        [Test]
        public void SemCalor_SedeNormal_SemDano()
        {
            Assert.AreEqual(1f, LogicaCalor.MultiplicadorSede(0, ProtecaoCalor.Nenhuma, config));
            Assert.AreEqual(0f, LogicaCalor.DanoPorSegundo(0, ProtecaoCalor.Nenhuma, config));
        }

        [Test]
        public void Savana_SombraEChapeuBaixamUmNivelCada()
        {
            Assert.AreEqual(1.3f, LogicaCalor.MultiplicadorSede(1, ProtecaoCalor.Nenhuma, config), 1e-5);
            Assert.AreEqual(1f, LogicaCalor.MultiplicadorSede(1, ProtecaoCalor.Sombra, config), 1e-5);
            Assert.AreEqual(1.3f, LogicaCalor.MultiplicadorSede(2, ProtecaoCalor.Chapeu, config), 1e-5);
            Assert.AreEqual(1f, LogicaCalor.MultiplicadorSede(2, ProtecaoCalor.Sombra | ProtecaoCalor.Chapeu, config), 1e-5);
        }

        [Test]
        public void Vulcao_SoARoupaTermicaTiraODano()
        {
            Assert.AreEqual(2.5f, LogicaCalor.MultiplicadorSede(3, ProtecaoCalor.Chapeu | ProtecaoCalor.Sombra, config), 1e-5);
            Assert.AreEqual(2f, LogicaCalor.DanoPorSegundo(3, ProtecaoCalor.Sombra, config), 1e-5);
            Assert.AreEqual(0f, LogicaCalor.DanoPorSegundo(3, ProtecaoCalor.RoupaTermica, config));
            Assert.AreEqual(1.5f, LogicaCalor.MultiplicadorSede(3, ProtecaoCalor.RoupaTermica, config), 1e-5);
        }

        [Test]
        public void SolDoMeioDia_EsquentaZonaAberta()
        {
            Assert.AreEqual(2, LogicaCalor.NivelDaZona(1, true, 0.5f, config));
            Assert.AreEqual(1, LogicaCalor.NivelDaZona(1, true, 0.2f, config));
            Assert.AreEqual(1, LogicaCalor.NivelDaZona(1, false, 0.5f, config));
            Assert.AreEqual(3, LogicaCalor.NivelDaZona(3, true, 0.5f, config), "nunca passa de 3");
        }
    }
}
