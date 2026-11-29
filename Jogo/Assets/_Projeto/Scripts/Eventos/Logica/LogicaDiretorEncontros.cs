namespace Jogo.Core
{
    /// <summary>
    /// Agenda dos encontros (E7, GDD 12.1 e 20): o primeiro avião vem logo depois de liberar, depois a cada
    /// 12 a 20 minutos de jogo, NUNCA durante combate com piratas e no máximo um por vez. Conta pura:
    /// recebe o tempo de jogo e um sorteio (0..1) para ficar testável e repetível.
    /// </summary>
    public static class LogicaDiretorEncontros
    {
        public const double PrimeiroAviaoApos = 60d;   // segundos depois de liberar
        public const double IntervaloMinimo = 12d * 60d;
        public const double IntervaloMaximo = 20d * 60d;
        public const double AdiamentoSeOcupado = 45d; // tenta de novo daqui a pouco

        /// <summary>Quando agendar o primeiro voo (tempo de jogo absoluto).</summary>
        public static double PrimeiroVoo(double tempoAgora) => tempoAgora + PrimeiroAviaoApos;

        /// <summary>Próximo voo depois de um que acabou de passar (sorteio de 0 a 1).</summary>
        public static double ProximoVoo(double tempoAgora, float sorteio)
        {
            if (sorteio < 0f) sorteio = 0f;
            if (sorteio > 1f) sorteio = 1f;
            return tempoAgora + IntervaloMinimo + (IntervaloMaximo - IntervaloMinimo) * sorteio;
        }

        /// <summary>
        /// Pode lançar o avião agora? Liberado, chegou a hora, sem outro encontro ativo e fora do respiro.
        /// Se for hora mas estiver ocupado, devolve false e o novo horário em <paramref name="adiarPara"/>.
        /// O chamador calcula respiroRestante com RespiroRestante e informa também navios em saque.
        /// </summary>
        public static bool PodeLancarAviao(bool liberado, double tempoAgora, double agendado, bool aviaoAtivo,
            bool combatePirata, out double adiarPara, bool navioAtivo = false, double respiroRestante = 0d)
        {
            adiarPara = agendado;
            if (!liberado || agendado < 0d || tempoAgora < agendado) return false;
            // Impede a sobreposição mesmo durante o saque: se a tempestade começar depois,
            // nunca encontrará avião e navio juntos. Não depende da ordem de avaliação dos encontros.
            if (aviaoAtivo || combatePirata || navioAtivo || respiroRestante > 0d)
            {
                adiarPara = tempoAgora + System.Math.Max(AdiamentoSeOcupado, respiroRestante);
                return false;
            }
            return true;
        }

        /// <summary>
        /// Janela de respiro, em segundos de jogo (pausa não conta). O chamador fornece os tempos
        /// decorridos e as durações vindas do balanceamento; não há relógio nem estado global aqui.
        /// Use PositiveInfinity quando o evento nunca ocorreu. A chegada conta desde entrar na área
        /// próxima da ilha, sem reiniciar a cada quadro; o retorno conta desde reviver/renascer.
        /// Para aviões, passe zero nas durações de retorno/ilha; para navios, aplique as três janelas.
        /// </summary>
        public static double RespiroRestante(double segundosDesdeRetorno, double segundosDesdeChegadaIlha,
            double segundosDesdeOutroEncontro, double respiroAposRetorno, double respiroNaIlha,
            double intervaloEntreEncontros)
        {
            return System.Math.Max(EsperaRestante(segundosDesdeRetorno, respiroAposRetorno),
                System.Math.Max(EsperaRestante(segundosDesdeChegadaIlha, respiroNaIlha),
                    EsperaRestante(segundosDesdeOutroEncontro, intervaloEntreEncontros)));
        }

        private static double EsperaRestante(double decorrido, double duracao)
        {
            return System.Math.Max(0d, duracao - System.Math.Max(0d, decorrido));
        }
    }
}
