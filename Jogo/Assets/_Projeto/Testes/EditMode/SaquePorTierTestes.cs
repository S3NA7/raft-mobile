using System.Collections.Generic;
using System.Reflection;
using Jogo.Core;
using Jogo.Eventos;
using Jogo.Inimigos.Piratas;
using Jogo.Itens;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    public class SaquePorTierTestes
    {
        [Test]
        public void Tabelas_Tier1TemSuprimentos_Tier2TemMateriaisAvancados()
        {
            EntradaLoot[] t1 = LogicaLootNavio.CriarTabelaPadraoTier1();
            EntradaLoot[] t2 = LogicaLootNavio.CriarTabelaPadraoTier2();
            CollectionAssert.AreNotEqual(t1, t2);
            foreach (string id in new[] { "peixe_assado", "copo_agua", "corda", "tabua", "bala_canhao" })
                Assert.IsTrue(Contem(t1, id), id);
            foreach (string id in new[] { "sucata_rara", "peca_motor", "polvora", "minerio_ferro", "blueprint_besta" })
            {
                Assert.IsFalse(Contem(t1, id), "T1: " + id);
                Assert.IsTrue(Contem(t2, id), "T2: " + id);
            }
        }

        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(1, true)]
        [TestCase(2, true)]
        public void DuzentasSementes_MediaDeCartuchosPorNavioAteUmEMeio(int tier, bool usarAsset)
        {
            EntradaLoot[] tabela = Tabela(tier, usarAsset);
            GameObject prefab = Resources.Load<GameObject>("Piratas/NavioPirata_T" + tier);
            Assert.IsNotNull(prefab);
            ContainerSaqueNavio[] containers = prefab.GetComponentsInChildren<ContainerSaqueNavio>(true);
            Assert.AreEqual(tier == 1 ? 3 : 4, containers.Length, "Reavaliar economia se mudar o número de containers");
            MethodInfo hash = typeof(NavioPirata).GetMethod("HashEstavel", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(hash);
            var sementesContainers = new int[containers.Length];
            for (int i = 0; i < containers.Length; i++)
                sementesContainers[i] = unchecked((int)hash.Invoke(null, new object[] { containers[i].IdContainer }) * 73856093);

            var itens = new List<PilhaItem>(10);
            int total = 0;
            for (int semente = 1; semente <= 200; semente++)
            {
                for (int i = 0; i < containers.Length; i++)
                {
                    LogicaLootNavio.RolarContainer(tabela, tier == 1 ? 6 : 11, semente ^ sementesContainers[i],
                        false, true, LogicaLootNavio.IdReceitaCanhao, 0f, null, itens);
                    int cartuchos = Quantidade(itens, "cartucho");
                    Assert.LessOrEqual(cartuchos, 1, "No máximo um cartucho por container");
                    total += cartuchos;
                }
            }
            double media = total / 200d;
            TestContext.WriteLine($"M6-02: T{tier}, asset={usarAsset}, 200 navios, {containers.Length} containers, {total} cartuchos, média={media:F3}");
            Assert.That(media, Is.InRange(0.5d, 1.5d), "Escasso, mas ainda encontrado no saque");
        }

        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(1, true)]
        [TestCase(2, true)]
        public void Tabelas_TodosOsItensExistemEAsEntradasSaoValidas(int tier, bool usarAsset)
        {
            var encontrados = new HashSet<string>();
            foreach (EntradaLoot entrada in Tabela(tier, usarAsset))
            {
                Assert.IsTrue(encontrados.Add(entrada.item), "Item duplicado: " + entrada.item);
                Assert.IsNotNull(Resources.Load<ItemDefinicao>("Itens/" + entrada.item), entrada.item);
                Assert.GreaterOrEqual(entrada.minimo, 1);
                Assert.GreaterOrEqual(entrada.maximo, entrada.minimo);
                Assert.That(entrada.chance, Is.InRange(0f, 1f));
                Assert.LessOrEqual(entrada.nivelMinimo, tier == 1 ? 6 : 11);
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        public void DefinicoesCarregadasEPadroes_UsamTabelaDoSeuTier(int tier)
        {
            var def = ScriptableObject.CreateInstance<NavioPirataDefinicao>();
            try
            {
                if (tier == 1) def.AplicarPadraoTier1();
                else def.AplicarPadraoTier2();
                CollectionAssert.AreEqual(Tabela(tier, false), def.tabelaLoot);
                CollectionAssert.AreEqual(Tabela(tier, false), Tabela(tier, true), "Asset antigo precisa receber a tabela M6-02");
                Assert.AreEqual(LogicaLootNavio.IdReceitaCanhao, def.idReceitaBlueprint);
            }
            finally { Object.DestroyImmediate(def); }
        }

        [Test]
        public void AtualizacaoDeTabelaLegada_PreservaTabelaPersonalizada()
        {
            var def = ScriptableObject.CreateInstance<NavioPirataDefinicao>();
            try
            {
                def.tier = 2;
                def.tabelaLoot = new[] { new EntradaLoot("tabua", 8, 8, 1f) };
                EntradaLoot[] personalizada = def.tabelaLoot;
                typeof(NavioPirataDefinicao).GetMethod("OnEnable", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(def, null);
                Assert.AreSame(personalizada, def.tabelaLoot);
            }
            finally { Object.DestroyImmediate(def); }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void Avioes_PreservamKit_EEscalamSuprimentosEBonus(int tier)
        {
            var itens = new List<PilhaItem> { new PilhaItem("tabua", 99) };
            MethodInfo montar = typeof(DiretorEncontros).GetMethod("MontarLoot", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(montar);
            montar.Invoke(null, new object[] { tier, itens });
            Assert.AreEqual(0, Quantidade(itens, "tabua"), "Limpa o saque anterior");
            Assert.AreEqual(tier == 3 ? 2 : 1, Quantidade(itens, "kit_reviver"));
            Assert.AreEqual(tier == 3 ? 4 : 2, Quantidade(itens, "copo_agua"));
            Assert.AreEqual(tier == 3 ? 0 : 2, Quantidade(itens, "peixe_assado"));
            Assert.AreEqual(tier == 3 ? 2 : 0, Quantidade(itens, "carne_tubarao_assada"));
            Assert.AreEqual(tier >= 2 ? 1 : 0, Quantidade(itens, "cartucho"));
            Assert.AreEqual(tier >= 2 ? 1 : 0, Quantidade(itens, "peca_motor"));
            Assert.AreEqual(tier == 3 ? 1 : 0, Quantidade(itens, "sucata_rara"));
            foreach (PilhaItem item in itens)
                Assert.IsNotNull(Resources.Load<ItemDefinicao>("Itens/" + item.id), item.id);
        }

        private static EntradaLoot[] Tabela(int tier, bool usarAsset)
        {
            if (!usarAsset) return tier == 1 ? LogicaLootNavio.CriarTabelaPadraoTier1() : LogicaLootNavio.CriarTabelaPadraoTier2();
            NavioPirataDefinicao def = Resources.Load<NavioPirataDefinicao>("Piratas/navio_tier" + tier);
            Assert.IsNotNull(def);
            return def.tabelaLoot;
        }

        private static bool Contem(EntradaLoot[] tabela, string id)
        {
            foreach (EntradaLoot entrada in tabela) if (entrada.item == id) return true;
            return false;
        }

        private static int Quantidade(List<PilhaItem> itens, string id)
        {
            int total = 0;
            foreach (PilhaItem item in itens) if (item.id == id) total += item.quantidade;
            return total;
        }
    }
}
