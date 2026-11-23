using Jogo.Core;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>Lógica pura do navio pirata (E9, GDD 11).</summary>
    public class NavioPirataTestes
    {
        private static SituacaoNavio Situacao(float distancia, float tempoNoEstado = 0f, int canhoes = 2)
        {
            return new SituacaoNavio
            {
                distanciaJangada = distancia,
                tempoNoEstado = tempoNoEstado,
                tier = 1,
                pontos = new PontosFracosNavio { canhoesTotal = 2, canhoesVivos = canhoes, mastroInteiro = true, lemeInteiro = true },
            };
        }

        [Test]
        public void Fluxo_AvistadoAproximaCombate()
        {
            ConfigNavio c = ConfigNavio.Padrao;
            Assert.AreEqual(EstadoNavio.Avistado, LogicaNavioPirata.Proximo(EstadoNavio.Avistado, Situacao(200f, 1f), c));
            Assert.AreEqual(EstadoNavio.Aproximando, LogicaNavioPirata.Proximo(EstadoNavio.Avistado, Situacao(200f, 7f), c));
            Assert.AreEqual(EstadoNavio.Combate, LogicaNavioPirata.Proximo(EstadoNavio.Aproximando, Situacao(40f), c));
        }

        [Test]
        public void Rendicao_SemCanhoes_OuSemMastroELeme()
        {
            var semCanhoes = new PontosFracosNavio { canhoesTotal = 2, canhoesVivos = 0, mastroInteiro = true, lemeInteiro = true };
            var semMastroLeme = new PontosFracosNavio { canhoesTotal = 2, canhoesVivos = 2, mastroInteiro = false, lemeInteiro = false };
            var soMastro = new PontosFracosNavio { canhoesTotal = 2, canhoesVivos = 2, mastroInteiro = false, lemeInteiro = true };
            Assert.IsTrue(LogicaNavioPirata.Rendeu(semCanhoes));
            Assert.IsTrue(LogicaNavioPirata.Rendeu(semMastroLeme));
            Assert.IsFalse(LogicaNavioPirata.Rendeu(soMastro));
            Assert.AreEqual(0.45f, LogicaNavioPirata.MultiplicadorVelocidade(soMastro), 1e-5);
            SituacaoNavio s = Situacao(40f, 0f, 0);
            Assert.AreEqual(EstadoNavio.Rendido, LogicaNavioPirata.Proximo(EstadoNavio.Combate, s, ConfigNavio.Padrao));
        }

        [Test]
        public void Rendido_EncostaAborda_SaqueiaAfunda_SomeNoFim()
        {
            ConfigNavio c = ConfigNavio.Padrao;
            SituacaoNavio s = Situacao(5f, 0f, 0);
            s.encostado = true;
            Assert.AreEqual(EstadoNavio.Abordavel, LogicaNavioPirata.Proximo(EstadoNavio.Rendido, s, c));
            s.saqueado = true;
            Assert.AreEqual(EstadoNavio.Afundando, LogicaNavioPirata.Proximo(EstadoNavio.Abordavel, s, c));
            s.tempoNoEstado = 13f;
            Assert.AreEqual(EstadoNavio.Removido, LogicaNavioPirata.Proximo(EstadoNavio.Afundando, s, c));
            SituacaoNavio esquecido = Situacao(10f, 0f, 0);
            esquecido.tempoDesdeRendicao = 241f;
            Assert.AreEqual(EstadoNavio.Afundando, LogicaNavioPirata.Proximo(EstadoNavio.Rendido, esquecido, c), "4 min rendido afunda");
            // Os 4 minutos contam desde a rendição: ficar abordável não zera o prazo.
            SituacaoNavio abordavelTarde = Situacao(5f, 1f, 0);
            abordavelTarde.encostado = true;
            abordavelTarde.tempoDesdeRendicao = 241f;
            Assert.AreEqual(EstadoNavio.Afundando, LogicaNavioPirata.Proximo(EstadoNavio.Abordavel, abordavelTarde, c));
        }

        [Test]
        public void Desistencia_LongeOuIgnorado()
        {
            ConfigNavio c = ConfigNavio.Padrao;
            Assert.AreEqual(EstadoNavio.Removido, LogicaNavioPirata.Proximo(EstadoNavio.Combate, Situacao(260f), c));
            SituacaoNavio ignorado = Situacao(40f);
            ignorado.tempoSemAtencao = 301f;
            Assert.AreEqual(EstadoNavio.Removido, LogicaNavioPirata.Proximo(EstadoNavio.Combate, ignorado, c));
        }

        [Test]
        public void Canhao_AvisaDoisSegundosAntesDeAtirar()
        {
            var canhao = new LogicaCanhaoPirata(6f, 2f, 0f);
            Assert.AreEqual(FaseCanhao.Avisando, canhao.Avancar(0.1f, true));
            Assert.AreEqual(FaseCanhao.Avisando, canhao.Avancar(1.5f, true));
            Assert.AreEqual(FaseCanhao.Disparou, canhao.Avancar(0.6f, true));
            Assert.AreEqual(FaseCanhao.Recarregando, canhao.Avancar(0.1f, true));
            // Sem poder atirar (ex.: rendido) o aviso é cancelado.
            var outro = new LogicaCanhaoPirata(6f, 2f, 0f);
            outro.Avancar(0.1f, true);
            Assert.AreEqual(FaseCanhao.Recarregando, outro.Avancar(0.1f, false));
        }

        [Test]
        public void Loot_MesmaSementeMesmoResultado_NivelEChance()
        {
            var tabela = new System.Collections.Generic.List<EntradaLoot>
            {
                new EntradaLoot("cartucho", 1, 2, 1f),          // sempre
                new EntradaLoot("tabua", 3, 6, 1f),
                new EntradaLoot("tabua", 1, 1, 1f),             // soma na mesma pilha
                new EntradaLoot("titanio", 1, 1, 1f, 15),       // nível alto: fica de fora no nível 5
                new EntradaLoot("raro", 1, 1, 0f),              // chance zero: nunca
            };
            var a = new System.Collections.Generic.List<PilhaItem>();
            var b = new System.Collections.Generic.List<PilhaItem>();
            RolarLoot.Rolar(tabela, 5, 1234, a);
            RolarLoot.Rolar(tabela, 5, 1234, b);
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++) { Assert.AreEqual(a[i].id, b[i].id); Assert.AreEqual(a[i].quantidade, b[i].quantidade); }
            Assert.AreEqual(2, a.Count, "cartucho e tabua (somada); titânio e raro de fora");
            int tabuas = a[0].id == "tabua" ? a[0].quantidade : a[1].quantidade;
            Assert.That(tabuas, Is.InRange(4, 7));
        }

        [Test]
        public void Bala_CaiNoPontoNoTempoPedido()
        {
            Vector3 de = new Vector3(0f, 3f, 0f), para = new Vector3(30f, 0f, 10f);
            const float g = 9.81f, tempo = 2.5f;
            Vector3 v = LogicaCanhaoPirata.VelocidadeParaAcertar(de, para, tempo, g);
            Vector3 fim = LogicaCanhaoPirata.PosicaoNoArco(de, v, tempo, g);
            Assert.AreEqual(para.x, fim.x, 1e-3);
            Assert.AreEqual(para.y, fim.y, 1e-3);
            Assert.AreEqual(para.z, fim.z, 1e-3);
        }
    }
}
