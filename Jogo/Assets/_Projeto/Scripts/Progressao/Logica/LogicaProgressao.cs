using System;
using System.Collections.Generic;
using Jogo.Core;
using UnityEngine;

namespace Jogo.Progressao
{
    /// <summary>Resultado sem alocação de uma tentativa de ganhar XP.</summary>
    public struct ResultadoGanhoXP
    {
        public int xpConcedido;
        public int nivelAnterior;
        public int nivelAtual;
        public bool bloqueadoPorTeto;
        public bool jaPremiado;

        public bool SubiuDeNivel => nivelAtual > nivelAnterior;
    }

    /// <summary>
    /// Lógica pura de progressão (E2, GDD seção 5), no assembly Jogo.Core e sem dependência da cena.
    /// Opera diretamente sobre <see cref="DadosProgressao"/> (parte do <see cref="EstadoJogo"/>)
    /// usando os números de <see cref="ConfigProgressao"/>.
    /// </summary>
    public sealed class LogicaProgressao
    {
        private readonly ConfigProgressao config;
        private readonly DadosProgressao dados;

        public LogicaProgressao(ConfigProgressao config, DadosProgressao dados)
        {
            this.config = config ?? throw new ArgumentNullException(nameof(config));
            this.dados = dados ?? throw new ArgumentNullException(nameof(dados));
            NormalizarDados();
        }

        public ConfigProgressao Config => config;
        public DadosProgressao Dados => dados;

        public int Nivel => dados.nivel;
        public int XP => dados.xp;
        public int NivelMaximo => Mathf.Max(1, config.nivelMaximo);
        public bool NoNivelMaximo => dados.nivel >= NivelMaximo;

        /// <summary>XP necessário para passar do nível informado para o próximo (0 se já está no máximo).</summary>
        public int XPParaProximoNivel(int nivel)
        {
            int maximo = NivelMaximo;
            if (nivel >= maximo) return 0;
            int n = nivel < 1 ? 1 : nivel;
            int necessario = config.xpBase + config.xpPorNivel * n;
            return necessario > 0 ? necessario : 1;
        }

        /// <summary>XP necessário para sair do nível atual (0 se já está no nível máximo).</summary>
        public int XPProximoNivel => XPParaProximoNivel(dados.nivel);

        /// <summary>Fração de progresso no nível atual (0 a 1; 1 no nível máximo).</summary>
        public float FracaoNivel
        {
            get
            {
                if (NoNivelMaximo) return 1f;
                int necessario = XPParaProximoNivel(dados.nivel);
                return necessario > 0 ? Mathf.Clamp01((float)dados.xp / necessario) : 1f;
            }
        }

        /// <summary>Soma de XP necessária para ir do nível 1 ao nível máximo.</summary>
        public int XPTotalAteMaximo()
        {
            int total = 0;
            int maximo = NivelMaximo;
            for (int n = 1; n < maximo; n++)
                total += XPParaProximoNivel(n);
            return total;
        }

        /// <summary>Este id de desbloqueio já foi liberado?</summary>
        public bool Desbloqueado(string id)
        {
            if (string.IsNullOrEmpty(id) || dados.desbloqueios == null) return false;
            return ContemTexto(dados.desbloqueios, id);
        }

        /// <summary>Este id único (receita, ilha, puzzle, colecionável) já rendeu o XP de primeira vez?</summary>
        public bool JaPremiado(string idUnico)
        {
            if (string.IsNullOrEmpty(idUnico) || dados.receitasPremiadas == null) return false;
            return ContemTexto(dados.receitasPremiadas, idUnico);
        }

        /// <summary>Quanto de XP esta fonte já rendeu na janela atual (considerando o tempo de jogo informado).</summary>
        public int XPNaJanelaAtual(string fonte, double tempoDeJogo)
        {
            if (string.IsNullOrEmpty(fonte) || JanelaExpirou(tempoDeJogo)) return 0;
            int indice = IndiceContador(fonte);
            return indice >= 0 ? dados.xpNaJanela[indice].xp : 0;
        }

        /// <summary>
        /// Concede XP de uma fonte, aplicando:
        /// 1. verificação de "primeira vez" quando <paramref name="idUnico"/> é informado;
        /// 2. teto por janela de tempo de jogo (ex.: 10 min) conforme <see cref="ConfigProgressao"/>;
        /// 3. subida de um ou vários níveis até o máximo, registrando os desbloqueios.
        /// Preenche <paramref name="novosDesbloqueios"/> (se fornecido) sem alocar novas listas.
        /// </summary>
        public ResultadoGanhoXP GanharXP(
            string fonte,
            int xp,
            double tempoDeJogo,
            string idUnico = null,
            List<DesbloqueioNivel> novosDesbloqueios = null)
        {
            novosDesbloqueios?.Clear();
            var resultado = new ResultadoGanhoXP
            {
                nivelAnterior = dados.nivel,
                nivelAtual = dados.nivel,
            };

            if (xp <= 0) return resultado;

            // 1. "Primeira vez" por id único (receitas, ilhas, puzzles, colecionáveis).
            bool temIdUnico = !string.IsNullOrEmpty(idUnico);
            if (temIdUnico && ContemTexto(dados.receitasPremiadas, idUnico))
            {
                resultado.jaPremiado = true;
                return resultado;
            }

            // 2. Janela do teto anti-grind (tempo de jogo em segundos).
            AtualizarJanela(tempoDeJogo);

            int xpEfetivo = xp;
            int teto = config.TetoPorJanela(fonte);
            if (teto > 0 && !string.IsNullOrEmpty(fonte))
            {
                int jaGanho = XPNoContador(fonte);
                int restante = teto - jaGanho;
                if (restante <= 0)
                {
                    resultado.bloqueadoPorTeto = true;
                    return resultado;
                }
                if (xpEfetivo > restante)
                {
                    xpEfetivo = restante;
                    resultado.bloqueadoPorTeto = true;
                }
            }

            // Registra o id único agora que a ação foi validada (mesmo no nível máximo, não repete).
            if (temIdUnico) dados.receitasPremiadas.Add(idUnico);

            if (NoNivelMaximo)
            {
                dados.xp = 0;
                return resultado;
            }

            // Contabiliza na janela só o XP realmente concedido.
            if (teto > 0 && !string.IsNullOrEmpty(fonte))
                SomarNoContador(fonte, xpEfetivo);

            // 3. Soma XP e sobe quantos níveis forem necessários.
            dados.xp += xpEfetivo;
            resultado.xpConcedido = xpEfetivo;

            int maximo = NivelMaximo;
            while (dados.nivel < maximo)
            {
                int necessario = XPParaProximoNivel(dados.nivel);
                if (dados.xp < necessario) break;
                dados.xp -= necessario;
                dados.nivel++;
                ColetarDesbloqueiosDoNivel(dados.nivel, novosDesbloqueios);
            }

            if (dados.nivel >= maximo)
            {
                dados.nivel = maximo;
                dados.xp = 0;
            }

            resultado.nivelAtual = dados.nivel;
            return resultado;
        }

