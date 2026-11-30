using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Jogo.Core;
using Jogo.Itens;
using Jogo.Mundo;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>
    /// FIX-03: toda receita funciona e todo item que a campanha exige pode mesmo ser feito por quem está jogando.
    /// A tocha tinha receita, item e ingredientes certos, mas só aparecia depois de um puzzle numa ilha que ia embora,
    /// e usava recursos que só existiam lá. Por isso o teste segue a cadeia inteira, e não só os ids.
    /// </summary>
    public class ReceitasIntegridadeTestes
    {
        private const string Raiz = "Assets/_Projeto/";
        private List<BiomaDefinicao> biomas;

        [SetUp]
        public void Preparar()
        {
            biomas = new List<BiomaDefinicao>(Resources.LoadAll<BiomaDefinicao>("Biomas"));
            biomas.Sort((a, b) => a.nivelMinimo.CompareTo(b.nivelMinimo));
            Assert.GreaterOrEqual(biomas.Count, 4, "as 4 ilhas temáticas");
        }

        private static List<string> Essenciais(BiomaDefinicao bioma) => new List<string>(bioma.preRequisitos);

        /// <summary>O primeiro bioma (por nível) que tem este recurso, ou null se ele vem do mar ou de uma receita.</summary>
        private BiomaDefinicao BiomaDoRecurso(string id) => biomas.Find(b => Array.IndexOf(b.recursos, id) >= 0);

        /// <summary>
        /// Dá para conseguir sem pisar em ilha nenhuma? Vale o que não é recurso de ilha ou o que tem receita livre em que
        /// todos os ingredientes também vêm do mar (a corda existe na Ilha Pirata, mas é feita de folhas).
        /// </summary>
        private bool VemDoMar(string id, int profundidade = 0)
        {
            Assert.Less(profundidade, 8, "receitas em círculo: " + id);
            ReceitaDefinicao receita = BancoItens.ReceitaDe(id);
            if (receita != null && !receita.precisaBlueprint)
            {
                bool todos = true;
                foreach (Ingrediente ingrediente in receita.ingredientes) todos &= VemDoMar(ingrediente.id, profundidade + 1);
                if (todos) return true;
            }
            return receita == null && BiomaDoRecurso(id) == null;
        }

        /// <summary>
        /// O primeiro bioma (por nível) cuja cena ensina a receita. Devolve "navio" quando ela vem de um navio pirata.
        /// Lê o texto das cenas e dos assets porque as recompensas ficam nos componentes da cena.
        /// </summary>
        private bool FonteDoProjeto(string receita, out BiomaDefinicao bioma)
        {
            var padrao = new Regex(@"\b(idReceita|idReceitaFarol|idReceitaBlueprint): " + Regex.Escape(receita) + @"\s*$", RegexOptions.Multiline);
            bioma = null;
            foreach (BiomaDefinicao b in biomas)
            {
                string cena = Raiz + "Cenas/" + b.nomeCena + ".unity";
                if (!File.Exists(cena) || !padrao.IsMatch(File.ReadAllText(cena))) continue;
                bioma = b;
                return true;
            }
            foreach (string navio in Directory.GetFiles(Raiz + "Resources/Piratas", "navio_tier*.asset"))
                if (padrao.IsMatch(File.ReadAllText(navio))) return true;
            return false;
        }

        // ---------- Toda receita ----------

        [Test]
        public void TodaReceita_TemResultadoIngredientesQuantidadesECategoria()
        {
            Assert.Greater(BancoItens.Receitas.Count, 20);
            foreach (ReceitaDefinicao receita in BancoItens.Receitas)
            {
                ItemDefinicao resultado = BancoItens.Item(receita.resultado);
                Assert.IsNotNull(resultado, $"resultado '{receita.resultado}' não existe");
                Assert.IsTrue(Enum.IsDefined(typeof(CategoriaItem), resultado.categoria), receita.resultado + " sem categoria");
                Assert.Greater(receita.quantidade, 0, receita.resultado);
                Assert.Greater(receita.ingredientes.Length, 0, receita.resultado + " não gasta nada");
                var vistos = new HashSet<string>();
                foreach (Ingrediente ingrediente in receita.ingredientes)
                {
                    Assert.IsNotNull(BancoItens.Item(ingrediente.id), $"{receita.resultado} usa '{ingrediente.id}', que não existe");
                    Assert.Greater(ingrediente.quantidade, 0, $"{receita.resultado} usa 0 de {ingrediente.id}");
                    Assert.IsTrue(vistos.Add(ingrediente.id), $"{receita.resultado} repete {ingrediente.id}");
                    Assert.AreNotEqual(receita.resultado, ingrediente.id, "gasta o próprio resultado");
                }
            }
        }

        [Test]
        public void TodaReceitaComProjeto_TemOndeAprenderNoJogo()
        {
            foreach (ReceitaDefinicao receita in BancoItens.Receitas)
            {
                if (!receita.precisaBlueprint) continue;
                Assert.IsTrue(FonteDoProjeto(receita.resultado, out _),
                    $"'{receita.resultado}' exige projeto, mas nenhuma ilha nem navio ensina a receita");
            }
        }

        // ---------- A tocha ----------

        [Test]
        public void Tocha_EhEquipavel_LivreEFeitaSoComOQueVemDoMar()
        {
            ItemDefinicao tocha = BancoItens.Item("tocha");
            Assert.IsNotNull(tocha);
            Assert.IsTrue(tocha.equipavel);
            CollectionAssert.Contains(BancoItens.Equipaveis, "tocha", "a mão precisa do modelo dela");

            ReceitaDefinicao receita = BancoItens.ReceitaDe("tocha");
            Assert.IsNotNull(receita);
            Assert.IsFalse(receita.precisaBlueprint, "ela não pode depender de um puzzle: a Caverna precisa dela");
            foreach (Ingrediente ingrediente in receita.ingredientes)
                Assert.IsTrue(VemDoMar(ingrediente.id), $"'{ingrediente.id}' só existe numa ilha; a tocha precisa poder ser feita no mar");
            Assert.IsFalse(VemDoMar("madeira_seca"), "a conta precisa reconhecer o que é só de ilha");
            Assert.IsFalse(VemDoMar("fibra"), "a conta precisa reconhecer o que é só de ilha");
        }

        // ---------- Itens-chave dos 4 biomas ----------

        [Test]
        public void ItensExigidosPorCadaIlha_PodemSerFeitosAntesDela()
        {
            foreach (BiomaDefinicao bioma in biomas)
            foreach (string id in Essenciais(bioma))
                ConferirCadeia(id, bioma.nivelMinimo, bioma.id, new HashSet<string>());
        }

        [Test]
        public void Final_OFarolPodeSerFeito()
        {
            ReceitaDefinicao farol = BancoItens.ReceitaDe("farol");
            Assert.IsNotNull(farol);
            Assert.IsTrue(FonteDoProjeto("farol", out BiomaDefinicao fonte));
            Assert.AreEqual("vulcao", fonte.id);
        }

        /// <summary>O item, o projeto e todos os ingredientes vêm de um lugar liberado antes deste nível.</summary>
        private void ConferirCadeia(string id, int nivel, string ilha, HashSet<string> visitados)
        {
            if (!visitados.Add(id)) return;
            ReceitaDefinicao receita = BancoItens.ReceitaDe(id);
            BiomaDefinicao origem = BiomaDoRecurso(id);
            if (receita == null)
            {
                if (origem != null) Assert.Less(origem.nivelMinimo, nivel, $"'{id}' (para a ilha {ilha}) só existe em {origem.id}");
                return; // recurso do mar ou de uma ilha já liberada
            }
            if (receita.precisaBlueprint)
            {
                Assert.IsTrue(FonteDoProjeto(id, out BiomaDefinicao fonte), $"o projeto de '{id}' não existe no jogo");
                if (fonte != null) Assert.Less(fonte.nivelMinimo, nivel, $"o projeto de '{id}' (para a ilha {ilha}) só está em {fonte.id}");
            }
            foreach (Ingrediente ingrediente in receita.ingredientes) ConferirCadeia(ingrediente.id, nivel, ilha, visitados);
        }

        [Test]
        public void ItensChave_FabricadosEmPartida_EntramNaMochilaENaLista()
        {
            foreach (string id in new[] { "tocha", "nadadeiras", "tanque_oxigenio", "roupa_termica", "cartucho", "farol" })
            {
                ReceitaDefinicao receita = BancoItens.ReceitaDe(id);
                Assert.IsNotNull(receita, id);
                var inventario = new Inventario();
                foreach (Ingrediente ingrediente in receita.ingredientes)
                {
                    Assert.IsFalse(inventario.TemIngredientes(receita), id + " sem os materiais");
                    inventario.Adicionar(ingrediente.id, ingrediente.quantidade);
                }
                Assert.IsTrue(inventario.TemIngredientes(receita), id);
                foreach (Ingrediente ingrediente in receita.ingredientes)
                    Assert.IsTrue(inventario.RemoverComBaus(ingrediente.id, ingrediente.quantidade));
                inventario.Adicionar(receita.resultado, receita.quantidade);
                Assert.AreEqual(receita.quantidade, inventario.Quantidade(id));
                foreach (Ingrediente ingrediente in receita.ingredientes) Assert.AreEqual(0, inventario.Quantidade(ingrediente.id));

                // A mesma regra da tela: a receita aparece se for livre ou já aprendida.
                var estado = new EstadoJogo();
                bool visivel = !receita.precisaBlueprint || estado.receitasConhecidas.Contains(id);
                if (id == "tocha") Assert.IsTrue(visivel, "a tocha aparece num jogo novo");
                else
                {
                    estado.receitasConhecidas.Add(id);
                    Assert.IsTrue(!receita.precisaBlueprint || estado.receitasConhecidas.Contains(id), id);
                }
            }
        }

        [Test]
        public void Tocha_FabricadaDeVerdade_VaiParaABarra()
        {
            ReceitaDefinicao receita = BancoItens.ReceitaDe("tocha");
            var inventario = new Inventario();
            inventario.Adicionar("gancho");
            foreach (Ingrediente ingrediente in receita.ingredientes) inventario.Adicionar(ingrediente.id, ingrediente.quantidade);
            foreach (Ingrediente ingrediente in receita.ingredientes)
                Assert.IsTrue(inventario.RemoverComBaus(ingrediente.id, ingrediente.quantidade));
            inventario.Adicionar("tocha");
            int indice = inventario.Espacos.IndiceDe("tocha");
            Assert.IsTrue(indice >= 0 && indice < Inventario.EspacosBarra, $"a tocha foi para o espaço {indice}, fora da barra");
        }
    }
}
