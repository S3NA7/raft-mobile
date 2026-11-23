using Jogo.Combate;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    public sealed class CombateE6Testes
    {
        [TestCase(false)]
        [TestCase(true)]
        public void CanhaoAcertaQuarentaMetrosNosDoisArcos(bool alto)
        {
            Vector3 origem = new Vector3(12f, 2f, -7f), alvo = origem + Vector3.forward * 40f;
            Assert.That(BalisticaCombate.VelocidadeInicialParaAlvo(origem, alvo, 30f, 9.81f, alto, out var v), Is.True);
            float tempo = 40f / v.z;
            BalisticaCombate.PassoBalistico(origem, v, 9.81f, tempo, out var fim, out _);
            Assert.That(Vector3.Distance(fim, alvo), Is.LessThan(.001f));
            Assert.That(v.magnitude, Is.EqualTo(30f).Within(.001f));
        }

        [Test] public void PassosPequenosConservamTrajetoria()
        {
            Vector3 posicao = Vector3.zero, velocidade = new Vector3(3f, 12f, 30f);
            BalisticaCombate.PassoBalistico(posicao, velocidade, 9.81f, 2f, out var esperado, out var velocidadeEsperada);
            for (int i = 0; i < 100; i++) BalisticaCombate.PassoBalistico(posicao, velocidade, 9.81f, .02f, out posicao, out velocidade);
            Assert.That(Vector3.Distance(posicao, esperado), Is.LessThan(.001f));
            Assert.That(Vector3.Distance(velocidade, velocidadeEsperada), Is.LessThan(.001f));
        }

        [Test] public void OrigemFlutuanteNaoAlteraTrajetoriaRelativa()
        {
            Vector3 deslocamento = new Vector3(-1200f, 0f, 600f), origem = Vector3.forward * 4f, v = new Vector3(0f, 10f, 30f);
            BalisticaCombate.PassoBalistico(origem, v, 9.81f, .1f, out var antes, out _);
            BalisticaCombate.PassoBalistico(origem + deslocamento, v, 9.81f, .1f, out var depois, out _);
            Assert.That(Vector3.Distance(antes, depois - deslocamento), Is.LessThan(.001f));
        }

        [TestCase(1000f, 0f)]
        [TestCase(0f, 100f)]
        [TestCase(0f, 0f)]
        public void SolucaoInalcancavelOuSemDeslocamentoEhRecusada(float frente, float altura)
        {
            Assert.That(BalisticaCombate.VelocidadeInicialParaAlvo(Vector3.zero, new Vector3(0f, altura, frente), 30f, 9.81f, false, out _), Is.False);
        }

        [Test] public void SegmentoRapidoAcertaEntradaDaEsfera()
        {
            Assert.That(BalisticaCombate.SegmentoAcertaEsfera(Vector3.zero, Vector3.forward * 20f, Vector3.forward * 10f, .5f, out float t, out var ponto), Is.True);
            Assert.That(t, Is.EqualTo(.475f).Within(.00001f));
            Assert.That(ponto.z, Is.EqualTo(9.5f).Within(.0001f));
        }
        [Test] public void EsferaAtrasOuForaDoSegmentoNaoRecebeTiro()
        {
            Assert.That(BalisticaCombate.SegmentoAcertaEsfera(Vector3.zero, Vector3.forward, Vector3.back * 3f, 1f, out _, out _), Is.False);
            Assert.That(BalisticaCombate.SegmentoAcertaEsfera(Vector3.zero, Vector3.forward, Vector3.forward * 3f, 1f, out _, out _), Is.False);
            Assert.That(BalisticaCombate.SegmentoAcertaEsfera(Vector3.zero, Vector3.zero, Vector3.zero, 1f, out float t, out _), Is.True);
            Assert.That(t, Is.Zero);
        }
        [Test] public void MiraPrefereMaisPertoMesmoComOutroMaisCentral()
        {
            var candidatos = new[] { new CandidatoMira(Vector3.forward * 20f), new CandidatoMira(new Vector3(.5f, 0f, 4f)) };
            Assert.That(LogicaMiraAssistida.EscolherAlvo(Vector3.zero, Vector3.forward, 30f, 10f, candidatos, out int indice, out _), Is.True);
            Assert.That(indice, Is.EqualTo(1));
        }
        [Test] public void MiraIgnoraAlvoInvalidoForaDoConeEForaDoAlcance()
        {
            var candidatos = new[] { new CandidatoMira(Vector3.forward, valido: false), new CandidatoMira(Vector3.right * 2f), new CandidatoMira(Vector3.forward * 50f) };
            Assert.That(LogicaMiraAssistida.EscolherAlvo(Vector3.zero, Vector3.forward, 10f, 10f, candidatos, out int indice, out _), Is.False);
            Assert.That(indice, Is.EqualTo(-1));
        }
        [Test] public void AssistenciaParcialNaoViraTravamentoAutomatico()
        {
            Vector3 alvo = Quaternion.Euler(0f, 8f, 0f) * Vector3.forward * 10f;
            var assistida = LogicaMiraAssistida.CalcularDirecaoAssistida(Vector3.zero, Vector3.forward, alvo, 10f, .25f);
            Assert.That(Vector3.Angle(Vector3.forward, assistida), Is.EqualTo(2f).Within(.01f));
            Assert.That(LogicaMiraAssistida.CalcularDirecaoAssistida(Vector3.zero, Vector3.forward, alvo, 10f, 0f), Is.EqualTo(Vector3.forward));
            Assert.That(LogicaMiraAssistida.CalcularDirecaoAssistida(Vector3.zero, Vector3.forward, Vector3.right, 10f, 1f), Is.EqualTo(Vector3.forward));
        }
        [Test] public void EspadaRespeitaConeCurtoELancaPreservaQuarentaGraus()
        {
            Vector3 alvo = Quaternion.Euler(0f, 35f, 0f) * Vector3.forward * 4f;
            Assert.That(LogicaMiraAssistida.AlvoNoConeCorpoACorpo(Vector3.zero, Vector3.forward, alvo, 0f, 4.5f, 40f, out _, out _), Is.True);
            Assert.That(LogicaMiraAssistida.AlvoNoConeCorpoACorpo(Vector3.zero, Vector3.forward, alvo, 0f, 2.6f, 28f, out _, out _), Is.False);
        }
        [Test] public void CadenciaBloqueiaSpamEUsaRelogioLongo()
        {
            var cadencia = new ControleCadencia();
            const double inicio = 100000000d;
            Assert.That(cadencia.TentarDisparar(inicio, .5f), Is.True);
            Assert.That(cadencia.TentarDisparar(inicio, .5f), Is.False);
            Assert.That(cadencia.TentarDisparar(inicio + .499d, .5f), Is.False);
            Assert.That(cadencia.ProgressoRecarga(inicio + .25d), Is.EqualTo(.5f));
            Assert.That(cadencia.TentarDisparar(inicio + .5d, .5f), Is.True);
        }
        [Test] public void CadenciaRejeitaRelogiosInvalidosSemEstragarEstado()
        {
            var cadencia = new ControleCadencia();
            Assert.That(cadencia.TentarDisparar(double.NaN, .5f), Is.False);
            Assert.That(cadencia.TentarDisparar(0d, float.PositiveInfinity), Is.False);
            Assert.That(cadencia.TentarDisparar(0d, .5f), Is.True);
        }
        [Test] public void CargaCanceladaPorMenuOuTrocaNaoDisparaAoSoltar()
        {
            var carga = new ControleCargaTiro();
            carga.Iniciar(); carga.Atualizar(1f, .7f); carga.Cancelar();
            Assert.That(carga.Soltar(.12f, out _), Is.False);
            carga.Iniciar(); carga.Atualizar(.01f, .7f);
            Assert.That(carga.Soltar(.12f, out _), Is.False);
            carga.Iniciar(); carga.Atualizar(.7f, .7f);
            Assert.That(carga.Soltar(.12f, out float forca), Is.True);
            Assert.That(forca, Is.EqualTo(1f));
            Assert.That(carga.Soltar(.12f, out _), Is.False);
        }
        [TestCase(TipoDano.Perfuracao)]
        [TestCase(TipoDano.Corte)]
        [TestCase(TipoDano.Impacto)]
        public void DanoDasArmasMantemTipoAtacanteEFaccao(TipoDano tipo)
        {
            var vida = new EstadoVida(100f, 100f, Faccao.Fauna);
            Dano recebido = default;
            vida.Ferida += d => recebido = d;
            Assert.That(vida.Receber(new Dano(25f, tipo, Faccao.Jogador, "jogador"), 0d), Is.True);
            Assert.That(vida.Atual, Is.EqualTo(75f));
            Assert.That(recebido.tipo, Is.EqualTo(tipo)); Assert.That(recebido.atacanteId, Is.EqualTo("jogador"));
            Assert.That(recebido.origem, Is.EqualTo(Faccao.Jogador));
        }
        [Test] public void ResistenciaInvencibilidadeEAliadosNaoGeramGolpeFalso()
        {
            var vida = new EstadoVida(100f, 100f, Faccao.Fauna, .2f);
            vida.DefinirResistencia(TipoDano.Corte, .5f);
            vida.DefinirResistencia(TipoDano.Fogo, 0f);
            int golpes = 0; vida.Ferida += _ => golpes++;
            Assert.That(vida.Receber(new Dano(20f, TipoDano.Corte, Faccao.Jogador), 0d), Is.True);
            Assert.That(vida.Atual, Is.EqualTo(90f));
            Assert.That(vida.Receber(new Dano(20f, TipoDano.Corte, Faccao.Jogador), .1d), Is.False);
            Assert.That(vida.Receber(new Dano(20f, TipoDano.Fogo, Faccao.Jogador), 1d), Is.False);
            Assert.That(golpes, Is.EqualTo(1));
            var fundacao = new EstadoVida(100f, 100f, Faccao.Jangada);
            Assert.That(fundacao.Receber(new Dano(100f, TipoDano.Impacto, Faccao.Jogador), 0d), Is.False);
        }
    }
}
