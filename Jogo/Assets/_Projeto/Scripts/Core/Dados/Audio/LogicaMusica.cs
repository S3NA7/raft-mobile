using System;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Estados musicais da V3-01, em ordem crescente de prioridade.</summary>
    public enum EstadoMusica
    {
        CalmoDia = 0,
        CalmoNoite = 1,
        Ilha = 2,
        Perigo = 3,
        Chefe = 4,
        Final = 5,
    }

    /// <summary>Parâmetros da lógica musical, recebidos de ScriptableObject por quem chama.</summary>
    [Serializable]
    public struct ConfigMusica
    {
        [Tooltip("Duração do crossfade de potência constante, em segundos (Plano V3-01: 2 a 3 s).")]
        [Min(0f)] public float duracaoCrossfade;

        [Tooltip("PROPOSTA (ausente no plano/GDD): permanência mínima no estado atual (s) antes de trocar sem urgência.")]
        [Min(0f)] public float permanenciaMinima;

        [Tooltip("Silêncio mínimo no mar calmo entre faixas, em segundos (Plano V3-01: 2 min).")]
        [Min(0f)] public float silencioCalmoMinimo;

        [Tooltip("Silêncio máximo no mar calmo entre faixas, em segundos (Plano V3-01: 3 min).")]
        [Min(0f)] public float silencioCalmoMaximo;

        [Tooltip("Volume base da música em relação aos efeitos (Plano V3-01: ~50–60%).")]
        [Range(0f, 1f)] public float escalaVolume;

        [Tooltip("PROPOSTA (ausente no plano/GDD): fade-in rápido (s) ao sair do silêncio por Perigo, Chefe ou Final.")]
        [Min(0f)] public float fadeEntradaUrgente;

        [Tooltip("PROPOSTA (ausente no plano/GDD): fade-in (s) ao iniciar faixa calma/ilha após silêncio ou início.")]
        [Min(0f)] public float fadeEntradaCalmo;

        public static ConfigMusica Padrao => new ConfigMusica
        {
            duracaoCrossfade = 2.5f,
            permanenciaMinima = 8f,
            silencioCalmoMinimo = 120f,
            silencioCalmoMaximo = 180f,
            escalaVolume = 0.55f,
            fadeEntradaUrgente = 0.4f,
            fadeEntradaCalmo = 2.5f,
        };

        /// <summary>Garante limites válidos caso o asset tenha números negativos, invertidos ou NaN.</summary>
        public ConfigMusica Normalizada()
        {
            ConfigMusica p = Padrao;
            ConfigMusica c = this;
            c.duracaoCrossfade = ValidoNaoNegativo(c.duracaoCrossfade, p.duracaoCrossfade);
            c.permanenciaMinima = ValidoNaoNegativo(c.permanenciaMinima, p.permanenciaMinima);
            c.silencioCalmoMinimo = ValidoNaoNegativo(c.silencioCalmoMinimo, p.silencioCalmoMinimo);
            c.silencioCalmoMaximo = ValidoNaoNegativo(c.silencioCalmoMaximo, p.silencioCalmoMaximo);
            if (c.silencioCalmoMaximo < c.silencioCalmoMinimo) c.silencioCalmoMaximo = c.silencioCalmoMinimo;
            c.escalaVolume = float.IsNaN(c.escalaVolume) || float.IsInfinity(c.escalaVolume) || c.escalaVolume < 0f
                ? p.escalaVolume
                : Mathf.Clamp01(c.escalaVolume);
            c.fadeEntradaUrgente = ValidoNaoNegativo(c.fadeEntradaUrgente, p.fadeEntradaUrgente);
            c.fadeEntradaCalmo = ValidoNaoNegativo(c.fadeEntradaCalmo, p.fadeEntradaCalmo);
            return c;
        }

        private static float ValidoNaoNegativo(float valor, float padrao) =>
            float.IsNaN(valor) || float.IsInfinity(valor) || valor < 0f ? padrao : valor;
    }

    /// <summary>Sinais do jogo usados para decidir o estado musical desejado (struct sem alocação).</summary>
    public struct ContextoMusica
    {
        public bool ehNoite;
        public bool emIlha;
        public bool emPerigo;
        public bool emChefe;
        public bool emFinal;
    }

    /// <summary>Saída calculada para uma das duas fontes de áudio da música.</summary>
    public struct EstadoFonteMusica
    {
        public bool ativa;
        public bool tocando;
        public bool pausada;
        public bool emLoop;
        public EstadoMusica estado;
        /// <summary>Incrementa toda vez que a fonte começa uma nova execução de faixa (após troca ou silêncio).</summary>
        public int geracao;
        /// <summary>Ganho normalizado do crossfade [0..1], antes de aplicar o volume da música.</summary>
        public float ganho;
        /// <summary>Volume final [0..1] pronto para a AudioSource.</summary>
        public float volume;
    }

    /// <summary>
    /// Lógica pura da música dinâmica (V3-01): 6 estados por prioridade, permanência mínima,
    /// crossfade de potência constante com no máximo 2 fontes sem pulo de volume mesmo em troca
    /// no meio da transição, silêncio de 2–3 min no mar calmo interrompido na hora por Perigo/Chefe,
    /// pausa e volume separado. Zero alocação por quadro.
    /// </summary>
    public sealed class LogicaMusica
    {
        public const int MaximoFontes = 2;
        private const float MeioPi = Mathf.PI * 0.5f;

        private ConfigMusica config;
        private uint estadoRng;

        private bool inicializada;
        private bool pausado;
        private EstadoMusica estadoAtual;
        private double tempoNoEstado;

        private bool emSilencio;
        private double silencioRestante;

        private bool emCrossfade;
        private int indiceSaindo;
        private int indiceEntrando;
        private double progressoCrossfade;
        private float duracaoTrocaAtual;
        private float ganhoInicialSaindo;

        private bool temEstadoPendente;
        private EstadoMusica estadoPendente;

        private EstadoFonteMusica fonte0;
        private EstadoFonteMusica fonte1;

        public LogicaMusica() : this(ConfigMusica.Padrao) { }

        public LogicaMusica(ConfigMusica config, uint semente = 0x9E3779B9u)
        {
            this.config = config.Normalizada();
            estadoRng = semente == 0u ? 0x9E3779B9u : semente;
            indiceEntrando = 0;
            indiceSaindo = 1;
        }

        public ConfigMusica Config => config;
        public EstadoMusica EstadoAtual => estadoAtual;
        public bool EmCrossfade => emCrossfade;
        public bool EmSilencio => emSilencio;
        public double SilencioRestante => silencioRestante;
        public double TempoNoEstado => tempoNoEstado;
        public bool Pausado => pausado;

        public int FontesAtivas => (fonte0.ativa ? 1 : 0) + (fonte1.ativa ? 1 : 0);
        public int FontesTocando => (fonte0.tocando ? 1 : 0) + (fonte1.tocando ? 1 : 0);

        public EstadoFonteMusica Fonte(int indice)
        {
            switch (indice)
            {
                case 0: return fonte0;
                case 1: return fonte1;
                default: throw new ArgumentOutOfRangeException(nameof(indice), "Só existem 2 fontes (0 e 1).");
            }
        }

        public void DefinirConfiguracao(ConfigMusica novaConfig)
        {
            config = novaConfig.Normalizada();
        }

        public static int Prioridade(EstadoMusica estado)
        {
            switch (estado)
            {
                case EstadoMusica.CalmoDia:
                case EstadoMusica.CalmoNoite:
                    return 0;
                case EstadoMusica.Ilha:
                    return 1;
                case EstadoMusica.Perigo:
                    return 2;
                case EstadoMusica.Chefe:
                    return 3;
                case EstadoMusica.Final:
                    return 4;
                default:
                    return 0;
            }
        }

        public static bool EhMarCalmo(EstadoMusica estado) =>
            estado == EstadoMusica.CalmoDia || estado == EstadoMusica.CalmoNoite;

        public static bool EhUrgente(EstadoMusica estado) =>
            estado == EstadoMusica.Perigo || estado == EstadoMusica.Chefe || estado == EstadoMusica.Final;

        public static bool UsaLoop(EstadoMusica estado) => !EhMarCalmo(estado);

        public static EstadoMusica ResolverEstado(in ContextoMusica contexto)
        {
            if (contexto.emFinal) return EstadoMusica.Final;
            if (contexto.emChefe) return EstadoMusica.Chefe;
            if (contexto.emPerigo) return EstadoMusica.Perigo;
            if (contexto.emIlha) return EstadoMusica.Ilha;
            return contexto.ehNoite ? EstadoMusica.CalmoNoite : EstadoMusica.CalmoDia;
        }

        public static float CalcularVolumeEfetivo(float volumeMusica, float escalaVolume, bool mudo)
        {
            if (mudo) return 0f;
            float vol = float.IsNaN(volumeMusica) || float.IsInfinity(volumeMusica) ? 1f : Mathf.Clamp01(volumeMusica);
            float esc = float.IsNaN(escalaVolume) || float.IsInfinity(escalaVolume) ? 0.55f : Mathf.Clamp01(escalaVolume);
            return vol * esc;
        }

        /// <summary>
        /// Avança um passo da lógica musical. Pode ser chamado todo quadro: não aloca memória
        /// e produz resultado equivalente a 30 fps e a 60 fps.
        /// </summary>
        public void Atualizar(
            float dt,
            in ContextoMusica contexto,
            bool jogoPausado,
            float volumeMusica,
            bool mudo,
            bool faixaPrincipalTerminou = false)
        {
            pausado = jogoPausado;
            float dtSeguro = SanitizarDt(dt);
            float volumeEfetivo = CalcularVolumeEfetivo(volumeMusica, config.escalaVolume, mudo);

            if (pausado)
            {
                SincronizarSaidas(volumeEfetivo);
                return;
            }

            EstadoMusica desejado = ResolverEstado(in contexto);

            if (!inicializada)
            {
                inicializada = true;
                IniciarDoSilencio(desejado, dtSeguro);
                SincronizarSaidas(volumeEfetivo);
                return;
            }

            tempoNoEstado += dtSeguro;

            if (emSilencio)
            {
                AtualizarEmSilencio(dtSeguro, desejado);
                SincronizarSaidas(volumeEfetivo);
                return;
            }

            // Troca de estado (se o contexto pedir outro estado).
            if (desejado != estadoAtual && PodeTrocarPara(desejado))
            {
                TrocarEstado(desejado);
            }

            // Avança crossfade ou fade-in ativo.
            if (emCrossfade)
            {
                AvancarCrossfade(dtSeguro);
            }
            else if (faixaPrincipalTerminou && EhMarCalmo(estadoAtual))
            {
                EntrarEmSilencio();
            }

            SincronizarSaidas(volumeEfetivo);
        }

        private static float SanitizarDt(float dt)
        {
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f) return 0f;
            return dt;
        }

        private bool PodeTrocarPara(EstadoMusica desejado)
        {
            if (EhUrgente(desejado) && Prioridade(desejado) > Prioridade(estadoAtual))
                return true;
            return tempoNoEstado >= config.permanenciaMinima;
        }

        private void AtualizarEmSilencio(float dt, EstadoMusica desejado)
        {
            if (EhMarCalmo(desejado))
            {
                // Entre CalmoDia e CalmoNoite durante o silêncio: apenas atualiza qual faixa tocará ao fim da pausa.
                estadoAtual = desejado;
                silencioRestante -= dt;
                if (silencioRestante <= 0d)
                {
                    emSilencio = false;
                    silencioRestante = 0d;
                    IniciarDoSilencio(estadoAtual, 0f);
                }
                return;
            }

            // Perigo, Chefe ou Final interrompem o silêncio na hora; Ilha também sai se respeitar permanência.
            if (PodeTrocarPara(desejado))
            {
                emSilencio = false;
                silencioRestante = 0d;
                IniciarDoSilencio(desejado, dt);
            }
        }

        private void EntrarEmSilencio()
        {
            emSilencio = true;
            emCrossfade = false;
            temEstadoPendente = false;
            DesativarFonte(0);
            DesativarFonte(1);
            silencioRestante = SortearSilencio();
        }

        private void IniciarDoSilencio(EstadoMusica estado, float dtInicial)
        {
            emSilencio = false;
            silencioRestante = 0d;
            temEstadoPendente = false;

            estadoAtual = estado;
            tempoNoEstado = dtInicial;

            // Usa o canal 0 para iniciar do zero (ambos estavam inativos).
            indiceEntrando = 0;
            indiceSaindo = 1;
            DesativarFonte(1);

            float duracaoFade = EhUrgente(estado) ? config.fadeEntradaUrgente : config.fadeEntradaCalmo;
            AtivarFonte(0, estado, duracaoFade <= 0f ? 1f : 0f);

            if (duracaoFade <= 0f)
            {
                emCrossfade = false;
                progressoCrossfade = 1d;
            }
            else
            {
                emCrossfade = true;
                ganhoInicialSaindo = 0f;
                duracaoTrocaAtual = duracaoFade;
                progressoCrossfade = 0d;
                if (dtInicial > 0f) AvancarCrossfade(dtInicial);
            }
        }

        private void TrocarEstado(EstadoMusica desejado)
        {
            estadoAtual = desejado;
            tempoNoEstado = 0d;

            if (!emCrossfade)
            {
                // Fonte entrando atual estava em ganho 1 e a outra livre em 0.
                int antigaPrincipal = indiceEntrando;
                int antigaLivre = antigaPrincipal == 0 ? 1 : 0;
                IniciarCrossfadeEntre(antigaPrincipal, antigaLivre, desejado, ganhoSaindoAtual: 1f);
                return;
            }

            // Já existe uma transição em andamento.
            EstadoFonteMusica saindo = Fonte(indiceSaindo);
            EstadoFonteMusica entrando = Fonte(indiceEntrando);

            if (desejado == entrando.estado)
            {
                // Voltamos para o estado que já está subindo: cancela qualquer pendente.
                temEstadoPendente = false;
                return;
            }

            if (!saindo.ativa || saindo.ganho <= 0f)
            {
                // Estava só em fade-in saindo do silêncio: a fonte que estava subindo passa a sair sem pulo.
                temEstadoPendente = false;
                IniciarCrossfadeEntre(indiceEntrando, indiceSaindo, desejado, ganhoSaindoAtual: entrando.ganho);
                return;
            }

            if (desejado == saindo.estado && Mathf.Approximately(ganhoInicialSaindo, 1f))
            {
                // O novo estado ainda está tocando na fonte saindo: inverte a direção exatamente no ponto atual!
                int antigoSaindo = indiceSaindo;
                indiceSaindo = indiceEntrando;
                indiceEntrando = antigoSaindo;
                progressoCrossfade = 1d - progressoCrossfade;
                temEstadoPendente = false;
                return;
            }

            // Terceiro estado com 2 fontes ativas: esvaziamos a fonte de menor ganho até 0 sem pulo
            // (mantendo g0^2 + g1^2 = 1) e então fazemos o crossfade limpo para o estado pendente.
            temEstadoPendente = true;
            estadoPendente = desejado;

            if (Mathf.Approximately(ganhoInicialSaindo, 1f) && progressoCrossfade < 0.5d)
            {
                int antigoSaindo = indiceSaindo;
                indiceSaindo = indiceEntrando;
                indiceEntrando = antigoSaindo;
                progressoCrossfade = 1d - progressoCrossfade;
            }
        }

        private void IniciarCrossfadeEntre(int saindo, int entrando, EstadoMusica novoEstado, float ganhoSaindoAtual)
        {
            indiceSaindo = saindo;
            indiceEntrando = entrando;
            ganhoInicialSaindo = Mathf.Clamp01(ganhoSaindoAtual);
            duracaoTrocaAtual = config.duracaoCrossfade;

            if (duracaoTrocaAtual <= 0f)
            {
                DesativarFonte(saindo);
                AtivarFonte(entrando, novoEstado, 1f);
                emCrossfade = false;
                progressoCrossfade = 1d;
                return;
            }

            AtivarFonte(entrando, novoEstado, 0f);
            progressoCrossfade = 0d;
            emCrossfade = true;
            AplicarGanhosCrossfade();
        }

        private void AvancarCrossfade(float dt)
        {
            if (duracaoTrocaAtual <= 0f)
            {
                ConcluirCrossfade();
                return;
            }

            progressoCrossfade += (double)dt / duracaoTrocaAtual;
            if (progressoCrossfade < 1d - 1e-6d)
            {
                AplicarGanhosCrossfade();
                return;
            }

            ConcluirCrossfade();
        }

        private void ConcluirCrossfade()
        {
            progressoCrossfade = 1d;
            emCrossfade = false;

            DesativarFonte(indiceSaindo);
            DefinirGanho(indiceEntrando, 1f);

            if (temEstadoPendente)
            {
                EstadoMusica proximo = estadoPendente;
                temEstadoPendente = false;
                // A fonte recém-desativada (indiceSaindo) está em 0 e recebe o estado pendente.
                IniciarCrossfadeEntre(indiceEntrando, indiceSaindo, proximo, ganhoSaindoAtual: 1f);
            }
        }

        private void AplicarGanhosCrossfade()
        {
            float u = Mathf.Clamp01((float)progressoCrossfade);
            float angulo = u * MeioPi;
            float ganhoEntrando = Mathf.Sin(angulo);
            float ganhoSaindo = ganhoInicialSaindo > 0f ? ganhoInicialSaindo * Mathf.Cos(angulo) : 0f;

            if (ganhoInicialSaindo > 0f) DefinirGanho(indiceSaindo, ganhoSaindo);
            DefinirGanho(indiceEntrando, ganhoEntrando);
        }

        private void AtivarFonte(int indice, EstadoMusica estado, float ganho)
        {
            ref EstadoFonteMusica f = ref RefFonte(indice);
            f.ativa = true;
            f.estado = estado;
            f.emLoop = UsaLoop(estado);
            f.geracao++;
            f.ganho = Mathf.Clamp01(ganho);
        }

        private void DesativarFonte(int indice)
        {
            ref EstadoFonteMusica f = ref RefFonte(indice);
            f.ativa = false;
            f.tocando = false;
            f.pausada = false;
            f.ganho = 0f;
            f.volume = 0f;
        }

        private void DefinirGanho(int indice, float ganho)
        {
            ref EstadoFonteMusica f = ref RefFonte(indice);
            f.ganho = Mathf.Clamp01(ganho);
        }

        private ref EstadoFonteMusica RefFonte(int indice)
        {
            if (indice == 0) return ref fonte0;
            return ref fonte1;
        }

        private void SincronizarSaidas(float volumeEfetivo)
        {
            SincronizarFonte(ref fonte0, volumeEfetivo);
            SincronizarFonte(ref fonte1, volumeEfetivo);
        }

        private void SincronizarFonte(ref EstadoFonteMusica f, float volumeEfetivo)
        {
            if (!f.ativa)
            {
                f.tocando = false;
                f.pausada = false;
                f.volume = 0f;
                return;
            }

            f.pausada = pausado;
            f.tocando = !pausado;
            f.volume = f.ganho * volumeEfetivo;
        }

        private double SortearSilencio()
        {
            float min = config.silencioCalmoMinimo;
            float max = config.silencioCalmoMaximo;
            if (max <= min) return min;

            // Xorshift32: zero alocação e determinístico para testes.
            uint x = estadoRng;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            estadoRng = x;

            double fracao = (x & 0x00FFFFFFu) / (double)0x00FFFFFFu;
            return min + (max - min) * fracao;
        }
    }
}
