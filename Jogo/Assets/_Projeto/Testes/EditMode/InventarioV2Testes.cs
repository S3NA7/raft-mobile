using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;
using Jogo.Qualidade;
using NUnit.Framework;

namespace Jogo.Testes
{
    /// <summary>V1-03: barra, mochila, pilhas com limite, durabilidade, bolsa-chave, sobras e baús.</summary>
    public class InventarioV2Testes
    {
        private static RegraItem Regras(string id)
        {
            switch (id)
            {
                case "gancho": return new RegraItem(1, barra: true, fixo: true);
                case "lanca": return new RegraItem(1, usos: 4, barra: true);
                case "pedra_lua": return new RegraItem(3, chave: true);
                case "comida": return new RegraItem(20);
                default: return new RegraItem(30);
            }
        }

        private static Inventario Novo() => new Inventario(Regras);

        private static RecipienteItens Bau(int espacos = 12) => new RecipienteItens(new List<EspacoItem>(), espacos, Regras);

        private static void Encher(Inventario inventario)
        {
            for (int i = 0; i < Inventario.EspacosBarra + Inventario.EspacosMochila; i++)
                Assert.AreEqual(0, inventario.TentarAdicionar("recurso" + i, 30));
            Assert.AreEqual(0, inventario.Espacos.EspacosLivres);
        }

        // ---------- Pilhas e espaços ----------

        [Test]
        public void Pilha_PassaDoLimite_UsaOutroEspaco()
        {
            Inventario inventario = Novo();
            Assert.AreEqual(0, inventario.TentarAdicionar("tabua", 70));
            Assert.AreEqual(70, inventario.Quantidade("tabua"));
            Assert.AreEqual(30, inventario.Espacos.Espaco(8).quantidade, "recurso começa na mochila, não na barra");
            Assert.AreEqual(30, inventario.Espacos.Espaco(9).quantidade);
            Assert.AreEqual(10, inventario.Espacos.Espaco(10).quantidade);
        }

        [Test]
        public void Ferramenta_VaiParaABarra()
        {
            Inventario inventario = Novo();
            inventario.Adicionar("gancho");
            inventario.Adicionar("lanca");
            Assert.AreEqual("gancho", inventario.Espacos.Espaco(0).id);
            Assert.AreEqual("lanca", inventario.Espacos.Espaco(1).id);
        }

        [Test]
        public void MochilaCheia_ColetaDevolveOQueNaoCoube()
        {
            Inventario inventario = Novo();
            Encher(inventario);
            Assert.AreEqual(5, inventario.TentarAdicionar("tabua", 5), "nada coube");
            Assert.AreEqual(0, inventario.Quantidade("tabua"));
            Assert.AreEqual(0, inventario.Sobras.Count, "coleta do mundo não vai para as sobras");
            Assert.AreEqual(0, inventario.CabeQuantos("tabua"));

            inventario.Remover("recurso20", 12);
            Assert.AreEqual(12, inventario.CabeQuantos("recurso20"));
            Assert.AreEqual(3, inventario.TentarAdicionar("recurso20", 15), "completa a pilha e devolve o resto");
        }

        [Test]
        public void MochilaCheia_RecompensaEsperaNasSobrasEEntraSozinha()
        {
            Inventario inventario = Novo();
            Encher(inventario);
            Assert.AreEqual(40, inventario.Adicionar("ouro", 40));
            Assert.AreEqual(40, inventario.Quantidade("ouro"), "a sobra conta como do jogador");

            Assert.IsTrue(inventario.Remover("recurso15", 30));
            Assert.AreEqual(40, inventario.Quantidade("ouro"), "abriu 1 espaço: 30 entram e 10 continuam esperando");
            Assert.AreEqual(1, inventario.Sobras.Count);
            Assert.AreEqual(10, inventario.Sobras[0].quantidade);

            Assert.IsTrue(inventario.Remover("ouro", 10));
            Assert.AreEqual(0, inventario.Sobras.Count, "gasta primeiro as sobras");
            Assert.AreEqual(30, inventario.Quantidade("ouro"));
        }

        [Test]
        public void ItemChave_NuncaDisputaEspaco()
        {
            Inventario inventario = Novo();
            Encher(inventario);
            Assert.AreEqual(0, inventario.TentarAdicionar("pedra_lua", 50));
            Assert.AreEqual(50, inventario.Quantidade("pedra_lua"));
            Assert.IsTrue(inventario.Remover("pedra_lua", 50));
            Assert.AreEqual(0, inventario.BolsaChave.Count);
        }

