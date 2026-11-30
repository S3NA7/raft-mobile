using System;
using System.IO;
using Jogo.Core;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>Save versão 3 (E1a, GDD seções 22 e 0.2): blocos da expansão, tempos em double e migração do v2.</summary>
    public class SaveV3Testes
    {
        private string pasta;
        private ArmazemSave armazem;

        [SetUp]
        public void Preparar()
        {
            pasta = Path.Combine(Path.GetTempPath(), "jogo-testes-save3-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(pasta);
            armazem = new ArmazemSave(pasta);
        }

        [TearDown]
        public void Limpar()
        {
            if (Directory.Exists(pasta)) Directory.Delete(pasta, true);
        }

        private static EstadoJogo EstadoV3()
        {
            var estado = new EstadoJogo { vida = 80f, tempoDeJogo = 36000.25d, plataformaJogador = "jangada" };
            estado.jangada.celulas.Add(new CelulaJangada(0, 0, "fundacao"));
            estado.progressao.nivel = 4;
            estado.progressao.xp = 123;
            estado.progressao.receitasPremiadas.Add("corda");
            estado.progressao.xpNaJanela.Add(new ContadorXP { fonte = "gancho", xp = 17 });
            estado.receitasConhecidas.Add("tocha");
            var ilha = new DadosIlhaTematica { id = "savana", bioma = "savana", x = 123456.5d, z = -9876.25d, visitada = true };
            ilha.puzzlesResolvidos.Add("savana/totens");
            ilha.gatilhos.Add(new ValorGatilho { id = "savana/totens/pedra_1", valor = 2 });
            estado.ilhas.Add(ilha);
            estado.encontros.temNavioAtivo = true;
            estado.encontros.navio.tier = 1;
            estado.encontros.navio.vidaPontosFracos.Add(35f);
            estado.encontros.temDropAtivo = false;
            estado.equipamento.maoAtual = "lanca";
            return estado;
        }

        [Test]
        public void V3_IdaEVolta_GuardaOsBlocosNovos()
        {
            Assert.IsNull(armazem.Salvar(1, EstadoV3()));
            EstadoJogo e = armazem.Carregar(1).estado;
            Assert.AreEqual(ArmazemSave.VersaoAtual, e.versao);
            Assert.AreEqual(36000.25d, e.tempoDeJogo, 1e-9, "tempo de jogo em double, sem perder precisão");
            Assert.AreEqual("jangada", e.plataformaJogador);
            Assert.AreEqual(4, e.progressao.nivel);
            Assert.AreEqual(123, e.progressao.xp);
            CollectionAssert.AreEqual(new[] { "corda" }, e.progressao.receitasPremiadas);
            Assert.AreEqual(17, e.progressao.xpNaJanela[0].xp);
            CollectionAssert.AreEqual(new[] { "tocha" }, e.receitasConhecidas);
            Assert.AreEqual(123456.5d, e.ilhas[0].x, 1e-9);
            Assert.AreEqual("savana/totens", e.ilhas[0].puzzlesResolvidos[0]);
            Assert.AreEqual(2, e.ilhas[0].gatilhos[0].valor);
            Assert.IsTrue(e.encontros.temNavioAtivo);
            Assert.AreEqual(35f, e.encontros.navio.vidaPontosFracos[0]);
            Assert.IsFalse(e.encontros.temDropAtivo);
            Assert.AreEqual("lanca", e.equipamento.maoAtual);
        }

        [Test]
        public void SaveV2_MigraParaV3_ComValoresPadrao()
        {
            // Um save v2 de verdade (sem nenhum campo novo; tempos ainda como float no JSON).
            const string v2 = "{\"versao\":2,\"tempoDeJogo\":1234.5,\"vida\":77.0,\"jogadorNaJangada\":false," +
                              "\"proximoAtaqueTubarao\":600.0,\"tubaraoRenasceEm\":-1.0," +
                              "\"jangada\":{\"celulas\":[{\"x\":0,\"z\":0,\"tipo\":\"fundacao\"}]}}";
            File.WriteAllText(Path.Combine(pasta, "save1.json"), v2);

            ResultadoCarregar r = armazem.Carregar(1);
            Assert.IsNotNull(r.estado, "o save v2 tem que abrir");
            EstadoJogo e = r.estado;
            Assert.AreEqual(ArmazemSave.VersaoAtual, e.versao);
            Assert.AreEqual(1234.5d, e.tempoDeJogo, 1e-6);
            Assert.AreEqual(600d, e.proximoAtaqueTubarao, 1e-6);
            Assert.AreEqual(77f, e.vida);
            Assert.AreEqual("mundo", e.plataformaJogador, "vem de jogadorNaJangada = false");
            Assert.AreEqual(1, e.progressao.nivel);
            Assert.IsNotNull(e.receitasConhecidas);
            Assert.IsNotNull(e.ilhas);
            Assert.IsNotNull(e.encontros.navio);
            Assert.IsFalse(e.encontros.temNavioAtivo);
            Assert.IsNotNull(e.equipamento);
        }

        [Test]
        public void JsonComBlocosNulos_NaoQuebra()
        {
            // JsonUtility recria classes vazias; a migração garante listas e nível mínimo mesmo assim.
            EstadoJogo e = JsonUtility.FromJson<EstadoJogo>("{\"versao\":3,\"progressao\":{\"nivel\":0}}");
            Assert.IsNotNull(e.progressao);
            Assert.IsNotNull(e.encontros);
            Assert.IsNotNull(e.encontros.drop);
        }
    }
}
