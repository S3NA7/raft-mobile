using System;
using System.Collections.Generic;
using Jogo.Core;

namespace Jogo.Puzzles
{
    /// <summary>Como os gatilhos de um puzzle são avaliados (GDD seção 8.2).</summary>
    public enum TipoCondicaoPuzzle
    {
        /// <summary>Todos os gatilhos listados precisam estar ativos ao mesmo tempo.</summary>
        Todas,
        /// <summary>Pelo menos um gatilho listado precisa estar ativo.</summary>
        Qualquer,
        /// <summary>Os gatilhos precisam ser ativados exatamente nesta ordem; errar reinicia.</summary>
        Sequencia,
        /// <summary>Todos os gatilhos listados precisam estar exatamente no valor alvo (inclusive 0).</summary>
        Combinacao,
    }

    /// <summary>Par (id do gatilho, valor alvo inteiro) usado na regra do puzzle.</summary>
    [Serializable]
    public struct AlvoGatilho
    {
        public string idGatilho;
        public int valorAlvo;

        public AlvoGatilho(string idGatilho, int valorAlvo = 1)
        {
            this.idGatilho = idGatilho;
            this.valorAlvo = valorAlvo;
        }
    }

    /// <summary>Resultado sem alocação de uma avaliação de mudança de gatilho.</summary>
    public struct ResultadoAvaliacaoPuzzle
    {
        public bool resolvido;
        public bool sequenciaReiniciada;
        public int passoSequencia;
    }

    /// <summary>
    /// Lógica pura (C# sem cena, assembly Jogo.Core) que avalia condições de puzzle
    /// sobre estados inteiros de gatilhos identificados por ID estável.
    /// </summary>
    public sealed class LogicaPuzzle
    {
        private readonly TipoCondicaoPuzzle tipo;
        private readonly AlvoGatilho[] alvos;
        private readonly Dictionary<string, int> estados;
        private readonly HashSet<string> idsMonitorados;

        private int passoSequencia;
        private bool resolvido;

        public TipoCondicaoPuzzle Tipo => tipo;
        public bool Resolvido => resolvido;
        public int PassoSequencia => passoSequencia;
        public int QuantidadeAlvos => alvos.Length;

        public LogicaPuzzle(TipoCondicaoPuzzle tipo, IReadOnlyList<AlvoGatilho> alvos)
        {
            this.tipo = tipo;
            int total = alvos != null ? alvos.Count : 0;
            this.alvos = new AlvoGatilho[total];
            estados = new Dictionary<string, int>(total, StringComparer.Ordinal);
            idsMonitorados = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < total; i++)
            {
                AlvoGatilho alvo = alvos[i];
                this.alvos[i] = alvo;
                if (!string.IsNullOrEmpty(alvo.idGatilho))
                {
                    idsMonitorados.Add(alvo.idGatilho);
                    if (!estados.ContainsKey(alvo.idGatilho))
                        estados.Add(alvo.idGatilho, 0);
                }
            }
        }

        /// <summary>Retorna o estado inteiro atual de um gatilho (0 se ainda não registrado).</summary>
        public int ObterValor(string idGatilho)
        {
            if (string.IsNullOrEmpty(idGatilho)) return 0;
            return estados.TryGetValue(idGatilho, out int valor) ? valor : 0;
        }

        /// <summary>Restaura o valor de um gatilho ao carregar o save, sem disparar resolução nem sequência.</summary>
        public void CarregarEstado(string idGatilho, int valor)
        {
            if (string.IsNullOrEmpty(idGatilho)) return;
            estados[idGatilho] = valor;
        }

        /// <summary>Restaura vários gatilhos vindos do save de uma ilha.</summary>
        public void CarregarEstados(IReadOnlyList<ValorGatilho> salvos)
        {
            if (salvos == null) return;
            for (int i = 0; i < salvos.Count; i++)
            {
                ValorGatilho entrada = salvos[i];
                if (!string.IsNullOrEmpty(entrada.id) && idsMonitorados.Contains(entrada.id))
                    estados[entrada.id] = entrada.valor;
            }
        }

        /// <summary>Marca o puzzle como já resolvido (ex.: ao carregar do save).</summary>
        public void MarcarResolvido()
        {
            resolvido = true;
            passoSequencia = alvos.Length;
        }

        /// <summary>Reinicia manualmente o progresso da sequência (não desfaz puzzle já resolvido).</summary>
        public void ReiniciarSequencia()
        {
            if (!resolvido) passoSequencia = 0;
        }

        /// <summary>
        /// Restaura o passo atual de uma sequência vindo do save, sem disparar resolução.
        /// Limita o valor ao intervalo válido [0, QuantidadeAlvos - 1] para evitar índice fora dos limites.
        /// </summary>
        public void RestaurarPassoSequencia(int passo)
        {
            if (resolvido || tipo != TipoCondicaoPuzzle.Sequencia || alvos.Length == 0) return;
            if (passo < 0) passo = 0;
            else if (passo >= alvos.Length) passo = alvos.Length - 1;
            passoSequencia = passo;
        }

