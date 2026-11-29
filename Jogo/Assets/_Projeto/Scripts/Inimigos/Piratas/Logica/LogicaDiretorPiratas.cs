using System;

namespace Jogo.Core
{
    /// <summary>
    /// Regras puras do diretor para navios piratas (E9, GDD 11 e 20):
    /// - Tier 1 liberado a partir do nível 6 (<see cref="NivelMinimoTier1"/>);
    /// - No máximo 1 navio ativo por vez;
    /// - Intervalo de 15 a 25 minutos de jogo entre navios;
    /// - Enquanto o navio está ameaçando/em combate, NUNCA lança avião (GDD 12.1).
    /// </summary>
    public static class LogicaDiretorPiratas
    {
        public const int NivelMinimoTier1 = 6;
        public const double PrimeiroNavioApos = 90d;      // 1,5 min depois de liberar
        public const double IntervaloMinimo = 15d * 60d;  // 15 min
        public const double IntervaloMaximo = 25d * 60d;  // 25 min
        public const double AdiamentoSeOcupado = 60d;     // tenta de novo em 1 min

        /// <summary>Quando agendar o primeiro navio (tempo de jogo ou contagem regressiva).</summary>
        public static double PrimeiroNavio(double tempoAgora) => tempoAgora + PrimeiroNavioApos;

        /// <summary>Próximo navio depois que o anterior terminou (sorteio de 0 a 1).</summary>
        public static double ProximoNavio(double tempoAgora, float sorteio)
        {
            if (sorteio < 0f) sorteio = 0f;
            if (sorteio > 1f) sorteio = 1f;
            return tempoAgora + IntervaloMinimo + (IntervaloMaximo - IntervaloMinimo) * sorteio;
        }

        /// <summary>
        /// Pode lançar um navio pirata agora? Exige desbloqueio, nível mínimo, horário vencido e nenhum
        /// outro encontro ativo. O chamador fornece o respiro após retorno, chegada à ilha ou outro
        /// encontro; enquanto houver impedimento, devolve false e o horário para tentar novamente.
        /// </summary>
        public static bool PodeLancarNavio(bool liberado, int nivel, double tempoAgora, double agendado,
            bool navioAtivo, out double adiarPara, bool aviaoAtivo = false, double respiroRestante = 0d)
        {
            adiarPara = agendado;
            if (!liberado || nivel < NivelMinimoTier1 || agendado < 0d || tempoAgora < agendado) return false;
            // Respiro calculado por LogicaDiretorEncontros.RespiroRestante com os tempos da partida.
            // Bloquear todo voo ativo também impede tempestade + navio + avião, em qualquer ordem.
            if (navioAtivo || aviaoAtivo || respiroRestante > 0d)
            {
                adiarPara = tempoAgora + Math.Max(AdiamentoSeOcupado, respiroRestante);
                return false;
            }
            return true;
        }

        /// <summary>
        /// Há combate pirata ativo que impede o lançamento de aviões?
        /// Bloqueia enquanto o navio está avistado, aproximando ou em combate; após rendição/saque, libera.
        /// </summary>
        public static bool EmCombatePirata(bool temNavioAtivo, EstadoNavio estado)
        {
            if (!temNavioAtivo) return false;
            return estado == EstadoNavio.Avistado
                || estado == EstadoNavio.Aproximando
                || estado == EstadoNavio.Combate;
        }
    }
}
