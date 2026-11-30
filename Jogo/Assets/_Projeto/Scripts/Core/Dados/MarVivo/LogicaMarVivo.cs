using System;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>
    /// Elementos previstos exclusivamente pela V3-03 (mar vivo entre as ilhas).
    /// </summary>
    public enum TipoMarVivo
    {
        Nenhum = 0,
        Baleia = 1,
        Cardume = 2,
        BalsaAbandonada = 3,
        RecifeRaso = 4,
        AvesHorta = 5,
        AveGrelha = 6,
        NeblinaAmanhecer = 7,
        MareDestrocos = 8,
        BarcoADeriva = 9,
        CampoDestrocos = 10,
        GarrafaMensagem = 11
    }

    public enum MotivoBloqueioMarVivo
    {
        Nenhum = 0,
        DadosInvalidos = 1,
        ForaDeMarAberto = 2,
        EventoGrandeAtivo = 3,
        AcontecimentoEmCurso = 4,
        AguardandoIntervalo = 5,
        LimiteGlobalAtingido = 6,
        NenhumTipoElegivel = 7,
        SemEspacoLivre = 8
    }

    public enum MotivoSaidaMarVivo
    {
        Concluido = 0,
        TempoExpirado = 1,
        FicouParaTras = 2,
        LongeDemais = 3,
        ResolvidoPorEspantalho = 4
    }

    [Serializable]
    public struct IlhaMarVivo
    {
        public double x;
        public double z;
        public float raioCosta;

        public IlhaMarVivo(double x, double z, float raioCosta)
        {
            this.x = x;
            this.z = z;
            this.raioCosta = raioCosta;
        }
    }

    [Serializable]
    public struct PosicaoJogadorMarVivo
    {
        public double x;
        public double z;

        public PosicaoJogadorMarVivo(double x, double z)
        {
            this.x = x;
            this.z = z;
        }
    }

    public struct ContextoMarVivo
    {
        public double tempoDeJogo;
        public float horaDoDia;
        public int ato;
        public double jangadaX;
        public double jangadaZ;
        public float direcaoMovimentoX;
        public float direcaoMovimentoZ;
        public float raioJangada;
        public bool jangadaAncorada;

        public PosicaoJogadorMarVivo[] jogadores;
        public int quantidadeJogadores;
        public IlhaMarVivo[] ilhas;
        public int quantidadeIlhas;

        public int hortasExpostas;
        public int grelhasComComida;
        public int bilhetesDisponiveis;

        public OrcamentoTensao orcamento;
        public PedidoTensao[] pedidosTensao;
        public int quantidadePedidosTensao;
    }

    [Serializable]
    public struct ConfigTipoMarVivo
    {
        public TipoMarVivo tipo;
        public bool habilitado;
        public bool ehAmbiente;
        public bool apenasAmanhecer;
        public bool requerHortaExposta;
        public bool requerGrelhaComComida;
        public bool removeAoExpirarTempo;
        public bool direcionaParaJangada;

        public int atoMinimo;
        public float pesoAto1;
        public float pesoAto2;
        public float pesoAto3;
        public float pesoAto4;
        public float pesoAto5;

        public int maximoSimultaneo;
        public float distanciaMinimaJogador;
        public float distanciaMaximaJogador;
        public float anguloMaximoFrenteGraus;
        public float distanciaMinimaIlha;

        public float duracaoMinimaSegundos;
        public float duracaoMaximaSegundos;
        public float tempoMaximoVidaNoMundoSegundos;
        public float velocidadeDeslocamento;
        public int quantidadeVisualMin;
        public int quantidadeVisualMax;

        public float PesoNoAto(int ato)
        {
            switch (ato)
            {
                case 1: return pesoAto1;
                case 2: return pesoAto2;
                case 3: return pesoAto3;
                case 4: return pesoAto4;
                case 5: return pesoAto5;
                default: return 0f;
            }
        }
    }

    /// <summary>
    /// Configuração recebida por quem chama (ScriptableObject futuro).
    /// Valores não definidos no plano/GDD estão marcados como proposta.
    /// </summary>
    [Serializable]
    public struct ConfiguracaoMarVivo
    {
        // Ritmo (V3-03: 4 a 6 min no mar aberto; 5 a 7 eventos em 30 min)
        public float intervaloMinimoSegundos;
        public float intervaloMaximoSegundos;
        // Proposta: primeiro acontecimento entre 140 e 210 s garante 5–7 eventos em 30 min.
        public float primeiroEventoMinimoSegundos;
        public float primeiroEventoMaximoSegundos;
        // Proposta: espera antes de tentar novamente quando bloqueado por ilha ou evento grande.
        public float adiamentoSeBloqueadoSegundos;
        // Proposta: intervalo curto de folga após o encerramento de um evento que atrasou o próximo.
        public float respiroAposEventoSegundos;
        public bool exigirSemOutroEventoAtivo;
        public bool pausarRelogioSeAncorado;
        // Proposta: evita repetir os últimos N tipos quando houver alternativas elegíveis.
        public int janelaSemRepeticao;

        // Orçamento de tensão (V2-01 / V3-03)
        public bool respeitarRespiroOrcamento;
        // Proposta: folga antes do prazo de um marco garantido no OrcamentoTensao.
        public float margemAntesMarcoGarantidoSegundos;

        // Limites simultâneos e orçamento de instancing (propostas baseadas na V3-03)
        public int maximoElementosAtivosNoMundo;
        public int maximoPeixesCardumeInstanciados;
        public int maximoAvesInstanciadas;

        // Distâncias espaciais e descarte
        // Proposta alinhada ao SistemaIlhas.PertoDaIlha (60 m): fora disso conta como mar aberto.
        public float margemMarAbertoIlha;
        // Proposta: distância mínima absoluta além do raio da jangada/jogador.
        public float distanciaMinimaAbsolutaJogador;
        // Proposta: distância mínima entre elementos ativos do mar vivo.
        public float distanciaMinimaEntreElementos;
        // Proposta: distância atrás da jangada a partir da qual o elemento some e libera a vaga.
        public float distanciaDescarteAtras;
        // GDD 0.1/0.3 (neblina fecha em 190 m): proposta de corte além da visão.
        public float distanciaDescarteMaxima;
        // Proposta: tentativas por sorteio para achar posição livre de ilhas/jogadores/outros elementos.
        public int tentativasPosicao;

        // Janela do amanhecer e garrafa
        // Proposta baseada no CicloDia (0.25 = amanhecer).
        public float horaAmanhecerInicio;
        public float horaAmanhecerFim;
        // Proposta: probabilidade de a garrafa trazer um bilhete da V3-02 quando houver pendentes.
        public float chanceBilheteNaGarrafa;

        // Proteção contra dt extremo
        public float dtMaximoQuadro;

        public ConfigTipoMarVivo[] tipos;

        public static ConfiguracaoMarVivo CriarPadrao()
        {
            return new ConfiguracaoMarVivo
            {
                intervaloMinimoSegundos = 240f,
                intervaloMaximoSegundos = 360f,
                primeiroEventoMinimoSegundos = 140f, // proposta
                primeiroEventoMaximoSegundos = 210f, // proposta
                adiamentoSeBloqueadoSegundos = 20f,  // proposta
                respiroAposEventoSegundos = 15f,     // proposta
                exigirSemOutroEventoAtivo = true,
                pausarRelogioSeAncorado = false,
                janelaSemRepeticao = 5,              // proposta (favorece 5–7 coisas distintas em 30 min)

                respeitarRespiroOrcamento = true,
                margemAntesMarcoGarantidoSegundos = 30f, // proposta

                maximoElementosAtivosNoMundo = 4,       // proposta
                maximoPeixesCardumeInstanciados = 48,   // proposta
                maximoAvesInstanciadas = 12,            // proposta

                margemMarAbertoIlha = 60f,              // proposta (mesmo valor de SistemaIlhas.PertoDaIlha)
                distanciaMinimaAbsolutaJogador = 18f,   // proposta
                distanciaMinimaEntreElementos = 35f,    // proposta
                distanciaDescarteAtras = 90f,           // proposta
                distanciaDescarteMaxima = 220f,         // proposta (acima dos 190 m da neblina do GDD)
                tentativasPosicao = 16,                 // proposta

                horaAmanhecerInicio = 0.19f,            // proposta (CicloDia: 0.25 = amanhecer)
                horaAmanhecerFim = 0.32f,               // proposta
                chanceBilheteNaGarrafa = 0.65f,         // proposta
                dtMaximoQuadro = 2.0f,                  // proposta

                tipos = new[]
                {
                    new ConfigTipoMarVivo
                    {
                        tipo = TipoMarVivo.Baleia, habilitado = true, removeAoExpirarTempo = true,
                        atoMinimo = 1, pesoAto1 = 0.7f, pesoAto2 = 1.0f, pesoAto3 = 1.1f, pesoAto4 = 1.0f, pesoAto5 = 0.9f,
                        maximoSimultaneo = 1,
                        distanciaMinimaJogador = 60f, distanciaMaximaJogador = 90f, // V3-03
                        anguloMaximoFrenteGraus = 100f, distanciaMinimaIlha = 45f,
                        duracaoMinimaSegundos = 35f, duracaoMaximaSegundos = 50f,
                        tempoMaximoVidaNoMundoSegundos = 60f,
                        velocidadeDeslocamento = 4.5f, quantidadeVisualMin = 1, quantidadeVisualMax = 1
                    },
                    new ConfigTipoMarVivo
                    {
                        tipo = TipoMarVivo.Cardume, habilitado = true, removeAoExpirarTempo = true,
                        atoMinimo = 1, pesoAto1 = 1.3f, pesoAto2 = 1.2f, pesoAto3 = 1.0f, pesoAto4 = 0.9f, pesoAto5 = 0.8f,
                        maximoSimultaneo = 1,
                        distanciaMinimaJogador = 60f, distanciaMaximaJogador = 90f, // V3-03
                        anguloMaximoFrenteGraus = 115f, distanciaMinimaIlha = 35f,
                        duracaoMinimaSegundos = 30f, duracaoMaximaSegundos = 45f,
                        tempoMaximoVidaNoMundoSegundos = 55f,
                        velocidadeDeslocamento = 3.5f, quantidadeVisualMin = 18, quantidadeVisualMax = 32
                    },
                    new ConfigTipoMarVivo
                    {
                        tipo = TipoMarVivo.BalsaAbandonada, habilitado = true, removeAoExpirarTempo = false,
                        atoMinimo = 1, pesoAto1 = 1.0f, pesoAto2 = 1.1f, pesoAto3 = 1.0f, pesoAto4 = 0.9f, pesoAto5 = 0.7f,
                        maximoSimultaneo = 1,
                        distanciaMinimaJogador = 70f, distanciaMaximaJogador = 110f,
                        anguloMaximoFrenteGraus = 35f, distanciaMinimaIlha = 50f,
                        duracaoMinimaSegundos = 120f, duracaoMaximaSegundos = 140f, // V3-03: paradas de 2 min
                        tempoMaximoVidaNoMundoSegundos = 300f,
                        velocidadeDeslocamento = 0f, quantidadeVisualMin = 1, quantidadeVisualMax = 1
                    },
                    new ConfigTipoMarVivo
                    {
                        tipo = TipoMarVivo.RecifeRaso, habilitado = true, removeAoExpirarTempo = false,
                        atoMinimo = 1, pesoAto1 = 0.7f, pesoAto2 = 1.1f, pesoAto3 = 1.2f, pesoAto4 = 1.0f, pesoAto5 = 0.8f,
                        maximoSimultaneo = 1,
                        distanciaMinimaJogador = 75f, distanciaMaximaJogador = 115f,
                        anguloMaximoFrenteGraus = 35f, distanciaMinimaIlha = 55f,
                        duracaoMinimaSegundos = 120f, duracaoMaximaSegundos = 140f, // V3-03: paradas de 2 min
                        tempoMaximoVidaNoMundoSegundos = 300f,
                        velocidadeDeslocamento = 0f, quantidadeVisualMin = 1, quantidadeVisualMax = 1
                    },
                    new ConfigTipoMarVivo
                    {
                        tipo = TipoMarVivo.AvesHorta, habilitado = true, requerHortaExposta = true,
                        removeAoExpirarTempo = true, direcionaParaJangada = true,
                        atoMinimo = 1, pesoAto1 = 1.0f, pesoAto2 = 1.0f, pesoAto3 = 1.0f, pesoAto4 = 0.9f, pesoAto5 = 0.8f,
                        maximoSimultaneo = 1,
                        distanciaMinimaJogador = 28f, distanciaMaximaJogador = 45f,
                        anguloMaximoFrenteGraus = 180f, distanciaMinimaIlha = 25f,
                        duracaoMinimaSegundos = 45f, duracaoMaximaSegundos = 70f,
                        tempoMaximoVidaNoMundoSegundos = 80f,
                        velocidadeDeslocamento = 7f, quantidadeVisualMin = 3, quantidadeVisualMax = 5
                    },
                    new ConfigTipoMarVivo
                    {
                        tipo = TipoMarVivo.AveGrelha, habilitado = true, requerGrelhaComComida = true,
                        removeAoExpirarTempo = true, direcionaParaJangada = true,
                        atoMinimo = 1, pesoAto1 = 0.8f, pesoAto2 = 0.9f, pesoAto3 = 1.0f, pesoAto4 = 0.9f, pesoAto5 = 0.8f,
                        maximoSimultaneo = 1,
                        distanciaMinimaJogador = 28f, distanciaMaximaJogador = 45f,
                        anguloMaximoFrenteGraus = 180f, distanciaMinimaIlha = 25f,
                        duracaoMinimaSegundos = 25f, duracaoMaximaSegundos = 40f,
                        tempoMaximoVidaNoMundoSegundos = 45f,
                        velocidadeDeslocamento = 8f, quantidadeVisualMin = 1, quantidadeVisualMax = 1
                    },
                    new ConfigTipoMarVivo
                    {
                        tipo = TipoMarVivo.NeblinaAmanhecer, habilitado = true, ehAmbiente = true,
                        apenasAmanhecer = true, removeAoExpirarTempo = true,
                        atoMinimo = 1, pesoAto1 = 1.0f, pesoAto2 = 1.1f, pesoAto3 = 1.0f, pesoAto4 = 1.0f, pesoAto5 = 1.2f,
                        maximoSimultaneo = 1,
                        distanciaMinimaJogador = 0f, distanciaMaximaJogador = 0f,
                        anguloMaximoFrenteGraus = 180f, distanciaMinimaIlha = 0f,
                        duracaoMinimaSegundos = 60f, duracaoMaximaSegundos = 90f,
                        tempoMaximoVidaNoMundoSegundos = 95f,
                        velocidadeDeslocamento = 0f, quantidadeVisualMin = 1, quantidadeVisualMax = 1
                    },
                    new ConfigTipoMarVivo
                    {
                        tipo = TipoMarVivo.MareDestrocos, habilitado = true, removeAoExpirarTempo = true,
                        atoMinimo = 1, pesoAto1 = 1.3f, pesoAto2 = 1.1f, pesoAto3 = 0.9f, pesoAto4 = 0.8f, pesoAto5 = 0.7f,
                        maximoSimultaneo = 1,
                        distanciaMinimaJogador = 38f, distanciaMaximaJogador = 58f,
                        anguloMaximoFrenteGraus = 35f, distanciaMinimaIlha = 40f,
                        duracaoMinimaSegundos = 45f, duracaoMaximaSegundos = 75f,
                        tempoMaximoVidaNoMundoSegundos = 90f,
                        velocidadeDeslocamento = 0f, quantidadeVisualMin = 12, quantidadeVisualMax = 20
                    },
                    new ConfigTipoMarVivo
                    {
                        tipo = TipoMarVivo.BarcoADeriva, habilitado = true, removeAoExpirarTempo = false,
                        atoMinimo = 1, pesoAto1 = 0.6f, pesoAto2 = 1.0f, pesoAto3 = 1.2f, pesoAto4 = 1.3f, pesoAto5 = 1.1f,
                        maximoSimultaneo = 1,
                        distanciaMinimaJogador = 70f, distanciaMaximaJogador = 110f,
                        anguloMaximoFrenteGraus = 40f, distanciaMinimaIlha = 50f,
                        duracaoMinimaSegundos = 90f, duracaoMaximaSegundos = 120f,
                        tempoMaximoVidaNoMundoSegundos = 260f,
                        velocidadeDeslocamento = 0f, quantidadeVisualMin = 1, quantidadeVisualMax = 1
                    },
                    new ConfigTipoMarVivo
                    {
                        tipo = TipoMarVivo.CampoDestrocos, habilitado = true, removeAoExpirarTempo = false,
                        atoMinimo = 1, pesoAto1 = 1.0f, pesoAto2 = 1.1f, pesoAto3 = 1.1f, pesoAto4 = 1.0f, pesoAto5 = 0.9f,
                        maximoSimultaneo = 1,
                        distanciaMinimaJogador = 55f, distanciaMaximaJogador = 95f,
                        anguloMaximoFrenteGraus = 35f, distanciaMinimaIlha = 45f,
                        duracaoMinimaSegundos = 75f, duracaoMaximaSegundos = 110f,
                        tempoMaximoVidaNoMundoSegundos = 240f,
                        velocidadeDeslocamento = 0f, quantidadeVisualMin = 15, quantidadeVisualMax = 25
                    },
                    new ConfigTipoMarVivo
                    {
                        tipo = TipoMarVivo.GarrafaMensagem, habilitado = true, removeAoExpirarTempo = false,
                        atoMinimo = 1, pesoAto1 = 1.1f, pesoAto2 = 1.2f, pesoAto3 = 1.2f, pesoAto4 = 1.2f, pesoAto5 = 1.0f,
                        maximoSimultaneo = 2,
                        distanciaMinimaJogador = 30f, distanciaMaximaJogador = 55f,
                        anguloMaximoFrenteGraus = 35f, distanciaMinimaIlha = 30f,
                        duracaoMinimaSegundos = 50f, duracaoMaximaSegundos = 75f,
                        tempoMaximoVidaNoMundoSegundos = 240f,
                        velocidadeDeslocamento = 0f, quantidadeVisualMin = 1, quantidadeVisualMax = 1
                    }
                }
            };
        }
    }

    public struct ElementoMarVivo
    {
        public int id;
        public TipoMarVivo tipo;
        public double x;
        public double z;
        public float dirX;
        public float dirZ;
        public float velocidade;
        public float duracaoEvento;
        public float tempoRestanteEvento;
        public float tempoRestanteVida;
        public int quantidadeVisual;
        public bool trazBilhete;
        public bool eventoEmCurso;
        public bool ehAmbiente;
        public bool removeAoExpirarTempo;
    }

    public struct EstadoSalvoMarVivo
    {
        public uint estadoPrng;
        public int proximoId;
        public double relogioDisparo;
        public TipoMarVivo ultimoTipo;
    }

    /// <summary>
    /// Lógica pura da V3-03 (mar vivo entre as ilhas): ritmo de 4–6 min no mar aberto,
    /// escolha por ato e semente sem repetir o anterior, limites simultâneos, respeito a ilhas,
    /// jogadores e ao <see cref="OrcamentoTensao"/>, e descarte ao ficar para trás.
    /// Zero alocação por quadro e resultado idêntico a 30 e 60 fps.
    /// </summary>
    public sealed class LogicaMarVivo
    {
        public const int TotalTipos = (int)TipoMarVivo.GarrafaMensagem;
        // 1/30 s em double: exatamente metade de (1f/30f) e igual a 2 * (1f/60f) no padrão IEEE-754.
        private const double PassoFixo = 1d / 30d;
        private const uint EstadoPrngReserva = 0x9E3779B9u;

        private readonly ConfiguracaoMarVivo config;
        private readonly ConfigTipoMarVivo[] tabelaTipos = new ConfigTipoMarVivo[TotalTipos + 1];
        private readonly ElementoMarVivo[] ativos;
        private readonly int[] contagemPorTipo = new int[TotalTipos + 1];
        private readonly TipoMarVivo[] historicoTipos;
        private readonly TipoMarVivo[] candidatosTipo = new TipoMarVivo[TotalTipos + 1];
        private readonly float[] candidatosPeso = new float[TotalTipos + 1];

        private uint estadoPrng;
        private int proximoId = 1;
        private int ativosCount;
        private int historicoCount;
        private int historicoCursor;
        private double acumuladorDt;
        private double relogioDisparo;
        private TipoMarVivo ultimoTipo;
        private MotivoBloqueioMarVivo ultimoBloqueio;

        public event Action<ElementoMarVivo> ElementoSurgiu;
        public event Action<ElementoMarVivo, MotivoSaidaMarVivo> ElementoSaiu;

        public LogicaMarVivo(ConfiguracaoMarVivo config, uint semente = 1u)
        {
            this.config = SanitizarConfiguracao(config);
            int cap = Math.Max(1, this.config.maximoElementosAtivosNoMundo);
            ativos = new ElementoMarVivo[cap];
            int jan = Math.Max(1, Math.Min(TotalTipos, this.config.janelaSemRepeticao));
            historicoTipos = new TipoMarVivo[jan];

            if (config.tipos != null)
            {
                for (int i = 0; i < config.tipos.Length; i++)
                {
                    ConfigTipoMarVivo t = SanitizarTipo(config.tipos[i]);
                    int idx = (int)t.tipo;
                    if (idx >= 1 && idx <= TotalTipos) tabelaTipos[idx] = t;
                }
            }

            estadoPrng = PrepararSemente(semente);
            relogioDisparo = SortearFaixa(this.config.primeiroEventoMinimoSegundos, this.config.primeiroEventoMaximoSegundos);
        }

        public int QuantidadeAtivos => ativosCount;
        public double SegundosAteProximoDisparo => relogioDisparo;
        public TipoMarVivo UltimoTipoDisparado => ultimoTipo;
        public MotivoBloqueioMarVivo UltimoMotivoBloqueio => ultimoBloqueio;

        public bool TemEventoEmCurso
        {
            get
            {
                for (int i = 0; i < ativosCount; i++)
                    if (ativos[i].eventoEmCurso) return true;
                return false;
            }
        }

        public TipoMarVivo EventoEmCurso
        {
            get
            {
                for (int i = 0; i < ativosCount; i++)
                    if (ativos[i].eventoEmCurso) return ativos[i].tipo;
                return TipoMarVivo.Nenhum;
            }
        }

        public ElementoMarVivo ObterAtivo(int indice)
        {
            if (indice < 0 || indice >= ativosCount) return default;
            return ativos[indice];
        }

        public Vector3 PosicaoUnity(int indice, in OrigemMundo origem, float altura = 0f)
        {
            if (indice < 0 || indice >= ativosCount) return Vector3.zero;
            return origem.ParaUnity(ativos[indice].x, ativos[indice].z, altura);
        }

        public void ExportarEstado(out EstadoSalvoMarVivo salvo)
        {
            salvo = new EstadoSalvoMarVivo
            {
                estadoPrng = estadoPrng,
                proximoId = proximoId,
                relogioDisparo = relogioDisparo,
                ultimoTipo = ultimoTipo
            };
        }

        public void RestaurarEstado(in EstadoSalvoMarVivo salvo)
        {
            estadoPrng = salvo.estadoPrng == 0u ? EstadoPrngReserva : salvo.estadoPrng;
            proximoId = Math.Max(1, salvo.proximoId);
            relogioDisparo = NumeroFinitoNaoNegativo(salvo.relogioDisparo, config.primeiroEventoMinimoSegundos);
            ultimoTipo = EhTipoValido(salvo.ultimoTipo) ? salvo.ultimoTipo : TipoMarVivo.Nenhum;
        }

        public void Atualizar(float dt, in ContextoMarVivo ctx)
        {
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f) return;
            if (!NumeroValido(ctx.jangadaX) || !NumeroValido(ctx.jangadaZ))
            {
                ultimoBloqueio = MotivoBloqueioMarVivo.DadosInvalidos;
                return;
            }

            float dtLimitado = Math.Min(dt, config.dtMaximoQuadro);
            acumuladorDt += dtLimitado;
            while (acumuladorDt + 1e-12d >= PassoFixo)
            {
                acumuladorDt -= PassoFixo;
                if (acumuladorDt < 0d) acumuladorDt = 0d;
                ExecutarPassoFixo((float)PassoFixo, in ctx);
            }
        }

        public bool ConcluirElemento(int id, MotivoSaidaMarVivo motivo = MotivoSaidaMarVivo.Concluido)
        {
            for (int i = 0; i < ativosCount; i++)
            {
                if (ativos[i].id != id) continue;
                RemoverIndice(i, motivo);
                return true;
            }
            return false;
        }

        public int ResolverAvesPorEspantalho()
        {
            int removidos = 0;
            for (int i = ativosCount - 1; i >= 0; i--)
            {
                if (ativos[i].tipo == TipoMarVivo.AvesHorta)
                {
                    RemoverIndice(i, MotivoSaidaMarVivo.ResolvidoPorEspantalho);
                    removidos++;
                }
            }
            return removidos;
        }

        public bool TentarForcar(TipoMarVivo tipo, in ContextoMarVivo ctx, out ElementoMarVivo criado)
        {
            criado = default;
            if (!EhTipoValido(tipo)) return false;
            ConfigTipoMarVivo def = tabelaTipos[(int)tipo];
            if (!def.habilitado) return false;
            if (ativosCount >= ativos.Length)
            {
                ultimoBloqueio = MotivoBloqueioMarVivo.LimiteGlobalAtingido;
                return false;
            }
            if (!PodeCriarTipo(in def, in ctx, ignorarRepeticao: true)) return false;

            NormalizarDirecao(ctx.direcaoMovimentoX, ctx.direcaoMovimentoZ, out float dirX, out float dirZ);
            if (!TentarSortearPosicao(in def, in ctx, dirX, dirZ, out double px, out double pz, out float movX, out float movZ))
            {
                ultimoBloqueio = MotivoBloqueioMarVivo.SemEspacoLivre;
                return false;
            }

            criado = CriarElemento(in def, in ctx, px, pz, movX, movZ);
            return true;
        }

        private void ExecutarPassoFixo(float dt, in ContextoMarVivo ctx)
        {
            NormalizarDirecao(ctx.direcaoMovimentoX, ctx.direcaoMovimentoZ, out float dirX, out float dirZ);

            // 1. Atualiza elementos ativos, move fauna e remove o que ficou para trás, longe ou resolvido.
            AtualizarAtivos(dt, in ctx, dirX, dirZ);

            // 2. Relógio de ritmo entre acontecimentos no mar aberto.
            if (ctx.jangadaAncorada && config.pausarRelogioSeAncorado)
            {
                ultimoBloqueio = MotivoBloqueioMarVivo.AguardandoIntervalo;
                return;
            }

            if (relogioDisparo > 0d)
            {
                relogioDisparo = Math.Max(0d, relogioDisparo - dt);
                if (relogioDisparo > 0d)
                {
                    ultimoBloqueio = MotivoBloqueioMarVivo.AguardandoIntervalo;
                    return;
                }
            }

            // 3. Portões de disparo: mar aberto, evento grande, exclusividade, vagas, elegibilidade e espaço.
            if (!EstaEmMarAberto(in ctx))
            {
                ultimoBloqueio = MotivoBloqueioMarVivo.ForaDeMarAberto;
                relogioDisparo = config.adiamentoSeBloqueadoSegundos;
                return;
            }

            if (config.exigirSemOutroEventoAtivo && TemEventoEmCurso)
            {
                ultimoBloqueio = MotivoBloqueioMarVivo.AcontecimentoEmCurso;
                relogioDisparo = Math.Max(config.adiamentoSeBloqueadoSegundos, config.respiroAposEventoSegundos);
                return;
            }

            if (ativosCount >= ativos.Length)
            {
                ultimoBloqueio = MotivoBloqueioMarVivo.LimiteGlobalAtingido;
                relogioDisparo = config.adiamentoSeBloqueadoSegundos;
                return;
            }

            if (BloqueadoPorOrcamento(in ctx, 0f))
            {
                ultimoBloqueio = MotivoBloqueioMarVivo.EventoGrandeAtivo;
                relogioDisparo = config.adiamentoSeBloqueadoSegundos;
                return;
            }

            if (!EscolherTipo(in ctx, out ConfigTipoMarVivo escolhido))
            {
                ultimoBloqueio = MotivoBloqueioMarVivo.NenhumTipoElegivel;
                relogioDisparo = config.adiamentoSeBloqueadoSegundos;
                return;
            }

            float duracaoMin = Math.Min(escolhido.duracaoMinimaSegundos, escolhido.duracaoMaximaSegundos);
            if (BloqueadoPorOrcamento(in ctx, duracaoMin))
            {
                ultimoBloqueio = MotivoBloqueioMarVivo.EventoGrandeAtivo;
                relogioDisparo = config.adiamentoSeBloqueadoSegundos;
                return;
            }

            if (!TentarSortearPosicao(in escolhido, in ctx, dirX, dirZ, out double px, out double pz, out float movX, out float movZ))
            {
                ultimoBloqueio = MotivoBloqueioMarVivo.SemEspacoLivre;
                relogioDisparo = config.adiamentoSeBloqueadoSegundos;
                return;
            }

            CriarElemento(in escolhido, in ctx, px, pz, movX, movZ);
            relogioDisparo = SortearFaixa(config.intervaloMinimoSegundos, config.intervaloMaximoSegundos);
            ultimoBloqueio = MotivoBloqueioMarVivo.Nenhum;
        }

        private void AtualizarAtivos(float dt, in ContextoMarVivo ctx, float dirX, float dirZ)
        {
            double descarteMax2 = (double)config.distanciaDescarteMaxima * config.distanciaDescarteMaxima;
            for (int i = ativosCount - 1; i >= 0; i--)
            {
                ElementoMarVivo e = ativos[i];

                // Aves na horta/grelha encerram se o espantalho resolveu ou a comida acabou.
                if (e.tipo == TipoMarVivo.AvesHorta && ctx.hortasExpostas <= 0)
                {
                    RemoverIndice(i, MotivoSaidaMarVivo.ResolvidoPorEspantalho);
                    continue;
                }
                if (e.tipo == TipoMarVivo.AveGrelha && ctx.grelhasComComida <= 0)
                {
                    RemoverIndice(i, MotivoSaidaMarVivo.Concluido);
                    continue;
                }

                if (e.velocidade > 0f)
                {
                    e.x += (double)e.dirX * e.velocidade * dt;
                    e.z += (double)e.dirZ * e.velocidade * dt;
                }

                e.tempoRestanteEvento -= dt;
                if (e.tempoRestanteEvento <= 0f)
                {
                    e.tempoRestanteEvento = 0f;
                    e.eventoEmCurso = false;
                }
                e.tempoRestanteVida -= dt;
                ativos[i] = e;

                if (e.removeAoExpirarTempo && e.tempoRestanteEvento <= 0f)
                {
                    RemoverIndice(i, MotivoSaidaMarVivo.TempoExpirado);
                    continue;
                }

                if (!e.ehAmbiente)
                {
                    double dx = e.x - ctx.jangadaX;
                    double dz = e.z - ctx.jangadaZ;
                    double projecao = dx * dirX + dz * dirZ;
                    double dist2 = dx * dx + dz * dz;

                    if (projecao < -(double)config.distanciaDescarteAtras)
                    {
                        RemoverIndice(i, MotivoSaidaMarVivo.FicouParaTras);
                        continue;
                    }
                    if (dist2 > descarteMax2)
                    {
                        RemoverIndice(i, MotivoSaidaMarVivo.LongeDemais);
                        continue;
                    }
                }

                if (e.tempoRestanteVida <= 0f)
                {
                    RemoverIndice(i, MotivoSaidaMarVivo.TempoExpirado);
                }
            }
        }

        private ElementoMarVivo CriarElemento(in ConfigTipoMarVivo def, in ContextoMarVivo ctx,
            double px, double pz, float movX, float movZ)
        {
            float duracao = SortearFaixa(def.duracaoMinimaSegundos, def.duracaoMaximaSegundos);
            float vidaMundo = Math.Max(duracao, def.tempoMaximoVidaNoMundoSegundos);
            int qtdVisual = CalcularQuantidadeVisual(in def);
            bool bilhete = def.tipo == TipoMarVivo.GarrafaMensagem &&
                           ctx.bilhetesDisponiveis > 0 &&
                           ProximoFloat01() < config.chanceBilheteNaGarrafa;

            var elem = new ElementoMarVivo
            {
                id = proximoId++,
                tipo = def.tipo,
                x = px,
                z = pz,
                dirX = movX,
                dirZ = movZ,
                velocidade = def.velocidadeDeslocamento,
                duracaoEvento = duracao,
                tempoRestanteEvento = duracao,
                tempoRestanteVida = vidaMundo,
                quantidadeVisual = qtdVisual,
                trazBilhete = bilhete,
                eventoEmCurso = true,
                ehAmbiente = def.ehAmbiente,
                removeAoExpirarTempo = def.removeAoExpirarTempo
            };

            ativos[ativosCount++] = elem;
            contagemPorTipo[(int)def.tipo]++;
            ultimoTipo = def.tipo;
            RegistrarNoHistorico(def.tipo);
            ElementoSurgiu?.Invoke(elem);
            return elem;
        }

        private void RemoverIndice(int indice, MotivoSaidaMarVivo motivo)
        {
            ElementoMarVivo removido = ativos[indice];
            int idxTipo = (int)removido.tipo;
            if (idxTipo >= 1 && idxTipo <= TotalTipos && contagemPorTipo[idxTipo] > 0)
                contagemPorTipo[idxTipo]--;

            int ultimo = ativosCount - 1;
            if (indice < ultimo) ativos[indice] = ativos[ultimo];
            ativos[ultimo] = default;
            ativosCount = ultimo;

            ElementoSaiu?.Invoke(removido, motivo);
        }

        private bool EstaEmMarAberto(in ContextoMarVivo ctx)
        {
            if (ctx.ilhas == null || ctx.quantidadeIlhas <= 0) return true;
            int n = Math.Min(ctx.quantidadeIlhas, ctx.ilhas.Length);
            for (int i = 0; i < n; i++)
            {
                IlhaMarVivo ilha = ctx.ilhas[i];
                if (!NumeroValido(ilha.x) || !NumeroValido(ilha.z)) continue;
                float raio = float.IsNaN(ilha.raioCosta) || float.IsInfinity(ilha.raioCosta) ? 0f : Math.Max(0f, ilha.raioCosta);
                double limite = raio + config.margemMarAbertoIlha;
                if (Distancia2(ctx.jangadaX, ctx.jangadaZ, ilha.x, ilha.z) < limite * limite)
                    return false;
            }
            return true;
        }

        private bool BloqueadoPorOrcamento(in ContextoMarVivo ctx, float duracaoPrevista)
        {
            if (ctx.orcamento == null) return false;
            if (ctx.orcamento.Ativo != EventoTensao.Nenhum) return true;

            double agora = ctx.tempoDeJogo;
            if (!LogicaCampanha.TempoValido(agora)) return true;

            if (config.respeitarRespiroOrcamento && ctx.orcamento.UltimoFim >= 0d &&
                agora < ctx.orcamento.ProximoInicioPermitido)
                return true;

            if (ctx.pedidosTensao != null && ctx.quantidadePedidosTensao > 0)
            {
                int n = Math.Min(ctx.quantidadePedidosTensao, ctx.pedidosTensao.Length);
                double fimPrevisto = agora + Math.Max(0f, duracaoPrevista) + config.margemAntesMarcoGarantidoSegundos;
                for (int i = 0; i < n; i++)
                {
                    PedidoTensao p = ctx.pedidosTensao[i];
                    if (!p.liberado || !p.garantido || !LogicaCampanha.TempoValido(p.prazo)) continue;
                    if (fimPrevisto >= p.prazo) return true;
                }
            }
            return false;
        }

        private bool EscolherTipo(in ContextoMarVivo ctx, out ConfigTipoMarVivo escolhido)
        {
            int ato = Math.Max(1, Math.Min(LogicaCampanha.TotalAtos, ctx.ato));
            int total = 0;
            float somaPesos = 0f;

            // Primeiro tenta respeitar a janela de variedade; se não sobrar nenhum, relaxa para != ultimoTipo.
            for (int passada = 0; passada < 2; passada++)
            {
                total = 0;
                somaPesos = 0f;
                bool aplicarJanela = passada == 0 && historicoCount > 0;

                for (int i = 1; i <= TotalTipos; i++)
                {
                    ConfigTipoMarVivo def = tabelaTipos[i];
                    if (!PodeCriarTipo(in def, in ctx, ignorarRepeticao: false)) continue;
                    if (aplicarJanela && EstaNoHistorico(def.tipo)) continue;

                    float peso = def.PesoNoAto(ato);
                    if (float.IsNaN(peso) || float.IsInfinity(peso) || peso <= 0f) continue;

                    candidatosTipo[total] = def.tipo;
                    candidatosPeso[total] = peso;
                    total++;
                    somaPesos += peso;
                }

                if (total > 0 && somaPesos > 0f) break;
            }

            if (total == 0 || somaPesos <= 0f)
            {
                escolhido = default;
                return false;
            }

            float alvo = ProximoFloat01() * somaPesos;
            float acumulado = 0f;
            TipoMarVivo sorteado = candidatosTipo[total - 1];
            for (int i = 0; i < total; i++)
            {
                acumulado += candidatosPeso[i];
                if (alvo <= acumulado)
                {
                    sorteado = candidatosTipo[i];
                    break;
                }
            }

            escolhido = tabelaTipos[(int)sorteado];
            return true;
        }

        private bool PodeCriarTipo(in ConfigTipoMarVivo def, in ContextoMarVivo ctx, bool ignorarRepeticao)
        {
            if (!def.habilitado || !EhTipoValido(def.tipo)) return false;
            if (!ignorarRepeticao && def.tipo == ultimoTipo) return false;

            int ato = Math.Max(1, Math.Min(LogicaCampanha.TotalAtos, ctx.ato));
            if (ato < Math.Max(1, def.atoMinimo)) return false;
            if (def.PesoNoAto(ato) <= 0f) return false;
            if (contagemPorTipo[(int)def.tipo] >= Math.Max(1, def.maximoSimultaneo)) return false;

            if (def.apenasAmanhecer && !EstaNoAmanhecer(ctx.horaDoDia)) return false;
            if (def.requerHortaExposta && ctx.hortasExpostas <= 0) return false;
            if (def.requerGrelhaComComida && ctx.grelhasComComida <= 0) return false;

            if (!CabeNoOrcamentoInstancing(in def)) return false;
            return true;
        }

        private bool CabeNoOrcamentoInstancing(in ConfigTipoMarVivo def)
        {
            if (def.tipo == TipoMarVivo.Cardume)
                return ContarInstanciados(TipoMarVivo.Cardume, TipoMarVivo.Nenhum) < config.maximoPeixesCardumeInstanciados;

            if (def.tipo == TipoMarVivo.AvesHorta || def.tipo == TipoMarVivo.AveGrelha)
                return ContarInstanciados(TipoMarVivo.AvesHorta, TipoMarVivo.AveGrelha) < config.maximoAvesInstanciadas;

            return true;
        }

        private int ContarInstanciados(TipoMarVivo a, TipoMarVivo b)
        {
            int soma = 0;
            for (int i = 0; i < ativosCount; i++)
            {
                TipoMarVivo t = ativos[i].tipo;
                if (t == a || (b != TipoMarVivo.Nenhum && t == b))
                    soma += Math.Max(0, ativos[i].quantidadeVisual);
            }
            return soma;
        }

        private int CalcularQuantidadeVisual(in ConfigTipoMarVivo def)
        {
            int min = Math.Max(1, def.quantidadeVisualMin);
            int max = Math.Max(min, def.quantidadeVisualMax);
            int sorteado = min == max ? min : min + (int)(ProximoFloat01() * (max - min + 0.9999f));
            if (sorteado > max) sorteado = max;

            if (def.tipo == TipoMarVivo.Cardume)
            {
                int folga = Math.Max(0, config.maximoPeixesCardumeInstanciados - ContarInstanciados(TipoMarVivo.Cardume, TipoMarVivo.Nenhum));
                return Math.Min(sorteado, folga);
            }
            if (def.tipo == TipoMarVivo.AvesHorta || def.tipo == TipoMarVivo.AveGrelha)
            {
                int folga = Math.Max(0, config.maximoAvesInstanciadas - ContarInstanciados(TipoMarVivo.AvesHorta, TipoMarVivo.AveGrelha));
                return Math.Min(sorteado, folga);
            }
            return sorteado;
        }

        private bool TentarSortearPosicao(in ConfigTipoMarVivo def, in ContextoMarVivo ctx, float dirX, float dirZ,
            out double px, out double pz, out float movX, out float movZ)
        {
            if (def.ehAmbiente)
            {
                px = ctx.jangadaX;
                pz = ctx.jangadaZ;
                movX = 0f;
                movZ = 0f;
                return true;
            }

            float raioJangada = float.IsNaN(ctx.raioJangada) || float.IsInfinity(ctx.raioJangada) ? 0f : Math.Max(0f, ctx.raioJangada);
            float distPiso = raioJangada + config.distanciaMinimaAbsolutaJogador;
            float distMin = Math.Max(def.distanciaMinimaJogador, distPiso);
            float distMax = Math.Max(distMin, def.distanciaMaximaJogador);
            float anguloMaxRad = Math.Max(0f, Math.Min(180f, def.anguloMaximoFrenteGraus)) * (float)(Math.PI / 180d);

            for (int t = 0; t < config.tentativasPosicao; t++)
            {
                float anguloRel = (ProximoFloat01() * 2f - 1f) * anguloMaxRad;
                float cos = (float)Math.Cos(anguloRel);
                float sin = (float)Math.Sin(anguloRel);
                float candDirX = dirX * cos - dirZ * sin;
                float candDirZ = dirX * sin + dirZ * cos;

                float dist = distMin + (distMax - distMin) * ProximoFloat01();
                double candX = ctx.jangadaX + (double)candDirX * dist;
                double candZ = ctx.jangadaZ + (double)candDirZ * dist;

                if (!PosicaoValida(candX, candZ, distMin, def.distanciaMinimaIlha, in ctx)) continue;

                px = candX;
                pz = candZ;
                CalcularDirecaoDeslocamento(in def, in ctx, px, pz, candDirX, candDirZ, out movX, out movZ);
                return true;
            }

            px = 0d;
            pz = 0d;
            movX = 0f;
            movZ = 0f;
            return false;
        }

        private bool PosicaoValida(double x, double z, float distMinJogador, float distMinIlha, in ContextoMarVivo ctx)
        {
            double minJog2 = (double)distMinJogador * distMinJogador;
            if (Distancia2(x, z, ctx.jangadaX, ctx.jangadaZ) < minJog2 - 1e-4d) return false;

            if (ctx.jogadores != null && ctx.quantidadeJogadores > 0)
            {
                int nJog = Math.Min(ctx.quantidadeJogadores, ctx.jogadores.Length);
                for (int i = 0; i < nJog; i++)
                {
                    PosicaoJogadorMarVivo j = ctx.jogadores[i];
                    if (!NumeroValido(j.x) || !NumeroValido(j.z)) continue;
                    if (Distancia2(x, z, j.x, j.z) < minJog2 - 1e-4d) return false;
                }
            }

            if (ctx.ilhas != null && ctx.quantidadeIlhas > 0)
            {
                int nIlha = Math.Min(ctx.quantidadeIlhas, ctx.ilhas.Length);
                for (int i = 0; i < nIlha; i++)
                {
                    IlhaMarVivo ilha = ctx.ilhas[i];
                    if (!NumeroValido(ilha.x) || !NumeroValido(ilha.z)) continue;
                    float raio = float.IsNaN(ilha.raioCosta) || float.IsInfinity(ilha.raioCosta) ? 0f : Math.Max(0f, ilha.raioCosta);
                    double minIlha = raio + distMinIlha;
                    if (Distancia2(x, z, ilha.x, ilha.z) < minIlha * minIlha) return false;
                }
            }

            double minEntre2 = (double)config.distanciaMinimaEntreElementos * config.distanciaMinimaEntreElementos;
            for (int i = 0; i < ativosCount; i++)
            {
                if (ativos[i].ehAmbiente) continue;
                if (Distancia2(x, z, ativos[i].x, ativos[i].z) < minEntre2) return false;
            }

            return true;
        }

        private void CalcularDirecaoDeslocamento(in ConfigTipoMarVivo def, in ContextoMarVivo ctx,
            double px, double pz, float dirRadialX, float dirRadialZ, out float movX, out float movZ)
        {
            if (def.velocidadeDeslocamento <= 0f)
            {
                movX = 0f;
                movZ = 0f;
                return;
            }
            if (def.direcionaParaJangada)
            {
                NormalizarDirecao((float)(ctx.jangadaX - px), (float)(ctx.jangadaZ - pz), out movX, out movZ);
                return;
            }
            // Fauna distante cruza perpendicularmente ao raio para passar ao largo da jangada.
            float sinal = ProximoFloat01() < 0.5f ? 1f : -1f;
            movX = -dirRadialZ * sinal;
            movZ = dirRadialX * sinal;
        }

        private bool EstaNoAmanhecer(float hora)
        {
            if (float.IsNaN(hora) || float.IsInfinity(hora)) return false;
            float h = hora - (float)Math.Floor(hora);
            float ini = config.horaAmanhecerInicio;
            float fim = config.horaAmanhecerFim;
            return ini <= fim ? (h >= ini && h <= fim) : (h >= ini || h <= fim);
        }

        private void RegistrarNoHistorico(TipoMarVivo tipo)
        {
            if (historicoTipos.Length == 0) return;
            historicoTipos[historicoCursor] = tipo;
            historicoCursor = (historicoCursor + 1) % historicoTipos.Length;
            if (historicoCount < historicoTipos.Length) historicoCount++;
        }

        private bool EstaNoHistorico(TipoMarVivo tipo)
        {
            for (int i = 0; i < historicoCount; i++)
                if (historicoTipos[i] == tipo) return true;
            return false;
        }

        private float ProximoFloat01()
        {
            // Xorshift32 determinístico e sem alocação.
            uint x = estadoPrng;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            estadoPrng = x == 0u ? EstadoPrngReserva : x;
            return (estadoPrng & 0x00FFFFFFu) / 16777216f;
        }

        private float SortearFaixa(float minimo, float maximo)
        {
            float a = Math.Min(minimo, maximo);
            float b = Math.Max(minimo, maximo);
            return a + (b - a) * ProximoFloat01();
        }

        private static uint PrepararSemente(uint semente)
        {
            uint z = semente + EstadoPrngReserva;
            z = (z ^ (z >> 16)) * 0x85EBCA6Bu;
            z = (z ^ (z >> 13)) * 0xC2B2AE35u;
            z ^= z >> 16;
            return z == 0u ? EstadoPrngReserva : z;
        }

        private static void NormalizarDirecao(float x, float z, out float nx, out float nz)
        {
            if (float.IsNaN(x) || float.IsNaN(z) || float.IsInfinity(x) || float.IsInfinity(z))
            {
                nx = 0f;
                nz = 1f;
                return;
            }
            double len2 = (double)x * x + (double)z * z;
            if (len2 < 1e-8d)
            {
                nx = 0f;
                nz = 1f;
                return;
            }
            double inv = 1d / Math.Sqrt(len2);
            nx = (float)(x * inv);
            nz = (float)(z * inv);
        }

        private static double Distancia2(double ax, double az, double bx, double bz)
        {
            double dx = ax - bx;
            double dz = az - bz;
            return dx * dx + dz * dz;
        }

        private static bool EhTipoValido(TipoMarVivo t) => (int)t >= 1 && (int)t <= TotalTipos;
        private static bool NumeroValido(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        private static float NumeroFinitoNaoNegativo(float v, float padrao) =>
            !float.IsNaN(v) && !float.IsInfinity(v) && v >= 0f ? v : padrao;

        private static double NumeroFinitoNaoNegativo(double v, double padrao) =>
            !double.IsNaN(v) && !double.IsInfinity(v) && v >= 0d ? v : padrao;

        private static ConfiguracaoMarVivo SanitizarConfiguracao(ConfiguracaoMarVivo c)
        {
            c.intervaloMinimoSegundos = NumeroFinitoNaoNegativo(c.intervaloMinimoSegundos, 240f);
            c.intervaloMaximoSegundos = Math.Max(c.intervaloMinimoSegundos, NumeroFinitoNaoNegativo(c.intervaloMaximoSegundos, 360f));
            c.primeiroEventoMinimoSegundos = NumeroFinitoNaoNegativo(c.primeiroEventoMinimoSegundos, 140f);
            c.primeiroEventoMaximoSegundos = Math.Max(c.primeiroEventoMinimoSegundos, NumeroFinitoNaoNegativo(c.primeiroEventoMaximoSegundos, 210f));
            c.adiamentoSeBloqueadoSegundos = Math.Max(1f, NumeroFinitoNaoNegativo(c.adiamentoSeBloqueadoSegundos, 20f));
            c.respiroAposEventoSegundos = NumeroFinitoNaoNegativo(c.respiroAposEventoSegundos, 15f);
            c.margemAntesMarcoGarantidoSegundos = NumeroFinitoNaoNegativo(c.margemAntesMarcoGarantidoSegundos, 30f);
            c.maximoElementosAtivosNoMundo = Math.Max(1, c.maximoElementosAtivosNoMundo);
            c.maximoPeixesCardumeInstanciados = Math.Max(0, c.maximoPeixesCardumeInstanciados);
            c.maximoAvesInstanciadas = Math.Max(0, c.maximoAvesInstanciadas);
            c.margemMarAbertoIlha = NumeroFinitoNaoNegativo(c.margemMarAbertoIlha, 60f);
            c.distanciaMinimaAbsolutaJogador = NumeroFinitoNaoNegativo(c.distanciaMinimaAbsolutaJogador, 18f);
            c.distanciaMinimaEntreElementos = NumeroFinitoNaoNegativo(c.distanciaMinimaEntreElementos, 35f);
            c.distanciaDescarteAtras = Math.Max(1f, NumeroFinitoNaoNegativo(c.distanciaDescarteAtras, 90f));
            c.distanciaDescarteMaxima = Math.Max(c.distanciaDescarteAtras, NumeroFinitoNaoNegativo(c.distanciaDescarteMaxima, 220f));
            c.tentativasPosicao = Math.Max(1, c.tentativasPosicao);
            c.horaAmanhecerInicio = NumeroFinitoNaoNegativo(c.horaAmanhecerInicio, 0.19f) % 1f;
            c.horaAmanhecerFim = NumeroFinitoNaoNegativo(c.horaAmanhecerFim, 0.32f) % 1f;
            c.chanceBilheteNaGarrafa = Math.Max(0f, Math.Min(1f, NumeroFinitoNaoNegativo(c.chanceBilheteNaGarrafa, 0.65f)));
            c.dtMaximoQuadro = Math.Max(0.05f, NumeroFinitoNaoNegativo(c.dtMaximoQuadro, 2.0f));
            return c;
        }

        private static ConfigTipoMarVivo SanitizarTipo(ConfigTipoMarVivo t)
        {
            t.atoMinimo = Math.Max(1, Math.Min(LogicaCampanha.TotalAtos, t.atoMinimo <= 0 ? 1 : t.atoMinimo));
            t.pesoAto1 = NumeroFinitoNaoNegativo(t.pesoAto1, 0f);
            t.pesoAto2 = NumeroFinitoNaoNegativo(t.pesoAto2, 0f);
            t.pesoAto3 = NumeroFinitoNaoNegativo(t.pesoAto3, 0f);
            t.pesoAto4 = NumeroFinitoNaoNegativo(t.pesoAto4, 0f);
            t.pesoAto5 = NumeroFinitoNaoNegativo(t.pesoAto5, 0f);
            t.maximoSimultaneo = Math.Max(1, t.maximoSimultaneo);
            t.distanciaMinimaJogador = NumeroFinitoNaoNegativo(t.distanciaMinimaJogador, 0f);
            t.distanciaMaximaJogador = Math.Max(t.distanciaMinimaJogador, NumeroFinitoNaoNegativo(t.distanciaMaximaJogador, t.distanciaMinimaJogador));
            t.anguloMaximoFrenteGraus = Math.Max(0f, Math.Min(180f, NumeroFinitoNaoNegativo(t.anguloMaximoFrenteGraus, 180f)));
            t.distanciaMinimaIlha = NumeroFinitoNaoNegativo(t.distanciaMinimaIlha, 0f);
            t.duracaoMinimaSegundos = Math.Max(1f, NumeroFinitoNaoNegativo(t.duracaoMinimaSegundos, 30f));
            t.duracaoMaximaSegundos = Math.Max(t.duracaoMinimaSegundos, NumeroFinitoNaoNegativo(t.duracaoMaximaSegundos, t.duracaoMinimaSegundos));
            t.tempoMaximoVidaNoMundoSegundos = Math.Max(t.duracaoMaximaSegundos, NumeroFinitoNaoNegativo(t.tempoMaximoVidaNoMundoSegundos, t.duracaoMaximaSegundos));
            t.velocidadeDeslocamento = NumeroFinitoNaoNegativo(t.velocidadeDeslocamento, 0f);
            t.quantidadeVisualMin = Math.Max(1, t.quantidadeVisualMin);
            t.quantidadeVisualMax = Math.Max(t.quantidadeVisualMin, t.quantidadeVisualMax);
            return t;
        }
    }
}
