using System;
using System.Collections.Generic;
using System.IO;
using Jogo.Core;
using Jogo.Itens;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>
    /// V1-04: saves antigos abrem no v4 sem perder nada. Em Dados/Saves, o "v1-real" foi gravado pelo jogo neste PC
    /// (21/11/2026); os "v3-...-montado" não vieram de uma partida: foram montados com os campos exatos do v3. O save
    /// v3 real do celular do Arthur é conferido no portão da fase 1.
    /// </summary>
    public class MigracaoSaveV4Testes
    {
        private const string PastaSaves = "Assets/_Projeto/Testes/EditMode/Dados/Saves/";
        private string pasta;
        private ArmazemSave armazem;

        [SetUp]
        public void Preparar()
        {
            pasta = Path.Combine(Path.GetTempPath(), "jogo-testes-save4-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(pasta);
            armazem = new ArmazemSave(pasta);
        }

        [TearDown]
        public void Limpar()
        {
            if (Directory.Exists(pasta)) Directory.Delete(pasta, true);
        }

        /// <summary>Só os campos que mudaram de lugar, lidos do arquivo v3 antes da migração.</summary>
        private static Dictionary<string, int> ItensDoV3(string json)
        {
            var total = new Dictionary<string, int>();
            foreach (PilhaItem p in JsonUtility.FromJson<EstadoJogo>(json).inventario) total[p.id] = p.quantidade;
            return total;
        }

        private static void Somar(Dictionary<string, int> total, string id, int quantidade)
        {
            total.TryGetValue(id, out int antes);
            total[id] = antes + quantidade;
        }

        [TestCase("v1-real-pc-2026-11-21.json", 1)]
        [TestCase("v3-inicio-montado.json", 3)]
        [TestCase("v3-meio-montado.json", 3)]
        [TestCase("v3-fim-montado.json", 3)]
        public void SaveAntigo_AbreNoV4_SemPerderNada(string arquivo, int versao)
        {
            string json = File.ReadAllText(PastaSaves + arquivo);
            StringAssert.Contains("\"versao\":" + versao, json);
            EstadoJogo antigo = JsonUtility.FromJson<EstadoJogo>(json);
            Dictionary<string, int> itensAntes = ItensDoV3(json);
            int paredesAntes = antigo.jangada.paredes.Count, estacoesAntes = antigo.jangada.estacoes.Count;
            File.WriteAllText(armazem.Caminho(1), json);

            ResultadoCarregar resultado = armazem.Carregar(1);
            Assert.AreEqual(SituacaoSave.Ok, resultado.situacao);
            Assert.IsTrue(resultado.podeSalvar);
            EstadoJogo e = resultado.estado;
            Assert.AreEqual(4, e.versao);

            // Nada do que já existia muda.
            Assert.AreEqual(antigo.tempoDeJogo, e.tempoDeJogo);
            Assert.AreEqual(antigo.vida, e.vida);
            Assert.AreEqual(antigo.fome, e.fome);
            Assert.AreEqual(antigo.sede, e.sede);
            // O v1 ainda não tinha este campo: vem de "jogadorNaJangada".
            Assert.AreEqual(versao < 3 ? (antigo.jogadorNaJangada ? "jangada" : "mundo") : antigo.plataformaJogador, e.plataformaJogador);
            Assert.AreEqual(antigo.posicaoJogadorLocal, e.posicaoJogadorLocal);
            Assert.AreEqual(antigo.posicaoJogadorMundo, e.posicaoJogadorMundo);
            Assert.AreEqual(antigo.origemMundoX, e.origemMundoX);
            Assert.AreEqual(antigo.origemMundoZ, e.origemMundoZ);
            Assert.AreEqual(antigo.progressao.nivel, e.progressao.nivel);
            Assert.AreEqual(antigo.progressao.xp, e.progressao.xp);
            Assert.AreEqual(antigo.tubaraoRenasceEm, e.tubaraoRenasceEm);
            Assert.AreEqual(antigo.temCama, e.temCama);
            Assert.AreEqual(antigo.ilhas.Count, e.ilhas.Count);
            Assert.AreEqual(antigo.final.etapa, e.final.etapa);
            CollectionAssert.AreEqual(antigo.receitasConhecidas, e.receitasConhecidas);

            // Campos novos: os padrões da tabela do plano.
            Assert.AreEqual("normal", e.dificuldade);
            Assert.AreEqual(0, e.campanha.ato);
            Assert.AreEqual(0, e.tubaroes.Count);
            Assert.AreEqual(0, e.outrosJogadores.Count);

            // Jangada: tudo no andar 0, madeira crua, uma meia-parede no lugar de cada parede.
            Assert.AreEqual(antigo.jangada.celulas.Count, e.jangada.celulas.Count);
            Assert.AreEqual(0, e.jangada.paredes.Count);
            Assert.AreEqual(paredesAntes, e.jangada.pecas.Count);
            DadosJangada v3 = JsonUtility.FromJson<EstadoJogo>(json).jangada;
            var ids = new HashSet<int>();
            foreach (DadosParede parede in v3.paredes)
            {
                PecaConstruida peca = e.jangada.PecaNaBorda(parede.x, 0, parede.z, parede.lado);
                Assert.IsNotNull(peca, $"parede em {parede.x},{parede.z} lado {parede.lado}");
                Assert.AreEqual(TiposPeca.MeiaParede, peca.tipo);
                Assert.AreEqual(0, peca.cor);
                Assert.Greater(peca.id, 0);
                Assert.IsTrue(ids.Add(peca.id), "id repetido");
                Assert.Less(peca.id, e.jangada.proximoId);
            }
            Assert.AreEqual(estacoesAntes, e.jangada.estacoes.Count);
            foreach (DadosEstacao estacao in e.jangada.estacoes) Assert.AreEqual(0, estacao.andar);

            // Mochila: espaços + bolsa-chave + sobras + baús criados = exatamente o que o jogador tinha.
            var inventario = new Inventario();
            inventario.Vincular(e);
            int baus = MigracaoMochila.GuardarSobrasEmBaus(e.jangada, e.sobras, RegrasItens.DoBanco);
            Dictionary<string, int> depois = Total(e);
            CollectionAssert.AreEquivalent(itensAntes, depois);
            Assert.AreEqual(0, e.inventario.Count, "a lista antiga fica vazia: reabrir não duplica");
            Assert.AreEqual(estacoesAntes + baus, e.jangada.estacoes.Count);
            for (int i = 0; i < inventario.Espacos.Capacidade; i++)
            {
                EspacoItem espaco = inventario.Espacos.Espaco(i);
                if (espaco.Vazio) continue;
                Assert.AreEqual(1f, espaco.durabilidade, "ferramentas antigas entram novas");
                Assert.LessOrEqual(espaco.quantidade, RegrasItens.DoBanco(espaco.id).pilhaMaxima);
            }

            // Salvar e reabrir duas vezes: mesmo total, sem baú novo.
            for (int vez = 0; vez < 2; vez++)
            {
                Assert.IsNull(armazem.Salvar(1, e));
                e = new ArmazemSave(pasta).Carregar(1).estado;
                Assert.AreEqual(0, e.inventario.Count, "só uma lista antiga cheia cria baús (Partida.VincularMochila)");
                new Inventario().Vincular(e);
                CollectionAssert.AreEquivalent(itensAntes, Total(e), "reabertura " + (vez + 1));
            }

            // O arquivo v3 original continua guardado, byte a byte, mesmo depois de vários saves.
            Assert.AreEqual(json, File.ReadAllText(armazem.CopiaDaVersao(1, versao)));
        }

        private static Dictionary<string, int> Total(EstadoJogo e)
        {
            var total = new Dictionary<string, int>();
            foreach (EspacoItem espaco in e.mochila) if (!espaco.Vazio) Somar(total, espaco.id, espaco.quantidade);
            foreach (PilhaItem p in e.bolsaChave) Somar(total, p.id, p.quantidade);
            foreach (PilhaItem p in e.sobras) Somar(total, p.id, p.quantidade);
            foreach (DadosEstacao estacao in e.jangada.estacoes)
                foreach (EspacoItem espaco in estacao.bau) if (!espaco.Vazio) Somar(total, espaco.id, espaco.quantidade);
            return total;
        }

        [Test]
        public void SaveCheio_CriaBausSoEmCelulaLivre_ENuncaNaPrimeira()
        {
            var jangada = new DadosJangada();
            for (int x = 0; x < 4; x++) jangada.celulas.Add(new CelulaJangada(x, 0, "fundacao"));
            jangada.estacoes.Add(new DadosEstacao(1, 0, "grelha"));
            var sobras = new List<PilhaItem> { new PilhaItem("tabua", 24 * 30 * 2 + 50) };
            Assert.AreEqual(2, MigracaoMochila.GuardarSobrasEmBaus(jangada, sobras, RegrasItens.DoBanco));
            Assert.IsNull(jangada.Estacao(0, 0), "onde o jogador começa fica livre");
            Assert.AreEqual("grelha", jangada.Estacao(1, 0).tipo);
            Assert.AreEqual(BausDaJangada.Grande, jangada.Estacao(2, 0).tipo);
            Assert.AreEqual(BausDaJangada.Grande, jangada.Estacao(3, 0).tipo);
            Assert.AreEqual(1, sobras.Count, "sem mais célula livre, o resto continua com o jogador");
            Assert.AreEqual(50, sobras[0].quantidade);
        }

        [Test]
        public void CopiaDaVersaoAntiga_NaoESobrescrita_ESaiNoNovoJogo()
        {
            const string v3 = "{\"versao\":3,\"vida\":12.0,\"jangada\":{\"celulas\":[{\"tipo\":\"fundacao\"}]}}";
            File.WriteAllText(armazem.Caminho(2), v3);
            EstadoJogo e = armazem.Carregar(2).estado;
            Assert.AreEqual(v3, File.ReadAllText(armazem.CopiaDaVersao(2, 3)));
            e.vida = 99f;
            Assert.IsNull(armazem.Salvar(2, e));
            armazem.Carregar(2);
            Assert.AreEqual(v3, File.ReadAllText(armazem.CopiaDaVersao(2, 3)));
            Assert.IsFalse(File.Exists(armazem.CopiaDaVersao(2, 4)), "save atual não gera cópia de versão");
            Assert.IsNull(armazem.Apagar(2));
            Assert.IsFalse(File.Exists(armazem.CopiaDaVersao(2, 3)));
        }

        [Test]
        public void PecasSemIdOuRepetidas_GanhamIdUnico()
        {
            var jangada = new DadosJangada { proximoId = 0 };
            jangada.pecas.Add(new PecaConstruida(TiposPeca.Pilar, 0, 0, 0, 2) { id = 7 });
            jangada.pecas.Add(new PecaConstruida(TiposPeca.Piso, 0, 1, 0) { id = 7 });
            jangada.pecas.Add(new PecaConstruida(TiposPeca.Telhado, 0, 2, 0));
            jangada.pecas.Add(null);
            jangada.decoracoes.Add(new DecoracaoLivre { tipo = "barril", id = 7 });
            jangada.paredes.Add(new DadosParede(0, 0, 1));
            jangada.paredes.Add(new DadosParede(0, 0, 1)); // repetida no save antigo
            ArmazemSave.PrepararConstrucao(jangada);

            Assert.AreEqual(4, jangada.pecas.Count);
            Assert.AreEqual(7, jangada.pecas[0].id, "quem já tinha id fica com o dele");
            var ids = new HashSet<int>();
            foreach (PecaConstruida peca in jangada.pecas) Assert.IsTrue(peca.id > 0 && ids.Add(peca.id));
            Assert.IsTrue(ids.Add(jangada.decoracoes[0].id));
            Assert.IsFalse(ids.Contains(jangada.proximoId));
        }
    }
}