        [Test]
        public void Ampliar_CriaEspacosAteOMaximoENuncaDiminui()
        {
            Inventario inventario = Novo();
            inventario.Ampliar(4);
            Assert.AreEqual(32, inventario.Espacos.Capacidade);
            inventario.Ampliar(99);
            Assert.AreEqual(36, inventario.Espacos.Capacidade, "barra 8 + mochila 28");
            inventario.Ampliar(0);
            Assert.AreEqual(36, inventario.Espacos.Capacidade);
        }

        [Test]
        public void Mover_JuntaTrocaEOcupa()
        {
            RecipienteItens r = Bau();
            r.Adicionar("tabua", 45);              // 0: 30, 1: 15
            Assert.IsTrue(r.Mover(1, 5));
            Assert.AreEqual(15, r.Espaco(5).quantidade, "ocupa o vazio");
            Assert.IsTrue(r.RemoverDoEspaco(0, 10).quantidade == 10);
            Assert.IsTrue(r.Mover(5, 0));
            Assert.AreEqual(30, r.Espaco(0).quantidade, "junta até o limite");
            Assert.AreEqual(5, r.Espaco(5).quantidade, "e o resto fica");
            r.Adicionar("pedra", 7);               // vai para o espaço 1
            Assert.IsTrue(r.Mover(1, 0));
            Assert.AreEqual("pedra", r.Espaco(0).id, "itens diferentes trocam de lugar");
            Assert.AreEqual("tabua", r.Espaco(1).id);
            Assert.AreEqual(35, r.Quantidade("tabua"));
            Assert.IsFalse(r.Mover(3, 4), "espaço vazio não move");
            Assert.IsFalse(r.Mover(0, 99));
        }

        [Test]
        public void Ordenar_JuntaPilhasEDeixaABarraQuieta()
        {
            Inventario inventario = Novo();
            inventario.Adicionar("gancho");
            RecipienteItens r = inventario.Espacos;
            inventario.TentarAdicionar("pedra", 5);
            inventario.TentarAdicionar("corda", 25);
            r.Mover(8, 20);
            inventario.TentarAdicionar("tabua", 1);
            r.Ordenar((a, b) => string.CompareOrdinal(a.id, b.id), Inventario.EspacosBarra);
            Assert.AreEqual("gancho", r.Espaco(0).id);
            Assert.AreEqual("corda", r.Espaco(8).id);
            Assert.AreEqual("pedra", r.Espaco(9).id);
            Assert.AreEqual("tabua", r.Espaco(10).id);
            Assert.IsTrue(r.Espaco(11).Vazio);
        }

        // ---------- Durabilidade ----------

        [Test]
        public void Durabilidade_QuebraExatamenteNoUltimoUso()
        {
            foreach (int usos in new[] { 1, 3, 7, 50, 160 })
            {
                var r = new RecipienteItens(new List<EspacoItem>(), 1, id => new RegraItem(1, usos: usos));
                r.Adicionar("arma", 1);
                for (int i = 1; i < usos; i++)
                {
                    Assert.IsFalse(r.GastarUso(0, out float restante), $"uso {i} de {usos}");
                    Assert.Greater(restante, 0f);
                }
                Assert.IsTrue(r.GastarUso(0, out float fim), $"quebra no uso {usos}");
                Assert.AreEqual(0f, fim);
                Assert.IsTrue(r.Espaco(0).Vazio);
            }
        }

        [Test]
        public void Durabilidade_GastaAMaisUsadaESemUsosNaoGasta()
        {
            Inventario inventario = Novo();
            inventario.TentarAdicionar("lanca", 1);
            inventario.TentarAdicionar("lanca", 1, 0.5f);
            Assert.IsFalse(inventario.GastarUso("lanca", out float restante));
            Assert.AreEqual(0.25f, restante, 0.001f);
            Assert.AreEqual(1f, inventario.Espacos.Espaco(0).durabilidade, "a nova continua nova");
            Assert.IsTrue(inventario.GastarUso("lanca", out _), "a gasta quebra");
            Assert.AreEqual(1, inventario.Quantidade("lanca"));

            inventario.TentarAdicionar("tabua", 1);
            Assert.IsFalse(inventario.GastarUso("tabua", out restante));
            Assert.AreEqual(1f, restante);
        }

        [Test]
        public void FerramentaGasta_NaoPerdeNemGanhaDurabilidadeAoIrParaOBau()
        {
            Inventario inventario = Novo();
            inventario.TentarAdicionar("lanca", 1, 0.5f);
            RecipienteItens bau = Bau();
            Assert.AreEqual(1, TransferenciaItens.MoverPilha(inventario.Espacos, 0, bau));
            Assert.AreEqual(0.5f, bau.Espaco(0).durabilidade);
            Assert.AreEqual(1, TransferenciaItens.MoverPilha(bau, 0, inventario.Espacos));
            Assert.AreEqual(0.5f, inventario.Espacos.Espaco(0).durabilidade);
        }

