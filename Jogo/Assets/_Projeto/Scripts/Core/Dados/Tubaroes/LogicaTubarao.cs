using System;
using System.Collections.Generic;

namespace Jogo.Core
{
    /// <summary>Cópia dos ajustes da espécie. Não referencia o assembly Jogo nem objetos de cena.</summary>
    public readonly struct ParametrosTubarao
    {
        public readonly string id;
        public readonly float vida, invulnerabilidade, tempoSemApanhar, tempoRenascer;
        public readonly int golpesParaEspantar, atoMinimo;

        public ParametrosTubarao(string id, float vida, float invulnerabilidade, float tempoSemApanhar,
            float tempoRenascer, int golpesParaEspantar, int atoMinimo)
        {
            this.id = id;
            this.vida = vida;
            this.invulnerabilidade = invulnerabilidade;
            this.tempoSemApanhar = tempoSemApanhar;
            this.tempoRenascer = tempoRenascer;
            this.golpesParaEspantar = golpesParaEspantar;
            this.atoMinimo = atoMinimo;
        }

        public bool Validos => !string.IsNullOrEmpty(id) && LogicaTubarao.Finito(vida) && vida > 0f
            && LogicaTubarao.Finito(invulnerabilidade) && invulnerabilidade >= 0f
            && LogicaTubarao.Finito(tempoSemApanhar) && tempoSemApanhar > invulnerabilidade
            && LogicaTubarao.Finito(tempoRenascer) && tempoRenascer > 0f
            && golpesParaEspantar > 0 && atoMinimo >= 1;
    }

    public enum ResultadoGolpeTubarao { Barrado, Atingido, Recuou, Morreu }

    /// <summary>
    /// Uma instância por tubarão, guardada num CAMPO (struct mutável). Sem física, eventos ou alocações
    /// nas operações. O dono fornece um DadosTubarao já alocado e o relógio salvo de jogo.
    /// DadosTubarao.vida fica em pontos BASE da espécie, antes da escala cooperativa: a fração sobrevive
    /// ao carregamento com outro número de jogadores. Nunca grave VidaAtual diretamente no save.
    /// Ajustar a vida-base do asset entre versões ainda exige migração da fração pelo integrador.
    /// </summary>
    public struct LogicaTubarao
    {
        public const string IdComum = "comum";
        public const string IdMartelo = "martelo";
        public const int LimiteAbsoluto = 2; // Contrato V2-03.

        private readonly ParametrosTubarao parametros;
        private readonly DadosTubarao dados;
        private double fracaoVida, ultimoTempo, ultimoGolpe, invulneravelAte;
        private float vidaMaxima;
        private int golpes;
        private bool temGolpe;

        public bool Vivo => dados != null && fracaoVida > 0d;
        public double FracaoVida => fracaoVida;
        public float VidaMaxima => vidaMaxima;
        public float VidaAtual => Pontos(fracaoVida, vidaMaxima);
        public double RenasceEm => dados != null ? dados.renasceEm : -1d;
        public double InvulneravelAte => invulneravelAte;
        public int GolpesFaltantes => Math.Max(0, parametros.golpesParaEspantar - golpes);

        /// <summary>Carregar não renasce automaticamente, mesmo se a hora já passou.</summary>
        public LogicaTubarao(in ParametrosTubarao parametros, DadosTubarao dados, double tempoDeJogo,
            EscalaCoop escala = null, int jogadores = 1)
        {
            this = default;
            if (!parametros.Validos) throw new ArgumentException("Parâmetros de tubarão inválidos.", nameof(parametros));
            if (dados == null) throw new ArgumentNullException(nameof(dados));
            if (NormalizarEspecie(dados.especie) != parametros.id)
                throw new ArgumentException("Resolva a espécie salva antes de carregar o tubarão.", nameof(parametros));
            this.parametros = parametros;
            this.dados = dados;
            ultimoTempo = Finito(tempoDeJogo) && tempoDeJogo >= 0d ? tempoDeJogo : 0d;
            // Prazo válido é autoridade: vida negativa não ressuscita um morto salvo.
            bool morto = (Finito(dados.renasceEm) && dados.renasceEm >= 0d) || dados.vida == 0f;
            fracaoVida = morto ? 0d : !Finito(dados.vida) || dados.vida < 0f
                ? 1d : Math.Min(1d, (double)dados.vida / parametros.vida);
            dados.especie = parametros.id;
            dados.renasceEm = morto ? Finito(dados.renasceEm) && dados.renasceEm >= 0d
                ? dados.renasceEm : SomarPrazo(ultimoTempo, parametros.tempoRenascer) : -1d;
            AtualizarJogadores(escala, jogadores);
        }

