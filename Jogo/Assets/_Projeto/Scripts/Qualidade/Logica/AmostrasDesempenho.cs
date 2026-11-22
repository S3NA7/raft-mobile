namespace Jogo.Qualidade
{
    /// <summary>Resumo de uma janela de tempo medida pelo <see cref="AmostrasDesempenho"/>.</summary>
    public struct ResumoDesempenho
    {
        public int quadros;
        public float segundos;
        public float fpsMedio;
        /// <summary>O pior segundo da janela (fps do segundo mais lento).</summary>
        public float fpsMinimo;
        public float msMedio;
        /// <summary>O quadro mais demorado da janela, em milissegundos.</summary>
        public float msPior;
        /// <summary>Quadros que demoraram mais de 100 ms (travada que o jogador percebe).</summary>
        public int travadas;
        /// <summary>
        /// "1% pior": a duração média do 1% de quadros mais lentos da janela, em milissegundos
        /// (precisão de 0,25 ms até 100 ms; acima disso, a média real dos quadros longos).
        /// </summary>
        public float msPior1Porcento;
    }

    /// <summary>
    /// Junta o tempo de cada quadro e calcula fps médio, pior segundo, pior quadro e travadas.
    /// Lógica pura (sem Unity), não cria lixo de memória: serve para o medidor e para os testes.
    /// </summary>
    public class AmostrasDesempenho
    {
        public const float LimiteTravadaSegundos = 0.1f;

        /// <summary>Trecho mínimo de um segundo incompleto para entrar no "pior segundo".</summary>
        public const float TrechoMinimoParcial = 0.25f;

        // Histogramas da duração dos quadros, para o "1% pior" sem guardar cada quadro (sem lixo):
        // fino (0,25 ms) até 100 ms, grosso (10 ms) de 100 ms a 2 s; acima de 2 s, a média real.
        public const float LarguraFaixaMs = 0.25f;
        public const float LarguraFaixaLongaMs = 10f;
        private const int Faixas = 400;       // 0 a 100 ms
        private const int FaixasLongas = 190; // 100 ms a 2 s
        private const float InicioLongasMs = Faixas * LarguraFaixaMs;
        private readonly int[] histograma = new int[Faixas];
        private readonly int[] histogramaLongo = new int[FaixasLongas];
        private int quadrosMuitoLongos;       // acima de 2 s
        private float somaMuitoLongosMs;

        private int quadros;
        private float segundos;
        private float piorQuadro;
        private int travadas;

        // Sub-janelas de 1 segundo, para achar o pior segundo.
        private int quadrosNoSegundo;
        private float tempoNoSegundo;
        private float menorFpsPorSegundo = float.MaxValue;

        public float SegundosAcumulados => segundos;

        /// <summary>Registra um quadro que levou <paramref name="duracao"/> segundos.</summary>
        public void Registrar(float duracao)
        {
            // NaN, infinito e zero não são quadros de verdade (e quebrariam o histograma).
            if (!(duracao > 0f) || float.IsInfinity(duracao)) return;
            quadros++;
            segundos += duracao;
            if (duracao > piorQuadro) piorQuadro = duracao;
            if (duracao > LimiteTravadaSegundos) travadas++;

            // Os limites são conferidos em float antes de virar índice (sem estouro de int).
            float ms = duracao * 1000f;
            if (ms < InicioLongasMs) histograma[System.Math.Min((int)(ms / LarguraFaixaMs), Faixas - 1)]++;
            else if (ms < InicioLongasMs + FaixasLongas * LarguraFaixaLongaMs)
                histogramaLongo[System.Math.Min((int)((ms - InicioLongasMs) / LarguraFaixaLongaMs), FaixasLongas - 1)]++;
            else
            {
                quadrosMuitoLongos++;
                somaMuitoLongosMs += ms;
            }

            quadrosNoSegundo++;
            tempoNoSegundo += duracao;
            if (tempoNoSegundo >= 1f)
            {
                float fps = quadrosNoSegundo / tempoNoSegundo;
                if (fps < menorFpsPorSegundo) menorFpsPorSegundo = fps;
                quadrosNoSegundo = 0;
                tempoNoSegundo = 0f;
            }
        }

        /// <summary>
        /// Devolve o resumo da janela e começa uma nova. O segundo que ainda não terminou continua
        /// na próxima janela (senão uma queda logo antes do fechamento sumiria do "pior segundo").
        /// </summary>
        public ResumoDesempenho Fechar()
        {
            var resumo = new ResumoDesempenho
            {
                quadros = quadros,
                segundos = segundos,
                fpsMedio = segundos > 0f ? quadros / segundos : 0f,
                msMedio = quadros > 0 ? segundos / quadros * 1000f : 0f,
                msPior = piorQuadro * 1000f,
                travadas = travadas,
                msPior1Porcento = MediaDoPior1Porcento(),
            };
            // Janela menor que 1 s: o pior segundo é a própria janela.
            resumo.fpsMinimo = menorFpsPorSegundo < float.MaxValue ? menorFpsPorSegundo : resumo.fpsMedio;
            // O segundo incompleto também conta agora (se já tiver tempo suficiente para não ser ruído),
            // para uma queda logo antes do fechamento aparecer nesta janela, e não só na próxima.
            if (tempoNoSegundo >= TrechoMinimoParcial)
            {
                float fpsParcial = quadrosNoSegundo / tempoNoSegundo;
                if (fpsParcial < resumo.fpsMinimo) resumo.fpsMinimo = fpsParcial;
            }

            quadros = 0;
            segundos = 0f;
            piorQuadro = 0f;
            travadas = 0;
            menorFpsPorSegundo = float.MaxValue;
            System.Array.Clear(histograma, 0, Faixas);
            System.Array.Clear(histogramaLongo, 0, FaixasLongas);
            quadrosMuitoLongos = 0;
            somaMuitoLongosMs = 0f;
            // quadrosNoSegundo e tempoNoSegundo NÃO zeram: o segundo incompleto segue para a próxima janela.
            return resumo;
        }

        /// <summary>Média dos quadros mais lentos: 1% dos quadros (pelo menos 1), do mais lento para baixo.</summary>
        private float MediaDoPior1Porcento()
        {
            if (quadros == 0) return 0f;
            int quantos = (quadros + 99) / 100; // arredonda para cima
            int faltam = quantos;
            float soma = 0f;

            // Os quadros acima de 2 s (raríssimos) entram com a média real deles.
            if (quadrosMuitoLongos > 0)
            {
                int usados = quadrosMuitoLongos < faltam ? quadrosMuitoLongos : faltam;
                soma += somaMuitoLongosMs / quadrosMuitoLongos * usados;
                faltam -= usados;
            }
            for (int i = FaixasLongas - 1; i >= 0 && faltam > 0; i--)
            {
                int usados = histogramaLongo[i] < faltam ? histogramaLongo[i] : faltam;
                soma += (InicioLongasMs + (i + 0.5f) * LarguraFaixaLongaMs) * usados; // meio da faixa
                faltam -= usados;
            }
            for (int i = Faixas - 1; i >= 0 && faltam > 0; i--)
            {
                int usados = histograma[i] < faltam ? histograma[i] : faltam;
                soma += (i + 0.5f) * LarguraFaixaMs * usados;
                faltam -= usados;
            }
            return soma / quantos;
        }
    }
}