        // ---------- Baús ----------

        [Test]
        public void GuardarIguais_SoPassaOQueOBauJaTem_ESemABarra()
        {
            Inventario inventario = Novo();
            inventario.TentarAdicionar("tabua", 40);
            inventario.TentarAdicionar("pedra", 5);
            Assert.IsTrue(inventario.Espacos.Mover(9, 0)); // 10 tábuas na barra
            RecipienteItens bau = Bau();
            bau.Adicionar("tabua", 1);

            Assert.AreEqual(30, TransferenciaItens.GuardarIguais(inventario.Espacos, bau, Inventario.EspacosBarra));
            Assert.AreEqual(31, bau.Quantidade("tabua"));
            Assert.AreEqual(10, inventario.Quantidade("tabua"), "a barra não entra");
            Assert.AreEqual(5, inventario.Quantidade("pedra"));
        }

        [Test]
        public void PegarTudo_ComPoucoEspaco_DeixaOResto_NadaSePerde()
        {
            Inventario inventario = Novo();
            Encher(inventario);
            inventario.Remover("recurso10", 30);
            RecipienteItens bau = Bau();
            bau.Adicionar("pedra", 50);
            Assert.AreEqual(30, TransferenciaItens.PegarTudo(bau, inventario.Espacos, Inventario.EspacosBarra));
            Assert.AreEqual(20, bau.Quantidade("pedra"));
            Assert.AreEqual(30, inventario.Quantidade("pedra"));
        }

        [Test]
        public void Gancho_NaoSaiDaMochila()
        {
            Inventario inventario = Novo();
            inventario.Adicionar("gancho");
            RecipienteItens bau = Bau();
            bau.Adicionar("gancho", 1);
            Assert.AreEqual(0, TransferenciaItens.MoverPilha(inventario.Espacos, 0, bau));
            Assert.AreEqual(0, TransferenciaItens.GuardarIguais(inventario.Espacos, bau));
            Assert.AreEqual(1, inventario.Quantidade("gancho"));
        }

        [Test]
        public void Fabricar_UsaAMochilaEDepoisOsBausProximos()
        {
            Inventario inventario = Novo();
            inventario.TentarAdicionar("tabua", 3);
            RecipienteItens perto = Bau(), outro = Bau();
            perto.Adicionar("tabua", 2);
            outro.Adicionar("tabua", 10);
            int avisos = 0;
            inventario.Mudou += () => avisos++;

            var lista = new List<RecipienteItens> { perto, outro };
            inventario.DefinirBausProximos(lista);
            inventario.DefinirBausProximos(lista);
            Assert.AreEqual(1, avisos, "a mesma lista não avisa de novo");
            Assert.AreEqual(15, inventario.QuantidadeComBaus("tabua"));
            Assert.AreEqual(3, inventario.Quantidade("tabua"));

            Assert.IsFalse(inventario.RemoverComBaus("tabua", 16), "tudo ou nada");
            Assert.AreEqual(15, inventario.QuantidadeComBaus("tabua"));
            Assert.IsTrue(inventario.RemoverComBaus("tabua", 7));
            Assert.AreEqual(0, inventario.Quantidade("tabua"));
            Assert.AreEqual(0, perto.Quantidade("tabua"));
            Assert.AreEqual(8, outro.Quantidade("tabua"));

            inventario.DefinirBausProximos(null);
            Assert.AreEqual(0, inventario.QuantidadeComBaus("tabua"), "longe do baú, não conta");
            int antes = avisos;
            outro.Adicionar("tabua", 1);
            Assert.AreEqual(antes, avisos, "baú longe não avisa a mochila");
        }

        [Test]
        public void Transferir100Pilhas_AvisaSoOsEspacosQueMudaram()
        {
            RecipienteItens a = Bau(100), b = Bau(100);
            for (int i = 0; i < 100; i++) a.Adicionar("item" + i, 30);
            int avisos = 0;
            a.EspacoMudou += _ => avisos++;
            b.EspacoMudou += _ => avisos++;
            Assert.AreEqual(3000, TransferenciaItens.PegarTudo(a, b));
            Assert.AreEqual(200, avisos, "1 aviso em cada lado por pilha");
            Assert.AreEqual(100, a.EspacosLivres);
        }

        [Test]
        public void MoverDiretoParaOBau_AvisaATelaDeReceitas()
        {
            Inventario inventario = Novo();
            inventario.TentarAdicionar("tabua", 10);
            RecipienteItens bau = Bau();
            int avisos = 0;
            inventario.Mudou += () => avisos++;
            TransferenciaItens.MoverPilha(inventario.Espacos, 8, bau);
            Assert.Greater(avisos, 0, "a quantidade de tábuas mudou");
            avisos = 0;
            inventario.TentarAdicionar("tabua", 70);
            Assert.AreEqual(1, avisos, "uma operação da mochila avisa uma vez só");
        }

