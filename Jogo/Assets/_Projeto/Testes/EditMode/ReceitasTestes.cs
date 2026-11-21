using System.Collections.Generic;
using Jogo.Itens;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>Testes das receitas padrão (Itens/BancoItens.cs) e do TemIngredientes.</summary>
    public class ReceitasTestes
    {
        private List<ItemDefinicao> itens;
        private List<ReceitaDefinicao> receitas;

        [SetUp]
        public void Preparar()
        {
            itens = BancoItens.CriarItensPadrao();
            receitas = BancoItens.CriarReceitasPadrao();
        }

        [TearDown]
        public void Limpar()
        {
            foreach (ItemDefinicao item in itens) Object.DestroyImmediate(item);
            foreach (ReceitaDefinicao receita in receitas) Object.DestroyImmediate(receita);
        }

        private bool ItemExiste(string id) => itens.Exists(i => i.id == id);

        [Test]
        public void TodaReceita_UsaEProduzItensQueExistem()
        {
            foreach (ReceitaDefinicao receita in receitas)
            {
                Assert.IsTrue(ItemExiste(receita.resultado), $"O resultado '{receita.resultado}' não existe nos itens.");
                foreach (Ingrediente ingrediente in receita.ingredientes)
                {
                    Assert.IsTrue(ItemExiste(ingrediente.id), $"A receita de '{receita.resultado}' usa '{ingrediente.id}', que não existe.");
                }
            }
        }

        [Test]
        public void TodaReceita_TemQuantidadesPositivasEIngredientes()
        {
            foreach (ReceitaDefinicao receita in receitas)
            {
                Assert.Greater(receita.quantidade, 0, $"Receita de '{receita.resultado}' produz 0.");
                Assert.Greater(receita.ingredientes.Length, 0, $"Receita de '{receita.resultado}' sem ingredientes.");
                foreach (Ingrediente ingrediente in receita.ingredientes)
                {
                    Assert.Greater(ingrediente.quantidade, 0, $"Receita de '{receita.resultado}' pede 0 de '{ingrediente.id}'.");
                }
            }
        }

        [Test]
        public void NenhumaReceita_UsaOProprioResultado()
        {
            foreach (ReceitaDefinicao receita in receitas)
            {
                foreach (Ingrediente ingrediente in receita.ingredientes)
                {
                    Assert.AreNotEqual(receita.resultado, ingrediente.id, $"A receita de '{receita.resultado}' usa ela mesma.");
                }
            }
        }

        [Test]
        public void CadaItem_TemNoMaximoUmaReceita()
        {
            var vistos = new HashSet<string>();
            foreach (ReceitaDefinicao receita in receitas)
            {
                Assert.IsTrue(vistos.Add(receita.resultado), $"Duas receitas produzem '{receita.resultado}'.");
            }
        }

        [Test]
        public void TemIngredientes_SoComTudoNaQuantidadeCerta()
        {
            ReceitaDefinicao lanca = receitas.Find(r => r.resultado == "lanca");
            Assert.IsNotNull(lanca, "Falta a receita da lança.");

            var inventario = new Inventario();
            foreach (Ingrediente ingrediente in lanca.ingredientes) inventario.Adicionar(ingrediente.id, ingrediente.quantidade - 1);
            Assert.IsFalse(inventario.TemIngredientes(lanca), "Com um a menos de cada, não pode fabricar.");

            foreach (Ingrediente ingrediente in lanca.ingredientes) inventario.Adicionar(ingrediente.id, 1);
            Assert.IsTrue(inventario.TemIngredientes(lanca), "Com tudo certinho, pode fabricar.");
        }
    }
}