        /// <summary>Relógio inválido ou regressivo é rejeitado; não adianta nem reinicia os prazos.</summary>
        public bool Atualizar(double tempoDeJogo)
        {
            if (dados == null || !Finito(tempoDeJogo) || tempoDeJogo < ultimoTempo) return false;
            ultimoTempo = tempoDeJogo;
            if (temGolpe && tempoDeJogo >= SomarPrazo(ultimoGolpe, parametros.tempoSemApanhar)) Recuar();
            return true;
        }

        public ResultadoGolpeTubarao ReceberGolpe(float dano, double tempoDeJogo)
        {
            if (!Finito(dano) || dano <= 0f || !Atualizar(tempoDeJogo) || !Vivo
                || tempoDeJogo < invulneravelAte) return ResultadoGolpeTubarao.Barrado;
            // Dano continua em pontos reais; só a representação do save usa pontos-base.
            double restante = (double)VidaAtual - dano;
            fracaoVida = restante <= 0d ? 0d : restante / vidaMaxima;
            ultimoGolpe = tempoDeJogo;
            temGolpe = true;
            invulneravelAte = SomarPrazo(tempoDeJogo, parametros.invulnerabilidade);
            if (!Vivo)
            {
                dados.renasceEm = SomarPrazo(tempoDeJogo, parametros.tempoRenascer);
                Recuar();
                GravarVida();
                return ResultadoGolpeTubarao.Morreu;
            }
            golpes++;
            GravarVida();
            if (golpes < parametros.golpesParaEspantar) return ResultadoGolpeTubarao.Atingido;
            Recuar();
            return ResultadoGolpeTubarao.Recuou;
        }

        /// <summary>Recuo externo também limpa a sequência, mas nunca cancela a invulnerabilidade.</summary>
        public void Recuar() { golpes = 0; temGolpe = false; }

        public bool TentarRenascer(double tempoDeJogo)
        {
            if (!Atualizar(tempoDeJogo) || Vivo || tempoDeJogo < dados.renasceEm) return false;
            fracaoVida = 1d;
            dados.renasceEm = -1d;
            invulneravelAte = 0d;
            Recuar();
            GravarVida();
            return true;
        }

        /// <summary>Entrada/saída não muda a fração, não dispara morte e não reinicia respawn.</summary>
        public void AtualizarJogadores(EscalaCoop escala, int jogadores)
        {
            if (dados == null) return;
            float multiplicador = escala != null ? escala.Multiplicador(jogadores) : 1f;
            // Escala zero não pode matar; valor inválido volta à escala neutra.
            if (!Finito(multiplicador) || multiplicador <= 0f) multiplicador = 1f;
            vidaMaxima = (float)Math.Min(float.MaxValue, (double)parametros.vida * multiplicador);
            if (vidaMaxima <= 0f) vidaMaxima = float.Epsilon;
            GravarVida();
        }

        private void GravarVida() => dados.vida = Pontos(fracaoVida, parametros.vida);

        private static float Pontos(double fracao, float maximo)
        {
            if (fracao <= 0d) return 0f;
            float pontos = (float)(fracao * maximo);
            return pontos > 0f ? pontos : float.Epsilon;
        }

        public static string NormalizarEspecie(string id) => id == IdMartelo ? IdMartelo : IdComum;

        public static bool PodeAparecer(in ParametrosTubarao especie, int ato)
            => especie.Validos && ato >= especie.atoMinimo;

        public static int LimiteAtivos(bool aguasAvancadas, int jogadores)
            => aguasAvancadas || jogadores > 1 ? LimiteAbsoluto : 1;

        public static bool PodeAdicionar(int ativos, bool aguasAvancadas, int jogadores)
            => ativos >= 0 && ativos < LimiteAtivos(aguasAvancadas, jogadores);

        /// <summary>
        /// Leitura da lista v4 ou do campo legado. Não cria lista/registro nem altera a lista recebida.
        /// O gerente fornece destino pré-alocado e registra-o uma vez, na carga. O slot 1 ausente não
        /// nasce implicitamente. Nunca remova um slot morto para liberar outra vaga.
        /// </summary>
        public static bool CopiarRegistroOuLegado(List<DadosTubarao> registros, int indice,
            double renasceLegado, DadosTubarao destino)
        {
            if (destino == null || indice < 0 || indice >= LimiteAbsoluto) return false;
            DadosTubarao origem = registros != null && indice < registros.Count ? registros[indice] : null;
            if (origem == null && indice != 0) return false;
            destino.especie = origem != null ? NormalizarEspecie(origem.especie) : IdComum;
            destino.vida = origem != null ? origem.vida : -1f;
            destino.renasceEm = origem != null ? origem.renasceEm : renasceLegado;
            return true;
        }

        internal static bool Finito(double valor) => !double.IsNaN(valor) && !double.IsInfinity(valor);
        private static double SomarPrazo(double tempo, double duracao)
            => tempo > double.MaxValue - duracao ? double.MaxValue : tempo + duracao;
    }
}
