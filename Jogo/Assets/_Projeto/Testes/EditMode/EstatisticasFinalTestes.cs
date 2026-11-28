using Jogo.Core;
using NUnit.Framework;

namespace Jogo.Testes
{
    /// <summary>Números da tela do resgate (E12).</summary>
    public class EstatisticasFinalTestes
    {
        [Test]
        public void Montar_ContaSoOQueOSaveGuarda()
        {
            var e = new EstadoJogo { tempoDeJogo = 720.0 * 10.5, itensColetados = 340, ataquesRepelidos = 7 };
            e.progressao.nivel = 18;
            e.ilhas.Add(new DadosIlhaTematica { id = "savana", visitada = true });
            e.ilhas.Add(new DadosIlhaTematica { id = "caverna", visitada = true });
            e.ilhas.Add(new DadosIlhaTematica { id = "pirata", visitada = false });
            e.ilhas[0].colecionaveis.Add("a");
            e.ilhas[0].colecionaveis.Add("b");
            e.ilhas[1].colecionaveis.Add("c");
            e.receitasConhecidas.Add("tocha");
            e.receitasConhecidas.Add("farol");

            EstatisticasFinal s = EstatisticasFinal.Montar(e, 720f);
            Assert.AreEqual(11, s.dias, "10,5 dias de jogo = no 11º dia");
            Assert.AreEqual(18, s.nivel);
            Assert.AreEqual(2, s.ilhasVisitadas);
            Assert.AreEqual(3, s.colecionaveis);
            Assert.AreEqual(340, s.itensColetados);
            Assert.AreEqual(7, s.tubaroesRepelidos);
            Assert.AreEqual(2, s.receitas);
        }

        [Test]
        public void Montar_SemSave_NaoQuebra()
        {
            EstatisticasFinal s = EstatisticasFinal.Montar(null, 720f);
            Assert.AreEqual(0, s.dias);
        }
    }
}
