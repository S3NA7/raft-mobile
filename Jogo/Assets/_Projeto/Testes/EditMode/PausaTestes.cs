using Jogo.Core;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>Pausa real (E1a): o tempo do jogo para com o menu de pausa e volta ao fechar.</summary>
    public class PausaTestes
    {
        [TearDown]
        public void Limpar() => PausaJogo.Definir(false);

        [Test]
        public void Pausar_ParaOTempo_EDespausar_Volta()
        {
            int avisos = 0;
            void Contar(bool _) => avisos++;
            PausaJogo.Mudou += Contar;
            try
            {
                PausaJogo.Definir(true);
                Assert.IsTrue(PausaJogo.Pausado);
                Assert.AreEqual(0f, Time.timeScale);
                PausaJogo.Definir(true); // repetir não avisa de novo
                PausaJogo.Definir(false);
                Assert.IsFalse(PausaJogo.Pausado);
                Assert.AreEqual(1f, Time.timeScale);
                Assert.AreEqual(2, avisos);
            }
            finally
            {
                PausaJogo.Mudou -= Contar;
            }
        }
    }
}