        /// <summary>
        /// Reconstrói o passo de uma sequência a partir dos estados já carregados dos gatilhos,
        /// contando quantos passos iniciais consecutivos já estão no valor alvo (reserva para saves antigos
        /// sem registro explícito do passo). Nunca marca o puzzle como resolvido nem ultrapassa o último passo.
        /// </summary>
        public int ReconstruirPassoSequencia()
        {
            if (resolvido || tipo != TipoCondicaoPuzzle.Sequencia || alvos.Length == 0)
                return passoSequencia;

            int passo = 0;
            int limite = alvos.Length - 1;
            for (int i = 0; i < limite; i++)
            {
                AlvoGatilho alvo = alvos[i];
                int valorEsperado = alvo.valorAlvo != 0 ? alvo.valorAlvo : 1;
                if (ObterValor(alvo.idGatilho) != valorEsperado) break;
                passo++;
            }

            passoSequencia = passo;
            return passoSequencia;
        }

        /// <summary>
        /// Registra a mudança de estado inteiro de um gatilho e avalia a condição do puzzle.
        /// Resolve no máximo uma vez; depois disso, novas chamadas retornam resolvido = true sem efeitos.
        /// </summary>
        public ResultadoAvaliacaoPuzzle RegistrarMudanca(string idGatilho, int novoValor)
        {
            if (resolvido)
            {
                return new ResultadoAvaliacaoPuzzle
                {
                    resolvido = true,
                    sequenciaReiniciada = false,
                    passoSequencia = passoSequencia,
                };
            }

            if (string.IsNullOrEmpty(idGatilho) || alvos.Length == 0)
            {
                return new ResultadoAvaliacaoPuzzle
                {
                    resolvido = false,
                    sequenciaReiniciada = false,
                    passoSequencia = passoSequencia,
                };
            }

            int valorAnterior = ObterValor(idGatilho);
            estados[idGatilho] = novoValor;

            if (!idsMonitorados.Contains(idGatilho))
            {
                return new ResultadoAvaliacaoPuzzle
                {
                    resolvido = false,
                    sequenciaReiniciada = false,
                    passoSequencia = passoSequencia,
                };
            }

            bool reiniciou = false;
            switch (tipo)
            {
                case TipoCondicaoPuzzle.Todas:
                    resolvido = AvaliarTodas();
                    break;
                case TipoCondicaoPuzzle.Qualquer:
                    resolvido = AvaliarQualquer();
                    break;
                case TipoCondicaoPuzzle.Combinacao:
                    resolvido = AvaliarCombinacao();
                    break;
                case TipoCondicaoPuzzle.Sequencia:
                    AvaliarSequencia(idGatilho, valorAnterior, novoValor, out reiniciou);
                    break;
            }

            return new ResultadoAvaliacaoPuzzle
            {
                resolvido = resolvido,
                sequenciaReiniciada = reiniciou,
                passoSequencia = passoSequencia,
            };
        }

        /// <summary>Avalia o estado atual para condições não-sequenciais (útil se o estado inicial já satisfaz).</summary>
        public bool AvaliarEstadoAtual()
        {
            if (resolvido) return true;
            if (alvos.Length == 0) return false;

            switch (tipo)
            {
                case TipoCondicaoPuzzle.Todas:
                    resolvido = AvaliarTodas();
                    break;
                case TipoCondicaoPuzzle.Qualquer:
                    resolvido = AvaliarQualquer();
                    break;
                case TipoCondicaoPuzzle.Combinacao:
                    resolvido = AvaliarCombinacao();
                    break;
            }
            return resolvido;
        }

        private bool AvaliarTodas()
        {
            for (int i = 0; i < alvos.Length; i++)
            {
                if (!GatilhoAtivo(alvos[i])) return false;
            }
            return true;
        }

        private bool AvaliarQualquer()
        {
            for (int i = 0; i < alvos.Length; i++)
            {
                if (GatilhoAtivo(alvos[i])) return true;
            }
            return false;
        }

        private bool AvaliarCombinacao()
        {
            for (int i = 0; i < alvos.Length; i++)
            {
                AlvoGatilho alvo = alvos[i];
                if (ObterValor(alvo.idGatilho) != alvo.valorAlvo) return false;
            }
            return true;
        }

        private void AvaliarSequencia(string idGatilho, int valorAnterior, int novoValor, out bool reiniciou)
        {
            reiniciou = false;

            // Sem mudança real de valor (chamada duplicada) ou desativação (ex.: saiu da placa): ignora.
            if (novoValor == valorAnterior || novoValor == 0) return;

            if (passoSequencia < 0 || passoSequencia >= alvos.Length)
                passoSequencia = 0;

            AlvoGatilho esperado = alvos[passoSequencia];
            int valorEsperado = esperado.valorAlvo != 0 ? esperado.valorAlvo : 1;

            if (string.Equals(idGatilho, esperado.idGatilho, StringComparison.Ordinal))
            {
                if (novoValor == valorEsperado)
                {
                    passoSequencia++;
                    if (passoSequencia >= alvos.Length) resolvido = true;
                }
                return;
            }

            // Outro gatilho do puzzle foi ativado fora de ordem: reinicia a sequência do começo.
            passoSequencia = 0;
            reiniciou = true;
        }

        private bool GatilhoAtivo(in AlvoGatilho alvo)
        {
            int valor = ObterValor(alvo.idGatilho);
            if (alvo.valorAlvo > 0) return valor >= alvo.valorAlvo;
            if (alvo.valorAlvo < 0) return valor == alvo.valorAlvo;
            return valor != 0;
        }
    }
}
