using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;
using NUnit.Framework;

namespace Jogo.Testes
{
    /// <summary>Testes do inventário (Itens/Inventario.cs).</summary>
    public class InventarioTestes
    {
        [Test]
        public void Adicionar_SomaNaMesmaPilha()
        {
            var inventario = new Inventario();
            inventario.Adicionar("tabua", 2);
            inventario.Adicionar("tabua", 3);
            Assert.AreEqual(5, inventario.Quantidade("tabua"));
        }

        [Test]
        public void Adicionar_IgnoraIdVazioEQuantidadeZeroOuNegativa()
        {
            var inventario = new Inventario();
            inventario.Adicionar("", 3);
            inventario.Adicionar(null, 3);
            inventario.Adicionar("tabua", 0);
            inventario.Adicionar("tabua", -2);
            Assert.AreEqual(0, inventario.ParaSalvar().Count);
        }

        [Test]
        public void Remover_MaisDoQueTem_FalhaENaoMuda()
        {
            var inventario = new Inventario();
            inventario.Adicionar("corda", 2);
            Assert.IsFalse(inventario.Remover("corda", 3));
            Assert.AreEqual(2, inventario.Quantidade("corda"));
        }

        [Test]
        public void Remover_Tudo_TiraOItemDaLista()
        {
            var inventario = new Inventario();
            inventario.Adicionar("corda", 2);
            Assert.IsTrue(inventario.Remover("corda", 2));
            Assert.AreEqual(0, inventario.Quantidade("corda"));
            Assert.IsFalse(inventario.Tem("corda"));
            Assert.AreEqual(0, inventario.ParaSalvar().Count);
        }

        [Test]
        public void Mudou_AvisaAoAdicionarERemover()
        {
            var inventario = new Inventario();
            int avisos = 0;
            inventario.Mudou += () => avisos++;
            inventario.Adicionar("folha", 1);
            inventario.Remover("folha", 1);
            inventario.Remover("folha", 1); // não tem: não avisa
            Assert.AreEqual(2, avisos);
        }

        [Test]
        public void ParaSalvarECarregar_IdaEVolta()
        {
            var original = new Inventario();
            original.Adicionar("tabua", 7);
            original.Adicionar("plastico", 3);
            List<PilhaItem> salvo = original.ParaSalvar();

            var carregado = new Inventario();
            carregado.Adicionar("lixo", 9); // Carregar substitui tudo
            carregado.Carregar(salvo);

            Assert.AreEqual(7, carregado.Quantidade("tabua"));
            Assert.AreEqual(3, carregado.Quantidade("plastico"));
            Assert.AreEqual(0, carregado.Quantidade("lixo"));
        }

        [Test]
        public void Carregar_ListaNula_DeixaVazio()
        {
            var inventario = new Inventario();
            inventario.Adicionar("tabua", 1);
            inventario.Carregar(null);
            Assert.AreEqual(0, inventario.ParaSalvar().Count);
        }
    }
}
