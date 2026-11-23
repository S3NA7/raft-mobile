using Jogo.Combate;
using NUnit.Framework;
using UnityEngine;
namespace Jogo.Testes
{
    public class DanoVidaE1bTestes
    {
        [TestCase(Faccao.Jogador, Faccao.Jangada)]
        [TestCase(Faccao.Jangada, Faccao.Jogador)]
        [TestCase(Faccao.Fauna, Faccao.Fauna)]
        public void AliadosNaoSeFerem(Faccao alvo, Faccao origem)
        {
            var vida = new EstadoVida(100, 100, alvo);
            Assert.That(vida.Receber(new Dano(50, TipoDano.Corte, origem), 0), Is.False);
            Assert.That(vida.Atual, Is.EqualTo(100));
        }
        [Test] public void InvencibilidadeNaoComeDanoContinuoNemEProlongadaPorEle()
        {
            var vida = new EstadoVida(100, 100, Faccao.Jogador, 0.5f);
            var mordida = new Dano(10, TipoDano.Mordida, Faccao.Fauna);
            Assert.That(vida.Receber(mordida, 0), Is.True);
            Assert.That(vida.Receber(mordida, 0.1), Is.False);
            Assert.That(vida.Receber(new Dano(1, TipoDano.Fome, Faccao.Neutro), 0.2), Is.True);
            Assert.That(vida.Receber(new Dano(1, TipoDano.Sede, Faccao.Neutro), 0.3), Is.True);
            Assert.That(vida.Receber(mordida, 0.5), Is.True);
            Assert.That(vida.Atual, Is.EqualTo(78));
        }
        [Test] public void MorteSoNotificaUmaVezEPreservaCreditoDoAtacante()
        {
            var vida = new EstadoVida(100, 5, Faccao.Fauna);
            int mortes = 0; Dano ultimo = default;
            vida.Morreu += dano => { mortes++; ultimo = dano; };
            var golpe = new Dano(25, TipoDano.Perfuracao, Faccao.Jogador, "arthur", Vector3.up, Vector3.forward);
            vida.Receber(golpe, 0); vida.Receber(golpe, 1); vida.Curar(100);
            Assert.That(mortes, Is.EqualTo(1)); Assert.That(vida.Atual, Is.Zero);
            Assert.That(ultimo.atacanteId, Is.EqualTo("arthur")); Assert.That(ultimo.ponto, Is.EqualTo(Vector3.up));
            vida.Restaurar(60); vida.Curar(90); Assert.That(vida.Atual, Is.EqualTo(100));
        }
        [TestCase(-1f)] [TestCase(0f)] [TestCase(float.NaN)] [TestCase(float.PositiveInfinity)]
        public void DanoInvalidoNaoCuraNemDisparaEventos(float valor)
        {
            var vida = new EstadoVida(100, 80, Faccao.Jogador); int eventos = 0;
            vida.Ferida += dano => eventos++;
            Assert.That(vida.Receber(new Dano(valor, TipoDano.Impacto, Faccao.Neutro), 0), Is.False);
            Assert.That(vida.Atual, Is.EqualTo(80)); Assert.That(eventos, Is.Zero);
        }
    }
}
