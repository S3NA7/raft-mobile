using Jogo.Mundo;
using NUnit.Framework;

namespace Jogo.Testes
{
    /// <summary>M4-01: identidade e distribuição da variante, sem criar objetos nem carregar cenas.</summary>
    public class EntulhoVarianteTestes
    {
        [Test]
        public void MesmaSemente_MantemVarianteMesmoComOutrasChamadasEntreElas()
        {
            for (int semente = 0; semente < 1000; semente++)
            {
                bool antes = EntulhoVariante.ECaixote(semente);
                for (int outra = 0; outra < 7; outra++)
                    EntulhoVariante.ECaixote(semente + outra + 1);

                Assert.AreEqual(antes, EntulhoVariante.ECaixote(semente),
                    "A aparência mudou ao repetir a semente {0}.", semente);
            }
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(int.MinValue)]
        [TestCase(int.MaxValue)]
        public void SementesLimite_SaoEstaveis(int semente)
        {
            bool antes = EntulhoVariante.ECaixote(semente);
            EntulhoVariante.ECaixote(~semente);
            Assert.AreEqual(antes, EntulhoVariante.ECaixote(semente));
        }

        [Test]
        public void MilSementes_AproximadamenteUmTercoSaoCaixotes()
        {
            int caixotes = 0;
            for (int semente = 0; semente < 1000; semente++)
                if (EntulhoVariante.ECaixote(semente)) caixotes++;

            // Tolerância de cinco pontos percentuais em torno de 1/3.
            Assert.That(caixotes / 1000d, Is.EqualTo(1d / 3d).Within(0.05d));
        }

        [Test]
        public void VinteEntulhos_RecriacaoEmOrdemInversaPreservaTodasAsVariantes()
        {
            var sementes = new int[20];
            var variantes = new bool[20];
            for (int i = 0; i < sementes.Length; i++)
            {
                sementes[i] = i * 7919 - 50000;
                variantes[i] = EntulhoVariante.ECaixote(sementes[i]);
            }

            // Reconstrói pela semente; não simula save, pois entulho boiando não é salvo hoje.
            for (int i = sementes.Length - 1; i >= 0; i--)
                Assert.AreEqual(variantes[i], EntulhoVariante.ECaixote(sementes[i]),
                    "A variante do entulho {0} mudou ao reconstruir pela semente.", i);
        }
    }
}
