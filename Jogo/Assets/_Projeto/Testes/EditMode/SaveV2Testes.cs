using System;
using System.IO;
using Jogo.Core;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>Testes do save versão 2 (Core/Dados/ArmazemSave.cs), numa pasta temporária.</summary>
    public class SaveV2Testes
    {
        private string pasta;
        private ArmazemSave armazem;

        [SetUp]
        public void Preparar()
        {
            pasta = Path.Combine(Path.GetTempPath(), "jogo-testes-save-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(pasta);
            armazem = new ArmazemSave(pasta);
        }

        [TearDown]
        public void Limpar()
        {
            if (Directory.Exists(pasta)) Directory.Delete(pasta, true);
        }

        private static EstadoJogo Estado(float vida)
        {
            var estado = new EstadoJogo { vida = vida, fome = 70f, sede = 30f, horaDoDia = 0.4f };
            estado.jangada.celulas.Add(new CelulaJangada(0, 0, "fundacao"));
            estado.inventario.Add(new PilhaItem("tabua", 4));
            return estado;
        }

        private int ArquivosProblema() => Directory.GetFiles(pasta, "*.problema-*").Length;

        [Test]
        public void SemSave_EhJogoNovo()
        {
            ResultadoCarregar r = armazem.Carregar(1);
            Assert.AreEqual(SituacaoSave.Novo, r.situacao);
            Assert.IsNull(r.estado);
            Assert.IsTrue(r.podeSalvar);
        }

        [Test]
        public void SalvarECarregar_IdaEVolta()
        {
            Assert.IsNull(armazem.Salvar(1, Estado(42f)));
            ResultadoCarregar r = armazem.Carregar(1);
            Assert.AreEqual(SituacaoSave.Ok, r.situacao);
            Assert.AreEqual(42f, r.estado.vida);
            Assert.AreEqual(4, r.estado.inventario[0].quantidade);
            Assert.AreEqual(ArmazemSave.VersaoAtual, r.estado.versao);
        }

        [Test]
        public void SegundoSave_GuardaOAnteriorComoCopia()
        {
            armazem.Salvar(1, Estado(10f));
            armazem.Salvar(1, Estado(20f));
            string copia = armazem.Caminho(1) + ".bak";
            Assert.IsTrue(File.Exists(copia));
            EstadoJogo anterior = JsonUtility.FromJson<EstadoJogo>(File.ReadAllText(copia));
            Assert.AreEqual(10f, anterior.vida);
        }

        [Test]
        public void SaveEstragado_VoltaParaACopiaEGuardaOEstragado()
        {
            armazem.Salvar(1, Estado(10f));
            armazem.Salvar(1, Estado(20f));
            File.WriteAllText(armazem.Caminho(1), "{isto não é json");

            ResultadoCarregar r = armazem.Carregar(1);
            Assert.AreEqual(SituacaoSave.RecuperadoDaCopia, r.situacao);
            Assert.AreEqual(10f, r.estado.vida);
            Assert.IsTrue(r.podeSalvar);
            Assert.AreEqual(1, ArquivosProblema(), "O arquivo estragado tem que ser guardado, não apagado.");

            // O próximo save não pode jogar a cópia boa fora.
            armazem.Salvar(1, Estado(30f));
            EstadoJogo copia = JsonUtility.FromJson<EstadoJogo>(File.ReadAllText(armazem.Caminho(1) + ".bak"));
            Assert.AreEqual(10f, copia.vida);
        }

        [Test]
        public void FechouNoMeioDaTroca_UsaOTemporario()
        {
            armazem.Salvar(1, Estado(10f));
            // Simula: o .tmp novo foi escrito e o save principal já tinha virado .bak.
            File.WriteAllText(armazem.Caminho(1) + ".tmp", JsonUtility.ToJson(Estado(99f)));
            File.Move(armazem.Caminho(1), armazem.Caminho(1) + ".bak");

            ResultadoCarregar r = armazem.Carregar(1);
            Assert.AreEqual(SituacaoSave.RecuperadoDoTemporario, r.situacao);
            Assert.AreEqual(99f, r.estado.vida);
            Assert.IsTrue(File.Exists(armazem.Caminho(1)), "O temporário vira o save oficial.");
        }

        [Test]
        public void TudoEstragado_ComecaDeNovoSemApagarNada()
        {
            File.WriteAllText(armazem.Caminho(2), "lixo");
            ResultadoCarregar r = armazem.Carregar(2);
            Assert.AreEqual(SituacaoSave.Corrompido, r.situacao);
            Assert.IsNull(r.estado);
            Assert.AreEqual(1, ArquivosProblema());
        }

        [Test]
        public void SaveSemJangada_ContaComoEstragado()
        {
            File.WriteAllText(armazem.Caminho(1), "{\"versao\":2,\"vida\":50}");
            Assert.AreEqual(SituacaoSave.Corrompido, armazem.Carregar(1).situacao);
        }

        [Test]
        public void SaveAntigoVersao1_ViraOEspaco1()
        {
            EstadoJogo antigo = Estado(77f);
            antigo.versao = 1;
            File.WriteAllText(Path.Combine(pasta, "save.json"), JsonUtility.ToJson(antigo));

            ResultadoCarregar r = armazem.Carregar(1);
            Assert.AreEqual(SituacaoSave.Ok, r.situacao);
            Assert.AreEqual(77f, r.estado.vida);
            Assert.AreEqual(ArmazemSave.VersaoAtual, r.estado.versao, "Migrado para a versão atual.");
            Assert.IsFalse(File.Exists(Path.Combine(pasta, "save.json")));
        }

        [Test]
        public void SaveAntigoSoComTemporario_ViraOEspaco1()
        {
            // O jogo antigo fechou entre apagar o save.json e promover o .tmp: só sobrou o .tmp.
            EstadoJogo antigo = Estado(55f);
            antigo.versao = 1;
            File.WriteAllText(Path.Combine(pasta, "save.json.tmp"), JsonUtility.ToJson(antigo));

            ResultadoCarregar r = armazem.Carregar(1);
            Assert.AreEqual(SituacaoSave.Ok, r.situacao);
            Assert.AreEqual(55f, r.estado.vida);
        }

        [Test]
        public void SoACopiaEstragada_AvisaEGuardaEmVezDeJogoNovo()
        {
            File.WriteAllText(armazem.Caminho(1) + ".bak", "estragado");
            ResultadoCarregar r = armazem.Carregar(1);
            Assert.AreEqual(SituacaoSave.Corrompido, r.situacao, "Um .bak estragado não pode virar 'jogo novo' em silêncio.");
            Assert.AreEqual(1, ArquivosProblema(), "A cópia estragada tem que ser guardada à parte.");
            Assert.IsFalse(armazem.Existe(1));
        }

        [Test]
        public void RecuperandoPelaCopia_GuardaTambemOTemporarioEstragado()
        {
            armazem.Salvar(1, Estado(10f));
            armazem.Salvar(1, Estado(20f));
            File.WriteAllText(armazem.Caminho(1), "lixo");
            File.WriteAllText(armazem.Caminho(1) + ".tmp", "lixo também");

            ResultadoCarregar r = armazem.Carregar(1);
            Assert.AreEqual(SituacaoSave.RecuperadoDaCopia, r.situacao);
            Assert.AreEqual(10f, r.estado.vida);
            Assert.AreEqual(2, ArquivosProblema());
            Assert.IsFalse(File.Exists(armazem.Caminho(1) + ".tmp"));
        }

        [Test]
        public void TresEspacos_SaoIndependentes()
        {
            armazem.Salvar(1, Estado(1f));
            armazem.Salvar(2, Estado(2f));
            armazem.Salvar(3, Estado(3f));
            Assert.AreEqual(1f, armazem.Carregar(1).estado.vida);
            Assert.AreEqual(2f, armazem.Carregar(2).estado.vida);
            Assert.AreEqual(3f, armazem.Carregar(3).estado.vida);

            Assert.IsNull(armazem.Apagar(2));
            Assert.AreEqual(SituacaoSave.Novo, armazem.Carregar(2).situacao);
            Assert.AreEqual(1f, armazem.Carregar(1).estado.vida);
        }

        [Test]
        public void EstadoSemJangada_NaoESalvo()
        {
            Assert.IsNotNull(armazem.Salvar(1, new EstadoJogo()));
            Assert.IsFalse(armazem.Existe(1));
        }

        [Test]
        public void EspacoForaDe1a3_DaErro()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => armazem.Carregar(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => armazem.Salvar(4, Estado(1f)));
        }
    }
}
