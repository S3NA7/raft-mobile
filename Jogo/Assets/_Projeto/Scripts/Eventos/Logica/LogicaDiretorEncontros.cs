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
        /// Pode lançar o avião agora? Liberado, chegou a hora, nenhum avião no céu e sem combate pirata.
        /// Se for hora mas estiver ocupado, devolve false e o novo horário em <paramref name="adiarPara"/>.
        /// </summary>
        public static bool PodeLancarAviao(bool liberado, double tempoAgora, double agendado, bool aviaoAtivo,
            bool combatePirata, out double adiarPara)
        {
            adiarPara = agendado;
            if (!liberado || agendado < 0d || tempoAgora < agendado) return false;
            if (aviaoAtivo || combatePirata)
            {
                adiarPara = tempoAgora + AdiamentoSeOcupado;
                return false;
            }
            return true;
        }
    }
}
