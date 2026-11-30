using Jogo.Combate;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Jogador
{
    /// <summary>
    /// Sensação da câmera em primeira pessoa (P7-01 e P7-02):
    /// - campo de visão confortável para celular em paisagem (~73°);
    /// - balanço suave ao andar e nadar (configurável, ligado por padrão, amplitude pequena);
    /// - leve inclinação acompanhando a rolagem e a arfagem da jangada (suavizada);
    /// - tremida curta ao golpear com a lança ou ao ser mordido pelo tubarão.
    ///
    /// É chamada pelo <see cref="JogadorControle"/> para nunca brigar com o fotógrafo automático
    /// quando o controle do jogador é desligado. Zero alocação por quadro.
    /// </summary>
    public class SensacaoCamera : MonoBehaviour
    {
        private const float VelocidadeAndarReferencia = 3.2f;
        private const float VelocidadeNadarReferencia = 2.2f;
        private const float LimiarDanoBrusco = 3f;

        [Header("Campo de visão (P7-01)")]
        [Tooltip("Campo de visão vertical da câmera em celular paisagem (70 a 75°).")]
        [SerializeField, Range(60f, 85f)] private float campoDeVisao = 73f;

        [Header("Mergulho (M2-03)")]
        [Tooltip("Variação suave do campo de visão ao submergir a cabeça (sensação de refração na água).")]
        [SerializeField, Range(-15f, 0f)] private float deltaFovMergulho = -8f;
        [SerializeField, Min(0.5f)] private float suavizacaoFovMergulho = 5.5f;

        [Header("Balanço ao andar (P7-01)")]
        [Tooltip("Liga/desliga o balanço suave da câmera ao andar.")]
        [SerializeField] private bool balancoAoAndar = true;
        [SerializeField, Range(0f, 0.06f)] private float amplitudeVerticalPasso = 0.026f;
        [SerializeField, Range(0f, 0.04f)] private float amplitudeHorizontalPasso = 0.013f;
        [SerializeField, Range(0f, 1.5f)] private float inclinacaoPassoGraus = 0.35f;

        [Header("Braçadas (M2-05)")]
        [SerializeField, Min(0.5f)] private float duracaoCicloNado = 1.65f;
        [SerializeField, Min(0.5f)] private float duracaoCicloMergulho = 2.35f;
        [SerializeField, Range(0f, 0.04f)] private float afundamentoPuxada = 0.024f;
        [SerializeField, Range(0f, 1.5f)] private float rolagemNado = 0.8f;

        [Header("Inclinação com a jangada (P7-01)")]
        [Tooltip("Fração da inclinação da jangada passada para a câmera (suave, sem enjoar).")]
        [SerializeField, Range(0f, 0.7f)] private float fatorInclinacaoJangada = 0.35f;
        [SerializeField, Range(0f, 6f)] private float limiteInclinacaoJangada = 3.0f;
        [SerializeField, Min(0.5f)] private float suavizacaoJangada = 5.5f;

        private static SensacaoCamera instancia;

        /// <summary>Configuração global do balanço ao andar (ligado por padrão; pronta para tela de opções).</summary>
        public static bool BalancoAtivo { get; set; } = true;

        private static float multiplicadorBalanco = 1f;
        /// <summary>Único ganho do balanço da câmera: 0 desliga sem parar as braçadas.</summary>
        public static float MultiplicadorBalanco
        {
            get => multiplicadorBalanco;
            set => multiplicadorBalanco = Mathf.Clamp01(value);
        }

        private JogadorControle jogador;
        private CharacterController controlador;
        private Transform cabeca;
        private Camera cameraPrincipal;
        private Jangada jangada;

        private Vector3 posicaoBaseCabeca = new Vector3(0f, 1.6f, 0f);
        private bool configurado;

        // Rastreamento de movimento (sem lixo, respeitando OrigemFlutuante)
        private bool temPosicaoAnterior;
        private bool estavaNaJangada;
        private Vector3 ultimaPosicaoLocalJangada;
        private Vector3 ultimaPosicaoMundo;
        private float intensidadeMovimento;
        private float fatorNado;
        private float fasePasso;

        // Relógio único: AnimacaoMao lê estes valores depois do Update do jogador.
        public float FaseBracada { get; private set; }
        public float IntensidadeNado { get; private set; }
        public float ImersaoNado { get; private set; }
        public float FaseFlutuacao { get; private set; }

        // Inclinação suavizada acompanhando a jangada (arfagem X, rolagem Z)
        private float arfagemJangada;
        private float rolagemJangada;

        // Tremida curta (golpe / mordida)
        private float duracaoTremida;
        private float restanteTremida;
        private float intensidadeTremida;
        private float frequenciaTremida = 28f;
        private float faseTremida;
        private float sementeTremida;

        // Detecção de dano/mordida sem editar Partida.cs ou StatusJogador.cs
        private Partida partidaLigada;
        private bool temVidaAnterior;
        private float vidaAnterior;
        private int ultimoQuadroDano = -1;
        private string avisoMordidaCache;
        private int versaoAvisoMordida = -1;

        // Transição suave de FOV ao mergulhar (M2-03)
        private float fatorFovMergulho;
        private float ultimoFovAplicado = -1f;

        public float CampoDeVisao
        {
            get => campoDeVisao;
            set
            {
                campoDeVisao = Mathf.Clamp(value, 60f, 85f);
                AplicarFovAtual(forcar: true);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEstaticos()
        {
            instancia = null;
            BalancoAtivo = true;
            MultiplicadorBalanco = 1f;
        }

        private void OnEnable()
        {
            Configuracoes.Mudou += AplicarConfiguracoes;
            AplicarConfiguracoes();
        }

        private void OnDisable() => Configuracoes.Mudou -= AplicarConfiguracoes;

        /// <summary>V1-05: campo de visão e balanço mudam na hora; sem balanço, a câmera também não inclina com a jangada.</summary>
        private void AplicarConfiguracoes()
        {
            MultiplicadorBalanco = Configuracoes.BalancoCamera ? 1f : 0f;
            CampoDeVisao = Configuracoes.CampoVisao;
        }

        public void Configurar(JogadorControle controle, Transform alvoCabeca, Jangada alvoJangada)
        {
            jogador = controle;
            controlador = controle != null ? controle.GetComponent<CharacterController>() : null;
            cabeca = alvoCabeca;
            jangada = alvoJangada;

            if (cabeca != null)
            {
                posicaoBaseCabeca = cabeca.localPosition;
                cameraPrincipal = cabeca.GetComponent<Camera>();
                AplicarFovAtual(forcar: true);
            }

            instancia = this;
            configurado = true;
            ReiniciarMovimento();
        }

        private void Awake()
        {
            OrigemFlutuante.Recentrou += AoRecentrar;
            if (instancia == null) instancia = this;
        }

        private void OnDestroy()
        {
            OrigemFlutuante.Recentrou -= AoRecentrar;
            if (partidaLigada != null)
            {
                partidaLigada.Mensagem -= AoReceberMensagem;
                partidaLigada = null;
            }
            if (instancia == this) instancia = null;
        }

        private void AoRecentrar(Vector3 deslocamento)
        {
            ultimaPosicaoMundo += deslocamento;
        }

        /// <summary>Descarta a posição anterior após teleporte para evitar pico no balanço.</summary>
        public void ReiniciarMovimento()
        {
            intensidadeMovimento = 0f;
            fatorNado = 0f;
            FaseBracada = IntensidadeNado = ImersaoNado = FaseFlutuacao = 0f;
            arfagemJangada = 0f;
            rolagemJangada = 0f;
            fatorFovMergulho = 0f;
            AplicarFovAtual(forcar: true);
            RegistrarPosicao();
        }

        private void RegistrarPosicao()
        {
            temPosicaoAnterior = false;
            if (jogador != null)
            {
                estavaNaJangada = jogador.NaJangada;
                ultimaPosicaoMundo = jogador.transform.position;
                if (jangada != null) ultimaPosicaoLocalJangada = jangada.transform.InverseTransformPoint(ultimaPosicaoMundo);
                temPosicaoAnterior = true;
            }
        }

        /// <summary>Tremida curta ao golpear com a lança (mais firme quando acerta o tubarão).</summary>
        public static void TremerGolpe(bool acertou)
        {
            if (instancia == null) return;
            var config = ConfiguracaoCombate.Atual;
            if (config == null) return;
            RetornoArma retorno = config.retornoCorpoACorpo;
            instancia.DispararTremida(retorno.intensidadeCamera * (acertou ? 1f : 0.45f),
                retorno.duracaoCamera, retorno.frequenciaCamera);
        }

        /// <summary>Arco/besta dão um pulso seco; canhão dá um tranco mais pesado e um pouco mais longo.</summary>
        public static void TremerDisparo(TipoArma tipo)
        {
            if (instancia == null) return;
            var config = ConfiguracaoCombate.Atual;
            if (config == null) return;
            RetornoArma retorno = config.Retorno(tipo);
            instancia.DispararTremida(retorno.intensidadeCamera, retorno.duracaoCamera, retorno.frequenciaCamera);
        }

        /// <summary>Tremida curta ao ser mordido ou sofrer impacto forte.</summary>
        public static void TremerDano(float intensidade = 1f)
        {
            if (instancia == null) return;
            instancia.DispararTremida(Mathf.Clamp(intensidade, 0.2f, 1.5f), 0.28f, 34f);
        }

        private void DispararTremida(float intensidade, float duracao, float frequencia)
        {
            if (!Configuracoes.TremidaCamera) return;
            float forcaRestante = duracaoTremida > 0f
                ? intensidadeTremida * (restanteTremida / duracaoTremida)
                : 0f;

            if (intensidade >= forcaRestante)
            {
                intensidadeTremida = intensidade;
                duracaoTremida = Mathf.Max(0.05f, duracao);
                restanteTremida = duracaoTremida;
                frequenciaTremida = frequencia;
                sementeTremida = (Time.frameCount * 1.6180339f) % 100f;
                faseTremida = 0f;
            }
        }

        /// <summary>Chamado ao fim de <see cref="JogadorControle.Update"/> com a arfagem base do olhar.</summary>
        public void AtualizarCamera(float dt, float pitchBase)
        {
            if (!configurado || cabeca == null || jogador == null) return;
            if (dt <= 0f || PausaJogo.Pausado || Time.timeScale <= 0f) return;
            float dtSeguro = Mathf.Min(dt, 0.05f);

            if (jangada == null && Partida.Instancia != null) jangada = Partida.Instancia.Jangada;
            VerificarDano();

            AtualizarMovimento(dtSeguro);
            AtualizarRitmoNado(dtSeguro);
            AtualizarFovMergulho(dtSeguro);
            AtualizarInclinacaoJangada(dtSeguro);

            Vector3 deslocamentoPos = Vector3.zero;
            Vector3 deslocamentoRot = Vector3.zero;

            SomarBalancoPasso(ref deslocamentoPos, ref deslocamentoRot);
            SomarBalancoNado(ref deslocamentoPos, ref deslocamentoRot);

            deslocamentoRot.x += arfagemJangada;
            deslocamentoRot.z += rolagemJangada;

            float ganhoBalanco = BalancoAtivo ? MultiplicadorBalanco : 0f;
            deslocamentoPos *= ganhoBalanco;
            deslocamentoRot *= ganhoBalanco;

            SomarTremida(dtSeguro, ref deslocamentoPos, ref deslocamentoRot);

            cabeca.localPosition = posicaoBaseCabeca + deslocamentoPos;
            cabeca.localRotation = Quaternion.Euler(
                Mathf.Clamp(pitchBase + deslocamentoRot.x, -88f, 88f),
                deslocamentoRot.y,
                deslocamentoRot.z);
        }

        private void VerificarDano()
        {
            Partida partida = Partida.Instancia;
            if (partida == null) return;

            if (partidaLigada != partida)
            {
                if (partidaLigada != null) partidaLigada.Mensagem -= AoReceberMensagem;
                partidaLigada = partida;
                partidaLigada.Mensagem += AoReceberMensagem;
            }

            if (partida.Estado == null) return;
            float vidaAtual = partida.Estado.vida;
            if (!temVidaAnterior)
            {
                vidaAnterior = vidaAtual;
                temVidaAnterior = true;
                return;
            }

            float queda = vidaAnterior - vidaAtual;
            vidaAnterior = vidaAtual;

            if (queda >= LimiarDanoBrusco && ultimoQuadroDano != Time.frameCount)
            {
                ultimoQuadroDano = Time.frameCount;
                float fator = Mathf.Clamp(queda / 20f, 0.65f, 1.25f);
                DispararTremida(fator, 0.28f, 34f);
            }
        }

        private void AoReceberMensagem(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return;
            if (versaoAvisoMordida != Textos.Versao)
            {
                avisoMordidaCache = Textos.T("aviso.mordida");
                versaoAvisoMordida = Textos.Versao;
            }

            if (texto == avisoMordidaCache && ultimoQuadroDano != Time.frameCount)
            {
                ultimoQuadroDano = Time.frameCount;
                DispararTremida(1.05f, 0.30f, 34f);
            }
        }

        private void AtualizarMovimento(float dt)
        {
            float velocidadeHorizontal = 0f;
            bool nadando = jogador.Nadando;
            bool naJangada = jogador.NaJangada;
            bool noAr = false;

            if (!temPosicaoAnterior || naJangada != estavaNaJangada)
            {
                RegistrarPosicao();
            }
            else if (naJangada && jangada != null)
            {
                Vector3 localAtual = jangada.transform.InverseTransformPoint(jogador.transform.position);
                Vector3 delta = localAtual - ultimaPosicaoLocalJangada;
                ultimaPosicaoLocalJangada = localAtual;
                ultimaPosicaoMundo = jogador.transform.position;
                noAr = localAtual.y > 0.08f;
                delta.y = 0f;
                if (delta.sqrMagnitude < 2.25f) velocidadeHorizontal = delta.magnitude / dt;
            }
            else
            {
                Vector3 mundoAtual = jogador.transform.position;
                Vector3 delta = mundoAtual - ultimaPosicaoMundo;
                ultimaPosicaoMundo = mundoAtual;
                noAr = !nadando && controlador != null && !controlador.isGrounded;
                delta.y = 0f;
                if (delta.sqrMagnitude < 2.25f) velocidadeHorizontal = delta.magnitude / dt;
            }

            float referencia = nadando ? VelocidadeNadarReferencia : VelocidadeAndarReferencia;
            float alvo = noAr ? 0f : Mathf.Clamp01(velocidadeHorizontal / referencia);
            if (alvo < 0.06f) alvo = 0f;

            intensidadeMovimento = Mathf.Lerp(intensidadeMovimento, alvo, 1f - Mathf.Exp(-9f * dt));
            fatorNado = Mathf.Lerp(fatorNado, nadando ? 1f : 0f, 1f - Mathf.Exp(-6f * dt));

            float frequencia = Mathf.Lerp(8.8f, 3.8f, fatorNado);
            if (intensidadeMovimento > 0.01f)
            {
                fasePasso += dt * frequencia * (0.45f + 0.55f * intensidadeMovimento);
                if (fasePasso > Mathf.PI * 200f) fasePasso -= Mathf.PI * 200f;
            }
        }

        private void SomarBalancoPasso(ref Vector3 pos, ref Vector3 rot)
        {
            if (!balancoAoAndar || !BalancoAtivo || intensidadeMovimento <= 0.002f) return;

            float peso = intensidadeMovimento * (1f - fatorNado);
            float ampY = Mathf.Lerp(amplitudeVerticalPasso, amplitudeVerticalPasso * 0.75f, fatorNado);
            float ampX = Mathf.Lerp(amplitudeHorizontalPasso, amplitudeHorizontalPasso * 0.75f, fatorNado);
            float ampRoll = Mathf.Lerp(inclinacaoPassoGraus, inclinacaoPassoGraus * 1.15f, fatorNado);

            float ondaX = Mathf.Cos(fasePasso);
            float ondaY = Mathf.Sin(fasePasso * 2f);

            pos.x += ondaX * ampX * peso;
            pos.y += ondaY * ampY * peso;
            rot.z -= ondaX * ampRoll * peso;
        }

        private void AtualizarRitmoNado(float dt)
        {
            bool nadando = jogador.Nadando;
            bool comandando = !Entrada.Bloqueado
                && (Entrada.Mover.sqrMagnitude > 0.0025f || Entrada.PularSegurando);
            // Ondas, empuxo e correnteza não disparam braçadas quando o jogador está parado.
            float alvo = nadando && comandando
                ? Mathf.Clamp01(jogador.VelocidadeMovimento.magnitude / Mathf.Max(0.1f, jogador.VelocidadeNadoReferencia))
                : 0f;
            IntensidadeNado = Mathf.Lerp(IntensidadeNado, alvo, 1f - Mathf.Exp(-7f * dt));
            ImersaoNado = Mathf.Lerp(ImersaoNado, nadando && jogador.CabecaSubmersa ? 1f : 0f,
                1f - Mathf.Exp(-4f * dt));
            if (!nadando) return;
            FaseFlutuacao = Mathf.Repeat(FaseFlutuacao + dt * 1.5f, Mathf.PI * 2f);
            float duracao = Mathf.Max(0.5f, Mathf.Lerp(duracaoCicloNado, duracaoCicloMergulho, ImersaoNado));
            FaseBracada = Mathf.Repeat(FaseBracada + dt / duracao
                * Mathf.Lerp(0.35f, 1f, IntensidadeNado), 1f);
        }

        /// <summary>Envelope da puxada (mesmos marcos da trajetória dos braços).</summary>
        public static float PulsoPuxada(float fase)
        {
            fase = Mathf.Repeat(fase, 1f);
            if (fase <= 0.28f || fase >= 0.72f) return 0f;
            float onda = Mathf.Sin((fase - 0.28f) / 0.44f * Mathf.PI);
            return onda * onda;
        }

        private void SomarBalancoNado(ref Vector3 pos, ref Vector3 rot)
        {
            if (!balancoAoAndar || !BalancoAtivo || !jogador.Nadando) return;
            float direita = PulsoPuxada(FaseBracada);
            float esquerda = PulsoPuxada(FaseBracada + 0.5f);
            float peso = fatorNado * IntensidadeNado;
            float alternancia = direita - esquerda;
            pos.x += alternancia * 0.009f * peso;
            pos.y -= (direita + esquerda) * afundamentoPuxada * peso;
            pos.y += Mathf.Sin(FaseFlutuacao) * 0.004f * fatorNado * (1f - IntensidadeNado);
            rot.x += (direita + esquerda) * 0.35f * peso;
            rot.z += alternancia * rolagemNado * peso;
        }

        private void AtualizarFovMergulho(float dt)
        {
            bool submerso = jogador.CabecaSubmersa || EmbaixoDagua.Submerso;
            float alvo = submerso ? 1f : 0f;
            fatorFovMergulho = Mathf.Lerp(fatorFovMergulho, alvo, 1f - Mathf.Exp(-suavizacaoFovMergulho * dt));
            if (Mathf.Abs(fatorFovMergulho - alvo) < 0.001f) fatorFovMergulho = alvo;
            AplicarFovAtual(forcar: false);
        }

        private void AplicarFovAtual(bool forcar)
        {
            if (cameraPrincipal == null) return;
            float fov = campoDeVisao + deltaFovMergulho * fatorFovMergulho;
            if (forcar || Mathf.Abs(fov - ultimoFovAplicado) > 0.01f)
            {
                ultimoFovAplicado = fov;
                cameraPrincipal.fieldOfView = fov;
            }
        }

        private void AtualizarInclinacaoJangada(float dt)
        {
            float arfagemAlvo = 0f;
            float rolagemAlvo = 0f;

            if (jogador.NaJangada && jangada != null)
            {
                // Projeta o "cima" inclinado da jangada nos eixos horizontais do jogador:
                // assim arfagem e rolagem acompanham o convés em qualquer direção que ele olhe.
                Vector3 cimaJangada = jangada.transform.up;
                float frenteDot = Mathf.Clamp(Vector3.Dot(cimaJangada, jogador.transform.forward), -1f, 1f);
                float ladoDot = Mathf.Clamp(Vector3.Dot(cimaJangada, jogador.transform.right), -1f, 1f);

                arfagemAlvo = Mathf.Clamp(Mathf.Asin(frenteDot) * Mathf.Rad2Deg * fatorInclinacaoJangada,
                    -limiteInclinacaoJangada, limiteInclinacaoJangada);
                rolagemAlvo = Mathf.Clamp(-Mathf.Asin(ladoDot) * Mathf.Rad2Deg * fatorInclinacaoJangada,
                    -limiteInclinacaoJangada, limiteInclinacaoJangada);
            }

            float fator = 1f - Mathf.Exp(-suavizacaoJangada * dt);
            arfagemJangada = Mathf.Lerp(arfagemJangada, arfagemAlvo, fator);
            rolagemJangada = Mathf.Lerp(rolagemJangada, rolagemAlvo, fator);
        }

        private void SomarTremida(float dt, ref Vector3 pos, ref Vector3 rot)
        {
            if (restanteTremida <= 0f) return;

            restanteTremida = Mathf.Max(0f, restanteTremida - dt);
            faseTremida += dt * frequenciaTremida;

            float progresso = duracaoTremida > 0f ? restanteTremida / duracaoTremida : 0f;
            float decaimento = progresso * progresso * intensidadeTremida;

            float ondaA = Mathf.Sin(faseTremida + sementeTremida);
            float ondaB = Mathf.Cos(faseTremida * 1.37f + sementeTremida * 2.1f);
            float ondaC = Mathf.Sin(faseTremida * 0.83f - sementeTremida * 1.4f);

            rot.x += ondaA * 1.6f * decaimento;
            rot.y += ondaB * 1.2f * decaimento;
            rot.z += ondaC * 2.1f * decaimento;

            pos.x += ondaB * 0.018f * decaimento;
            pos.y += ondaA * 0.014f * decaimento;
        }
    }
}
