using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    public class ArquiteturaTestes
    {
        private static readonly string[] PastasPermitidas = { "Jogador/", "Editor/", "Qualidade/" };
        // O integrador remove as exceções ao migrar seus arquivos.
        private static readonly string[] PendentesDoClaude =
        {
            "Core/Partida*.cs", "UI/HUD.cs", "UI/ControlesToque.cs", "Construcao/ConstrutorJogador.cs"
        };

        [Test]
        public void ScriptsDoJogoDependemDoContratoDeJogador()
        {
            string raiz = Path.Combine(Application.dataPath, "_Projeto/Scripts");
            string[] arquivos = Directory.GetFiles(raiz, "*.cs", SearchOption.AllDirectories);
            Array.Sort(arquivos, StringComparer.Ordinal);
            var erros = new StringBuilder();
            var palavra = new Regex(@"\bJogadorControle\b");
            for (int i = 0; i < arquivos.Length; i++)
            {
                string relativo = arquivos[i].Substring(raiz.Length + 1).Replace('\\', '/');
                if (Permitido(relativo)) continue;
                string[] linhas = SemComentarios(File.ReadAllText(arquivos[i])).Split('\n');
                for (int linha = 0; linha < linhas.Length; linha++)
                    if (palavra.IsMatch(linhas[linha]))
                        erros.Append(relativo).Append(':').Append(linha + 1).AppendLine();
            }
            Assert.IsEmpty(erros.ToString(), "Dependências diretas fora da lista permitida:\n" + erros);
        }

        private static bool Permitido(string caminho)
        {
            for (int i = 0; i < PastasPermitidas.Length; i++)
                if (caminho.StartsWith(PastasPermitidas[i], StringComparison.Ordinal)) return true;
            for (int i = 0; i < PendentesDoClaude.Length; i++)
            {
                string padrao = "^" + Regex.Escape(PendentesDoClaude[i]).Replace("\\*", "[^/]*") + "$";
                if (Regex.IsMatch(caminho, padrao)) return true;
            }
            return false;
        }

        private static string SemComentarios(string codigo)
        {
            // Preserva literais com barras e as quebras de linha para indicar a linha original.
            const string padrao = "@\"(?:\"\"|[^\"])*\"|\"(?:\\\\.|[^\"\\\\])*\"|'(?:\\\\.|[^'\\\\])*'|//[^\\r\\n]*|/\\*[\\s\\S]*?\\*/";
            return Regex.Replace(codigo, padrao, trecho =>
            {
                if (!trecho.Value.StartsWith("//", StringComparison.Ordinal) &&
                    !trecho.Value.StartsWith("/*", StringComparison.Ordinal)) return trecho.Value;
                return Regex.Replace(trecho.Value, @"[^\r\n]", " ");
            });
        }

        [Test]
        public void BuscaIgnoraComentariosMasPreservaLinhasELiterais()
        {
            string codigo = "// JogadorControle\n/* JogadorControle\n */\nJogadorControle alvo;\nvar url = \"https://teste\"; // JogadorControle";
            string[] linhas = SemComentarios(codigo).Split('\n');
            Assert.AreEqual(5, linhas.Length);
            Assert.IsFalse(linhas[0].Contains("JogadorControle"));
            Assert.IsFalse(linhas[1].Contains("JogadorControle"));
            Assert.IsTrue(linhas[3].Contains("JogadorControle"));
            Assert.IsTrue(linhas[4].Contains("https://teste"));
            Assert.IsFalse(linhas[4].Contains("JogadorControle"));
        }
    }
}
