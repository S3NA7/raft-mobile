using Jogo.Inimigos;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    public class GeometriaRotaTubaraoTestes
    {
        [Test]
        public void PatrulhaCresceEDeixaTodosOsCantosDentroDaMargem()
        {
            Rect pequena = Rect.MinMaxRect(-1f, -1f, 2f, 2f);
            Rect grande = Rect.MinMaxRect(-10f, -2f, 4f, 7f);
            float raio = GeometriaRotaTubarao.RaioPatrulha(grande, 5f);
            Assert.That(raio, Is.GreaterThan(GeometriaRotaTubarao.RaioPatrulha(pequena, 5f)));
            Assert.That(raio - Vector2.Distance(grande.center, grande.max), Is.EqualTo(5f).Within(0.0001f));
        }

        [Test]
        public void SegmentoDetectaTravessiaTangenciaEInicioDentro()
        {
            Rect limites = Rect.MinMaxRect(-2f, -2f, 2f, 2f);
            Assert.That(GeometriaRotaTubarao.CruzaContorno(limites, new Vector2(-6f, 0f), new Vector2(6f, 0f), 1f), Is.True);
            Assert.That(GeometriaRotaTubarao.CruzaContorno(limites, new Vector2(-6f, 3f), new Vector2(6f, 3f), 1f), Is.True);
            Assert.That(GeometriaRotaTubarao.CruzaContorno(limites, Vector2.zero, new Vector2(6f, 0f), 1f), Is.True);
            Assert.That(GeometriaRotaTubarao.CruzaContorno(limites, new Vector2(-6f, 3.1f), new Vector2(6f, 3.1f), 1f), Is.False);
            Assert.That(GeometriaRotaTubarao.CruzaContorno(limites, new Vector2(4f, 0f), new Vector2(4f, 6f), 1f), Is.False);
        }

        [Test]
        public void AtaqueSaiPelaBordaExternaSemCruzarOConves()
        {
            Rect limites = Rect.MinMaxRect(0f, 0f, 9f, 3f);
            Vector2 fundacao = new Vector2(8.25f, 0.75f);
            Assert.That(GeometriaRotaTubarao.LadoExterno(limites, fundacao, Vector2.right, 1.5f), Is.True);
            Assert.That(GeometriaRotaTubarao.LadoExterno(limites, fundacao, Vector2.left, 1.5f), Is.False);
            Vector2 mordida = GeometriaRotaTubarao.PontoFora(fundacao, Vector2.right, 1.5f, 1.22f);
            Vector2 preparacao = mordida + Vector2.right * 4f;
            Assert.That(mordida.x, Is.EqualTo(limites.xMax + 1.22f).Within(0.0001f));
            Assert.That(GeometriaRotaTubarao.CruzaContorno(limites, preparacao, mordida, 0.95f), Is.False);
        }
    }
}
