using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Itens;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Jogo.Testes
{
    public class TextosTestes
    {
        private string idiomaAnterior;

        [SetUp]
        public void Preparar()
        {
            idiomaAnterior = Textos.Idioma;
            Textos.DefinirIdioma("pt-BR");
        }

        [TearDown]
        public void Restaurar() => Textos.DefinirIdioma(idiomaAnterior);

        private static Textos.Tabela LerTabela()
        {
            TextAsset arquivo = Resources.Load<TextAsset>("Textos/pt-BR");
            Assert.IsNotNull(arquivo, "Falta Resources/Textos/pt-BR.json.");
            Textos.Tabela tabela = JsonUtility.FromJson<Textos.Tabela>(arquivo.text);
            Assert.IsNotNull(tabela);
            Assert.IsNotNull(tabela.textos);
            Assert.IsNotEmpty(tabela.textos);
            return tabela;
        }

        [Test]
        public void TabelaCarrega_EConsultaRetornaOsTextos()
        {
            foreach (Textos.Entrada entrada in LerTabela().textos)
                Assert.AreEqual(entrada.texto, Textos.T(entrada.chave), entrada.chave);
        }

        [Test]
        public void TabelaNaoTemChaveRepetidaNemTextoVazio()
        {
            var chaves = new HashSet<string>(StringComparer.Ordinal);
            foreach (Textos.Entrada entrada in LerTabela().textos)
            {
                Assert.IsNotNull(entrada);
                Assert.IsFalse(string.IsNullOrWhiteSpace(entrada.chave), "Chave vazia.");
                Assert.IsTrue(chaves.Add(entrada.chave), "Chave repetida: " + entrada.chave);
                Assert.IsFalse(string.IsNullOrWhiteSpace(entrada.texto), "Texto vazio: " + entrada.chave);
            }
        }

        [Test]
        public void TodaChaveLiteralUsadaNosScriptsExisteNaTabela()
        {
            var chaves = new HashSet<string>(StringComparer.Ordinal);
            foreach (Textos.Entrada entrada in LerTabela().textos) chaves.Add(entrada.chave);
            string pasta = Path.Combine(Application.dataPath, "_Projeto", "Scripts");
            var chamadas = new Regex(@"\bTextos\s*\.\s*(?:T|F)\s*\(\s*""([^""]+)""");
            int encontradas = 0;
            foreach (string caminho in Directory.GetFiles(pasta, "*.cs", SearchOption.AllDirectories))
            {
                foreach (Match chamada in chamadas.Matches(File.ReadAllText(caminho)))
                {
                    string chave = chamada.Groups[1].Value;
                    if (chave.EndsWith(".", StringComparison.Ordinal))
                    {
                        // Chave montada (ex.: "peca." + tipo): cada uma é conferida em ChavesMontadasExistemTodas.
                        CollectionAssert.Contains(PrefixosConferidos, chave, $"prefixo novo em {caminho}: acrescente-o no teste das chaves montadas");
                        encontradas++;
                        continue;
                    }
                    Assert.IsTrue(chaves.Contains(chave), $"Falta '{chave}' usada em {caminho}.");
                    encontradas++;
                }
            }
            Assert.Greater(encontradas, 0, "A busca não encontrou nenhuma chamada de localização.");
        }

        private static readonly string[] PrefixosConferidos = { "peca.", "construcao.motivo.", "cor.", "hud.", "descricao.", "decoracao." };

        [Test]
        public void ChavesMontadasExistemTodas()
        {
            var chaves = new HashSet<string>(StringComparer.Ordinal);
            foreach (Textos.Entrada entrada in LerTabela().textos) chaves.Add(entrada.chave);
            var esperadas = new List<string>();
            foreach (Jogo.Construcao.PecaDefinicao peca in Jogo.Construcao.BancoPecas.CriarPadroes()) esperadas.Add("peca." + peca.tipo);
            foreach (System.Reflection.FieldInfo campo in typeof(TiposPeca).GetFields())
                if (campo.IsLiteral) esperadas.Add("peca." + (string)campo.GetRawConstantValue());
            foreach (MotivoConstrucao motivo in Enum.GetValues(typeof(MotivoConstrucao)))
                esperadas.Add("construcao.motivo." + motivo.ToString().ToLowerInvariant());
            esperadas.Add("construcao.motivo.material");
            for (int i = 0; i < Jogo.Construcao.PaletaPintura.Quantidade; i++) esperadas.Add("cor." + i);
            esperadas.Add("hud." + BausDaJangada.Pequeno);
            esperadas.Add("hud." + BausDaJangada.Grande);
            foreach (ItemDefinicao item in Resources.LoadAll<ItemDefinicao>("Itens")) esperadas.Add("descricao." + item.id);
            foreach (ItemDefinicao item in BancoItens.CriarItensPadrao()) esperadas.Add("descricao." + item.id);
            foreach (Jogo.Construcao.DecoracaoDefinicao d in Jogo.Construcao.BancoDecoracoes.Todas) esperadas.Add("decoracao." + d.id);
            foreach (string chave in esperadas) Assert.IsTrue(chaves.Contains(chave), "falta '" + chave + "' na tabela");
        }

        [Test]
        public void TodosOsItensDosAssetsEPadroesTemNomeNaTabela()
        {
            var padroes = BancoItens.CriarItensPadrao();
            try
            {
                var itens = new List<ItemDefinicao>(Resources.LoadAll<ItemDefinicao>("Itens"));
                itens.AddRange(padroes);
                foreach (ItemDefinicao item in itens)
                {
                    Assert.IsTrue(Textos.Tentar("item." + item.id, out string nome), item.id);
                    Assert.AreEqual(item.nome, nome, "O nome atual deve ser preservado: " + item.id);
                    Assert.AreEqual(nome, BancoItens.Nome(item.id), item.id);
                }
            }
            finally
            {
                foreach (ItemDefinicao item in padroes) UnityEngine.Object.DestroyImmediate(item);
            }
        }

        [Test]
        public void FSubstituiValores_EUsaCulturaBrasileira()
        {
            CultureInfo anterior = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
                Assert.AreEqual("+3  Tábua", Textos.F("hud.coleta", 3, Textos.T("item.tabua")));
                Assert.AreEqual("12,5", Textos.F("hud.numero", 12.5m));
            }
            finally { CultureInfo.CurrentCulture = anterior; }
        }

        [Test]
        public void ChaveAusenteRetornaMarcador_EAvisaUmaVez()
        {
            string chave = "teste.ausente." + Guid.NewGuid().ToString("N");
            LogAssert.Expect(LogType.Warning, "Texto ausente (pt-BR): " + chave);
            string primeiro = Textos.T(chave);
            Assert.AreEqual("[" + chave + "]", primeiro);
            Assert.AreSame(primeiro, Textos.T(chave));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void RotuloEstacaoReutilizaTexto_AteMudarOSegundoOuEstado()
        {
            var estacao = new DadosEstacao(0, 0, "purificador") { produzindo = "copo_agua", tempoRestante = 2.9f };
            var inventario = new CapacidadesTeste();
            string primeiro = Estacoes.Rotulo(estacao, inventario);
            estacao.tempoRestante = 2.1f;
            Assert.AreSame(primeiro, Estacoes.Rotulo(estacao, inventario));
            estacao.tempoRestante = 1.9f;
            Assert.AreEqual(Textos.F("estacao.purificando", 2), Estacoes.Rotulo(estacao, inventario));
            estacao.tempoRestante = 0f;
            Assert.AreEqual(Textos.T("estacao.pegar_agua"), Estacoes.Rotulo(estacao, inventario));
        }

        /// <summary>Capacidades mínimas para os rótulos das estações (E1b: ICapacidadesInteracao).</summary>
        private sealed class CapacidadesTeste : Jogo.Interacao.ICapacidadesInteracao
        {
            public Inventario Inventario { get; } = new Inventario();
            public float HoraDoDia => 0.5f;
            public bool Ancorada => false;
            public void Coletar(Jogo.Itens.ItemDefinicao item, int quantidade) { }
            public bool PodeColetar(string id, int quantidade) => true;
            public void AbrirBau(DadosEstacao estacao) { }
            public void RegistrarColetaIlha(string id) { }
            public void Dar(string id, int quantidade) { }
            public void Avisar(string texto) { }
            public void DefinirCama(UnityEngine.Vector2Int celula, int andar = 0) { }
            public void Dormir() { }
            public void Ancorar(bool ancorada) { }
        }
    }
}
