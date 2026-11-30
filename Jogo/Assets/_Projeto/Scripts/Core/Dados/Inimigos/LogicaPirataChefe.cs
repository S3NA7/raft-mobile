using System;
using Jogo.Combate;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Estados da máquina pura do Pirata-Chefe (V2-04).</summary>
    public enum EstadoChefe
    {
        Entrada,
        Perseguindo,
        Aviso,
        Golpe,
        JanelaContraAtaque,
        Atordoado,
        Morto,
    }

    /// <summary>Golpes disponíveis do Pirata-Chefe escolhidos pela faixa de distância.</summary>
    public enum GolpePirataChefe
    {
        Nenhum,
        CortePesado,
        VarreduraEscudo,
        Investida,
        SaltoImpacto,
    }

    /// <summary>Resultado da tentativa de aplicar dano no Pirata-Chefe.</summary>
    public enum ResultadoDanoChefe
    {
        Ignorado,
        BloqueadoEscudo,
        Acertou,
        Interrompeu,
        Morreu,
    }

    /// <summary>Parâmetros de um golpe carregado do Pirata-Chefe.</summary>
    [Serializable]
    public struct ConfigGolpeChefe
    {
        public bool habilitado;
        public float distanciaMinima;
        public float distanciaMaxima;
        public float duracaoAviso;
        public float duracaoGolpe;
        public float duracaoJanela;
        public float dano;
        public float alcanceAcerto;
        public float anguloAcerto;
        public TipoDano tipoDano;

        public bool Valido =>
            !float.IsNaN(distanciaMinima) && !float.IsInfinity(distanciaMinima) && distanciaMinima >= 0f &&
            !float.IsNaN(distanciaMaxima) && !float.IsInfinity(distanciaMaxima) && distanciaMaxima >= distanciaMinima &&
            !float.IsNaN(duracaoAviso) && !float.IsInfinity(duracaoAviso) && duracaoAviso > 0f &&
            !float.IsNaN(duracaoGolpe) && !float.IsInfinity(duracaoGolpe) && duracaoGolpe > 0f &&
            !float.IsNaN(duracaoJanela) && !float.IsInfinity(duracaoJanela) && duracaoJanela > 0f &&
            !float.IsNaN(dano) && !float.IsInfinity(dano) && dano >= 0f &&
            !float.IsNaN(alcanceAcerto) && !float.IsInfinity(alcanceAcerto) && alcanceAcerto >= 0f &&
            !float.IsNaN(anguloAcerto) && !float.IsInfinity(anguloAcerto) && anguloAcerto >= 0f && anguloAcerto <= 360f;

        public bool Alcanca(float distancia) =>
            habilitado &&
            !float.IsNaN(distancia) &&
            !float.IsInfinity(distancia) &&
            distancia >= distanciaMinima &&
            distancia <= distanciaMaxima;
    }

    /// <summary>
    /// Configuração recebida por quem chama o Pirata-Chefe (ScriptableObject ou asset de definição).
    /// O Plano-evolucao.md e o GDD não definem valores numéricos do chefe; todos os números padrão
    /// abaixo são PROPOSTAS ajustáveis no ScriptableObject na integração.
    /// </summary>
    [Serializable]
    public struct ConfigPirataChefe
    {
        // PROPOSTA: vida base para ~12 a 20 acertos considerando escudo e janelas.
        public float vidaBase;
        // PROPOSTA: 50% de vida dispara a fase agressiva (uma vez só).
        public float limiarFaseAgressiva;
        // PROPOSTA: aviso 25% mais rápido na fase agressiva.
        public float multiplicadorAvisoAgressivo;
        // PROPOSTA: recarga 40% menor entre golpes na fase agressiva.
        public float multiplicadorRecargaAgressivo;
        // PROPOSTA: janela de contra-ataque 15% mais curta na fase agressiva.
        public float multiplicadorJanelaAgressivo;
        // PROPOSTA: dano 20% maior na fase agressiva.
        public float multiplicadorDanoAgressivo;

        // PROPOSTA: arco frontal de 120° bloqueado pelo escudo (±60° da frente).
        public float anguloEscudoFrontal;
        // PROPOSTA: 1,0× na janela (ajustável caso deseje bônus de contra-ataque).
        public float multiplicadorDanoJanela;

        // PROPOSTA: dano não bloqueado acumulado para quebrar a postura e interromper o aviso.
        public float danoParaInterromper;
        // PROPOSTA: intervalo mínimo entre interrupções para evitar trava contínua.
        public float recargaInterrupcao;
        // PROPOSTA: duração do atordoamento após interrupção (escudo aberto).
        public float duracaoAtordoamento;
        // PROPOSTA: só o aviso do golpe carregado permite interrupção por padrão.
        public bool permitirInterrupcaoNoAviso;
        public bool permitirInterrupcaoNaPerseguicao;
        public bool permitirInterrupcaoNoGolpe;

        // PROPOSTA: entrada, pausa entre golpes e limite seguro de dt por passo.
        public float duracaoEntrada;
        public float recargaEntreGolpes;
        public float dtMaximo;

        public ConfigGolpeChefe cortePesado;
        public ConfigGolpeChefe varreduraEscudo;
        public ConfigGolpeChefe investida;
        public ConfigGolpeChefe saltoImpacto;

        public static ConfigPirataChefe Padrao => new ConfigPirataChefe
        {
            vidaBase = 500f,
            limiarFaseAgressiva = 0.5f,
            multiplicadorAvisoAgressivo = 0.75f,
            multiplicadorRecargaAgressivo = 0.6f,
            multiplicadorJanelaAgressivo = 0.85f,
            multiplicadorDanoAgressivo = 1.2f,

            anguloEscudoFrontal = 120f,
            multiplicadorDanoJanela = 1.0f,

            danoParaInterromper = 80f,
            recargaInterrupcao = 6f,
            duracaoAtordoamento = 1.5f,
            permitirInterrupcaoNoAviso = true,
            permitirInterrupcaoNaPerseguicao = false,
            permitirInterrupcaoNoGolpe = false,

            duracaoEntrada = 1.5f,
            recargaEntreGolpes = 1.2f,
            dtMaximo = 5f,

            // PROPOSTAS de golpes por distância (sempre >= 2 opções entre 0 m e 9 m):
            cortePesado = new ConfigGolpeChefe
            {
                habilitado = true,
                distanciaMinima = 0f,
                distanciaMaxima = 3.5f,
                duracaoAviso = 0.9f,
                duracaoGolpe = 0.25f,
                duracaoJanela = 1.4f,
                dano = 26f,
                alcanceAcerto = 3.8f,
                anguloAcerto = 110f,
                tipoDano = TipoDano.Corte,
            },
            varreduraEscudo = new ConfigGolpeChefe
            {
                habilitado = true,
                distanciaMinima = 0f,
                distanciaMaxima = 4.5f,
                duracaoAviso = 0.8f,
                duracaoGolpe = 0.25f,
                duracaoJanela = 1.2f,
                dano = 20f,
                alcanceAcerto = 4.6f,
                anguloAcerto = 360f,
                tipoDano = TipoDano.Impacto,
            },
            investida = new ConfigGolpeChefe
            {
                habilitado = true,
                distanciaMinima = 2.8f,
                distanciaMaxima = 9f,
                duracaoAviso = 1.15f,
                duracaoGolpe = 0.4f,
                duracaoJanela = 1.7f,
                dano = 30f,
                alcanceAcerto = 4.2f,
                anguloAcerto = 90f,
                tipoDano = TipoDano.Impacto,
            },
            saltoImpacto = new ConfigGolpeChefe
            {
                habilitado = true,
                distanciaMinima = 3.2f,
                distanciaMaxima = 9f,
                duracaoAviso = 1.25f,
                duracaoGolpe = 0.35f,
                duracaoJanela = 1.9f,
                dano = 34f,
                alcanceAcerto = 4.5f,
                anguloAcerto = 360f,
                tipoDano = TipoDano.Impacto,
            },
        };

        public bool Valida
        {
            get
            {
                if (!FinitoPositivo(vidaBase)) return false;
                if (float.IsNaN(limiarFaseAgressiva) || float.IsInfinity(limiarFaseAgressiva) ||
                    limiarFaseAgressiva < 0f || limiarFaseAgressiva > 1f) return false;
                if (!FinitoPositivo(multiplicadorAvisoAgressivo) ||
                    !FinitoPositivo(multiplicadorRecargaAgressivo) ||
                    !FinitoPositivo(multiplicadorJanelaAgressivo) ||
                    !FinitoPositivo(multiplicadorDanoAgressivo)) return false;
                if (float.IsNaN(anguloEscudoFrontal) || float.IsInfinity(anguloEscudoFrontal) ||
                    anguloEscudoFrontal < 0f || anguloEscudoFrontal > 360f) return false;
                if (float.IsNaN(multiplicadorDanoJanela) || float.IsInfinity(multiplicadorDanoJanela) ||
                    multiplicadorDanoJanela < 0f) return false;
                if (!FinitoPositivo(danoParaInterromper) || !FinitoPositivo(duracaoAtordoamento)) return false;
                if (float.IsNaN(recargaInterrupcao) || float.IsInfinity(recargaInterrupcao) || recargaInterrupcao < 0f) return false;
                if (float.IsNaN(duracaoEntrada) || float.IsInfinity(duracaoEntrada) || duracaoEntrada < 0f) return false;
                if (float.IsNaN(recargaEntreGolpes) || float.IsInfinity(recargaEntreGolpes) || recargaEntreGolpes < 0f) return false;
                if (!FinitoPositivo(dtMaximo)) return false;

                int habilitados = 0;
                if (cortePesado.habilitado) { if (!cortePesado.Valido) return false; habilitados++; }
                if (varreduraEscudo.habilitado) { if (!varreduraEscudo.Valido) return false; habilitados++; }
                if (investida.habilitado) { if (!investida.Valido) return false; habilitados++; }
                if (saltoImpacto.habilitado) { if (!saltoImpacto.Valido) return false; habilitados++; }
                return habilitados > 0;
            }
        }

        public ConfigGolpeChefe ConfigDoGolpe(GolpePirataChefe golpe)
        {
            switch (golpe)
            {
                case GolpePirataChefe.CortePesado: return cortePesado;
                case GolpePirataChefe.VarreduraEscudo: return varreduraEscudo;
                case GolpePirataChefe.Investida: return investida;
                case GolpePirataChefe.SaltoImpacto: return saltoImpacto;
                default: return default;
            }
        }

        private static bool FinitoPositivo(float v) => !float.IsNaN(v) && !float.IsInfinity(v) && v > 0f;
    }

    /// <summary>Dados do golpe disparado pelo Pirata-Chefe no instante da execução.</summary>
    public readonly struct GolpeExecutadoChefe
    {
        public readonly GolpePirataChefe golpe;
        public readonly float dano;
        public readonly float alcance;
        public readonly float angulo;
        public readonly TipoDano tipoDano;
        public readonly bool faseAgressiva;

        public bool Valido => golpe != GolpePirataChefe.Nenhum;

        public GolpeExecutadoChefe(
            GolpePirataChefe golpe,
            float dano,
            float alcance,
            float angulo,
            TipoDano tipoDano,
            bool faseAgressiva)
        {
            this.golpe = golpe;
            this.dano = dano;
            this.alcance = alcance;
            this.angulo = angulo;
            this.tipoDano = tipoDano;
            this.faseAgressiva = faseAgressiva;
        }
    }

    /// <summary>Eventos ocorridos num passo de <see cref="LogicaPirataChefe.Avancar"/> (sem alocação).</summary>
    public struct ResultadoAvancoChefe
    {
        public bool entrouEmAviso;
        public bool entrouEmJanela;
        public bool terminouAtordoamento;
        public int golpesNoPasso;
        public GolpeExecutadoChefe golpe;

        public bool GolpeDisparado => golpesNoPasso > 0;
    }

    /// <summary>
    /// Máquina de estados pura do Pirata-Chefe (V2-04):
    /// - Golpes carregados na ordem estrita Aviso → Golpe → JanelaContraAtaque;
    /// - Escudo ativo bloqueia pela frente e abre na janela de contra-ataque (e no atordoamento);
    /// - Escolha de golpe pela distância com semente externa e no máximo 2 repetições seguidas;
    /// - Fase mais agressiva com pouca vida (dispara uma única vez);
    /// - Dano só interrompe nos estados e limites permitidos;
    /// - Morto nunca ataca nem troca de fase;
    /// - Vida escalada por <see cref="EscalaCoop"/> guardada como fração (entrar/sair jogador não cura nem mata).
    /// </summary>
    public struct LogicaPirataChefe
    {
        private const int MaxPassosPorAvanco = 32;

        private readonly ConfigPirataChefe config;
        private readonly bool inicializado;

        private uint semente;
        private double fracaoVida;
        private float multiplicadorCoop;
        private double tempoNaFase;
        private double recargaAtual;
        private double tempoDesdeUltimaInterrupcao;
        private float acumuladoInterrupcao;
        private GolpePirataChefe ultimoGolpe;
        private int repeticoesSeguidas;
        private bool alertaFaseAgressivaPendente;

        public EstadoChefe Estado { get; private set; }
        public GolpePirataChefe GolpeAtual { get; private set; }
        public bool FaseAgressiva { get; private set; }
        public bool FaseAgressivaAtivada { get; private set; }
        public int Jogadores { get; private set; }
        public float VidaMaxima { get; private set; }

        public int RepeticoesSeguidas => repeticoesSeguidas;
        public GolpePirataChefe UltimoGolpe => ultimoGolpe;
        public double FracaoVida => inicializado ? fracaoVida : 0d;
        public bool Vivo => inicializado && fracaoVida > 0d && Estado != EstadoChefe.Morto;
        public float TempoNaFase => inicializado ? (float)tempoNaFase : 0f;
        public float MultiplicadorCoop => inicializado ? multiplicadorCoop : 1f;

        /// <summary>
        /// O escudo fica levantado durante entrada, perseguição, aviso e golpe;
        /// abre na janela de contra-ataque e no atordoamento.
        /// </summary>
        public bool EscudoAtivo =>
            Vivo &&
            Estado != EstadoChefe.JanelaContraAtaque &&
            Estado != EstadoChefe.Atordoado;

        public float VidaAtual
        {
            get
            {
                if (!Vivo) return 0f;
                double valor = fracaoVida * VidaMaxima;
                if (double.IsNaN(valor) || double.IsInfinity(valor)) return VidaMaxima;
                float resultado = (float)valor;
                if (resultado <= 0f) return float.Epsilon;
                return resultado > VidaMaxima ? VidaMaxima : resultado;
            }
        }

        public float ProgressoAviso =>
            inicializado && Estado == EstadoChefe.Aviso
                ? ProgressoDe(DuracaoAvisoAtual(GolpeAtual))
                : 0f;

        public float ProgressoGolpe =>
            inicializado && Estado == EstadoChefe.Golpe
                ? ProgressoDe(DuracaoGolpeAtual(GolpeAtual))
                : 0f;

        public float ProgressoJanela =>
            inicializado && Estado == EstadoChefe.JanelaContraAtaque
                ? ProgressoDe(DuracaoJanelaAtual(GolpeAtual))
                : 0f;

        public LogicaPirataChefe(
            in ConfigPirataChefe config,
            uint sementeInicial,
            EscalaCoop escala = null,
            int jogadores = 1,
            double fracaoVidaInicial = 1d)
        {
            if (!config.Valida)
                throw new ArgumentException("ConfigPirataChefe inválida.", nameof(config));

            this.config = config;
            inicializado = true;
            semente = sementeInicial == 0u ? 0x9E3779B9u : sementeInicial;
            tempoNaFase = 0d;
            recargaAtual = 0d;
            tempoDesdeUltimaInterrupcao = config.recargaInterrupcao;
            acumuladoInterrupcao = 0f;
            ultimoGolpe = GolpePirataChefe.Nenhum;
            repeticoesSeguidas = 0;
            alertaFaseAgressivaPendente = false;
            GolpeAtual = GolpePirataChefe.Nenhum;
            FaseAgressiva = false;
            FaseAgressivaAtivada = false;
            Jogadores = 1;
            multiplicadorCoop = 1f;
            VidaMaxima = config.vidaBase;

            if (double.IsNaN(fracaoVidaInicial) || double.IsInfinity(fracaoVidaInicial))
                fracaoVidaInicial = 1d;
            if (fracaoVidaInicial <= 0d)
            {
                fracaoVida = 0d;
                Estado = EstadoChefe.Morto;
            }
            else
            {
                fracaoVida = fracaoVidaInicial > 1d ? 1d : fracaoVidaInicial;
                Estado = config.duracaoEntrada > 0f ? EstadoChefe.Entrada : EstadoChefe.Perseguindo;
                if (fracaoVida <= config.limiarFaseAgressiva)
                {
                    FaseAgressiva = true;
                    FaseAgressivaAtivada = true;
                }
            }

            AtualizarJogadores(escala, jogadores);
        }

        /// <summary>Consome o aviso único de entrada na fase agressiva (para som/animação na cena).</summary>
        public bool ConsumirEntrouFaseAgressiva()
        {
            if (!alertaFaseAgressivaPendente) return false;
            alertaFaseAgressivaPendente = false;
            return true;
        }

        /// <summary>
        /// Atualiza a vida máxima pela <see cref="EscalaCoop"/> sem alterar <see cref="FracaoVida"/>.
        /// Entrada ou saída de jogadores nunca cura nem mata.
        /// </summary>
        public void AtualizarJogadores(EscalaCoop escala, int jogadores)
        {
            if (!inicializado) return;
            int qtd = jogadores < 1 ? 1 : jogadores;
            Jogadores = qtd;
            float mult = escala != null ? escala.Multiplicador(qtd) : 1f;
            if (float.IsNaN(mult) || float.IsInfinity(mult) || mult <= 0f) mult = 1f;
            multiplicadorCoop = mult;

            double max = (double)config.vidaBase * mult;
            if (double.IsNaN(max) || double.IsInfinity(max) || max > float.MaxValue) max = float.MaxValue;
            if (max < 1d) max = 1d;
            VidaMaxima = (float)max;
        }

        /// <summary>Avança a máquina de estados em <paramref name="dt"/> segundos. 0 alocação.</summary>
        public bool Avancar(float dt, float distanciaAlvo, bool podeAtacar, out GolpeExecutadoChefe golpeExecutado)
        {
            bool avancou = Avancar(dt, distanciaAlvo, podeAtacar, out ResultadoAvancoChefe resultado);
            golpeExecutado = resultado.golpe;
            return avancou && resultado.GolpeDisparado;
        }

        /// <summary>Avança a máquina de estados em <paramref name="dt"/> segundos com resumo completo. 0 alocação.</summary>
        public bool Avancar(float dt, float distanciaAlvo, bool podeAtacar, out ResultadoAvancoChefe resultado)
        {
            resultado = default;
            if (!inicializado || !Vivo) return false;
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f) return false;

            double restante = dt > config.dtMaximo ? config.dtMaximo : dt;
            tempoDesdeUltimaInterrupcao = Math.Min(1e6d, tempoDesdeUltimaInterrupcao + restante);

            for (int passo = 0; passo < MaxPassosPorAvanco; passo++)
            {
                switch (Estado)
                {
                    case EstadoChefe.Entrada:
                    {
                        double dur = config.duracaoEntrada;
                        if (dur <= 0d)
                        {
                            MudarEstado(EstadoChefe.Perseguindo);
                            recargaAtual = 0d;
                            continue;
                        }
                        double falta = dur - tempoNaFase;
                        if (restante < falta)
                        {
                            tempoNaFase += restante;
                            restante = 0d;
                            return true;
                        }
                        restante -= falta;
                        MudarEstado(EstadoChefe.Perseguindo);
                        recargaAtual = 0d;
                        continue;
                    }

                    case EstadoChefe.Perseguindo:
                    {
                        if (recargaAtual > 0d && restante > 0d)
                        {
                            double consumir = restante < recargaAtual ? restante : recargaAtual;
                            recargaAtual -= consumir;
                            tempoNaFase += consumir;
                            restante -= consumir;
                        }

                        if (recargaAtual <= 0d && podeAtacar)
                        {
                            GolpePirataChefe escolhido = EscolherGolpe(distanciaAlvo);
                            if (escolhido != GolpePirataChefe.Nenhum)
                            {
                                IniciarGolpe(escolhido);
                                resultado.entrouEmAviso = true;
                                if (restante > 0d) continue;
                                return true;
                            }
                        }

                        if (restante > 0d)
                        {
                            tempoNaFase += restante;
                            restante = 0d;
                        }
                        return true;
                    }

                    case EstadoChefe.Aviso:
                    {
                        if (restante <= 0d) return true;
                        double dur = DuracaoAvisoAtual(GolpeAtual);
                        double falta = dur - tempoNaFase;
                        if (restante < falta)
                        {
                            tempoNaFase += restante;
                            restante = 0d;
                            return true;
                        }
                        restante -= falta;
                        MudarEstado(EstadoChefe.Golpe);
                        DispararGolpe(ref resultado);
                        if (restante > 0d) continue;
                        return true;
                    }

                    case EstadoChefe.Golpe:
                    {
                        if (restante <= 0d) return true;
                        double dur = DuracaoGolpeAtual(GolpeAtual);
                        double falta = dur - tempoNaFase;
                        if (restante < falta)
                        {
                            tempoNaFase += restante;
                            restante = 0d;
                            return true;
                        }
                        restante -= falta;
                        MudarEstado(EstadoChefe.JanelaContraAtaque);
                        resultado.entrouEmJanela = true;
                        if (restante > 0d) continue;
                        return true;
                    }

                    case EstadoChefe.JanelaContraAtaque:
                    {
                        if (restante <= 0d) return true;
                        double dur = DuracaoJanelaAtual(GolpeAtual);
                        double falta = dur - tempoNaFase;
                        if (restante < falta)
                        {
                            tempoNaFase += restante;
                            restante = 0d;
                            return true;
                        }
                        restante -= falta;
                        GolpeAtual = GolpePirataChefe.Nenhum;
                        MudarEstado(EstadoChefe.Perseguindo);
                        recargaAtual = DuracaoRecargaAtual();
                        continue;
                    }

                    case EstadoChefe.Atordoado:
                    {
                        if (restante <= 0d) return true;
                        double dur = config.duracaoAtordoamento;
                        double falta = dur - tempoNaFase;
                        if (restante < falta)
                        {
                            tempoNaFase += restante;
                            restante = 0d;
                            return true;
                        }
                        restante -= falta;
                        MudarEstado(EstadoChefe.Perseguindo);
                        recargaAtual = DuracaoRecargaAtual();
                        resultado.terminouAtordoamento = true;
                        continue;
                    }

                    default:
                        return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Verifica se um golpe vem dentro do arco frontal do escudo no plano horizontal.
        /// </summary>
        public bool AtaqueVemPelaFrente(Vector3 frenteChefe, Vector3 posicaoChefe, in Dano dano)
        {
            if (!inicializado || config.anguloEscudoFrontal <= 0f) return false;
            if (!VetorFinito(frenteChefe) || !VetorFinito(posicaoChefe) ||
                !VetorFinito(dano.direcao) || !VetorFinito(dano.ponto))
                return false;

            float fx = frenteChefe.x;
            float fz = frenteChefe.z;
            float flenSq = fx * fx + fz * fz;
            if (flenSq <= 1e-6f) return false;

            float ox, oz;
            float dSq = dano.direcao.x * dano.direcao.x + dano.direcao.z * dano.direcao.z;
            if (dSq > 1e-6f)
            {
                ox = -dano.direcao.x;
                oz = -dano.direcao.z;
            }
            else
            {
                ox = dano.ponto.x - posicaoChefe.x;
                oz = dano.ponto.z - posicaoChefe.z;
                dSq = ox * ox + oz * oz;
                if (dSq <= 1e-6f) return false;
            }

            float invF = 1f / Mathf.Sqrt(flenSq);
            float invO = 1f / Mathf.Sqrt(dSq);
            float dot = (fx * invF) * (ox * invO) + (fz * invF) * (oz * invO);
            float cosLimite = Mathf.Cos(config.anguloEscudoFrontal * 0.5f * Mathf.Deg2Rad);
            return dot >= cosLimite - 1e-5f;
        }

        /// <summary>Aplica dano usando a orientação e a posição do chefe para checar o escudo frontal.</summary>
        public ResultadoDanoChefe ReceberDano(in Dano dano, Vector3 frenteChefe, Vector3 posicaoChefe)
        {
            bool pelaFrente = !dano.Continuo && AtaqueVemPelaFrente(frenteChefe, posicaoChefe, dano);
            return ReceberDano(dano, pelaFrente);
        }

        /// <summary>Aplica dano informando diretamente se veio pela frente.</summary>
        public ResultadoDanoChefe ReceberDano(in Dano dano, bool pelaFrente)
        {
            if (!inicializado || !Vivo) return ResultadoDanoChefe.Ignorado;
            if (float.IsNaN(dano.valor) || float.IsInfinity(dano.valor) || dano.valor <= 0f)
                return ResultadoDanoChefe.Ignorado;
            if (Aliancas.Aliados(Faccao.Piratas, dano.origem))
                return ResultadoDanoChefe.Ignorado;

            if (!dano.Continuo && EscudoAtivo && pelaFrente)
                return ResultadoDanoChefe.BloqueadoEscudo;

            float multJanela = Estado == EstadoChefe.JanelaContraAtaque ? config.multiplicadorDanoJanela : 1f;
            double efetivo = (double)dano.valor * multJanela;
            if (double.IsNaN(efetivo) || double.IsInfinity(efetivo) || efetivo <= 0d)
                return ResultadoDanoChefe.Ignorado;

            double perdaFracao = efetivo / VidaMaxima;
            fracaoVida = Math.Max(0d, fracaoVida - perdaFracao);

            if (fracaoVida <= 0d)
            {
                fracaoVida = 0d;
                GolpeAtual = GolpePirataChefe.Nenhum;
                acumuladoInterrupcao = 0f;
                MudarEstado(EstadoChefe.Morto);
                return ResultadoDanoChefe.Morreu;
            }

            if (!FaseAgressivaAtivada && fracaoVida <= config.limiarFaseAgressiva)
            {
                FaseAgressiva = true;
                FaseAgressivaAtivada = true;
                alertaFaseAgressivaPendente = true;
            }

            if (!dano.Continuo && PodeInterromperNoEstadoAtual())
            {
                acumuladoInterrupcao += (float)efetivo;
                if (acumuladoInterrupcao >= config.danoParaInterromper &&
                    tempoDesdeUltimaInterrupcao >= config.recargaInterrupcao)
                {
                    acumuladoInterrupcao = 0f;
                    tempoDesdeUltimaInterrupcao = 0d;
                    GolpeAtual = GolpePirataChefe.Nenhum;
                    MudarEstado(EstadoChefe.Atordoado);
                    return ResultadoDanoChefe.Interrompeu;
                }
            }

            return ResultadoDanoChefe.Acertou;
        }

        /// <summary>Mata o chefe imediatamente (ex.: fim de encontro / depuração).</summary>
        public void Matar()
        {
            if (!inicializado || !Vivo) return;
            fracaoVida = 0d;
            GolpeAtual = GolpePirataChefe.Nenhum;
            acumuladoInterrupcao = 0f;
            MudarEstado(EstadoChefe.Morto);
        }

        private GolpePirataChefe EscolherGolpe(float distanciaAlvo)
        {
            if (float.IsNaN(distanciaAlvo) || float.IsInfinity(distanciaAlvo) || distanciaAlvo < 0f)
                return GolpePirataChefe.Nenhum;

            bool pode1 = config.cortePesado.Alcanca(distanciaAlvo) && !RepetiuDemais(GolpePirataChefe.CortePesado);
            bool pode2 = config.varreduraEscudo.Alcanca(distanciaAlvo) && !RepetiuDemais(GolpePirataChefe.VarreduraEscudo);
            bool pode3 = config.investida.Alcanca(distanciaAlvo) && !RepetiuDemais(GolpePirataChefe.Investida);
            bool pode4 = config.saltoImpacto.Alcanca(distanciaAlvo) && !RepetiuDemais(GolpePirataChefe.SaltoImpacto);

            int total = (pode1 ? 1 : 0) + (pode2 ? 1 : 0) + (pode3 ? 1 : 0) + (pode4 ? 1 : 0);
            if (total == 0) return GolpePirataChefe.Nenhum;

            int escolha = 0;
            if (total > 1)
            {
                escolha = (int)(Sortear() * total);
                if (escolha >= total) escolha = total - 1;
            }

            if (pode1) { if (escolha == 0) return GolpePirataChefe.CortePesado; escolha--; }
            if (pode2) { if (escolha == 0) return GolpePirataChefe.VarreduraEscudo; escolha--; }
            if (pode3) { if (escolha == 0) return GolpePirataChefe.Investida; escolha--; }
            return GolpePirataChefe.SaltoImpacto;
        }

        private bool RepetiuDemais(GolpePirataChefe candidato) =>
            ultimoGolpe == candidato && repeticoesSeguidas >= 2;

        private void IniciarGolpe(GolpePirataChefe golpe)
        {
            GolpeAtual = golpe;
            if (ultimoGolpe == golpe)
            {
                repeticoesSeguidas++;
            }
            else
            {
                ultimoGolpe = golpe;
                repeticoesSeguidas = 1;
            }
            acumuladoInterrupcao = 0f;
            MudarEstado(EstadoChefe.Aviso);
        }

        private void DispararGolpe(ref ResultadoAvancoChefe resultado)
        {
            ConfigGolpeChefe g = config.ConfigDoGolpe(GolpeAtual);
            float danoFinal = g.dano * (FaseAgressiva ? config.multiplicadorDanoAgressivo : 1f);
            resultado.golpesNoPasso++;
            resultado.golpe = new GolpeExecutadoChefe(
                GolpeAtual,
                danoFinal,
                g.alcanceAcerto,
                g.anguloAcerto,
                g.tipoDano,
                FaseAgressiva);
        }

        private bool PodeInterromperNoEstadoAtual()
        {
            switch (Estado)
            {
                case EstadoChefe.Aviso: return config.permitirInterrupcaoNoAviso;
                case EstadoChefe.Perseguindo: return config.permitirInterrupcaoNaPerseguicao;
                case EstadoChefe.Golpe: return config.permitirInterrupcaoNoGolpe;
                default: return false;
            }
        }

        private double DuracaoAvisoAtual(GolpePirataChefe golpe)
        {
            double baseDur = config.ConfigDoGolpe(golpe).duracaoAviso;
            return baseDur * (FaseAgressiva ? config.multiplicadorAvisoAgressivo : 1d);
        }

        private double DuracaoGolpeAtual(GolpePirataChefe golpe) =>
            config.ConfigDoGolpe(golpe).duracaoGolpe;

        private double DuracaoJanelaAtual(GolpePirataChefe golpe)
        {
            double baseDur = config.ConfigDoGolpe(golpe).duracaoJanela;
            return baseDur * (FaseAgressiva ? config.multiplicadorJanelaAgressivo : 1d);
        }

        private double DuracaoRecargaAtual() =>
            config.recargaEntreGolpes * (FaseAgressiva ? config.multiplicadorRecargaAgressivo : 1d);

        private float ProgressoDe(double duracao) =>
            duracao > 0d ? Mathf.Clamp01((float)(tempoNaFase / duracao)) : 0f;

        private void MudarEstado(EstadoChefe novo)
        {
            Estado = novo;
            tempoNaFase = 0d;
        }

        // xorshift32: [0, 1)
        private float Sortear()
        {
            semente ^= semente << 13;
            semente ^= semente >> 17;
            semente ^= semente << 5;
            return (semente & 0xFFFFFFu) / 16777216f;
        }

        private static bool VetorFinito(Vector3 v) =>
            !float.IsNaN(v.x) && !float.IsInfinity(v.x) &&
            !float.IsNaN(v.y) && !float.IsInfinity(v.y) &&
            !float.IsNaN(v.z) && !float.IsInfinity(v.z);
    }
}