        /// <summary>Garante que todos os desbloqueios até o nível atual estejam presentes na lista salva.</summary>
        public void SincronizarDesbloqueios()
        {
            if (config.desbloqueios == null) return;
            for (int i = 0; i < config.desbloqueios.Length; i++)
            {
                DesbloqueioNivel item = config.desbloqueios[i];
                if (item.nivel <= dados.nivel && !string.IsNullOrEmpty(item.id) && !ContemTexto(dados.desbloqueios, item.id))
                    dados.desbloqueios.Add(item.id);
            }
        }

        /// <summary>Preenche a lista de destino com os desbloqueios configurados exatamente para aquele nível.</summary>
        public void DesbloqueiosDoNivel(int nivel, List<DesbloqueioNivel> destino)
        {
            if (destino == null) return;
            destino.Clear();
            if (config.desbloqueios == null) return;
            for (int i = 0; i < config.desbloqueios.Length; i++)
            {
                if (config.desbloqueios[i].nivel == nivel)
                    destino.Add(config.desbloqueios[i]);
            }
        }

        private void NormalizarDados()
        {
            if (dados.desbloqueios == null) dados.desbloqueios = new List<string>();
            if (dados.receitasPremiadas == null) dados.receitasPremiadas = new List<string>();
            if (dados.xpNaJanela == null) dados.xpNaJanela = new List<ContadorXP>();

            int maximo = NivelMaximo;
            if (dados.nivel < 1) dados.nivel = 1;
            if (dados.nivel >= maximo)
            {
                dados.nivel = maximo;
                dados.xp = 0;
            }
            else if (dados.xp < 0)
            {
                dados.xp = 0;
            }

            if (dados.inicioJanelaXP < 0d) dados.inicioJanelaXP = 0d;
            SincronizarDesbloqueios();
        }

        private bool JanelaExpirou(double tempoDeJogo)
        {
            double duracao = config.duracaoJanelaSegundos > 0d ? config.duracaoJanelaSegundos : 600d;
            if (tempoDeJogo < dados.inicioJanelaXP) return true;
            return (tempoDeJogo - dados.inicioJanelaXP) >= duracao;
        }

        private void AtualizarJanela(double tempoDeJogo)
        {
            double tempo = tempoDeJogo > 0d ? tempoDeJogo : 0d;
            if (JanelaExpirou(tempo))
            {
                dados.xpNaJanela.Clear();
                dados.inicioJanelaXP = tempo;
            }
        }

        private int IndiceContador(string fonte)
        {
            for (int i = 0; i < dados.xpNaJanela.Count; i++)
            {
                if (string.Equals(dados.xpNaJanela[i].fonte, fonte, StringComparison.Ordinal))
                    return i;
            }
            return -1;
        }

        private int XPNoContador(string fonte)
        {
            int indice = IndiceContador(fonte);
            return indice >= 0 ? dados.xpNaJanela[indice].xp : 0;
        }

        private void SomarNoContador(string fonte, int delta)
        {
            int indice = IndiceContador(fonte);
            if (indice >= 0)
            {
                ContadorXP contador = dados.xpNaJanela[indice];
                contador.xp += delta;
                dados.xpNaJanela[indice] = contador;
            }
            else
            {
                dados.xpNaJanela.Add(new ContadorXP { fonte = fonte, xp = delta });
            }
        }

        private void ColetarDesbloqueiosDoNivel(int nivel, List<DesbloqueioNivel> destino)
        {
            if (config.desbloqueios == null) return;
            for (int i = 0; i < config.desbloqueios.Length; i++)
            {
                DesbloqueioNivel item = config.desbloqueios[i];
                if (item.nivel != nivel) continue;
                if (!string.IsNullOrEmpty(item.id) && !ContemTexto(dados.desbloqueios, item.id))
                    dados.desbloqueios.Add(item.id);
                destino?.Add(item);
            }
        }

        private static bool ContemTexto(List<string> lista, string valor)
        {
            for (int i = 0; i < lista.Count; i++)
            {
                if (string.Equals(lista[i], valor, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }
    }
}
