using Jogo.Core;
using Jogo.Interacao;
using Jogo.Jogador;
using NUnit.Framework;
namespace Jogo.Testes
{
    public class EntradaInteracaoE1bTestes
    {
        [Test] public void PrincipalPreservaPressionarSegurarESoltar()
        {
            var entrada = new EstadoAcaoPrincipal(); entrada.Atualizar(true, false);
            Assert.That(entrada.Apertou && entrada.Segurando && !entrada.Soltou, Is.True);
            entrada.Atualizar(true, false); Assert.That(entrada.Apertou, Is.False); Assert.That(entrada.Segurando, Is.True);
            entrada.Atualizar(false, false); Assert.That(entrada.Soltou, Is.True);
            entrada.Atualizar(false, false); Assert.That(entrada.Soltou, Is.False);
        }
        [TestCase(true)] [TestCase(false)]
        public void MenuPausaOuTrocaNaoGeramLancamentoAoSoltar(bool menu)
        {
            var entrada = new EstadoAcaoPrincipal(); entrada.Atualizar(true, false);
            if (menu) entrada.Atualizar(true, true); else entrada.Cancelar();
            entrada.Atualizar(true, false); Assert.That(entrada.Segurando, Is.False);
            entrada.Atualizar(false, false); Assert.That(entrada.Soltou, Is.False);
            entrada.Atualizar(true, false); Assert.That(entrada.Apertou, Is.True);
        }
        [Test] public void ConeEPrioridadePreservamSelecaoDeToque()
        {
            Assert.That(SelecaoInteracao.NoCone(3f, 30f, 3f), Is.True);
            Assert.That(SelecaoInteracao.NoCone(3.1f, 0f, 3f), Is.False);
            Assert.That(SelecaoInteracao.NoCone(1f, 31f, 3f), Is.False);
            Assert.That(SelecaoInteracao.Melhor(100, 40f, 20, 1f), Is.True);
            Assert.That(SelecaoInteracao.Melhor(100, 10f, 100, 20f), Is.True);
            Assert.That(SelecaoInteracao.Melhor(100, 20f, 100, 10f), Is.False);
        }
        [Test] public void SaveAntigoAncoradoSemEstacaoSoltaSemMudarItens()
        {
            var estado = new EstadoJogo { ancorada = true }; int itens = estado.inventario.Count;
            Assert.That(RegrasAncora.CorrigirSaveAntigo(estado), Is.True);
            Assert.That(estado.ancorada, Is.False); Assert.That(estado.inventario.Count, Is.EqualTo(itens));
            Assert.That(RegrasAncora.CorrigirSaveAntigo(estado), Is.False);
            estado.jangada.estacoes.Add(new DadosEstacao(0, 0, "ancora")); estado.ancorada = true;
            Assert.That(RegrasAncora.CorrigirSaveAntigo(estado), Is.False); Assert.That(estado.ancorada, Is.True);
        }
        [Test] public void EventosDaPartidaPodemSerRemovidosELimpos()
        {
            var eventos = new EventosPartida(); int total = 0;
            System.Action<string> contar = tipo => total++;
            eventos.Construiu += contar; eventos.PecaDestruida += contar;
            eventos.TubaraoEspantado += () => total++; eventos.TubaraoMorto += () => total++;
            eventos.AvisarConstruiu("ancora"); eventos.AvisarPecaDestruida("fundacao");
            eventos.AvisarTubaraoEspantado(); eventos.AvisarTubaraoMorto();
            Assert.That(total, Is.EqualTo(4)); eventos.Construiu -= contar; eventos.AvisarConstruiu("parede");
            eventos.Limpar(); eventos.AvisarPecaDestruida("ancora"); eventos.AvisarTubaraoMorto();
            Assert.That(total, Is.EqualTo(4));
        }
    }
}
