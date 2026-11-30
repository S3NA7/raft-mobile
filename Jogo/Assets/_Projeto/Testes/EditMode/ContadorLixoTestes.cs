using System.Collections.Generic;
using System.IO;
using Jogo.Qualidade;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>
    /// Confere o próprio contador de lixo. Um contador que devolve sempre 0 deixa qualquer teste de "0 de lixo"
    /// passar sem medir nada, então ele precisa enxergar uma alocação feita de propósito.
    /// </summary>
    public class ContadorLixoTestes
    {
        private static object guardado; // impede o compilador de tirar a alocação

        [Test]
        public void EnxergaAlocacoesDeProposito()
        {
            int vistas = ContadorLixo.Alocacoes(() =>
            {
                for (int i = 0; i < 100; i++) guardado = new byte[1000];
            });
            TestContext.WriteLine($"100 alocações de propósito: o contador viu {vistas}");
            Assert.GreaterOrEqual(vistas, 100);
        }

        [Test]
        public void EnxergaUmaAlocacaoSo()
        {
            Assert.GreaterOrEqual(ContadorLixo.Alocacoes(() => guardado = new object()), 1);
        }

        [Test]
        public void SemAlocar_DaZero()
        {
            int soma = 0;
            void Conta() { for (int i = 0; i < 1000; i++) soma += i; }
            ContadorLixo.Alocacoes(Conta); // aquece
            Assert.AreEqual(0, ContadorLixo.Alocacoes(Conta));
            Assert.Greater(soma, 0);
        }

        [Test]
        public void Repetir_LixoDeVerdadeApareceEmTodasAsMedidas()
        {
            int[] comLixo = ContadorLixo.Repetir(() => guardado = new object());
            int soma = 0;
            int[] semLixo = ContadorLixo.Repetir(() => { for (int i = 0; i < 1000; i++) soma += i; });
            TestContext.WriteLine($"com lixo: {string.Join(", ", comLixo)}; sem lixo: {string.Join(", ", semLixo)}");
            foreach (int vez in comLixo) Assert.GreaterOrEqual(vez, 1);
            for (int i = 1; i < semLixo.Length; i++) Assert.AreEqual(0, semLixo[i]);
            Assert.Greater(soma, 0);
        }

        /// <summary>O contador que devolve sempre 0 no Unity não pode voltar ao projeto.</summary>
        [Test]
        public void NinguemUsaOContadorQueDevolveSempreZero()
        {
            string proibido = "GetAllocatedBytes" + "ForCurrentThread(";
            var achados = new List<string>();
            foreach (string arquivo in Directory.GetFiles(Path.Combine(Application.dataPath, "_Projeto"), "*.cs", SearchOption.AllDirectories))
                if (File.ReadAllText(arquivo).Contains(proibido)) achados.Add(Path.GetFileName(arquivo));
            Assert.IsEmpty(achados, "use ContadorLixo.Alocacoes: " + string.Join(", ", achados));
        }
    }
}
