using System.Collections.Generic;
using Jogo.Core;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>V1-05: padrões, limites, gravação no aparelho e aviso de mudança.</summary>
    public class ConfiguracoesTestes
    {
        // Guarda e devolve as configurações deste PC: o teste não pode mexer nos controles de quem joga aqui.
        private readonly Dictionary<string, float> floats = new Dictionary<string, float>();
        private readonly Dictionary<string, int> inteiros = new Dictionary<string, int>();
        private int avisos;

        private static bool EhLigaDesliga(string chave) =>
            chave == "inverter_y" || chave == "balanco_camera" || chave == "tremida_camera" || chave == "canhoto";

        private void Contar() => avisos++;

        [SetUp]
        public void Preparar()
        {
            floats.Clear();
            inteiros.Clear();
            foreach (string chave in Configuracoes.Chaves)
            {
                string completa = Configuracoes.Prefixo + chave;
                if (!PlayerPrefs.HasKey(completa)) continue;
                if (EhLigaDesliga(chave)) inteiros[completa] = PlayerPrefs.GetInt(completa);
                else floats[completa] = PlayerPrefs.GetFloat(completa);
            }
            Configuracoes.RestaurarPadrao();
            avisos = 0;
            Configuracoes.Mudou += Contar;
        }

        [TearDown]
        public void Devolver()
        {
            Configuracoes.Mudou -= Contar;
            Configuracoes.RestaurarPadrao();
            foreach (KeyValuePair<string, float> par in floats) PlayerPrefs.SetFloat(par.Key, par.Value);
            foreach (KeyValuePair<string, int> par in inteiros) PlayerPrefs.SetInt(par.Key, par.Value);
            PlayerPrefs.Save();
            Configuracoes.Recarregar();
        }

        [Test]
        public void Padroes_DeixamOJogoComoEra()
        {
            Assert.AreEqual(1f, Configuracoes.SensibilidadeOlhar);
            Assert.AreEqual(1f, Configuracoes.SensibilidadeMira);
            Assert.IsFalse(Configuracoes.InverterY);
            Assert.AreEqual(73f, Configuracoes.CampoVisao);
            Assert.AreEqual(Jogo.Jogador.ProjecaoMao.CampoVisual, Configuracoes.CampoVisao, "a mão é calculada para este campo de visão");
            Assert.IsTrue(Configuracoes.BalancoCamera);
            Assert.IsTrue(Configuracoes.TremidaCamera);
            Assert.AreEqual(1f, Configuracoes.TamanhoBotoes);
            Assert.AreEqual(1f, Configuracoes.OpacidadeBotoes);
            Assert.IsFalse(Configuracoes.Canhoto);
            Assert.AreEqual(1f, Configuracoes.VolumeGeral);
            Assert.AreEqual(1f, Configuracoes.VolumeEfeitos);
        }

        [Test]
        public void Limites_ValemParaCimaEParaBaixo()
        {
            Configuracoes.SensibilidadeOlhar = 50f; Assert.AreEqual(3f, Configuracoes.SensibilidadeOlhar);
            Configuracoes.SensibilidadeOlhar = -1f; Assert.AreEqual(0.3f, Configuracoes.SensibilidadeOlhar);
            Configuracoes.SensibilidadeMira = 50f; Assert.AreEqual(3f, Configuracoes.SensibilidadeMira);
            Configuracoes.CampoVisao = 170f; Assert.AreEqual(85f, Configuracoes.CampoVisao);
            Configuracoes.CampoVisao = 1f; Assert.AreEqual(65f, Configuracoes.CampoVisao);
            Configuracoes.TamanhoBotoes = 9f; Assert.AreEqual(1.3f, Configuracoes.TamanhoBotoes);
            Configuracoes.TamanhoBotoes = 0f; Assert.AreEqual(0.8f, Configuracoes.TamanhoBotoes);
            Configuracoes.OpacidadeBotoes = 0f; Assert.AreEqual(0.35f, Configuracoes.OpacidadeBotoes, "o botão nunca some");
            Configuracoes.VolumeGeral = -5f; Assert.AreEqual(0f, Configuracoes.VolumeGeral);
            Configuracoes.VolumeEfeitos = 5f; Assert.AreEqual(1f, Configuracoes.VolumeEfeitos);
        }

        [Test]
        public void ValorEstragado_ViraOPadrao()
        {
            Configuracoes.CampoVisao = 80f;
            Configuracoes.CampoVisao = float.NaN;
            Assert.AreEqual(73f, Configuracoes.CampoVisao);
            PlayerPrefs.SetFloat(Configuracoes.Prefixo + "campo_visao", float.PositiveInfinity);
            PlayerPrefs.SetFloat(Configuracoes.Prefixo + "tamanho_botoes", -40f);
            Configuracoes.Recarregar();
            Assert.AreEqual(73f, Configuracoes.CampoVisao);
            Assert.AreEqual(0.8f, Configuracoes.TamanhoBotoes);
        }

        [Test]
        public void TodasVoltamIguaisAoReabrir_ERestaurarDesfaz()
        {
            Configuracoes.SensibilidadeOlhar = 1.75f;
            Configuracoes.SensibilidadeMira = 0.5f;
            Configuracoes.InverterY = true;
            Configuracoes.CampoVisao = 82f;
            Configuracoes.BalancoCamera = false;
            Configuracoes.TremidaCamera = false;
            Configuracoes.TamanhoBotoes = 1.25f;
            Configuracoes.OpacidadeBotoes = 0.5f;
            Configuracoes.Canhoto = true;
            Configuracoes.VolumeGeral = 0.25f;
            Configuracoes.VolumeEfeitos = 0.75f;
            Assert.AreEqual(Configuracoes.Chaves.Length, avisos, "um aviso por mudança");
            foreach (string chave in Configuracoes.Chaves)
                Assert.IsTrue(PlayerPrefs.HasKey(Configuracoes.Prefixo + chave), chave + " não foi guardada");
            Configuracoes.Gravar();
            Configuracoes.Recarregar();

            Assert.AreEqual(1.75f, Configuracoes.SensibilidadeOlhar);
            Assert.AreEqual(0.5f, Configuracoes.SensibilidadeMira);
            Assert.IsTrue(Configuracoes.InverterY);
            Assert.AreEqual(82f, Configuracoes.CampoVisao);
            Assert.IsFalse(Configuracoes.BalancoCamera);
            Assert.IsFalse(Configuracoes.TremidaCamera);
            Assert.AreEqual(1.25f, Configuracoes.TamanhoBotoes);
            Assert.AreEqual(0.5f, Configuracoes.OpacidadeBotoes);
            Assert.IsTrue(Configuracoes.Canhoto);
            Assert.AreEqual(0.25f, Configuracoes.VolumeGeral);
            Assert.AreEqual(0.75f, Configuracoes.VolumeEfeitos);

            Configuracoes.RestaurarPadrao();
            Padroes_DeixamOJogoComoEra();
        }

        [Test]
        public void MesmoValor_NaoAvisa()
        {
            Configuracoes.CampoVisao = 73f;
            Configuracoes.Canhoto = false;
            Assert.AreEqual(0, avisos);
        }
    }
}
