using Jogo.Core;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    public class OrigemFlutuanteTestes
    {
        [Test]
        public void OrigemNova_EZero()
        {
            var origem = new OrigemMundo();
            Assert.AreEqual(0d, origem.x);
            Assert.AreEqual(0d, origem.z);
        }

        [TestCase(-1001f, 500f)]
        [TestCase(250f, -1500f)]
        [TestCase(0f, 1100f)]
        public void Recentrar_PreservaPosicaoAbsoluta(float deslocamentoX, float deslocamentoZ)
        {
            var origem = new OrigemMundo { x = 7000.125d, z = -4000.75d };
            var posicao = new Vector3(72.125f, 4.5f, -83.25f);
            var deslocamento = new Vector3(deslocamentoX, 0f, deslocamentoZ);
            origem.ParaAbsoluta(posicao, out double antesX, out double antesZ);

            origem.Acumular(deslocamento);
            Vector3 depois = posicao + deslocamento;
            origem.ParaAbsoluta(depois, out double depoisX, out double depoisZ);

            Assert.AreEqual(antesX, depoisX, 0.000001d);
            Assert.AreEqual(antesZ, depoisZ, 0.000001d);
            Assert.AreEqual(posicao.y, depois.y);
            Assert.AreEqual(depois, origem.ParaUnity(antesX, antesZ, posicao.y));
        }

        [Test]
        public void DezQuilometros_AcumulamSemPerderAsFracoes()
        {
            var origem = new OrigemMundo();
            var posicao = new Vector3(0.125f, 2f, -0.25f);
            // Dez deslocamentos diagonais de 1000 m (triângulo 600/800/1000).
            for (int i = 0; i < 10; i++) origem.Acumular(new Vector3(600f, 0f, -800f));
            origem.ParaAbsoluta(posicao, out double x, out double z);
            Assert.AreEqual(-5999.875d, x);
            Assert.AreEqual(7999.75d, z);
            Assert.AreEqual(posicao, origem.ParaUnity(x, z, posicao.y));
        }

        [Test]
        public void Conversao_SubtraiEmDoubleAntesDeUsarFloat()
        {
            var origem = new OrigemMundo { x = 1000000000000d, z = -1000000000000d };
            var posicao = new Vector3(0.125f, 8f, -0.25f);
            origem.ParaAbsoluta(posicao, out double x, out double z);
            Assert.AreEqual(posicao, origem.ParaUnity(x, z, posicao.y));
        }

        [Test]
        public void Acumular_IgnoraAltura()
        {
            var origem = new OrigemMundo();
            origem.Acumular(new Vector3(-1200f, 500f, 250f));
            Assert.AreEqual(1200d, origem.x);
            Assert.AreEqual(-250d, origem.z);
            Assert.AreEqual(new Vector3(2f, 6f, 4f), origem.ParaUnity(1202d, -246d, 6f));
        }

        [Test]
        public void SaveAntigo_SemOrigem_MantemCoordenadas()
        {
            EstadoJogo estado = JsonUtility.FromJson<EstadoJogo>(
                "{\"versao\":2,\"posicaoJangada\":{\"x\":12345,\"y\":1,\"z\":-5678}}");
            Assert.AreEqual(0d, estado.origemMundoX);
            Assert.AreEqual(0d, estado.origemMundoZ);
            var origem = new OrigemMundo { x = estado.origemMundoX, z = estado.origemMundoZ };
            origem.ParaAbsoluta(estado.posicaoJangada, out double x, out double z);
            Assert.AreEqual(12345d, x);
            Assert.AreEqual(-5678d, z);
        }

        [Test]
        public void SaveComOrigem_RestauraPosicoesAbsolutasEPrecisao()
        {
            var estado = new EstadoJogo
            {
                origemMundoX = 1000000000.125d,
                origemMundoZ = -1000000000.75d,
                posicaoJangada = new Vector3(5.25f, 0.5f, -10.5f),
                posicaoJogadorMundo = new Vector3(7.125f, 1.75f, -11.25f),
                posicaoIlha = new Vector3(350f, 0f, 23f),
            };
            EstadoJogo carregado = JsonUtility.FromJson<EstadoJogo>(JsonUtility.ToJson(estado));
            Assert.AreEqual(estado.origemMundoX, carregado.origemMundoX);
            Assert.AreEqual(estado.origemMundoZ, carregado.origemMundoZ);
            Assert.AreEqual(ArmazemSave.VersaoAtual, carregado.versao);
            var origem = new OrigemMundo { x = carregado.origemMundoX, z = carregado.origemMundoZ };
            origem.ParaAbsoluta(carregado.posicaoJangada, out double x, out double z);
            Assert.AreEqual(1000000005.375d, x);
            Assert.AreEqual(-1000000011.25d, z);
            Assert.AreEqual(estado.posicaoIlha, carregado.posicaoIlha);
            Assert.AreEqual(estado.posicaoJogadorMundo, carregado.posicaoJogadorMundo);
        }
    }
}