        [Test]
        public void Ordenar_NaoCriaLixoDepoisDaPrimeiraVez()
        {
            RecipienteItens bau = Bau(24);
            for (int i = 0; i < 12; i++) bau.Adicionar("item" + (11 - i), 10);
            System.Comparison<EspacoItem> crescente = (a, b) => string.CompareOrdinal(a.id, b.id);
            System.Comparison<EspacoItem> decrescente = (a, b) => string.CompareOrdinal(b.id, a.id);
            bau.Ordenar(crescente); // aquece
            bau.Ordenar(decrescente);
            int alocacoes = ContadorLixo.Alocacoes(() =>
            {
                bau.Ordenar(crescente);
                bau.Ordenar(decrescente);
            });
            Assert.AreEqual("item9", bau.Espaco(0).id, "ordenou de verdade");
            Assert.AreEqual(0, alocacoes);
        }

        [Test]
        public void Transferir100Pilhas_NaoCriaLixo()
        {
            RecipienteItens a = Bau(100), b = Bau(100);
            for (int i = 0; i < 100; i++) a.Adicionar("item" + i, 30);
            TransferenciaItens.PegarTudo(a, b); // aquece
            TransferenciaItens.PegarTudo(b, a);
            int foram = 0;
            int alocacoes = ContadorLixo.Alocacoes(() => foram = TransferenciaItens.PegarTudo(a, b));
            Assert.AreEqual(3000, foram);
            Assert.AreEqual(0, alocacoes, "transferir 100 pilhas não pode criar lixo");
        }

        [Test]
        public void ListaDoSaveEstragada_ViraEspacosValidos()
        {
            var lista = new List<EspacoItem>
            {
                new EspacoItem("tabua", -3), new EspacoItem("", 5), new EspacoItem("lanca", 1, 0f),
                new EspacoItem("lanca", 1, 9f), new EspacoItem(null, 2),
            };
            var r = new RecipienteItens(lista, 8, Regras);
            Assert.AreEqual(8, r.Capacidade);
            Assert.IsTrue(r.Espaco(0).Vazio);
            Assert.IsTrue(r.Espaco(1).Vazio);
            Assert.AreEqual(1f, r.Espaco(2).durabilidade, "sem o campo, a ferramenta vale como nova");
            Assert.AreEqual(1f, r.Espaco(3).durabilidade);
            Assert.AreEqual(2, r.Quantidade("lanca"));
        }

        // ---------- Regras dos itens de verdade ----------

        [Test]
        public void RegrasDoBanco_SeguemOPlano()
        {
            Assert.AreEqual(30, RegrasItens.DoBanco("tabua").pilhaMaxima);
            Assert.AreEqual(20, RegrasItens.DoBanco("batata").pilhaMaxima);
            Assert.AreEqual(1, RegrasItens.DoBanco("lanca").pilhaMaxima);
            Assert.AreEqual(3, RegrasItens.DoBanco("kit_reviver").pilhaMaxima, "vale o menor: o do item");
            Assert.IsTrue(RegrasItens.DoBanco("gancho").fixo);
            Assert.AreEqual(0, RegrasItens.DoBanco("gancho").usos, "a ferramenta inicial nunca quebra");
            Assert.AreEqual(30, RegrasItens.DoBanco("item_que_nao_existe").pilhaMaxima);
            Assert.IsTrue(RegrasItens.DoBanco("blueprint_tocha").chave);
            foreach (string id in new[]
                     {
                         "diario_capitao", "engrenagem_grande", "engrenagem_pequena", "nucleo_farol", "pedaco_mapa_a",
                         "pedaco_mapa_b", "pedaco_mapa_c", "pedra_lua", "pedra_onda", "pedra_sol",
                     })
                Assert.IsTrue(RegrasItens.DoBanco(id).chave, id + " é de puzzle ou da campanha: não pode travar por falta de espaço");
            foreach (string id in new[] { "lanca", "vara", "espada_sucata", "arco", "besta" })
            {
                Assert.Greater(RegrasItens.DoBanco(id).usos, 0, id + " gasta com o uso");
                Assert.IsNotNull(BancoItens.ReceitaDe(id), id + " quebra, então precisa poder ser feita de novo");
            }
            Assert.AreEqual(0, RegrasItens.DoBanco("pa").usos, "só existe uma, e o baú enterrado da Savana precisa dela");
        }
    }
}
