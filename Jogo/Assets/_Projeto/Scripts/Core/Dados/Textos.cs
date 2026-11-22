using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Tabela de textos, independente da cena e do assembly Jogo. Usar na thread principal.</summary>
    public static class Textos
    {
        [Serializable]
        public sealed class Entrada
        {
            public string chave;
            public string texto;
        }

        [Serializable]
        public sealed class Tabela
        {
            public Entrada[] textos;
        }

        public static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("pt-BR");
        public static string Idioma { get; private set; } = "pt-BR";
        public static int Versao { get; private set; }
        private static Dictionary<string, string> tabela;
        private static readonly Dictionary<string, string> ausentes = new Dictionary<string, string>();

        /// <summary>Prepara outro catálogo (por exemplo en ou es). Recrie a interface/cena após trocar.</summary>
        public static void DefinirIdioma(string idioma)
        {
            if (string.IsNullOrWhiteSpace(idioma) || idioma.IndexOfAny(new[] { '/', '\\', '.' }) >= 0)
                throw new ArgumentException("Idioma inválido.", nameof(idioma));
            if (Idioma == idioma) return;
            Idioma = idioma;
            LimparTabela();
        }

        public static string T(string chave)
        {
            Tentar(chave, out string texto);
            return texto;
        }

        public static string F(string chave, params object[] valores) => string.Format(Cultura, T(chave), valores);

        /// <summary>Permite reserva no nome do asset. Ausências também são avisadas só uma vez.</summary>
        public static bool Tentar(string chave, out string texto)
        {
            Carregar();
            chave = chave ?? string.Empty;
            if (tabela.TryGetValue(chave, out texto)) return true;
            if (!ausentes.TryGetValue(chave, out texto))
            {
                texto = "[" + chave + "]";
                ausentes.Add(chave, texto);
                Debug.LogWarning($"Texto ausente ({Idioma}): {chave}");
            }
            return false;
        }

        private static void Carregar()
        {
            if (tabela != null) return;
            tabela = new Dictionary<string, string>(StringComparer.Ordinal);
            TextAsset arquivo = Resources.Load<TextAsset>("Textos/" + Idioma);
            if (arquivo == null)
            {
                Debug.LogWarning($"Tabela de textos não encontrada: {Idioma}");
                return;
            }
            Tabela dados;
            try { dados = JsonUtility.FromJson<Tabela>(arquivo.text); }
            catch (ArgumentException erro)
            {
                Debug.LogWarning($"Tabela de textos inválida ({Idioma}): {erro.Message}");
                return;
            }
            if (dados?.textos == null) return;
            foreach (Entrada entrada in dados.textos)
            {
                if (entrada == null || string.IsNullOrWhiteSpace(entrada.chave) || string.IsNullOrWhiteSpace(entrada.texto))
                {
                    Debug.LogWarning($"Entrada vazia na tabela de textos: {Idioma}");
                    continue;
                }
                if (tabela.ContainsKey(entrada.chave))
                {
                    Debug.LogWarning($"Chave de texto repetida ({Idioma}): {entrada.chave}");
                    continue;
                }
                tabela.Add(entrada.chave, entrada.texto);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reiniciar()
        {
            Idioma = "pt-BR";
            LimparTabela();
        }

        private static void LimparTabela()
        {
            tabela = null;
            ausentes.Clear();
            Versao++;
        }
    }
}
