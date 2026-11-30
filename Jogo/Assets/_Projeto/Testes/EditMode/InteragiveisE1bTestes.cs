using Jogo.Core;
using Jogo.Construcao;
using Jogo.Interacao;
using Jogo.Itens;
using Jogo.Sobrevivencia;
using Jogo.Combate;
using NUnit.Framework;
using UnityEngine;
namespace Jogo.Testes
{
    public class InteragiveisE1bTestes
    {
        // Capacidades falsas: nenhuma referência a JogadorControle ou Partida.
        private sealed class Capacidades : ICapacidadesInteracao
        {
            public Inventario Inventario { get; } = new Inventario();
            public float HoraDoDia => 0.3f;
            public bool Ancorada { get; private set; }
            public void Coletar(ItemDefinicao item, int quantidade) => Dar(item.id, quantidade);
            public bool PodeColetar(string id, int quantidade) => true;
            public void AbrirBau(DadosEstacao estacao) { }
            public void RegistrarColetaIlha(string id) { }
            public void Dar(string id, int quantidade) => Inventario.Adicionar(id, quantidade);
            public void Avisar(string texto) { }
            public void DefinirCama(Vector2Int celula, int andar = 0) { }
            public void Dormir() { }
            public void Ancorar(bool ancorada) => Ancorada = ancorada;
        }
        [Test] public void EstacaoPurificaComCapacidadesERetornaFaltaDeRecursos()
        {
            var capacidades = new Capacidades(); var contexto = new ContextoInteracao(capacidades, "gancho");
            var estacao = new DadosEstacao(0, 0, "purificador");
            Assert.That(Estacoes.Interagir(null, estacao, contexto), Is.EqualTo(ResultadoInteracao.FaltamRecursos));
            capacidades.Inventario.Adicionar("copo"); capacidades.Inventario.Adicionar("tabua");
            Assert.That(Estacoes.Interagir(null, estacao, contexto), Is.EqualTo(ResultadoInteracao.Concluida));
            Assert.That(estacao.produzindo, Is.EqualTo("copo_agua"));
            Assert.That(Estacoes.Interagir(null, estacao, contexto), Is.EqualTo(ResultadoInteracao.Indisponivel));
            Estacoes.Atualizar(null, estacao, Balanceamento.Atual.tempoPurificar);
            Assert.That(Estacoes.Interagir(null, estacao, contexto), Is.EqualTo(ResultadoInteracao.Concluida));
            Assert.That(capacidades.Inventario.Quantidade("copo_agua"), Is.EqualTo(1));
            Assert.That(capacidades.Inventario.Quantidade("tabua"), Is.Zero);
        }
        [Test] public void AncoraAlternaPeloContratoDeInteracao()
        {
            var capacidades = new Capacidades(); var contexto = new ContextoInteracao(capacidades, "gancho");
            var estacao = new DadosEstacao(0, 0, "ancora");
            string antes = Estacoes.Rotulo(estacao, capacidades);
            Assert.That(Estacoes.Interagir(null, estacao, contexto), Is.EqualTo(ResultadoInteracao.Concluida));
            Assert.That(capacidades.Ancorada, Is.True);
            Assert.That(Estacoes.Rotulo(estacao, capacidades), Is.Not.EqualTo(antes));
            Estacoes.Interagir(null, estacao, contexto); Assert.That(capacidades.Ancorada, Is.False);
        }
        [TestCase(0f, 50f, TipoDano.Fome)] [TestCase(50f, 0f, TipoDano.Sede)] [TestCase(0f, 0f, TipoDano.Sede)]
        public void NecessidadesZeradasUsamUmaUnicaTaxa(float fome, float sede, TipoDano tipo)
        {
            Dano dano = DanoNecessidades.Calcular(fome, sede, 1.5f, 2f);
            Assert.That(dano.valor, Is.EqualTo(3f)); Assert.That(dano.tipo, Is.EqualTo(tipo));
            var vida = new EstadoVida(100, 2, Faccao.Jogador); int mortes = 0; vida.Morreu += d => mortes++;
            vida.Receber(dano, 0); Assert.That(mortes, Is.EqualTo(1));
        }
        [Test] public void PausaENecessidadesPreenchidasNaoGeramDano()
        {
            Assert.That(DanoNecessidades.Calcular(0, 0, 1.5f, 0).valor, Is.Zero);
            Assert.That(DanoNecessidades.Calcular(1, 1, 1.5f, 1).valor, Is.Zero);
        }
    }
}
