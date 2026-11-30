using System;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Papéis dos esqueletos da invasão (V2-04, KayKit Skeletons).</summary>
    public enum TipoEsqueleto
    {
        Marujo = 0,
        Guerreiro = 1,
        Atirador = 2,
    }

    /// <summary>Estados da máquina pura de um esqueleto pirata (V2-04).</summary>
    public enum EstadoEsqueleto
    {
        Parado = 0,
        Andar = 1,
        AtacarJogador = 2,
        AtacarPeca = 3,
        Atordoado = 4,
        Morto = 5,
    }

    /// <summary>Subfase do ataque para garantir aviso justo antes do golpe e janela de recuperação.</summary>
    public enum SubfaseAtaqueEsqueleto
    {
        Nenhuma = 0,
        Avisando = 1,
        Golpeando = 2,
        Recuperando = 3,
    }

    /// <summary>Resumo de um jogador (1 a 4) para escolha de alvo sem acoplar ao assembly Jogo.</summary>
    public struct CandidatoJogador
    {
        public int idJogador;
        public Vector3 posicao;
        public bool ativo;
        public bool vivo;

        public CandidatoJogador(int idJogador, Vector3 posicao, bool ativo = true, bool vivo = true)
        {
            this.idJogador = idJogador;
            this.posicao = posicao;
            this.ativo = ativo;
            this.vivo = vivo;
        }
    }

    /// <summary>
    /// Parâmetros configuráveis do esqueleto. Valores não definidos pelo Plano-evolucao.md ou GDD.md
    /// estão marcados como PROPOSTA para ajuste fino em ScriptableObject.
    /// </summary>
    [Serializable]
    public struct ConfigEsqueleto
    {
        public TipoEsqueleto tipo;
        public float vidaMaxima;               // PROPOSTA (nao especificado no plano/GDD)
        public float velocidadeAndar;          // PROPOSTA (nao especificado no plano/GDD)
        public float alcanceAtaqueJogador;     // PROPOSTA (nao especificado no plano/GDD)
        public float alcanceImpactoJogador;    // PROPOSTA (nao especificado no plano/GDD)
        public float alcanceAtaquePeca;        // PROPOSTA (nao especificado no plano/GDD)
        public float alcancePerseguicao;       // PROPOSTA (nao especificado no plano/GDD)
        public float tempoAvisoGolpe;          // PROPOSTA (nao especificado no plano/GDD)
        public float tempoRecuperacaoGolpe;    // PROPOSTA (nao especificado no plano/GDD)
        public float danoJogador;              // PROPOSTA (nao especificado no plano/GDD)
        public float danoPeca;                 // PROPOSTA (nao especificado no plano/GDD)
        public float duracaoAtordoamento;      // PROPOSTA (nao especificado no plano/GDD)
        public float intervaloRecalculoCaminho;// Plano V2-04: 0,5 s
        public float dtMaximoPorPasso;         // PROPOSTA (protecao contra lag extremo)

        public static ConfigEsqueleto Guerreiro => new ConfigEsqueleto
        {
            tipo = TipoEsqueleto.Guerreiro,
            vidaMaxima = 90f,
            velocidadeAndar = 2.4f,
            alcanceAtaqueJogador = 1.8f,
            alcanceImpactoJogador = 2.2f,
            alcanceAtaquePeca = 1.8f,
            alcancePerseguicao = 60f,
            tempoAvisoGolpe = 0.65f,
            tempoRecuperacaoGolpe = 0.85f,
            danoJogador = 14f,
            danoPeca = 18f,
            duracaoAtordoamento = 1.2f,
            intervaloRecalculoCaminho = 0.5f,
            dtMaximoPorPasso = 0.5f,
        };

        public static ConfigEsqueleto Marujo => new ConfigEsqueleto
        {
            tipo = TipoEsqueleto.Marujo,
            vidaMaxima = 65f,
            velocidadeAndar = 2.6f,
            alcanceAtaqueJogador = 1.7f,
            alcanceImpactoJogador = 2.1f,
            alcanceAtaquePeca = 1.7f,
            alcancePerseguicao = 60f,
            tempoAvisoGolpe = 0.60f,
            tempoRecuperacaoGolpe = 0.80f,
            danoJogador = 11f,
            danoPeca = 14f,
            duracaoAtordoamento = 1.2f,
            intervaloRecalculoCaminho = 0.5f,
            dtMaximoPorPasso = 0.5f,
        };

        public static ConfigEsqueleto Atirador => new ConfigEsqueleto
        {
            tipo = TipoEsqueleto.Atirador,
            vidaMaxima = 60f, // alinhado com AtiradorPirata (60)
            velocidadeAndar = 2.2f,
            alcanceAtaqueJogador = 12f,
            alcanceImpactoJogador = 14f,
            alcanceAtaquePeca = 1.8f,
            alcancePerseguicao = 60f,
            tempoAvisoGolpe = 0.90f,
            tempoRecuperacaoGolpe = 1.10f,
            danoJogador = 10f, // alinhado com ConfigAtirador (10)
            danoPeca = 12f,
            duracaoAtordoamento = 1.0f,
            intervaloRecalculoCaminho = 0.5f,
            dtMaximoPorPasso = 0.5f,
        };

        public static ConfigEsqueleto Padrao => Guerreiro;
    }

    /// <summary>Entradas por quadro para <see cref="LogicaEsqueleto.Avancar"/> (0 alocação).</summary>
    public struct ContextoEsqueleto
    {
        public CandidatoJogador[] jogadores;
        public int quantidadeJogadores;
        public bool temCaminho;
        public Vector3 proximoPonto;
        public bool bloqueadoPorPeca;
        public int idPecaBloqueio;
        public Vector3 posicaoPecaBloqueio;
        public bool pecaAindaExiste;
    }

    /// <summary>Eventos e saída de um passo de atualização do esqueleto (sem alocar).</summary>
    public struct ResultadoPassoEsqueleto
    {
        public EstadoEsqueleto estadoAnterior;
        public EstadoEsqueleto estadoAtual;
        public SubfaseAtaqueEsqueleto subfaseAtaque;
        public float progressoAviso;
        public bool mudouEstado;
        public bool iniciouAviso;
        public bool golpeNoJogador;
        public int idJogadorGolpeado;
        public bool golpeNaPeca;
        public int idPecaGolpeada;
        public float danoGolpe;
        public Vector3 posicaoAtual;
        public Vector3 direcaoMovimento;
    }

    /// <summary>Snapshot serializável do esqueleto para guardar e restaurar estado.</summary>
    [Serializable]
    public struct DadosEsqueleto
    {
        public int idInstancia;
        public TipoEsqueleto tipo;
        public EstadoEsqueleto estado;
        public SubfaseAtaqueEsqueleto subfaseAtaque;
        public float vidaAtual;
        public float vidaMaxima;
        public Vector3 posicaoLocal;
        public float tempoNaSubfase;
        public float tempoAtordoadoRestante;
        public int idAlvoJogador;
        public int idPecaBloqueio;
    }

    /// <summary>
    /// Máquina de estados pura de um esqueleto invasor (V2-04):
    /// estados Parado, Andar, AtacarJogador, AtacarPeca, Atordoado e Morto;
    /// aviso justo antes do golpe; escolha do jogador vivo mais perto entre 1 e 4;
    /// resultado consistente a 30 e 60 fps; resiliente a dt inválido e sem alocações.
    /// </summary>
    public struct LogicaEsqueleto
    {
        public const int MaximoJogadores = 4;

        private int idInstancia;
        private TipoEsqueleto tipo;
        private EstadoEsqueleto estado;
        private SubfaseAtaqueEsqueleto subfaseAtaque;
        private float vidaAtual;
        private float vidaMaxima;
        private Vector3 posicaoLocal;
        private float tempoNaSubfase;
        private float tempoAtordoadoRestante;
        private int idAlvoJogador;
        private int idPecaBloqueio;
        private Vector3 direcaoMovimento;

        public int IdInstancia => idInstancia;
        public TipoEsqueleto Tipo => tipo;
        public EstadoEsqueleto Estado => estado;
        public SubfaseAtaqueEsqueleto SubfaseAtaque => subfaseAtaque;
        public float VidaAtual => vidaAtual;
        public float VidaMaxima => vidaMaxima;
        public bool Vivo => estado != EstadoEsqueleto.Morto && vidaAtual > 0f;
        public Vector3 PosicaoLocal => posicaoLocal;
        public int IdAlvoJogador => idAlvoJogador;
        public int IdPecaBloqueio => idPecaBloqueio;
        public float TempoAtordoadoRestante => tempoAtordoadoRestante;
        public float TempoNaSubfase => tempoNaSubfase;

        public LogicaEsqueleto(int idInstancia, Vector3 posicaoInicial, in ConfigEsqueleto config)
        {
            ConfigEsqueleto c = SanitizarConfig(in config);
            this.idInstancia = idInstancia;
            tipo = c.tipo;
            estado = EstadoEsqueleto.Parado;
            subfaseAtaque = SubfaseAtaqueEsqueleto.Nenhuma;
            vidaMaxima = c.vidaMaxima;
            vidaAtual = c.vidaMaxima;
            posicaoLocal = PosicaoFinita(posicaoInicial) ? posicaoInicial : Vector3.zero;
            tempoNaSubfase = 0f;
            tempoAtordoadoRestante = 0f;
            idAlvoJogador = -1;
            idPecaBloqueio = -1;
            direcaoMovimento = Vector3.zero;
        }

        public float ProgressoAviso(in ConfigEsqueleto config)
        {
            if (subfaseAtaque != SubfaseAtaqueEsqueleto.Avisando) return 0f;
            float aviso = SanitizarPositivo(config.tempoAvisoGolpe, 0.65f);
            return Mathf.Clamp01(tempoNaSubfase / aviso);
        }

        /// <summary>
        /// Escolhe o jogador vivo e ativo mais perto da origem (até 4 candidatos, sem alocar).
        /// Empate mantém o primeiro da lista.
        /// </summary>
        public static bool EscolherAlvoMaisPerto(
            Vector3 origem,
            CandidatoJogador[] candidatos,
            int quantidade,
            float alcanceMaximo,
            out CandidatoJogador escolhido)
        {
            escolhido = default;
            if (candidatos == null || quantidade <= 0 || !PosicaoFinita(origem)) return false;
            if (float.IsNaN(alcanceMaximo) || alcanceMaximo < 0f) return false;

            int limite = quantidade < candidatos.Length ? quantidade : candidatos.Length;
            float melhorDistQuad = float.IsInfinity(alcanceMaximo)
                ? float.PositiveInfinity
                : alcanceMaximo * alcanceMaximo;
            bool achou = false;

            for (int i = 0; i < limite; i++)
            {
                CandidatoJogador c = candidatos[i];
                if (!c.ativo || !c.vivo || !PosicaoFinita(c.posicao)) continue;

                float distQuad = DistanciaHorizontalQuad(origem, c.posicao);
                if (distQuad > melhorDistQuad) continue;

                if (!achou || distQuad < melhorDistQuad)
                {
                    melhorDistQuad = distQuad;
                    escolhido = c;
                    achou = true;
                }
            }

            return achou;
        }

        /// <summary>Aplica dano ao esqueleto. Retorna true se ainda estava vivo e recebeu o golpe.</summary>
        public bool ReceberDano(float quantidade, bool causarAtordoamento, in ConfigEsqueleto config)
        {
            if (estado == EstadoEsqueleto.Morto) return false;
            if (float.IsNaN(quantidade) || float.IsInfinity(quantidade) || quantidade <= 0f) return false;

            vidaAtual = Mathf.Max(0f, vidaAtual - quantidade);
            if (vidaAtual <= 0f)
            {
                Morrer();
                return true;
            }

            if (causarAtordoamento)
                AplicarAtordoamento(SanitizarPositivo(config.duracaoAtordoamento, 1.2f));

            return true;
        }

        /// <summary>Atordoa o esqueleto e interrompe qualquer aviso/ataque em andamento.</summary>
        public void AplicarAtordoamento(float duracao)
        {
            if (estado == EstadoEsqueleto.Morto) return;
            if (float.IsNaN(duracao) || float.IsInfinity(duracao) || duracao <= 0f) return;

            estado = EstadoEsqueleto.Atordoado;
            subfaseAtaque = SubfaseAtaqueEsqueleto.Nenhuma;
            tempoNaSubfase = 0f;
            tempoAtordoadoRestante = Mathf.Max(tempoAtordoadoRestante, duracao);
            direcaoMovimento = Vector3.zero;
        }

        /// <summary>Mata imediatamente e limpa ataque/atordoamento.</summary>
        public void Morrer()
        {
            vidaAtual = 0f;
            estado = EstadoEsqueleto.Morto;
            subfaseAtaque = SubfaseAtaqueEsqueleto.Nenhuma;
            tempoNaSubfase = 0f;
            tempoAtordoadoRestante = 0f;
            direcaoMovimento = Vector3.zero;
        }

        /// <summary>Exporta o estado atual para persistência sem alocar memória.</summary>
        public void ExportarEstado(ref DadosEsqueleto destino)
        {
            destino.idInstancia = idInstancia;
            destino.tipo = tipo;
            destino.estado = estado;
            destino.subfaseAtaque = subfaseAtaque;
            destino.vidaAtual = vidaAtual;
            destino.vidaMaxima = vidaMaxima;
            destino.posicaoLocal = posicaoLocal;
            destino.tempoNaSubfase = tempoNaSubfase;
            destino.tempoAtordoadoRestante = tempoAtordoadoRestante;
            destino.idAlvoJogador = idAlvoJogador;
            destino.idPecaBloqueio = idPecaBloqueio;
        }

        /// <summary>Restaura o estado salvo, sanitizando qualquer valor inválido ou corrompido.</summary>
        public void RestaurarEstado(in DadosEsqueleto dados, in ConfigEsqueleto config)
        {
            ConfigEsqueleto c = SanitizarConfig(in config);
            idInstancia = dados.idInstancia;
            tipo = dados.tipo;
            vidaMaxima = SanitizarPositivo(dados.vidaMaxima, c.vidaMaxima);
            vidaAtual = float.IsNaN(dados.vidaAtual) || float.IsInfinity(dados.vidaAtual)
                ? vidaMaxima
                : Mathf.Clamp(dados.vidaAtual, 0f, vidaMaxima);
            posicaoLocal = PosicaoFinita(dados.posicaoLocal) ? dados.posicaoLocal : Vector3.zero;
            tempoNaSubfase = SanitizarNaoNegativo(dados.tempoNaSubfase);
            tempoAtordoadoRestante = SanitizarNaoNegativo(dados.tempoAtordoadoRestante);
            idAlvoJogador = dados.idAlvoJogador;
            idPecaBloqueio = dados.idPecaBloqueio;
            direcaoMovimento = Vector3.zero;

            if (vidaAtual <= 0f || dados.estado == EstadoEsqueleto.Morto)
            {
                Morrer();
                return;
            }

            if (dados.estado < EstadoEsqueleto.Parado || dados.estado > EstadoEsqueleto.Morto)
                estado = EstadoEsqueleto.Parado;
            else
                estado = dados.estado;

            if (estado == EstadoEsqueleto.Atordoado && tempoAtordoadoRestante <= 0f)
                estado = EstadoEsqueleto.Parado;

            if (estado == EstadoEsqueleto.AtacarJogador || estado == EstadoEsqueleto.AtacarPeca)
            {
                subfaseAtaque = dados.subfaseAtaque >= SubfaseAtaqueEsqueleto.Avisando
                    && dados.subfaseAtaque <= SubfaseAtaqueEsqueleto.Recuperando
                    ? dados.subfaseAtaque
                    : SubfaseAtaqueEsqueleto.Avisando;
            }
            else
            {
                subfaseAtaque = SubfaseAtaqueEsqueleto.Nenhuma;
                tempoNaSubfase = 0f;
            }
        }

        /// <summary>
        /// Avança a simulação por <paramref name="dt"/> segundos.
        /// Seguro para dt zero, negativo, NaN, infinito ou muito grande; 0 alocação por quadro.
        /// </summary>
        public ResultadoPassoEsqueleto Avancar(float dt, in ContextoEsqueleto ctx, in ConfigEsqueleto config)
        {
            ConfigEsqueleto c = SanitizarConfig(in config);
            var resultado = new ResultadoPassoEsqueleto
            {
                estadoAnterior = estado,
                estadoAtual = estado,
                subfaseAtaque = subfaseAtaque,
                progressoAviso = ProgressoAviso(in c),
                posicaoAtual = posicaoLocal,
                direcaoMovimento = Vector3.zero,
                idJogadorGolpeado = -1,
                idPecaGolpeada = -1,
            };

            if (estado == EstadoEsqueleto.Morto || vidaAtual <= 0f)
            {
                if (estado != EstadoEsqueleto.Morto) Morrer();
                resultado.estadoAtual = EstadoEsqueleto.Morto;
                resultado.subfaseAtaque = SubfaseAtaqueEsqueleto.Nenhuma;
                return resultado;
            }

            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f)
                return resultado;

            float restante = dt;

            // 1. Atordoado: consome atordoamento antes de voltar a agir.
            if (estado == EstadoEsqueleto.Atordoado)
            {
                if (restante < tempoAtordoadoRestante)
                {
                    tempoAtordoadoRestante -= restante;
                    resultado.estadoAtual = estado;
                    return resultado;
                }

                restante -= tempoAtordoadoRestante;
                tempoAtordoadoRestante = 0f;
                estado = EstadoEsqueleto.Parado;
                subfaseAtaque = SubfaseAtaqueEsqueleto.Nenhuma;
                tempoNaSubfase = 0f;
                if (restante > c.dtMaximoPorPasso) restante = c.dtMaximoPorPasso;
            }
            else if (restante > c.dtMaximoPorPasso)
            {
                // Limita dt gigante em estados ativos para nunca desferir múltiplos golpes num único quadro.
                restante = c.dtMaximoPorPasso;
            }

            // 2. Seleciona o jogador vivo mais perto (1 a 4 jogadores).
            bool temAlvo = EscolherAlvoMaisPerto(
                posicaoLocal,
                ctx.jogadores,
                ctx.quantidadeJogadores,
                c.alcancePerseguicao,
                out CandidatoJogador alvo);

            if (!temAlvo)
            {
                idAlvoJogador = -1;
                // Mesmo sem jogador, se não há alvo vivo o esqueleto cessa ataque e fica parado.
                estado = EstadoEsqueleto.Parado;
                subfaseAtaque = SubfaseAtaqueEsqueleto.Nenhuma;
                tempoNaSubfase = 0f;
                direcaoMovimento = Vector3.zero;
                PreencherSaida(ref resultado, in c);
                return resultado;
            }

            // Se o alvo mudou no meio de um ataque ao jogador, verifica se o antigo ainda é válido.
            if (estado == EstadoEsqueleto.AtacarJogador && alvo.idJogador != idAlvoJogador)
            {
                if (!TentarObterJogadorPorId(ctx.jogadores, ctx.quantidadeJogadores, idAlvoJogador, out CandidatoJogador antigo)
                    || !antigo.ativo || !antigo.vivo)
                {
                    // Alvo anterior caiu/sumiu: interrompe golpe em curso e troca para o novo mais perto.
                    idAlvoJogador = alvo.idJogador;
                    estado = EstadoEsqueleto.Parado;
                    subfaseAtaque = SubfaseAtaqueEsqueleto.Nenhuma;
                    tempoNaSubfase = 0f;
                }
                else
                {
                    alvo = antigo;
                }
            }
            else
            {
                idAlvoJogador = alvo.idJogador;
            }

            // 3. Executa ataque em andamento ou decide movimento/novo ataque.
            if (estado == EstadoEsqueleto.AtacarJogador)
            {
                AtualizarAtaqueJogador(restante, in alvo, in c, ref resultado);
            }
            else if (estado == EstadoEsqueleto.AtacarPeca)
            {
                AtualizarAtaquePeca(restante, in ctx, in c, ref resultado);
            }

            // Se saiu do ataque durante o passo (ou já estava Parado/Andar), decide o que fazer.
            if (estado == EstadoEsqueleto.Parado || estado == EstadoEsqueleto.Andar)
            {
                AvaliarMovimentoOuAtaque(restante, in alvo, in ctx, in c, ref resultado);
            }

            PreencherSaida(ref resultado, in c);
            return resultado;
        }

        private void AvaliarMovimentoOuAtaque(
            float dtDisponivel,
            in CandidatoJogador alvo,
            in ContextoEsqueleto ctx,
            in ConfigEsqueleto c,
            ref ResultadoPassoEsqueleto resultado)
        {
            float distJogador = Mathf.Sqrt(DistanciaHorizontalQuad(posicaoLocal, alvo.posicao));
            bool pecaValida = ctx.bloqueadoPorPeca && ctx.pecaAindaExiste && PosicaoFinita(ctx.posicaoPecaBloqueio);
            float distPeca = pecaValida ? Mathf.Sqrt(DistanciaHorizontalQuad(posicaoLocal, ctx.posicaoPecaBloqueio)) : float.PositiveInfinity;

            // Prioridade 1: jogador já está no alcance direto e nenhuma peça está mais perto bloqueando.
            if (distJogador <= c.alcanceAtaqueJogador && (!pecaValida || distJogador <= distPeca))
            {
                IniciarAtaqueJogador(dtDisponivel, in alvo, in c, ref resultado);
                return;
            }

            // Prioridade 2: peça bloqueia o caminho.
            if (pecaValida)
            {
                idPecaBloqueio = ctx.idPecaBloqueio;
                if (distPeca <= c.alcanceAtaquePeca)
                {
                    IniciarAtaquePeca(dtDisponivel, in ctx, in c, ref resultado);
                    return;
                }

                // Anda até ficar ao alcance da peça bloqueando (consumindo tempo exato para paridade 30/60 fps).
                MoverAteAlcance(dtDisponivel, ctx.posicaoPecaBloqueio, c.alcanceAtaquePeca, c.velocidadeAndar, out float tempoRestante);
                estado = EstadoEsqueleto.Andar;
                if (tempoRestante > 0f && DistanciaHorizontalQuad(posicaoLocal, ctx.posicaoPecaBloqueio) <= c.alcanceAtaquePeca * c.alcanceAtaquePeca + 1e-4f)
                    IniciarAtaquePeca(tempoRestante, in ctx, in c, ref resultado);
                return;
            }

            idPecaBloqueio = -1;

            // Prioridade 3: perseguir pelo caminho.
            if (ctx.temCaminho && PosicaoFinita(ctx.proximoPonto))
            {
                // Se o próximo ponto é o próprio jogador (ou último trecho), para na borda do alcance de ataque.
                bool destinoEhJogador = DistanciaHorizontalQuad(ctx.proximoPonto, alvo.posicao) <= 0.01f;
                if (destinoEhJogador)
                {
                    MoverAteAlcance(dtDisponivel, alvo.posicao, c.alcanceAtaqueJogador, c.velocidadeAndar, out float tempoRestante);
                    estado = EstadoEsqueleto.Andar;
                    if (tempoRestante > 0f && DistanciaHorizontalQuad(posicaoLocal, alvo.posicao) <= c.alcanceAtaqueJogador * c.alcanceAtaqueJogador + 1e-4f)
                        IniciarAtaqueJogador(tempoRestante, in alvo, in c, ref resultado);
                }
                else
                {
                    MoverAtePonto(dtDisponivel, ctx.proximoPonto, c.velocidadeAndar);
                    estado = EstadoEsqueleto.Andar;
                }
                return;
            }

            // Sem caminho válido e sem peça para quebrar.
            estado = EstadoEsqueleto.Parado;
            direcaoMovimento = Vector3.zero;
        }

        private void IniciarAtaqueJogador(float dtRestante, in CandidatoJogador alvo, in ConfigEsqueleto c, ref ResultadoPassoEsqueleto resultado)
        {
            estado = EstadoEsqueleto.AtacarJogador;
            subfaseAtaque = SubfaseAtaqueEsqueleto.Avisando;
            tempoNaSubfase = 0f;
            direcaoMovimento = Vector3.zero;
            resultado.iniciouAviso = true;
            if (dtRestante > 0f)
                AtualizarAtaqueJogador(dtRestante, in alvo, in c, ref resultado);
        }

        private void IniciarAtaquePeca(float dtRestante, in ContextoEsqueleto ctx, in ConfigEsqueleto c, ref ResultadoPassoEsqueleto resultado)
        {
            estado = EstadoEsqueleto.AtacarPeca;
            subfaseAtaque = SubfaseAtaqueEsqueleto.Avisando;
            tempoNaSubfase = 0f;
            idPecaBloqueio = ctx.idPecaBloqueio;
            direcaoMovimento = Vector3.zero;
            resultado.iniciouAviso = true;
            if (dtRestante > 0f)
                AtualizarAtaquePeca(dtRestante, in ctx, in c, ref resultado);
        }

        private void AtualizarAtaqueJogador(float dt, in CandidatoJogador alvo, in ConfigEsqueleto c, ref ResultadoPassoEsqueleto resultado)
        {
            tempoNaSubfase += dt;

            if (subfaseAtaque == SubfaseAtaqueEsqueleto.Avisando)
            {
                if (tempoNaSubfase < c.tempoAvisoGolpe) return;

                float excesso = tempoNaSubfase - c.tempoAvisoGolpe;
                // Aviso terminou: só acerta se o jogador não esquivou para fora do alcance de impacto.
                float distQuad = DistanciaHorizontalQuad(posicaoLocal, alvo.posicao);
                if (distQuad <= c.alcanceImpactoJogador * c.alcanceImpactoJogador)
                {
                    resultado.golpeNoJogador = true;
                    resultado.idJogadorGolpeado = alvo.idJogador;
                    resultado.danoGolpe = c.danoJogador;
                }

                subfaseAtaque = SubfaseAtaqueEsqueleto.Recuperando;
                tempoNaSubfase = excesso;
            }

            if (subfaseAtaque == SubfaseAtaqueEsqueleto.Recuperando)
            {
                if (tempoNaSubfase < c.tempoRecuperacaoGolpe) return;

                // Fim da recuperação: reavalia no próximo quadro ou volta a Parado para ser avaliado.
                subfaseAtaque = SubfaseAtaqueEsqueleto.Nenhuma;
                tempoNaSubfase = 0f;
                estado = EstadoEsqueleto.Parado;
            }
        }

        private void AtualizarAtaquePeca(float dt, in ContextoEsqueleto ctx, in ConfigEsqueleto c, ref ResultadoPassoEsqueleto resultado)
        {
            if (!ctx.pecaAindaExiste || !ctx.bloqueadoPorPeca || ctx.idPecaBloqueio != idPecaBloqueio)
            {
                subfaseAtaque = SubfaseAtaqueEsqueleto.Nenhuma;
                tempoNaSubfase = 0f;
                estado = EstadoEsqueleto.Parado;
                return;
            }

            tempoNaSubfase += dt;

            if (subfaseAtaque == SubfaseAtaqueEsqueleto.Avisando)
            {
                if (tempoNaSubfase < c.tempoAvisoGolpe) return;

                float excesso = tempoNaSubfase - c.tempoAvisoGolpe;
                float distQuad = PosicaoFinita(ctx.posicaoPecaBloqueio)
                    ? DistanciaHorizontalQuad(posicaoLocal, ctx.posicaoPecaBloqueio)
                    : 0f;
                if (distQuad <= (c.alcanceAtaquePeca + 0.4f) * (c.alcanceAtaquePeca + 0.4f))
                {
                    resultado.golpeNaPeca = true;
                    resultado.idPecaGolpeada = idPecaBloqueio;
                    resultado.danoGolpe = c.danoPeca;
                }

                subfaseAtaque = SubfaseAtaqueEsqueleto.Recuperando;
                tempoNaSubfase = excesso;
            }

            if (subfaseAtaque == SubfaseAtaqueEsqueleto.Recuperando)
            {
                if (tempoNaSubfase < c.tempoRecuperacaoGolpe) return;

                subfaseAtaque = SubfaseAtaqueEsqueleto.Nenhuma;
                tempoNaSubfase = 0f;
                estado = EstadoEsqueleto.Parado;
            }
        }

        private void MoverAteAlcance(float dt, Vector3 destino, float alcance, float velocidade, out float tempoRestante)
        {
            tempoRestante = 0f;
            Vector3 delta = destino - posicaoLocal;
            float dy = delta.y;
            delta.y = 0f;
            float dist = delta.magnitude;
            float falta = dist - alcance;

            if (falta <= 0f)
            {
                tempoRestante = dt;
                direcaoMovimento = Vector3.zero;
                return;
            }

            float passoMax = velocidade * dt;
            Vector3 dir = dist > 1e-5f ? delta / dist : Vector3.zero;
            direcaoMovimento = dir;

            if (passoMax >= falta)
            {
                posicaoLocal += dir * falta;
                posicaoLocal.y += dy * Mathf.Clamp01(falta / Mathf.Max(dist, 1e-4f));
                tempoRestante = dt - (falta / Mathf.Max(velocidade, 1e-4f));
                if (tempoRestante < 0f) tempoRestante = 0f;
            }
            else
            {
                posicaoLocal += dir * passoMax;
                posicaoLocal.y += dy * Mathf.Clamp01(passoMax / Mathf.Max(dist, 1e-4f));
            }
        }

        private void MoverAtePonto(float dt, Vector3 destino, float velocidade)
        {
            Vector3 delta = destino - posicaoLocal;
            float dist = delta.magnitude;
            if (dist <= 1e-5f)
            {
                direcaoMovimento = Vector3.zero;
                return;
            }

            float passo = velocidade * dt;
            direcaoMovimento = new Vector3(delta.x, 0f, delta.z).normalized;
            if (passo >= dist)
                posicaoLocal = destino;
            else
                posicaoLocal += (delta / dist) * passo;
        }

        private void PreencherSaida(ref ResultadoPassoEsqueleto resultado, in ConfigEsqueleto c)
        {
            resultado.estadoAtual = estado;
            resultado.subfaseAtaque = subfaseAtaque;
            resultado.progressoAviso = ProgressoAviso(in c);
            resultado.mudouEstado = resultado.estadoAnterior != estado;
            resultado.posicaoAtual = posicaoLocal;
            resultado.direcaoMovimento = direcaoMovimento;
        }

        private static bool TentarObterJogadorPorId(CandidatoJogador[] lista, int qtd, int id, out CandidatoJogador encontrado)
        {
            encontrado = default;
            if (lista == null || qtd <= 0) return false;
            int limite = qtd < lista.Length ? qtd : lista.Length;
            for (int i = 0; i < limite; i++)
            {
                if (lista[i].idJogador == id)
                {
                    encontrado = lista[i];
                    return true;
                }
            }
            return false;
        }

        private static float DistanciaHorizontalQuad(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        private static bool PosicaoFinita(Vector3 p) =>
            !float.IsNaN(p.x) && !float.IsInfinity(p.x)
            && !float.IsNaN(p.y) && !float.IsInfinity(p.y)
            && !float.IsNaN(p.z) && !float.IsInfinity(p.z);

        private static ConfigEsqueleto SanitizarConfig(in ConfigEsqueleto c)
        {
            ConfigEsqueleto s = c;
            s.vidaMaxima = SanitizarPositivo(c.vidaMaxima, 80f);
            s.velocidadeAndar = SanitizarPositivo(c.velocidadeAndar, 2.4f);
            s.alcanceAtaqueJogador = SanitizarPositivo(c.alcanceAtaqueJogador, 1.8f);
            s.alcanceImpactoJogador = Mathf.Max(s.alcanceAtaqueJogador, SanitizarPositivo(c.alcanceImpactoJogador, 2.2f));
            s.alcanceAtaquePeca = SanitizarPositivo(c.alcanceAtaquePeca, 1.8f);
            s.alcancePerseguicao = SanitizarPositivo(c.alcancePerseguicao, 60f);
            s.tempoAvisoGolpe = SanitizarPositivo(c.tempoAvisoGolpe, 0.65f);
            s.tempoRecuperacaoGolpe = SanitizarPositivo(c.tempoRecuperacaoGolpe, 0.85f);
            s.danoJogador = SanitizarNaoNegativo(c.danoJogador);
            s.danoPeca = SanitizarNaoNegativo(c.danoPeca);
            s.duracaoAtordoamento = SanitizarPositivo(c.duracaoAtordoamento, 1.2f);
            s.intervaloRecalculoCaminho = SanitizarPositivo(c.intervaloRecalculoCaminho, 0.5f);
            s.dtMaximoPorPasso = SanitizarPositivo(c.dtMaximoPorPasso, 0.5f);
            return s;
        }

        private static float SanitizarPositivo(float valor, float padrao) =>
            float.IsNaN(valor) || float.IsInfinity(valor) || valor <= 0f ? padrao : valor;

        private static float SanitizarNaoNegativo(float valor) =>
            float.IsNaN(valor) || float.IsInfinity(valor) || valor < 0f ? 0f : valor;
    }
}
