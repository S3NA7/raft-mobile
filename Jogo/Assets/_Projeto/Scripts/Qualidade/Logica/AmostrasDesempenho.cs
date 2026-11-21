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
            if (duracao <= 0f) return;
            quadros++;
            segundos += duracao;
            if (duracao > piorQuadro) piorQuadro = duracao;
            if (duracao > LimiteTravadaSegundos) travadas++;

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
            // quadrosNoSegundo e tempoNoSegundo NÃO zeram: o segundo incompleto segue para a próxima janela.
            return resumo;
        }
    }
}
